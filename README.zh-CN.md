# GTA VI · larp 双卡优化版（AMD & NVIDIA · 中英双语）

[English](README.md) | **简体中文**

基于 [`gamingwithhomie/larp`](https://github.com/gamingwithhomie/larp)（`v1.1.6-amd`）深度优化的 Windows 双卡便携版与源码分支，重点攻克**长时间游玩越玩越卡 / 显存碎片**、**AMD RDNA 1–4 兼容与画面修复**，并配备**中英双语图形启动器**（内置全部 89 项画质细调）。

---

## 核心优化亮点

### 1. 根治“越玩越卡”与显存碎片
- **5 级分尺寸防碎片 D3D12MA 显存分配器**（`crates/larp-gpu/d3d12ma/shim.cpp`）：将原版 3 个 64 MiB 混装显存池重构为按尺寸隔离的 5 级池（`16 / 32 / 64 MiB`），启用 `D3D12MA_RECOMMENDED_POOL_FLAGS` + `ALLOCATION_FLAG_STRATEGY_MIN_MEMORY`；大于 16 MiB 的大贴图走 `ALLOCATION_FLAG_COMMITTED` 独立堆，释放后 100% 立即归还 Windows。
- **4 项长时间游玩卡顿根治补丁**：
  - 描述符表 4 分片增量清扫 + 批量回收 + 后台 `larp-reaper` 线程异步释放 COM 与槽位（`descriptor/stage.rs`）。
  - 10 GB 及以上大显存卡 `may_place()` 上限从 80% 放宽至 93.75%（`cardmem.rs`）。
  - 显存紧张时将常驻显存的 shadow 空闲窗口超时从 `10 秒 → 2 秒` 并后台释放（`shadow.rs`）。
  - 禁用非诊断构建下无限增长的 `PLACED_RAW` 集合（`resource.rs`）。
- **默认开启显存堆别名共享**（`LARP_ALIAS_SHARE=1`）。

### 2. AMD RDNA 1–4 全系优化与 RX 6000 崩溃修复
- **保留 AMD 200 万原生大描述符堆**（`2,097,152`），内置 **86×2 双堆替换着色器**（`bin\shader-replace\` 供 N 卡 100 万堆，`bin\shader-replace\heap-2097152\` 供 A 卡 200 万堆），无需砍堆迁就 N 卡。
- **AMD 64-lane 计算着色器回退 + 4 个 `[WaveSize(32)]` 替换着色器**：修复此前在 AMD 64-lane 下被直接丢弃的约 14 个/帧计算着色器（影响人物脸部与水面光影），自动重试并回退 32-lane 翻译。
- **RX 6000（RDNA 2）防掉驱动三件套**：
  - `byteviews.rs`：无 byte-offset view 支持的驱动遇到超过 4 GiB 的 buffer view 时自动回退为 null view，避免触发 `DXGI_ERROR_DEVICE_REMOVED`。
  - `LARP_HEAP_FIRST_LANE`：像素着色器堆索引统一 `WaveReadLaneFirst` 读取（RDNA 2 默认开启，不误伤 compute shader）。
  - `LARP_HEAP_NONUNIFORM`：对过场/受伤掉驱动的 `3e28ebd6128bd351` 标记 `NonUniformResourceIndex`（RDNA 2 默认开启）。

### 3. 超分辨率、帧生成、HDR10 与音频
- **超分辨率**：AMD FSR 4.1.2（RX 9000）/ FSR 3.1（RX 5000–7000 & GTX）/ NVIDIA DLSS + 光线重建。
- **帧生成**：Intel XeFG 3.0.2（2x / 3x / 4x 通用独立代理交换链）、AMD FSR FG（支持 `LARP_FSR_FG_VERSION=3.1|4.0` 锁定版本）、NVIDIA DLSS FG / 多帧生成（2x / 3x / 4x，支持 Streamline + Reflex）。
- **HDR10 输出**：启动器一键开关（`LARP_HDR=1|0`），Windows 未开 HDR 时自动无损回退 SDR。
- **默认无边框全屏**（满足 Windows 11 Independent Flip），`Alt+Enter` 随时切换窗口。
- **音频防破音开关**：新增 `LARP_DSP_GAIN`（0~4 缩放混响增益）与 `LARP_DSP_CONVOLVE=0`，缓解电视/手机通话爆音。
- **掉驱动日志防吞**：`mips.rs` 异常终止前延迟 5 秒，确保 DRED 硬件崩溃日志完整落盘。

### 4. 中英双语图形启动器
- **自动识别系统语言**（中文系统默认简体中文，其他系统默认 English），右上角一键切换 **`English` / `简体中文`**，并**自动同步游戏内 F10 菜单语言**。
- **89 项详细画质面板**（设置 → 详细画质）：8 大分类、实时搜索、4 套一键预设（恢复默认 / 推荐均衡 / 拉满极致 / 省显存畅玩），与 `data\7952987A\settings.ini` 及游戏内 `F10` 双向无损同步。
- **多存档隔离管理**、后台静默预编译进度条、自定义缓存 SSD 目录、Windows 页面文件检测、**自动中文路径警告**。

---

## 快速上手

1. **请务必解压到纯英文路径**（例如 `D:\gta\larp-amd` 或 `D:\gta\larp-nvidia`）。
   > **NVIDIA 玩家特别注意**：路径中若包含中文或非 ASCII 字符，会导致 `nvngx_dlss.dll` 初始化失败（报错 `-1160773628`），DLSS 超分与帧生成将无法启用！
2. 双击运行 `larp-launcher.exe`。
3. 在 **「设置 → 游戏与缓存」** 中选择你的 `game_scarlett_master.exe`。
4. *（仅 NVIDIA 玩家）* 在 **「设置 → 显存与系统」** 中点击一次 **「一键写入 N 卡着色器堆 (防闪退)」**（需允许管理员权限）。
5. 回到 **「开始游戏」** 页点击 **「▶ 启动游戏」**，首次运行会自动静默预编译着色器与管线，完成后自动全屏进入游戏。

### 游戏内快捷键
| 快捷键 | 功能 |
|---|---|
| `F10` | 打开/关闭游戏内画质与超分菜单 |
| `F9` | 打开/关闭性能与显存监控面板 |
| `F7` | 切换第一人称视角 |
| `Alt + Enter` | 切换无边框全屏 / 窗口模式 |

---

## 进阶环境变量一览

| 环境变量 | 说明 |
|---|---|
| `LARP_HDR=1\|0` | 开关 HDR10 高动态范围输出 |
| `LARP_ALIAS_SHARE=1` | 启用 D3D12 显存堆别名共享（启动器默认开启） |
| `LARP_FSR_VERSION=3` | 锁定 FSR 超分为 3.1.x |
| `LARP_FSR_FG_VERSION=3.1\|4.0` | 锁定 AMD FSR 帧生成版本（驱动不支持时自动回退默认） |
| `LARP_HEAP_FIRST_LANE=0\|1` | 手动开关 RDNA 2 像素着色器堆索引保护 |
| `LARP_HEAP_NONUNIFORM=default\|on\|off\|<哈希>` | 自定义强制非均匀索引的着色器列表 |
| `LARP_DSP_GAIN=<0..4>` | 缩放环境/电视/手机卷积混响音量（如 `0.5` 防破音） |
| `LARP_DSP_CONVOLVE=0` | 关闭 DSP 卷积混响 |
| `LARP_RT_OFF=1` | 关闭硬件光线追踪（8 GB 显存 / RDNA 1 / GTX 推荐） |
| `LARP_LANGUAGE=zh-CN\|en` | 游戏内 F10 菜单语言 |

---

## 致谢与协议
- 上游项目：[`gamingwithhomie/larp`](https://github.com/gamingwithhomie/larp)
- 部分 AMD RDNA 2 / 64-lane / DSP / FSR FG 思路参考自 [`iceboerg00/larp-amd`](https://github.com/iceboerg00/larp-amd)
- 遵循上游开源协议（`GPL-3.0`，详见仓库 `LICENSE`）。
