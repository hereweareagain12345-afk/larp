//! Intel XeSS Frame Generation (XeFG 3.0.2) via `libxess_fg.dll` proxy swap chain.
//!
//! Wraps the DXGI swap chain via `xefgSwapChainD3D12InitFromSwapChainDesc` so XeSS-FG
//! drives its own hardware-paced presentation thread (supporting 2x / 3x / 4x frame
//! generation on AMD, Intel, and NVIDIA D3D12 GPUs).

use std::collections::VecDeque;
use std::ffi::{CStr, c_char, c_void};
use std::path::{Path, PathBuf};
use std::sync::{Arc, Mutex, OnceLock};
use std::sync::atomic::{AtomicBool, AtomicU32, AtomicU64, Ordering::Relaxed};

use windows::Win32::Foundation::{HMODULE, HWND};
use windows::Win32::Graphics::Direct3D12::{
    D3D12_RESOURCE_STATE_NON_PIXEL_SHADER_RESOURCE, D3D12_RESOURCE_STATES, ID3D12CommandQueue,
    ID3D12Device, ID3D12Resource,
};
use windows::Win32::Graphics::Dxgi::{
    DXGI_SWAP_CHAIN_DESC1, DXGI_SWAP_CHAIN_FULLSCREEN_DESC, IDXGIFactory2, IDXGISwapChain3,
};
use windows::Win32::System::LibraryLoader::{GetProcAddress, LoadLibraryW};
use windows::core::{GUID, HSTRING, Interface, PCSTR};

// ---------------------------------------------------------------------------
// FFI definitions matching Intel XeSS SDK 3.0.2 (`xefg_swapchain.h` &
// `xefg_swapchain_d3d12.h`, `#pragma pack(push, 8)`).
// ---------------------------------------------------------------------------

type XefgHandle = *mut c_void;
type XellHandle = *mut c_void;
type XefgResult = i32;
type XellResult = i32;

const XEFG_SUCCESS: XefgResult = 0;
const XELL_SUCCESS: XellResult = 0;
const XEFG_USE_MAX_INTERPOLATED: u32 = u32::MAX;

#[repr(C)]
#[derive(Clone, Copy)]
struct XellSleepParams {
    minimum_interval_us: u32,
    flags: u32, // bit 0: bLowLatencyMode
}

const XEFG_INIT_FLAG_INVERTED_DEPTH: u32 = 1 << 0;
const XEFG_INIT_FLAG_JITTERED_MV: u32 = 1 << 4;

const XEFG_RES_DEPTH: u32 = 1;
const XEFG_RES_MOTION_VECTOR: u32 = 2;

const XEFG_RV_UNTIL_NEXT_PRESENT: u32 = 0;
const XEFG_UI_MODE_NONE: u32 = 1;

#[repr(C)]
#[derive(Clone, Copy, Default)]
struct XefgVersion {
    major: u16,
    minor: u16,
    patch: u16,
    reserved: u16,
}

#[repr(C)]
#[derive(Clone, Copy, Default)]
struct Xefg2d {
    x: u32,
    y: u32,
}

#[repr(C)]
#[derive(Clone, Copy)]
struct XefgFrameConstants {
    view_matrix: [f32; 16],
    projection_matrix: [f32; 16],
    jitter_offset_x: f32,
    jitter_offset_y: f32,
    motion_vector_scale_x: f32,
    motion_vector_scale_y: f32,
    reset_history: u32,
    frame_render_time: f32,
}

#[repr(C)]
#[derive(Clone, Copy, Default)]
struct XefgProperties {
    required_descriptor_count: u32,
    temp_buffer_heap_size: u64,
    temp_texture_heap_size: u64,
    constant_buffer_size: u64,
    max_supported_interpolations: u32,
}

#[repr(C)]
#[derive(Clone, Copy, Default)]
struct XefgPresentStatus {
    frames_presented: u32,
    frame_gen_result: XefgResult,
    is_frame_gen_enabled: u32,
}

#[repr(C)]
struct XefgD3d12InitParams {
    application_swap_chain: *mut c_void, // IDXGISwapChain*
    init_flags: u32,
    max_interpolated_frames: u32,
    creation_node_mask: u32,
    visible_node_mask: u32,
    temp_buffer_heap: *mut c_void, // ID3D12Heap*
    buffer_heap_offset: u64,
    temp_texture_heap: *mut c_void, // ID3D12Heap*
    texture_heap_offset: u64,
    pipeline_library: *mut c_void, // ID3D12PipelineLibrary*
    ui_mode: u32,
}

