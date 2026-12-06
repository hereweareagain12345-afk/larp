using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace LarpLauncher
{
    internal static class LauncherI18n
    {
        private static string _langPref = "auto";
        public static bool IsEn { get; private set; }
        public static string LangPref
        {
            get { return _langPref; }
            private set { _langPref = value; }
        }

        public static void Init(string configPath)
        {
            LangPref = "auto";
            try
            {
                if (!string.IsNullOrEmpty(configPath) && File.Exists(configPath))
                {
                    foreach (var line in File.ReadAllLines(configPath, Encoding.UTF8))
                    {
                        var trimmed = line.Trim();
                        if (trimmed.StartsWith("ui_lang=", StringComparison.OrdinalIgnoreCase))
                        {
                            var val = trimmed.Substring("ui_lang=".Length).Trim();
                            if (!string.IsNullOrEmpty(val)) LangPref = val;
                            break;
                        }
                    }
                }
            }
            catch { }

            if (LangPref.Equals("en", StringComparison.OrdinalIgnoreCase) ||
                LangPref.Equals("en-US", StringComparison.OrdinalIgnoreCase))
            {
                IsEn = true;
            }
            else if (LangPref.StartsWith("zh", StringComparison.OrdinalIgnoreCase))
            {
                IsEn = false;
            }
            else
            {
                string ui = CultureInfo.CurrentUICulture.Name;
                IsEn = !ui.StartsWith("zh", StringComparison.OrdinalIgnoreCase);
            }
        }

        public static void SaveLangPref(string configPath, bool english)
        {
            IsEn = english;
            LangPref = english ? "en" : "zh-CN";
            try
            {
                var lines = new List<string>();
                bool replaced = false;
                if (File.Exists(configPath))
                {
                    foreach (var line in File.ReadAllLines(configPath, Encoding.UTF8))
                    {
                        if (line.Trim().StartsWith("ui_lang=", StringComparison.OrdinalIgnoreCase))
                        {
                            lines.Add("ui_lang=" + LangPref);
                            replaced = true;
                        }
                        else
                        {
                            lines.Add(line);
                        }
                    }
                }
                if (!replaced) lines.Add("ui_lang=" + LangPref);
                File.WriteAllLines(configPath, lines, Encoding.UTF8);
            }
            catch { }
        }

        public static string LarpLanguageCode()
        {
            return IsEn ? "en" : "zh-CN";
        }

        public static string T(string zh, string en)
        {
            return IsEn ? en : zh;
        }

        public static bool HasNonAscii(string s)
        {
            if (string.IsNullOrEmpty(s)) return false;
            for (int i = 0; i < s.Length; i++)
            {
                if (s[i] > 127) return true;
            }
            return false;
        }

        public static string Tr(string text)
        {
            if (!IsEn || string.IsNullOrEmpty(text)) return text;

            string exact;
            if (ExactMap.TryGetValue(text, out exact)) return exact;

            // Dynamic / formatted strings
            if (text.StartsWith("正在编译管线：", StringComparison.Ordinal))
                return "Compiling pipelines: " + text.Substring("正在编译管线：".Length);

            if (text.StartsWith("显卡：", StringComparison.Ordinal))
            {
                return text
                    .Replace("显卡：", "GPU: ")
                    .Replace("默认分辨率", "Default Res")
                    .Replace("硬件光追开启", "Hardware RT On")
                    .Replace("光追关闭", "RT Off")
                    .Replace("原生Wave64", "Native Wave64")
                    .Replace("帧生成关", "FG Off");
            }

            if (text.StartsWith("缓存文件：", StringComparison.Ordinal))
            {
                return text
                    .Replace("缓存文件：", "Cache files: ")
                    .Replace(" 个（约 ", " (")
                    .Replace(" GB）  |  替换光追着色器：", " GB)  |  RT Shaders: ")
                    .Replace(" 个  |  XeFG：", "  |  XeFG: ")
                    .Replace(" 个  |  DLSS：", "  |  DLSS: ")
                    .Replace("已就绪", "Ready")
                    .Replace("未找到", "Not Found");
            }

            if (text.StartsWith("当前系统页面文件约 ", StringComparison.Ordinal))
            {
                return text
                    .Replace("当前系统页面文件约 ", "Current Windows pagefile: ~")
                    .Replace(" GB（低于 32 GB 推荐值，大场景长时间游玩可能卡顿或崩溃，建议调大）。",
                             " GB (below 32 GB recommended; may stutter or crash in long sessions).")
                    .Replace(" GB（已满足 32 GB 推荐标准，流式加载稳定）。",
                             " GB (meets 32 GB recommendation for stable streaming).");
            }

            if (text.StartsWith("缓存 ", StringComparison.Ordinal) && text.Contains("页面文件"))
            {
                return text
                    .Replace("缓存 ", "Cache ")
                    .Replace(" · 光追着色器 ", " · RT Shaders ")
                    .Replace(" 个\n页面文件 ", "\nPagefile ")
                    .Replace("系统管理", "System Managed");
            }

            if (text.Contains("· 锐化 "))
            {
                return text
                    .Replace("· 锐化 ", "· Sharpness ")
                    .Replace("不限帧率", "Uncapped")
                    .Replace("原版缩放", "Native Scale")
                    .Replace("帧生成关", "FG Off")
                    .Replace("原生 100%", "Native 100%")
                    .Replace("超高质量 77%", "Ultra Quality 77%")
                    .Replace("质量 67%", "Quality 67%")
                    .Replace("平衡 58%", "Balanced 58%")
                    .Replace("性能 50%", "Performance 50%")
                    .Replace("超高性能 33%", "Ultra Perf 33%");
            }

            if (text.StartsWith("游戏已退出 (退出码 ", StringComparison.Ordinal))
                return text.Replace("游戏已退出 (退出码 ", "Game exited (code ");

            if (text.StartsWith("预编译异常退出 (代码 ", StringComparison.Ordinal))
                return text.Replace("预编译异常退出 (代码 ", "Prewarm exited with error (code ");

            if (text.StartsWith("已按 ", StringComparison.Ordinal))
            {
                return text
                    .Replace("已按 ", "Applied recommended preset for ")
                    .Replace(" 自动匹配推荐分辨率、显存预算与防编译闪退参数。", " (resolution, VRAM budget & stability flags).")
                    .Replace(" 自动匹配推荐分辨率、DLSS/帧生成与显存预算。", " (resolution, DLSS/FG & VRAM budget).");
            }

            if (text.StartsWith("[架构匹配]", StringComparison.Ordinal))
            {
                return text
                    .Replace("[架构匹配]", "[Arch Profile]")
                    .Replace("光追=", "RT=")
                    .Replace("并发编译=", "CompileJobs=")
                    .Replace("开", "On")
                    .Replace("关", "Off");
            }

            if (text.StartsWith("=== 启动 GTA VI (", StringComparison.Ordinal))
                return text.Replace("=== 启动 GTA VI (", "=== Launching GTA VI (");

            if (text.StartsWith("备份配置: ", StringComparison.Ordinal))
                return "Backup Profile: " + text.Substring("备份配置: ".Length);

            if (text.StartsWith("当前生效存档路径：", StringComparison.Ordinal))
                return "Active Save Path: " + text.Substring("当前生效存档路径：".Length);

            if (text.StartsWith("备份配置路径：", StringComparison.Ordinal))
                return "Backup Profile Path: " + text.Substring("备份配置路径：".Length);

            if (text.StartsWith("启动失败：", StringComparison.Ordinal))
                return "Launch failed: " + text.Substring("启动失败：".Length);

            if (text.StartsWith("清理失败：", StringComparison.Ordinal))
                return "Clear failed: " + text.Substring("清理失败：".Length);

            if (text.StartsWith("备份失败：", StringComparison.Ordinal))
                return "Backup failed: " + text.Substring("备份失败：".Length);

            if (text.StartsWith("切换失败：", StringComparison.Ordinal))
                return "Switch failed: " + text.Substring("切换失败：".Length);

            if (text.StartsWith("删除失败：", StringComparison.Ordinal))
                return "Delete failed: " + text.Substring("删除失败：".Length);

            if (text.StartsWith("已将当前存档备份为：", StringComparison.Ordinal))
                return "Backed up active save as: " + text.Substring("已将当前存档备份为：".Length);

            if (text.StartsWith("已切换到存档配置：", StringComparison.Ordinal))
                return "Switched to save profile: " + text.Substring("已切换到存档配置：".Length);

            if (text.StartsWith("未能执行驱动配置（可能取消了管理员授权）：", StringComparison.Ordinal))
                return "Failed to apply NVIDIA profile (UAC cancelled?): " + text.Substring("未能执行驱动配置（可能取消了管理员授权）：".Length);

            if (text.StartsWith("配置脚本返回错误码：", StringComparison.Ordinal))
                return text
                    .Replace("配置脚本返回错误码：", "Profile script returned exit code: ")
                    .Replace("，请确认已安装 NVIDIA 显卡驱动并允许管理员权限。", ". Ensure NVIDIA driver is installed and UAC is allowed.");

            if (text.StartsWith("无法打开系统性能设置：", StringComparison.Ordinal))
                return "Failed to open Windows Performance Options: " + text.Substring("无法打开系统性能设置：".Length);

            return text;
        }

        public static void ApplyToTree(Control root)
        {
            if (!IsEn || root == null) return;

            if (!(root is TextBox))
            {
                string t = Tr(root.Text);
                if (t != root.Text) root.Text = t;
            }

            var cmb = root as ComboBox;
            if (cmb != null && cmb.Items.Count > 0)
            {
                int sel = cmb.SelectedIndex;
                for (int i = 0; i < cmb.Items.Count; i++)
                {
                    var s = cmb.Items[i] as string;
                    if (s != null)
                    {
                        string tr = Tr(s);
                        if (tr != s) cmb.Items[i] = tr;
                    }
                }
                if (sel >= 0 && sel < cmb.Items.Count) cmb.SelectedIndex = sel;
            }

            foreach (Control child in root.Controls)
            {
                ApplyToTree(child);
            }
        }

        private static readonly Dictionary<string, string> ExactMap = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            // Window titles & headers
            { "GTA VI · larp AMD 优化中文启动器", "GTA VI · larp AMD Optimized Launcher" },
            { "GTA VI · larp NVIDIA 优化中文启动器", "GTA VI · larp NVIDIA Optimized Launcher" },
            { "larp AMD 专属优化中文版 · 200万原生描述符堆 + 85光追着色器 + FSR4 + XeFG", "larp AMD Optimized Edition · 2M Native Heap + 86 RT Shaders + FSR4 + XeFG" },
            { "larp NVIDIA 专属优化中文版 · 100万描述符堆 + 85光追着色器 + DLSS / DLSS-FG + XeFG", "larp NVIDIA Optimized Edition · 1M Heap + 86 RT Shaders + DLSS / DLSS-FG + XeFG" },
            { "游戏内: F10 菜单 · F9 监控 · Alt+Enter 全屏", "In-Game: F10 Menu · F9 Stats · Alt+Enter Fullscreen" },
            { "F10 中文菜单 · F9 性能监控 · Alt+Enter 全屏切换", "F10 Overlay · F9 Perf HUD · Alt+Enter Fullscreen" },

            // Main nav & sub tabs
            { "开始游戏", "Play" },
            { "设置", "Settings" },
            { "存档配置", "Save Profiles" },
            { "显示与输出", "Display" },
            { "超分与帧生成", "Upscaling & FG" },
            { "显存与系统", "VRAM & System" },
            { "游戏与缓存", "Game & Cache" },
            { "详细画质", "Graphics Detail" },

            // Home cards & buttons
            { "显示与超分", "Display & Upscaling" },
            { "缓存与系统状态", "Cache & System" },
            { "修改设置 →", "Settings →" },
            { "缓存管理 →", "Manage Cache →" },
            { "管理存档 →", "Manage Saves →" },
            { "支持多存档隔离与一键备份恢复", "Isolated save slots with 1-click backup & restore" },
            { "▶  启动游戏", "▶  Launch Game" },
            { "仅预编译", "Prewarm Only" },
            { "■ 停止", "■ Stop" },
            { "■ 结束", "■ Stop" },
            { "实时运行与预编译日志", "Live Runtime & Prewarm Log" },
            { "准备就绪", "Ready" },
            { "着色器与管线已就绪，可直接启动游戏", "Shaders & pipelines ready — click Launch to play" },
            { "准备就绪，随时可再次启动", "Ready to launch anytime" },
            { "正在检测显卡与游戏环境...", "Detecting GPU and game environment..." },
            { "正在统计缓存与虚拟内存...", "Scanning cache and pagefile..." },
            { "正在统计缓存大小...", "Scanning shader cache..." },
            { "正在检测系统页面文件大小...", "Checking Windows pagefile..." },
            { "缓存已预热 · 可秒进", "Prewarmed · Fast Launch" },
            { "着色器缓存就绪", "Shader Cache Ready" },
            { "首次启动需预编译", "First-run prewarm needed" },
            { "未配置游戏路径", "Game Path Not Set" },
            { "正在后台预编译着色器与管线...", "Prewarming shaders & pipelines in background..." },
            { "请稍候，编译完成后将自动启动全屏游戏", "Please wait — game will launch automatically when done" },
            { "预编译完成", "Prewarm Complete" },
            { "所有管线已缓存，后续启动将自动跳过预编译", "All pipelines cached — future launches will skip prewarm" },
            { "游戏正在运行中", "Game Running" },
            { "已手动停止。", "Stopped by user." },
            { "启动器关闭，已停止预编译。", "Launcher closed; prewarm stopped." },
            { "请查看 logs\\prepare.log", "Check logs\\prepare.log for details" },
            { "=== 检测到当前版本着色器与管线缓存已预热，自动复用缓存并直接启动游戏 ===", "=== Shader & pipeline cache up to date — launching directly ===" },
            { "=== 开始后台静默预编译着色器与管线 ===", "=== Starting silent background shader & pipeline prewarm ===" },
            { "=== 预编译完成，正在启动全屏游戏 ===", "=== Prewarm complete — launching fullscreen game ===" },
            { "就绪。点击下方「开始游戏」将自动检查缓存并全屏启动。\r\n", "Ready. Click 'Launch Game' below to verify cache and start.\r\n" },
            { "· 硬件光线追踪（阴影 / 全局光照 / 反射）已默认启用，85 个替换着色器已按 AMD 200 万原生大堆重编译。\r\n", "· Hardware Ray Tracing (Shadows / GI / Reflections) enabled by default with 86 shaders compiled for AMD 2M native view heap.\r\n" },
            { "· 硬件光线追踪（阴影 / 全局光照 / 反射）已默认启用，86 个替换着色器已按 NVIDIA 100 万描述符堆编译。\r\n", "· Hardware Ray Tracing (Shadows / GI / Reflections) enabled by default with 86 shaders compiled for NVIDIA 1M view heap.\r\n" },
            { "· 启动默认无边框全屏；游戏中随时按 F10 开关中文画质菜单，按 F9 开关性能面板，按 Alt+Enter 切换窗口。", "· Borderless fullscreen by default. Press F10 for graphics overlay, F9 for perf HUD, Alt+Enter for fullscreen toggle." },
            { "· 内置 DLSS / DLSS-RR / Streamline + Reflex 与 XeFG；游戏中随时按 F10 调画质、F9 看性能、F7 切第一人称。", "· Built-in DLSS / DLSS-RR / Streamline + Reflex & XeFG. Press F10 for menu, F9 for stats, F7 for first-person." },

            // Settings sub-page 1: Display
            { "设置渲染输出分辨率、帧率上限与主机目标模式", "Configure output resolution, FPS cap, console target & HDR" },
            { "输出分辨率", "Output Resolution" },
            { "选 4K + 质量档即 1440p 内部渲染超分到 4K", "4K + Quality = 1440p internal render upscaled to 4K" },
            { "3840x2160 (4K 推荐 · 配合质量档=1440p→4K)", "3840x2160 (4K Rec · Quality = 1440p→4K)" },
            { "目标帧率上限", "Frame Rate Cap" },
            { "解除上限可充分发挥显卡与帧生成性能", "Uncapped recommended for frame generation" },
            { "不限帧率 (240 FPS)", "Uncapped (240 FPS)" },
            { "30 FPS (主机原版)", "30 FPS (Console Default)" },
            { "模拟主机型号", "Console Target" },
            { "12GB+ 显存选 Series X，8GB 显存选 Series S", "Series X for 12GB+ VRAM; Series S for 8GB VRAM" },
            { "Xbox Series X (高画质推荐)", "Xbox Series X (High Quality Rec)" },
            { "Xbox Series S (低显存模式)", "Xbox Series S (Low VRAM Mode)" },
            { "跳过开场动画 (-skipToIIS，直接进入主菜单)", "Skip intro videos (-skipToIIS, straight to main menu)" },
            { "启动时默认显示 F9 性能与显存监控面板", "Show F9 performance & VRAM HUD on startup" },
            { "关闭游戏自带动态模糊（消除转动视角发糊，推荐开启）", "Disable in-game motion blur (sharper camera pan, recommended)" },
            { "启用 HDR10 高动态范围输出（需先在 Windows 中开启 HDR，关闭时自动回退 SDR）", "Enable HDR10 output (requires Windows HDR enabled; falls back to SDR otherwise)" },

            // Settings sub-page 2: Upscaling & FG
            { "配置 AMD FSR 4 / DLSS 超分辨率与 Intel XeFG / FSR 帧生成", "Configure AMD FSR 4/3.1 upscaling & Intel XeFG / FSR frame generation" },
            { "配置 NVIDIA DLSS 超分辨率 / DLSS 帧生成 (2x/3x/4x) 与 XeFG 帧生成", "Configure NVIDIA DLSS upscaling, DLSS-FG (2x/3x/4x) & Intel XeFG" },
            { "超分辨率方案", "Upscaler" },
            { "90系自动 FSR 4.1.2 · 50/60/70系自动 FSR 3.1", "RX 9000 auto FSR 4.1.2 · RX 5000-7000 auto FSR 3.1" },
            { "RTX 推荐 DLSS（含光线重建）；GTX 请选 FSR 3.1", "DLSS (+ Ray Reconstruction) for RTX; FSR 3.1 for GTX" },
            { "AMD FSR (90系FSR 4 / 50-70系自动FSR 3.1)", "AMD FSR (RX 9000 FSR 4 / RX 5000-7000 FSR 3.1)" },
            { "AMD FSR 3.1 (GTX / 通用兼容)", "AMD FSR 3.1 (GTX / Universal)" },
            { "NVIDIA DLSS (N卡)", "NVIDIA DLSS" },
            { "NVIDIA DLSS (RTX 推荐 · 超分 + 光线重建)", "NVIDIA DLSS (RTX Rec · SR + Ray Reconstruction)" },
            { "关闭 (游戏自带缩放)", "Off (Title Built-in Scaling)" },
            { "超分辨率画质档位", "Upscaling Quality" },
            { "4K 输出时：质量=1440p渲染、平衡=1252p、性能=1080p", "At 4K: Quality=1440p, Balanced=1252p, Perf=1080p internal" },
            { "原生抗锯齿 Native AA (100%)", "Native AA (100%)" },
            { "超高质量 Ultra Quality (77% · 1664p→4K)", "Ultra Quality (77% · 1664p→4K)" },
            { "质量 Quality (67% · 1440p→4K 推荐)", "Quality (67% · 1440p→4K Rec)" },
            { "平衡 Balanced (58%)", "Balanced (58%)" },
            { "性能 Performance (50%)", "Performance (50%)" },
            { "超级性能 Ultra Perf (33%)", "Ultra Performance (33%)" },
            { "帧生成方案", "Frame Generation" },
            { "XeFG 使用独立硬件代理交换链，步调最平滑", "XeFG uses a dedicated proxy swapchain for smooth pacing" },
            { "RTX 40/50 推荐 DLSS 帧生成；RTX 20/30 可选 XeFG", "DLSS FG for RTX 40/50; Intel XeFG works on RTX 20/30 too" },
            { "XeFG 2x (Intel XeSS-FG 3.0.2 推荐)", "XeFG 2x (Intel XeSS-FG 3.0.2 Rec)" },
            { "XeFG 2x (RTX 20/30/40/50 通用)", "XeFG 2x (RTX 20/30/40/50 Universal)" },
            { "XeFG 3x (Intel 多帧生成)", "XeFG 3x (Intel Multi-Frame Gen)" },
            { "XeFG 4x (Intel 多帧生成)", "XeFG 4x (Intel Multi-Frame Gen)" },
            { "DLSS 帧生成 2x (RTX 40/50 推荐)", "DLSS Frame Gen 2x (RTX 40/50 Rec)" },
            { "DLSS 多帧生成 3x (RTX 50 专属)", "DLSS Multi-Frame Gen 3x (RTX 50)" },
            { "DLSS 多帧生成 4x (RTX 50 专属)", "DLSS Multi-Frame Gen 4x (RTX 50)" },
            { "关闭", "Off" },
            { "超分锐化强度", "Upscaler Sharpness" },
            { "消除画面轻微涂抹感（游戏内 F10 可实时调整）", "Reduces soft look (also adjustable live via F10)" },
            { "0.3 (柔和)", "0.3 (Soft)" },
            { "0.5 (标准)", "0.5 (Standard)" },
            { "0.6 (清晰推荐)", "0.6 (Crisp Rec)" },
            { "0.8 (强锐化)", "0.8 (Strong)" },
            { "1.0 (最大)", "1.0 (Max)" },
            { "使用 NVIDIA Streamline + Reflex 帧生成后端（RTX 40/50 推荐，延迟更低、步调更稳）", "Use NVIDIA Streamline + Reflex FG backend (RTX 40/50 Rec, lower latency)" },
            { "硬件光追与优化说明", "Hardware RT & Optimization Notes" },

            // Settings sub-page 3: VRAM & System
            { "锁定独立显卡、调整贴图流显存预算并检查 Windows 虚拟内存", "Pin discrete GPU, tune streaming VRAM budget & check pagefile" },
            { "渲染显卡锁定", "GPU Selection" },
            { "多显卡机器请锁定独立显卡（支持 RDNA 1/2/3/4）", "Pin your discrete GPU on multi-GPU systems (RDNA 1-4)" },
            { "多显卡机器请锁定 NVIDIA 独立显卡（支持 RTX 20/30/40/50 & GTX）", "Pin your NVIDIA GPU on multi-GPU systems (RTX 20-50 & GTX)" },
            { "自动选择 (优先高性能独立显卡)", "Auto (Prefer High-Performance Discrete GPU)" },
            { "自动独立显卡", "Auto Discrete GPU" },
            { "RDNA 架构兼容模式", "RDNA Architecture Profile" },
            { "自动识别显卡代际，匹配防编译闪退与 FSR 方案", "Auto-detect RDNA generation for stability & FSR settings" },
            { "自动识别显卡架构 (推荐)", "Auto-Detect GPU Architecture (Rec)" },
            { "RDNA 4 (RX 9000 · FSR 4 + 原生 Wave64)", "RDNA 4 (RX 9000 · FSR 4 + Native Wave64)" },
            { "RDNA 3 (RX 7000 · FSR 3.1 + 中并发防编译崩)", "RDNA 3 (RX 7000 · FSR 3.1 + Balanced Compile)" },
            { "RDNA 2 (RX 6000 · FSR 3.1 + Wave32 + 低并发)", "RDNA 2 (RX 6000 · FSR 3.1 + Wave32 + Safe Compile)" },
            { "RDNA 1 (RX 5000 · FSR 3.1 + Wave32 + 关光追)", "RDNA 1 (RX 5000 · FSR 3.1 + Wave32 + RT Off)" },
            { "NVIDIA / 通用模式 (DLSS)", "NVIDIA / Universal (DLSS)" },
            { "NVIDIA 显卡代际模式", "NVIDIA GPU Generation Profile" },
            { "自动识别 RTX 50/40/30/20/GTX，匹配 DLSS 与显存方案", "Auto-detect RTX 50/40/30/20/GTX for DLSS & VRAM profile" },
            { "自动识别 NVIDIA 显卡代际 (推荐)", "Auto-Detect NVIDIA GPU Generation (Rec)" },
            { "RTX 50 系 (DLSS + DLSS 帧生成 / 多帧生成)", "RTX 50 Series (DLSS + DLSS FG / MFG)" },
            { "RTX 40 系 (DLSS + DLSS 帧生成 2x)", "RTX 40 Series (DLSS + DLSS FG 2x)" },
            { "RTX 30 系 (DLSS + 可选 XeFG)", "RTX 30 Series (DLSS + Optional XeFG)" },
            { "RTX 20 系 (DLSS + 轻量显存)", "RTX 20 Series (DLSS + Light VRAM)" },
            { "GTX 16/10 系 (FSR 3.1 + 关光追)", "GTX 16/10 Series (FSR 3.1 + RT Off)" },
            { "应用推荐配置", "Apply Recommended" },
            { "已应用推荐配置", "Recommended Preset Applied" },
            { "贴图流显存预算", "Texture Streaming Budget" },
            { "显存吃紧或溢出共享显存时可适当调低", "Lower this if VRAM spills into shared system RAM" },
            { "默认 (16GB 显存推荐)", "Default (16GB VRAM Rec)" },
            { "默认 (16GB+ 显存推荐)", "Default (16GB+ VRAM Rec)" },
            { "4000 MB (防止共享显存溢出)", "4000 MB (Prevent Shared VRAM Spill)" },
            { "3000 MB (10~12GB 显存推荐)", "3000 MB (10-12GB VRAM Rec)" },
            { "2000 MB (8GB 显存推荐)", "2000 MB (8GB VRAM Rec)" },
            { "强制 Wave32 着色器模式 (RDNA 1/2 自动启用，防止着色器编译闪退)", "Force Wave32 shader mode (auto on RDNA 1/2 to prevent compile crashes)" },
            { "强制 Wave32 着色器模式 (NVIDIA 默认即为 Warp32，一般无需勾选)", "Force Wave32 shader mode (NVIDIA already uses Warp32 by default)" },
            { "关闭硬件光线追踪 (RDNA 1/2 8GB 显存防闪退 / 提升帧率)", "Disable hardware Ray Tracing (prevents OOM & boosts FPS on 8GB GPUs)" },
            { "关闭硬件光线追踪 (GTX / 8GB 显存防爆显存与提升帧率)", "Disable hardware Ray Tracing (for GTX / 8GB GPUs to prevent OOM)" },
            { "启用 D3D12 DRED 硬件诊断（仅排查崩溃时开启，平时建议关闭）", "Enable D3D12 DRED diagnostics (crash debugging only; keep off normally)" },
            { "Windows 页面文件（虚拟内存）检测", "Windows Pagefile (Virtual Memory) Check" },
            { "Windows 页面文件 与 NVIDIA 驱动着色器堆 (0x001ABC0F)", "Windows Pagefile & NVIDIA Driver Shader Heap (0x001ABC0F)" },
            { "页面文件由 Windows 自动管理（推荐确保系统盘剩余空间 ≥ 40 GB）。", "Pagefile is system-managed (ensure >= 40 GB free space on system drive)." },
            { "打开虚拟内存设置", "Virtual Memory Settings" },
            { "一键写入 N 卡着色器堆 (防闪退)", "Apply NVIDIA Shader Heap (Fix Crashes)" },
            { "还原驱动配置", "Restore Driver Profile" },
            { "NVIDIA 驱动配置", "NVIDIA Driver Profile" },
            { "已成功写入 NVIDIA 驱动着色器堆配置 (0x001ABC0F = 0x40000000)，重启游戏生效！", "NVIDIA shader heap profile applied (0x001ABC0F = 0x40000000). Restart game to take effect!" },
            { "已还原 NVIDIA 驱动配置。", "NVIDIA driver profile restored." },
            { "未找到 bin\\nvidia-profile.ps1 脚本。", "bin\\nvidia-profile.ps1 not found." },

            // Arch labels
            { "RDNA 4 满血模式", "RDNA 4 Full Performance" },
            { "RDNA 3 兼容模式", "RDNA 3 Balanced Mode" },
            { "RDNA 2 防编译崩模式", "RDNA 2 Safe Mode" },
            { "RDNA 1 轻量兼容模式", "RDNA 1 Lite Mode" },
            { "NVIDIA DLSS 模式", "NVIDIA DLSS Mode" },
            { "通用兼容模式", "Universal Mode" },
            { "RTX 50 满血 DLSS 模式", "RTX 50 Full DLSS Mode" },
            { "RTX 40 DLSS-FG 模式", "RTX 40 DLSS-FG Mode" },
            { "RTX 30 DLSS 模式", "RTX 30 DLSS Mode" },
            { "RTX 20 轻量 DLSS 模式", "RTX 20 Lite DLSS Mode" },
            { "GTX 兼容模式 (FSR 3.1)", "GTX Compat Mode (FSR 3.1)" },

            // Settings sub-page 4: Game & Cache
            { "配置 GTA VI 主程序路径与着色器 / 管线预编译缓存", "Configure GTA VI executable path and shader / pipeline prewarm cache" },
            { "游戏主程序 (game_scarlett_master.exe)", "Game Executable (game_scarlett_master.exe)" },
            { "浏览...", "Browse..." },
            { "打开游戏目录", "Open Game Dir" },
            { "着色器与管线缓存（支持自定义到其他空闲 SSD 盘）", "Shader & Pipeline Cache (can be moved to another SSD)" },
            { "更改目录...", "Change Dir..." },
            { "恢复默认", "Reset Default" },
            { "首次或更新后自动静默预编译着色器与管线（已预热时自动跳过，推荐）", "Auto-prewarm shaders & pipelines silently on first run or update (Recommended)" },
            { "立即预编译缓存", "Prewarm Now" },
            { "清理着色器缓存", "Clear Shader Cache" },
            { "打开日志文件夹", "Open Logs Folder" },
            { "打开启动器目录", "Open Launcher Dir" },
            { "打开日志目录", "Open Logs" },
            { "选择 GTA VI 主程序 (game_scarlett_master.exe)", "Select GTA VI Executable (game_scarlett_master.exe)" },
            { "GTA VI 主程序|game_scarlett_master.exe|所有可执行文件|*.exe", "GTA VI Executable|game_scarlett_master.exe|All Executables|*.exe" },
            { "选择着色器与管线缓存存放目录（建议选剩余空间充足的 SSD）", "Select Shader & Pipeline Cache Folder (SSD with ample free space recommended)" },
            { "确认清理", "Confirm Clear" },
            { "确定清理着色器与管线缓存吗？\n下次启动将重新预编译（约需 1~3 分钟）。", "Clear shader and pipeline cache?\nNext launch will re-prewarm (~1-3 minutes)." },
            { "缓存已清理完成。", "Shader and pipeline cache cleared." },

            // Save profiles tab
            { "存档配置管理", "Save Profile Manager" },
            { "管理多个相互独立的 GTA VI 存档，支持一键备份、切换与打开目录", "Manage multiple isolated GTA VI save slots with 1-click backup & switch" },
            { "+ 备份当前存档为新配置", "+ Backup Active Save" },
            { "切换到选中配置", "Switch to Selected" },
            { "删除选中备份", "Delete Selected" },
            { "打开存档目录", "Open Saves Dir" },
            { "当前生效存档 (saves)", "Active Save (saves)" },
            { "请选择一个存档配置查看详情", "Select a save profile to view details" },
            { "尚未生成存档（首次进入游戏后自动创建）。", "No save files yet (created automatically on first play)." },
            { "（点击「切换到选中配置」可将当前存档自动备份并载入该存档）", "(Click 'Switch to Selected' to auto-backup current save and load this profile)" },
            { "当前还没有可备份的游戏存档。", "No active save files to back up yet." },
            { "备份当前存档", "Backup Active Save" },
            { "请输入新存档配置名称（仅限字母、数字、下划线或短横线）：", "Enter backup profile name (letters, digits, underscore, hyphen only):" },
            { "备份成功", "Backup Complete" },
            { "切换存档配置", "Switch Save Profile" },
            { "切换成功", "Switch Complete" },
            { "确认删除", "Confirm Delete" },
            { "「当前生效存档」受保护，不可直接删除。", "The active save slot is protected and cannot be deleted." },

            // Common dialogs
            { "提示", "Notice" },
            { "完成", "Done" },
            { "错误", "Error" },
            { "确定", "OK" },
            { "取消", "Cancel" },
            { "配置未完成", "Setup Incomplete" },
            { "请先在「设置 → 游戏与缓存」中选择 game_scarlett_master.exe！", "Please select game_scarlett_master.exe in 'Settings → Game & Cache' first!" },
            { "未找到 bin\\larp.exe！", "bin\\larp.exe not found!" },
            { "默认", "Default" },
            { "游戏默认", "Game Default" },
            { "系统管理", "System Managed" },
            { "已就绪", "Ready" },
            { "未找到", "Not Found" },
            { "不限帧率", "Uncapped" },
            { "原版缩放", "Native Scale" },
            { "帧生成关", "FG Off" },
            { "质量", "Quality" },
            { "原生 100%", "Native 100%" },
            { "超高质量 77%", "Ultra Quality 77%" },
            { "质量 67%", "Quality 67%" },
            { "平衡 58%", "Balanced 58%" },
            { "性能 50%", "Performance 50%" },
            { "超高性能 33%", "Ultra Perf 33%" }
        };
    }
}
