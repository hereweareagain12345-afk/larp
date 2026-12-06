# LARP VRAM & Frame-Pacing Fix · 显存防碎片防掉帧版 `v2026.12.06-opt` (AMD & NVIDIA · Bilingual EN/中文)

## Downloads / 下载

| Package / 安装包 | Target GPU / 适用显卡 | Size / 大小 | SHA-256 |
|---|---|---|---|
| `larp-amd-portable-v2026.12.06.zip` | AMD Radeon RX 5000–9000 (RDNA 1–4) | 140.13 MB | `F470979E30942390ACE5552C213ABA3BAABACBF0D73BDF9326F87A61F0E470B1` |
| `larp-nvidia-portable-v2026.12.06.zip` | NVIDIA GeForce RTX 20–50 & GTX | 144.90 MB | `E406C659D897BD4D99B0FD00E41A33A5DC2AAF8F902FEC237F1CB05B6DBB982B` |

> **Important / 重要提示**: Extract to an **ASCII-only** folder (e.g. `D:\gta\larp-amd` or `D:\gta\larp-nvidia`). Non-ASCII / Chinese characters in the path cause NVIDIA NGX (DLSS / Frame Generation) to fail with `-1160773628`.

## What's New / 本次更新亮点

### Performance & Long-Session Stability / 根治越玩越卡与显存碎片
- **5-Tier Size-Segregated D3D12MA Anti-Fragmentation Allocator** (`16 / 32 / 64 MiB` pools + `ALLOCATION_FLAG_STRATEGY_MIN_MEMORY` + `ALLOCATION_FLAG_COMMITTED` for `> 16 MiB` textures).
- **4 Progressive-Slowdown Fixes**: Incremental 4-slice descriptor sweeping + `larp-reaper` background cleanup, `93.75%` VRAM headroom on 10 GB+ GPUs, `10s → 2s` idle shadow window timeout, gated diagnostic tracking, and default `LARP_ALIAS_SHARE=1`.
- **Persistent Descriptor-Table Idle Pruning**: Automatically frees per-command-list persistent descriptor-table cache buffers unused for 16 consecutive resets, curbing long-session RAM growth.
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