#[repr(C)]
struct XefgD3d12ResourceData {
    res_type: u32,
    validity: u32,
    resource_base: Xefg2d,
    resource_size: Xefg2d,
    resource: *mut c_void, // ID3D12Resource*
    incoming_state: D3D12_RESOURCE_STATES,
}

type FnGetVersion = unsafe extern "C" fn(*mut XefgVersion) -> XefgResult;
type FnCreateContext = unsafe extern "C" fn(*mut c_void, *mut XefgHandle) -> XefgResult;
type FnDestroy = unsafe extern "C" fn(XefgHandle) -> XefgResult;
type FnGetProperties = unsafe extern "C" fn(XefgHandle, *mut XefgProperties) -> XefgResult;
type FnInitFromDesc = unsafe extern "C" fn(
    XefgHandle,
    HWND,
    *const DXGI_SWAP_CHAIN_DESC1,
    *const DXGI_SWAP_CHAIN_FULLSCREEN_DESC,
    *mut c_void, // ID3D12CommandQueue*
    *mut c_void, // IDXGIFactory2*
    *const XefgD3d12InitParams,
) -> XefgResult;
type FnGetSwapChainPtr = unsafe extern "C" fn(XefgHandle, *const GUID, *mut *mut c_void) -> XefgResult;
type FnSetEnabled = unsafe extern "C" fn(XefgHandle, u32) -> XefgResult;
type FnSetNumInterpolated = unsafe extern "C" fn(XefgHandle, u32) -> XefgResult;
type FnTagConstants = unsafe extern "C" fn(XefgHandle, u32, *const XefgFrameConstants) -> XefgResult;
type FnTagResource =
    unsafe extern "C" fn(XefgHandle, *mut c_void, u32, *const XefgD3d12ResourceData) -> XefgResult;
type FnSetPresentId = unsafe extern "C" fn(XefgHandle, u32) -> XefgResult;
type FnGetLastPresentStatus = unsafe extern "C" fn(XefgHandle, *mut XefgPresentStatus) -> XefgResult;
type FnSetLoggingCallback = unsafe extern "C" fn(
    XefgHandle,
    u32,
    unsafe extern "C" fn(*const c_char, u32, *mut c_void),
    *mut c_void,
) -> XefgResult;

type FnSetLatencyReduction = unsafe extern "C" fn(XefgHandle, XellHandle) -> XefgResult;
type FnXellCreateContext = unsafe extern "C" fn(*mut c_void, *mut XellHandle) -> XellResult;
type FnXellDestroyContext = unsafe extern "C" fn(XellHandle) -> XellResult;
type FnXellSetSleepMode = unsafe extern "C" fn(XellHandle, *const XellSleepParams) -> XellResult;

struct Api {
    _module: HMODULE,
    _xell_module: HMODULE,
    version: XefgVersion,
    create_context: FnCreateContext,
    destroy: FnDestroy,
    get_properties: FnGetProperties,
    init_from_desc: FnInitFromDesc,
    get_swap_chain_ptr: FnGetSwapChainPtr,
    set_enabled: FnSetEnabled,
    set_num_interpolated: Option<FnSetNumInterpolated>,
    tag_constants: FnTagConstants,
    tag_resource: FnTagResource,
    set_present_id: FnSetPresentId,
    get_last_present_status: FnGetLastPresentStatus,
    set_logging_callback: Option<FnSetLoggingCallback>,
    set_latency_reduction: FnSetLatencyReduction,
    xell_create_context: FnXellCreateContext,
    xell_destroy_context: FnXellDestroyContext,
    xell_set_sleep_mode: Option<FnXellSetSleepMode>,
}

// SAFETY: loaded DLL function pointers live for the lifetime of the process.
unsafe impl Send for Api {}
unsafe impl Sync for Api {}

static API: OnceLock<Result<Api, String>> = OnceLock::new();

