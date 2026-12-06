# Changelog / 更新日志

## [v2026.12.06-opt] – 2026-12-06

Based on `gamingwithhomie/larp` (`v1.1.6-amd`).

### Added / 新增
- **Bilingual GUI Launcher (English / 简体中文)**: Auto-detects Windows UI language, adds a 1-click top-right `English / 简体中文` switcher, and automatically syncs in-game `F10` overlay language (`LARP_LANGUAGE`).
- **Full 89-Option Detailed Graphics Panel** (`Settings → Graphics Detail`): Category filter, live search, 4 presets (Reset / Balanced / Ultra / Low VRAM), and comment-preserving bidirectional sync with `data\7952987A\settings.ini` and in-game `F10`.
- **HDR10 Toggle (`LARP_HDR`)** in both AMD and NVIDIA launchers.
- **Automatic Non-ASCII Path Warning** on launcher startup (prevents NVIDIA NGX `-1160773628` DLSS init failure).
- **FSR Frame Generation Version Pin (`LARP_FSR_FG_VERSION`)**: Pin `3.1` or `4.0` with automatic fallback if refused.
- **Audio Anti-Crackle Controls (`LARP_DSP_GAIN`, `LARP_DSP_CONVOLVE=0`)**: Scale or mute DSP convolution reverb to eliminate TV/phone clipping.

### Performance & Stability / 性能与稳定性根治
- **5-Tier Size-Segregated D3D12MA Anti-Fragmentation Allocator** (`crates/larp-gpu/d3d12ma/shim.cpp`): 16 / 32 / 64 MiB segregated pools + `ALLOCATION_FLAG_STRATEGY_MIN_MEMORY` + `ALLOCATION_FLAG_COMMITTED` for `> 16 MiB` non-RT textures.
- **4 Progressive-Slowdown Fixes**:
  1. Incremental 4-slice `sweep()` + batched `retire_all()` + background `larp-reaper` cleanup (`descriptor/stage.rs`).
  2. Raised `may_place()` VRAM ceiling from `80%` to `93.75%` on `>= 10 GiB` GPUs (`cardmem.rs`).
  3. Tightened idle VRAM shadow window timeout `10 s → 2 s` under pressure + background release (`shadow.rs`).
  4. Gated unbounded `PLACED_RAW` tracking behind `#[cfg(feature = "diagnostics")]` (`resource.rs`).

### AMD RDNA Fixes / AMD 显卡专项修复
- **64-Lane Compute Fallback + 4 `[WaveSize(32)]` Replacement Shaders**: Recovers ~14 dropped compute dispatches/frame on AMD RDNA (faces & water), recompiled for both 1M and 2M (`heap-2097152`) descriptor heaps.
- **RX 6000 (RDNA 2) Crash Trio**:
  - 4 GiB null buffer view guard for drivers without byte-offset views (`byteviews.rs`).
  - Pixel-only `WaveReadLaneFirst` heap index read (`LARP_HEAP_FIRST_LANE`, auto-enabled on RDNA 2).
  - Non-uniform heap index tagging for compute `3e28ebd6128bd351` (`LARP_HEAP_NONUNIFORM`, auto-enabled on RDNA 2).
- **DRED Crash Log Preservation**: 5-second delay before `mips.rs` abort so GPU device-removed breadcrumbs flush completely.
- **NVIDIA Launcher Polish**: Fixed top-left brand badge to `LARP · NVIDIA` (`RTX / GTX · DLSS · XeFG`).
