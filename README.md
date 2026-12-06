# GTA VI · larp Optimized Edition (AMD & NVIDIA)

**English** | [简体中文](README.zh-CN.md)

An optimized, bilingual (English / 简体中文) Windows distribution and fork of [`gamingwithhomie/larp`](https://github.com/gamingwithhomie/larp) (`v1.1.6-amd` base) engineered for **long-session stability**, **zero progressive slowdown**, **native AMD RDNA 1–4 & NVIDIA RTX/GTX support**, and a **modern GUI launcher** with full 89-option graphics tuning.

---

## Key Highlights

### 1. Progressive Slowdown & VRAM Fragmentation Eliminated
- **5-Tier Size-Segregated D3D12MA Allocator** (`crates/larp-gpu/d3d12ma/shim.cpp`): Replaces coarse 64 MiB mixed pools with size-segregated pools (`16 / 32 / 64 MiB`) using `D3D12MA_RECOMMENDED_POOL_FLAGS` + `ALLOCATION_FLAG_STRATEGY_MIN_MEMORY`, while routing non-RT allocations `> 16 MiB` to `ALLOCATION_FLAG_COMMITTED` so freed memory returns 100% to Windows immediately.
- **4 Progressive-Slowdown Root-Cause Fixes**:
  - Incremental 4-slice descriptor table sweeping + batched retirement + background `larp-reaper` COM/slot cleanup (`descriptor/stage.rs`).
  - Raised VRAM placement headroom (`may_place()`) from 80% to 93.75% on 10 GB+ GPUs (`cardmem.rs`).
  - Tightened idle VRAM shadow window timeout (`10 s → 2 s`) under pressure with background release (`shadow.rs`).
  - Gated unbounded `PLACED_RAW` diagnostic set behind `#[cfg(feature = "diagnostics")]` (`resource.rs`).
- **Heap Aliasing Enabled by Default** (`LARP_ALIAS_SHARE=1`).

### 2. Full AMD RDNA 1–4 & RX 6000 (RDNA 2) Fixes
- **Native 2M Descriptor Heap on AMD** (`2,097,152` views) with **86×2 dual-heap replacement shaders** (`bin\shader-replace\` for 1M NVIDIA heap + `bin\shader-replace\heap-2097152\` for 2M AMD heap) — no heap cap downgrade required.
- **AMD 64-Lane Compute Fallback + `[WaveSize(32)]` Replacement Shaders**: Wave64 compute shaders previously dropped on AMD (~14 dispatches/frame affecting faces & water) now retry without early-outs/skips and fall back to Wave32 forms automatically; 4 compute replacement shaders declare `[WaveSize(32)]`.
- **RX 6000 (RDNA 2) Crash Trio**:
  - Null buffer view guard for element views past 4 GiB on drivers without byte-offset views (`byteviews.rs`).
  - Pixel-only `WaveReadLaneFirst` heap index stabilization (`LARP_HEAP_FIRST_LANE`, auto-enabled on RDNA 2).
  - Per-shader `NonUniformResourceIndex` tagging for compute `3e28ebd6128bd351` (`LARP_HEAP_NONUNIFORM`, auto-enabled on RDNA 2).

### 3. Upscaling, Frame Generation, HDR & Audio
- **Upscaling**: AMD FSR 4.1.2 (RX 9000) / FSR 3.1 (RX 5000–7000 & GTX) / NVIDIA DLSS + Ray Reconstruction.
- **Frame Generation**: Intel XeFG 3.0.2 (2x / 3x / 4x universal proxy swapchain), AMD FSR FG (`LARP_FSR_FG_VERSION=3.1|4.0` pin supported), and NVIDIA DLSS FG / MFG (2x / 3x / 4x) with Streamline + Reflex.
- **HDR10 Output**: Toggleable in the launcher (`LARP_HDR=1|0`), falls back to SDR automatically if Windows HDR is off.
- **Borderless Fullscreen** by default (Independent Flip compatible); `Alt+Enter` toggles window mode.
- **Audio Anti-Crackle Controls**: `LARP_DSP_GAIN` (0.0–4.0) and `LARP_DSP_CONVOLVE=0` to prevent clipping/crackling on TVs & phone calls.
- **DRED Crash Log Safety**: 5-second flush delay before `mips.rs` abort so GPU device-removed breadcrumbs finish writing.

### 4. Bilingual GUI Launcher (English / 简体中文)
- **Auto-detects Windows UI language** (Chinese on `zh-*` Windows, English elsewhere) with a **1-click top-right language switcher** (`English` / `简体中文`) that also syncs the in-game `F10` overlay language (`LARP_LANGUAGE`).
- **All 89 `settings.ini` Graphics Options** in the **Settings → Graphics Detail** sub-tab (8 categories, live search, 4 one-click presets, comment-preserving bidirectional sync with in-game `F10`).
- **Multi-Slot Save Manager**, silent shader/pipeline prewarming with progress bar, custom SSD cache folder, Windows pagefile check, and automatic non-ASCII path warning.

---

## Quick Start

1. **Extract to an ASCII-only path** (e.g. `D:\gta\larp-amd` or `D:\gta\larp-nvidia`).
   > **Important (NVIDIA users):** Non-ASCII / Chinese characters in the folder path cause NVIDIA NGX (`nvngx_dlss.dll`) to fail with `-1160773628` (`0xBAD00004`), disabling DLSS and Frame Generation.
2. Run `larp-launcher.exe`.
3. In **Settings → Game & Cache**, browse and select your `game_scarlett_master.exe`.
4. *(NVIDIA users)* In **Settings → VRAM & System**, click **Apply NVIDIA Shader Heap (Fix Crashes)** once (requires admin prompt).
5. Click **▶ Launch Game** on the **Play** tab. The first launch will precompile shaders & pipelines silently, then launch automatically.

### In-Game Shortcuts
| Key | Action |
|---|---|
| `F10` | Toggle in-game graphics & upscaling overlay |
| `F9` | Toggle performance & VRAM monitor HUD |
| `F7` | Toggle First-Person view |
| `Alt + Enter` | Toggle Borderless Fullscreen / Windowed |

---

## Environment Variables (Advanced)

| Variable | Description |
|---|---|
| `LARP_HDR=1\|0` | Enable/disable HDR10 output |
| `LARP_ALIAS_SHARE=1` | Enable D3D12 heap aliasing (default on in launcher) |
| `LARP_FSR_VERSION=3` | Pin FSR upscaler to 3.1.x |
| `LARP_FSR_FG_VERSION=3.1\|4.0` | Pin AMD FSR Frame Generation version (falls back if refused) |
| `LARP_HEAP_FIRST_LANE=0\|1` | Override RDNA 2 pixel-shader first-lane heap index read |
| `LARP_HEAP_NONUNIFORM=default\|on\|off\|<hashes>` | Override non-uniform heap index shader list |
| `LARP_DSP_GAIN=<0..4>` | Scale convolution reverb gain (e.g. `0.5` to prevent audio clipping) |
| `LARP_DSP_CONVOLVE=0` | Silence DSP convolution streams (TVs / phone reverb) |
| `LARP_RT_OFF=1` | Disable hardware ray tracing (for 8 GB GPUs / RDNA 1 / GTX) |
| `LARP_LANGUAGE=en\|zh-CN` | In-game overlay language |

---

## Building from Source

### Engine (`larp.exe` + Dual-Heap Replacement Shaders)
Requires Rust (stable MSVC toolchain) and Windows 10/11 SDK (`dxc.exe` for replacement shaders):
```powershell
cargo test --release -p larp-shader --lib
cargo build --release -p larp
```
Compiled outputs:
- `target\release\larp.exe`
- `target\shader-replace\*.dxil` (1M NVIDIA heap)
- `target\shader-replace\heap-2097152\*.dxil` (2M AMD heap)

### Bilingual GUI Launchers (`larp-launcher.exe`)
Requires .NET Framework 4.x `csc.exe` (pre-installed on Windows 10/11):
```powershell
# AMD Launcher
C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe /nologo /target:winexe /optimize+ /platform:x64 /utf8output /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Management.dll /r:System.Core.dll /out:larp-launcher.exe launcher\LarpLauncher.cs launcher\GraphicsDetailPanel.cs launcher\LauncherI18n.cs

# NVIDIA Launcher
C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe /nologo /target:winexe /optimize+ /platform:x64 /utf8output /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Management.dll /r:System.Core.dll /out:larp-launcher.exe launcher\LarpLauncherNvidia.cs launcher\GraphicsDetailPanel.cs launcher\LauncherI18n.cs
```

---

## Credits & License
- Upstream engine: [`gamingwithhomie/larp`](https://github.com/gamingwithhomie/larp)
- Selected AMD RDNA 2 / 64-lane / DSP / FSR FG ideas referenced from [`iceboerg00/larp-amd`](https://github.com/iceboerg00/larp-amd)
- Licensed under the same license as upstream (`GPL-3.0` / see repository `LICENSE`).