unsafe extern "C" fn xefg_log_cb(msg: *const c_char, level: u32, _user: *mut c_void) {
    if msg.is_null() {
        return;
    }
    let text = unsafe { CStr::from_ptr(msg) }.to_string_lossy();
    match level {
        3 => tracing::error!(target: "larp_gpu::xefg", "XeFG: {text}"),
        2 => tracing::warn!(target: "larp_gpu::xefg", "XeFG: {text}"),
        1 => tracing::info!(target: "larp_gpu::xefg", "XeFG: {text}"),
        _ => tracing::debug!(target: "larp_gpu::xefg", "XeFG: {text}"),
    }
}

fn find_dll() -> Option<PathBuf> {
    if let Some(dir) = std::env::var_os("LARP_XEFG_PATH") {
        let p = Path::new(&dir).join("libxess_fg.dll");
        if p.is_file() {
            return Some(p);
        }
    }
    if let Ok(exe) = std::env::current_exe()
        && let Some(dir) = exe.parent()
    {
        for rel in ["xefg/libxess_fg.dll", "libxess_fg.dll"] {
            let p = dir.join(rel);
            if p.is_file() {
                return Some(p);
            }
        }
    }
    None
}

fn load_api() -> &'static Result<Api, String> {
    API.get_or_init(|| {
        let Some(path) = find_dll() else {
            return Err("libxess_fg.dll not found beside executable (bin/xefg/)".to_owned());
        };
        let dir = path.parent().ok_or_else(|| "invalid libxess_fg.dll path".to_owned())?;
        let xell_path = dir.join("libxell.dll");
        if !xell_path.is_file() {
            return Err(format!("libxell.dll not found next to {}", path.display()));
        }
        let xell_w = HSTRING::from(xell_path.as_os_str());
        let xell_module = unsafe { LoadLibraryW(&xell_w) }
            .map_err(|e| format!("LoadLibraryW({}): {e}", xell_path.display()))?;
        let w = HSTRING::from(path.as_os_str());
        let module = unsafe { LoadLibraryW(&w) }.map_err(|e| format!("LoadLibraryW({}): {e}", path.display()))?;
        unsafe {
            macro_rules! sym {
                ($m:expr, $name:literal, $ty:ty) => {{
                    let p = GetProcAddress($m, PCSTR(concat!($name, "\0").as_ptr()))
                        .ok_or_else(|| format!("missing export {}", $name))?;
                    std::mem::transmute::<_, $ty>(p)
                }};
            }
            macro_rules! opt_sym {
                ($m:expr, $name:literal, $ty:ty) => {{
                    GetProcAddress($m, PCSTR(concat!($name, "\0").as_ptr()))
                        .map(|p| std::mem::transmute::<_, $ty>(p))
                }};
            }
            let get_version: FnGetVersion = sym!(module, "xefgSwapChainGetVersion", FnGetVersion);
            let mut version = XefgVersion::default();
            let _ = get_version(&mut version);
            let api = Api {
                _module: module,
                _xell_module: xell_module,
                version,
                create_context: sym!(module, "xefgSwapChainD3D12CreateContext", FnCreateContext),
                destroy: sym!(module, "xefgSwapChainDestroy", FnDestroy),
                get_properties: sym!(module, "xefgSwapChainGetProperties", FnGetProperties),
                init_from_desc: sym!(module, "xefgSwapChainD3D12InitFromSwapChainDesc", FnInitFromDesc),
                get_swap_chain_ptr: sym!(module, "xefgSwapChainD3D12GetSwapChainPtr", FnGetSwapChainPtr),
                set_enabled: sym!(module, "xefgSwapChainSetEnabled", FnSetEnabled),
                set_num_interpolated: opt_sym!(module, "xefgSwapChainSetNumInterpolatedFrames", FnSetNumInterpolated),
                tag_constants: sym!(module, "xefgSwapChainTagFrameConstants", FnTagConstants),
                tag_resource: sym!(module, "xefgSwapChainD3D12TagFrameResource", FnTagResource),
                set_present_id: sym!(module, "xefgSwapChainSetPresentId", FnSetPresentId),
                get_last_present_status: sym!(module, "xefgSwapChainGetLastPresentStatus", FnGetLastPresentStatus),
                set_logging_callback: opt_sym!(module, "xefgSwapChainSetLoggingCallback", FnSetLoggingCallback),
                set_latency_reduction: sym!(module, "xefgSwapChainSetLatencyReduction", FnSetLatencyReduction),
                xell_create_context: sym!(xell_module, "xellD3D12CreateContext", FnXellCreateContext),
                xell_destroy_context: sym!(xell_module, "xellDestroyContext", FnXellDestroyContext),
                xell_set_sleep_mode: opt_sym!(xell_module, "xellSetSleepMode", FnXellSetSleepMode),
            };
            tracing::info!(
                dll = %path.display(),
                version = format_args!("{}.{}.{}", version.major, version.minor, version.patch),
                "XeFG: loaded Intel XeSS-FG library"
            );
            Ok(api)
        }
    })
}

