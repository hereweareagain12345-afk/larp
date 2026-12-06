# LARP VRAM & Frame-Pacing Fix · 显存防碎片防掉帧版 `v2026.12.06-opt` (AMD & NVIDIA · Bilingual EN/中文)

## Downloads / 下载

| Package / 安装包 | Target GPU / 适用显卡 | Size / 大小 | SHA-256 |
|---|---|---|---|
| `larp-amd-portable-v2026.12.06.zip` | AMD Radeon RX 5000–9000 (RDNA 1–4) | 140.14 MB | `406D05C222EC22E05BB881C258BFD94900A291AAB81C8918B7B79E728BA08DDD` |
| `larp-nvidia-portable-v2026.12.06.zip` | NVIDIA GeForce RTX 20–50 & GTX | 144.91 MB | `E9A44725E237AC36CA83F5D0BE180D527C1439B98CAE873031B2207B716BB6A6` |

> **Important / 重要提示**: Extract to an **ASCII-only** folder (e.g. `D:\gta\larp-amd` or `D:\gta\larp-nvidia`). Non-ASCII / Chinese characters in the path cause NVIDIA NGX (DLSS / Frame Generation) to fail with `-1160773628`.

## What's New / 本次更新亮点

### Performance & Long-Session Stability / 根治越玩越卡与显存碎片
- **5-Tier Size-Segregated D3D12MA Anti-Fragmentation Allocator** (`16 / 32 / 64 MiB` pools + `ALLOCATION_FLAG_STRATEGY_MIN_MEMORY` + `ALLOCATION_FLAG_COMMITTED` for `> 16 MiB` textures).
- **4 Progressive-Slowdown Fixes**: Incremental 4-slice descriptor sweeping + `larp-reaper` background cleanup, `93.75%` VRAM headroom on 10 GB+ GPUs, `10s → 2s` idle shadow window timeout, gated diagnostic tracking, and default `LARP_ALIAS_SHARE=1`.
- **Root-Cause Long-Session RAM Leak Fixes (Upstream `a3e5531` + `d569e10` + `97bf394` + `f63a6f5`)**: Normalizes uninitialized padding in placed-view descriptors (`normalize_placed_desc`), pools `draw::Built` with a bounded cap, caps ownerless placed-view table entries at 1,048,576 (preventing ~15,000 leaked rows/sec and 20+ GB RAM growth / audio crackle after 30–60 min), and bounds descriptor-reader spin loops when writers are preempted.
- **Kept Texture Mip Cap (`LARP_KEPT_MIPS_MB`, Upstream `v1.1.9` `65f63e3` + Auto Default)**: Caps kept texture mip levels at `min(budget/8, 512 MiB)` by default (override with `LARP_KEPT_MIPS_MB=<MiB>` or `off`) so fragmented texture-heap holes no longer prevent old mips from evicting until VRAM overflows into shared RAM (#889).
- **Zero-Allocation Audio Pools + Console FTZ/DAZ + Overflow Guard (PR `#763` + `#1127` + Upstream `8b333a9` / `009a819` / `69d088d`)**: Pre-allocates and reuses APU/Opus scratch buffers, deactivated streams, and XMA voice PCM/frame buffers so real-time audio threads never block on Windows process heap locks after 20–30 min; flushes denormals to zero (`MXCSR FTZ/DAZ`, opt-out via `LARP_DENORMALS=keep`) to stop 10–100× reverb/filter slowdown; locks the APU heap in RAM by default (`LARP_AUDIO_LOCK`); rejects overflowing APU heap ranges.
- **Per-Minute Memory Telemetry & Orphan Reclamation (Upstream `v1.1.9` `4778214`)**: Logs a per-subsystem memory breakdown every minute in `play.log` and supports `LARP_MEMORY_ORPHANS=1` to release unreferenced numbered shadow copies (#468).
- **Upstream `v1.1.9` Hot-Path CPU & Streaming Speedups (`a7b8618` + `6f1b3f4` + `0a931de` + `072ad72` + `44218d2` + `b5cc12a` + `1072b96` + `a582c51`)**: Deduplicates buffer uploads once per submission (~2× faster `preparing`), adds runtime-detected AVX2 `changed_runs` diffing, lock-free `RangeSet` for heap queries, DirectStorage scratch-buffer reuse, DRED collection on non-submit failures, and `LARP_PIPELINE_DROP_GRACE_MS` (2500 ms driving shader-compile grace window).
- **Staged Descriptor-Slot Deadlock & Race Fix (`stage.rs` + Upstream `9d68c33`)**: Fixes `ranged.remove()` lock ordering in `stage::sweep()`, offloads bursts of `>= 32` ended views to `larp-reaper`, and evicts stale/abandoned live lists (>300 frames old) when `ended` queues back up.
- **GPU Hitch Elimination (Upstream `5b29228`)**: Removes the synchronous 5-second GPU pipeline drain during idle sweeps (async retirement instead), replaces global ray-tracing UAV barriers with targeted per-resource barriers, and stack-allocates `SetDescriptorHeaps`.
- **Faster Pipeline Compilation (Upstream `e168b47`)**: Scales compilation workers by CPU cores & RAM cap (uses all logical cores while held at the menu), prioritizes compute pipelines ahead of graphics variants, waits for the blob writer to drain during preload, and includes an optional Windows Defender exclusion script for `cache\pipelines`.
- **XeFG F9 Performance HUD Fix**: Counts XeFG-interpolated frames in the F9 overlay so generated FPS (e.g. `36 (72) fps`) displays accurately when XeFG is active.

### Visual Quality & Stability Fixes / 画质与体验修复
- **Blocky Smoke / Fire / Blood / Car-Window Fix (`v_interp_p2_f16`)**: Properly applies VOP3 `omod` and `clamp` before narrowing to `f16` and writes to the high/low 16-bit half selected by `op_sel` bit 3 (clear old shader cache after updating to recompile affected pixel shaders).
- **RT Sun Shadows Medium Floor**: Prevents blocky shadow tiles caused by selecting Low on ray-traced directional shadows.
- **Controller Play Display Keep-Awake**: Calls `SetThreadExecutionState` while the game window is active so the display does not sleep during controller sessions.

### AMD RDNA 1–4 & RX 6000 (RDNA 2) Fixes / AMD 专项修复
- **Native 2M Descriptor Heap** + **86×2 Dual-Heap Replacement Shaders**.
- **64-Lane Compute Fallback + 4 `[WaveSize(32)]` Replacement Shaders** (recovers ~14 dropped compute dispatches/frame affecting faces & water).
- **RX 9070 XT / AMD Startup OOM Cushion (Upstream `151d91f`)**: Reserves a virtual-only low-4GiB cushion before `D3D12CreateDevice` to prevent AMD startup address-space OOM.
- **RX 6000 (RDNA 2) Crash Trio**: 4 GiB null buffer view guard, pixel-only `LARP_HEAP_FIRST_LANE`, and `LARP_HEAP_NONUNIFORM` for compute `3e28ebd6128bd351`.

### Bilingual GUI Launcher, HDR & Audio / 中英双语启动器、HDR 与音频
- **Auto-detects Windows language** (简体中文 / English) + 1-click top-right switcher synced with in-game `F10` overlay.
- **All 89 `settings.ini` Graphics Options** with category filter, live search, and 4 one-click presets.
- **HDR10 Toggle** (`LARP_HDR`), **Default Upscaler Sharpening = Off (0.0)**, **FSR FG Version Pin** (`LARP_FSR_FG_VERSION`), **Audio Anti-Crackle** (`LARP_DSP_GAIN` / `LARP_DSP_CONVOLVE`), and **5s DRED Crash Log Preservation**.