pub(crate) fn available() -> Result<u32, String> {
    let _api = load_api().as_ref().map_err(Clone::clone)?;
    // XeSS-FG 3.x supports up to 3 interpolated frames (4x) on supported hardware,
    // or at least 1 (2x) on all SM 6.4+ GPUs.
    Ok(MAX_INTERPOLATIONS.load(Relaxed).max(1))
}

pub(crate) fn version_string() -> Option<String> {
    let api = load_api().as_ref().ok()?;
    Some(format!("{}.{}.{}", api.version.major, api.version.minor, api.version.patch))
}

struct ProxyState {
    handle: XefgHandle,
    _xell: XellHandle,
    max_interpolations: u32,
    enabled: bool,
    num_interpolated: u32,
    present_id: u32,
    logged_first: bool,
    /// Keep tagged input copies alive across frames while XeFG reads them.
    keep_alive: VecDeque<Arc<dyn std::any::Any + Send + Sync>>,
}

// SAFETY: protected by PROXY mutex.
unsafe impl Send for ProxyState {}

static PROXY: Mutex<Option<ProxyState>> = Mutex::new(None);
static ACTIVE: AtomicBool = AtomicBool::new(false);
static MAX_INTERPOLATIONS: AtomicU32 = AtomicU32::new(3);
static GENERATED_TOTAL: AtomicU64 = AtomicU64::new(0);

/// Returns whether the swap chain was created through the XeFG proxy.
pub(crate) fn proxy_ready() -> bool {
    ACTIVE.load(Relaxed)
}

/// Attempts to create the DXGI swap chain wrapped by Intel XeSS-FG.
/// Returns `Ok(IDXGISwapChain3)` if XeFG initialized cleanly, or `Err(reason)`
/// so the caller can fall back to a plain DXGI swap chain.
pub(crate) fn create_swap_chain(
    device: &ID3D12Device,
    queue: &ID3D12CommandQueue,
    factory: &IDXGIFactory2,
    hwnd: HWND,
    desc: &DXGI_SWAP_CHAIN_DESC1,
) -> Result<IDXGISwapChain3, String> {
    let api = load_api().as_ref().map_err(Clone::clone)?;
    unsafe {
        let mut xell: XellHandle = std::ptr::null_mut();
        let rx = (api.xell_create_context)(device.as_raw(), &mut xell);
        if rx != XELL_SUCCESS || xell.is_null() {
            return Err(format!("xellD3D12CreateContext failed ({rx})"));
        }
        if let Some(set_sleep) = api.xell_set_sleep_mode {
            let params = XellSleepParams { minimum_interval_us: 0, flags: 1 };
            let _ = set_sleep(xell, &params);
        }
        let mut handle: XefgHandle = std::ptr::null_mut();
        let r = (api.create_context)(device.as_raw(), &mut handle);
        if r != XEFG_SUCCESS || handle.is_null() {
            let _ = (api.xell_destroy_context)(xell);
            return Err(format!("xefgSwapChainD3D12CreateContext failed ({r})"));
        }
        if let Some(set_log) = api.set_logging_callback {
            let _ = set_log(handle, 2, xefg_log_cb, std::ptr::null_mut());
        }
        let r = (api.set_latency_reduction)(handle, xell);
        if r != XEFG_SUCCESS {
            let _ = (api.destroy)(handle);
            let _ = (api.xell_destroy_context)(xell);
            return Err(format!("xefgSwapChainSetLatencyReduction failed ({r})"));
        }
        let mut props = XefgProperties::default();
        let _ = (api.get_properties)(handle, &mut props);
        let max_interp = props.max_supported_interpolations.clamp(1, 3);
        MAX_INTERPOLATIONS.store(max_interp, Relaxed);

        let init = XefgD3d12InitParams {
            application_swap_chain: std::ptr::null_mut(),
            init_flags: XEFG_INIT_FLAG_INVERTED_DEPTH,
            max_interpolated_frames: XEFG_USE_MAX_INTERPOLATED,
            creation_node_mask: 0,
            visible_node_mask: 0,
            temp_buffer_heap: std::ptr::null_mut(),
            buffer_heap_offset: 0,
            temp_texture_heap: std::ptr::null_mut(),
            texture_heap_offset: 0,
            pipeline_library: std::ptr::null_mut(),
            ui_mode: XEFG_UI_MODE_NONE,
        };
        let r = (api.init_from_desc)(
            handle,
            hwnd,
            desc,
            std::ptr::null(),
            queue.as_raw(),
            factory.as_raw(),
            &init,
        );
        if r != XEFG_SUCCESS {
            let _ = (api.destroy)(handle);
            let _ = (api.xell_destroy_context)(xell);
            return Err(format!("xefgSwapChainD3D12InitFromSwapChainDesc failed ({r})"));
        }
        let mut sc_raw: *mut c_void = std::ptr::null_mut();
        let r = (api.get_swap_chain_ptr)(handle, &IDXGISwapChain3::IID, &mut sc_raw);
        if r != XEFG_SUCCESS || sc_raw.is_null() {
            let _ = (api.destroy)(handle);
            let _ = (api.xell_destroy_context)(xell);
            return Err(format!("xefgSwapChainD3D12GetSwapChainPtr failed ({r})"));
        }
        // Start disabled until frames with valid depth/MV arrive and user enables XeFG.
        let _ = (api.set_enabled)(handle, 0);
        let swap_chain = IDXGISwapChain3::from_raw(sc_raw);
        let _ = (api.get_properties)(handle, &mut props);
        let max_interp = props.max_supported_interpolations.clamp(1, 3);
        MAX_INTERPOLATIONS.store(max_interp, Relaxed);
        *PROXY.lock().unwrap_or_else(|e| e.into_inner()) = Some(ProxyState {
            handle,
            _xell: xell,
            max_interpolations: max_interp,
            enabled: false,
            num_interpolated: 1,
            present_id: 1,
            logged_first: false,
            keep_alive: VecDeque::new(),
        });
        ACTIVE.store(true, Relaxed);
        tracing::info!(
            max_interpolations = max_interp,
            "XeFG: proxy swap chain initialized (supports up to {}x frame generation)",
            max_interp + 1
        );
        Ok(swap_chain)
    }
}

pub(crate) struct FrameInput {
    pub(crate) depth: ID3D12Resource,
    pub(crate) vectors: ID3D12Resource,
    pub(crate) render: [u32; 2],
    pub(crate) vectors_size: [u32; 2],
    pub(crate) jitter: [f32; 2],
    pub(crate) vectors_scale: [f32; 2],
    pub(crate) view_matrix: [f32; 16],
    pub(crate) projection_matrix: [f32; 16],
    pub(crate) reset: bool,
    pub(crate) frame_ms: f32,
    pub(crate) keep: Arc<dyn std::any::Any + Send + Sync>,
}

/// Called right before `swap_chain.Present()` when the swap chain is XeFG-wrapped.
pub(crate) fn before_present(wanted_frames: u32, input: Option<FrameInput>) {
    let Ok(api) = load_api().as_ref() else { return };
    let mut guard = PROXY.lock().unwrap_or_else(|e| e.into_inner());
    let Some(state) = guard.as_mut() else { return };

    let want_enable = wanted_frames > 0 && input.is_some();
    if !want_enable {
        if state.enabled {
            unsafe {
                let _ = (api.set_enabled)(state.handle, 0);
            }
            state.enabled = false;
        }
        return;
    }

    let input = input.unwrap();
    let target_num = wanted_frames.clamp(1, state.max_interpolations);
    if target_num != state.num_interpolated {
        if let Some(set_num) = api.set_num_interpolated {
            let r = unsafe { set_num(state.handle, target_num) };
            if r == XEFG_SUCCESS {
                state.num_interpolated = target_num;
                tracing::info!(num_interpolated = target_num, "XeFG: set frame generation to {}x", target_num + 1);
            }
        }
    }
    if !state.enabled {
        let r = unsafe { (api.set_enabled)(state.handle, 1) };
        if r == XEFG_SUCCESS {
            state.enabled = true;
            tracing::info!(
                num_interpolated = state.num_interpolated,
                "XeFG: frame generation enabled ({}x)",
                state.num_interpolated + 1
            );
        } else {
            return;
        }
    }

    let pid = state.present_id;
    state.present_id = state.present_id.wrapping_add(1).max(1);

    let constants = XefgFrameConstants {
        view_matrix: input.view_matrix,
        projection_matrix: input.projection_matrix,
        jitter_offset_x: input.jitter[0],
        jitter_offset_y: input.jitter[1],
        motion_vector_scale_x: input.vectors_scale[0],
        motion_vector_scale_y: input.vectors_scale[1],
        reset_history: u32::from(input.reset),
        frame_render_time: input.frame_ms.clamp(1.0, 200.0),
    };
    let depth_data = XefgD3d12ResourceData {
        res_type: XEFG_RES_DEPTH,
        validity: XEFG_RV_UNTIL_NEXT_PRESENT,
        resource_base: Xefg2d { x: 0, y: 0 },
        resource_size: Xefg2d { x: input.render[0], y: input.render[1] },
        resource: input.depth.as_raw(),
        incoming_state: D3D12_RESOURCE_STATE_NON_PIXEL_SHADER_RESOURCE,
    };
    let mv_data = XefgD3d12ResourceData {
        res_type: XEFG_RES_MOTION_VECTOR,
        validity: XEFG_RV_UNTIL_NEXT_PRESENT,
        resource_base: Xefg2d { x: 0, y: 0 },
        resource_size: Xefg2d { x: input.vectors_size[0], y: input.vectors_size[1] },
        resource: input.vectors.as_raw(),
        incoming_state: D3D12_RESOURCE_STATE_NON_PIXEL_SHADER_RESOURCE,
    };

    unsafe {
        let _ = (api.tag_constants)(state.handle, pid, &constants);
        let _ = (api.tag_resource)(state.handle, std::ptr::null_mut(), pid, &depth_data);
        let _ = (api.tag_resource)(state.handle, std::ptr::null_mut(), pid, &mv_data);
        let _ = (api.set_present_id)(state.handle, pid);
    }

    // Keep copies alive for 4 frames while XeFG's async thread reads them.
    state.keep_alive.push_back(input.keep);
    while state.keep_alive.len() > 4 {
        state.keep_alive.pop_front();
    }
}

/// Called right after `swap_chain.Present()` to record generated frames for the F9 HUD.
pub(crate) fn after_present() {
    let Ok(api) = load_api().as_ref() else { return };
    let mut guard = PROXY.lock().unwrap_or_else(|e| e.into_inner());
    let Some(state) = guard.as_mut() else { return };
    if !state.enabled {
        return;
    }
    let mut status = XefgPresentStatus::default();
    let r = unsafe { (api.get_last_present_status)(state.handle, &mut status) };
    if r == XEFG_SUCCESS && status.is_frame_gen_enabled != 0 && status.frames_presented > 1 {
        let generated = u64::from(status.frames_presented - 1);
        GENERATED_TOTAL.fetch_add(generated, Relaxed);
        crate::overlay::perf::presented_extra(generated);
        if !state.logged_first {
            state.logged_first = true;
            tracing::info!(
                frames_presented = status.frames_presented,
                result = status.frame_gen_result,
                "XeFG: interpolated frames are now actively presenting"
            );
        }
    }
}

/// Called before `ResizeBuffers`: disable XeFG and release kept copies.
pub(crate) fn before_resize() {
    let Ok(api) = load_api().as_ref() else { return };
    let mut guard = PROXY.lock().unwrap_or_else(|e| e.into_inner());
    let Some(state) = guard.as_mut() else { return };
    if state.enabled {
        unsafe {
            let _ = (api.set_enabled)(state.handle, 0);
        }
        state.enabled = false;
    }
    state.keep_alive.clear();
}

pub(crate) fn generated_total() -> u64 {
    GENERATED_TOTAL.load(Relaxed)
}

pub(crate) fn is_enabled() -> bool {
    PROXY
        .lock()
        .unwrap_or_else(|e| e.into_inner())
        .as_ref()
        .is_some_and(|s| s.enabled)
}

pub(crate) fn current_multiplier() -> u32 {
    PROXY
        .lock()
        .unwrap_or_else(|e| e.into_inner())
        .as_ref()
        .filter(|s| s.enabled)
        .map_or(1, |s| s.num_interpolated + 1)
}
