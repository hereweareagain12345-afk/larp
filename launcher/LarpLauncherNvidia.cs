using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Management;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace LarpLauncher
{
    internal sealed class DoubleBufferedPanel : Panel
    {
        public DoubleBufferedPanel()
        {
            DoubleBuffered = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer, true);
            UpdateStyles();
        }
    }
    internal static class Program
    {
        [DllImport("user32.dll")]
        private static extern bool SetProcessDpiAwarenessContext(IntPtr value);
        [DllImport("user32.dll")]
        private static extern bool SetProcessDPIAware();

        [STAThread]
        private static void Main()
        {
            try
            {
                // Per-Monitor V2 DPI Awareness (-4)
                if (!SetProcessDpiAwarenessContext(new IntPtr(-4)))
                {
                    SetProcessDPIAware();
                }
            }
            catch
            {
                try { SetProcessDPIAware(); } catch { }
            }

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new MainForm());
        }
    }

    public class MainForm : Form
    {
        // --- Palette (ReVIctory Dark Obsidian + Vice Coral/Amber Accent) ---
        private readonly Color BgRoot = Color.FromArgb(14, 16, 22);
        private readonly Color BgTopBar = Color.FromArgb(19, 22, 30);
        private readonly Color BgSide = Color.FromArgb(18, 21, 29);
        private readonly Color BgCard = Color.FromArgb(24, 28, 38);
        private readonly Color BgCardHover = Color.FromArgb(30, 35, 48);
        private readonly Color BgInput = Color.FromArgb(32, 37, 50);
        private readonly Color BorderCol = Color.FromArgb(46, 53, 72);
        private readonly Color Accent = Color.FromArgb(232, 72, 108);      // Vice Coral Red
        private readonly Color AccentHover = Color.FromArgb(245, 92, 126);
        private readonly Color AccentBlue = Color.FromArgb(64, 156, 255);
        private readonly Color AccentGreen = Color.FromArgb(52, 205, 130);
        private readonly Color AccentAmber = Color.FromArgb(245, 180, 65);
        private readonly Color TextMain = Color.FromArgb(240, 244, 252);
        private readonly Color TextSub = Color.FromArgb(156, 166, 188);
        private readonly Color TextMuted = Color.FromArgb(112, 122, 144);

        // --- Paths ---
        private readonly string baseDir;
        private readonly string binDir;
        private string cacheDir;
        private readonly string dataDir;
        private readonly string logsDir;
        private readonly string configPath;
        private readonly string gameDirPath;
        private readonly string progressPath;
        private string prewarmStampPath;
        private readonly string titleSettingsPath;

        // --- DPI scaling helper ---
        private float dpiScale = 1.0f;
        private int S(int px) { return (int)Math.Round(px * dpiScale); }
        private Font F(float pt, FontStyle style = FontStyle.Regular)
        {
            return new Font("Microsoft YaHei UI", pt, style, GraphicsUnit.Point);
        }

        // --- Top Nav ---
        private Button[] navTabs;
        private Panel[] tabPages;
        private int activeTab = 0;

        // --- Settings Sub-tabs ---
        private Button[] subTabs;
        private Panel[] subPages;
        private int activeSubTab = 0;

        // --- Home Controls ---
        private Label lblHeroSub;
        private ComboBox cmbHomeProfile;
        private Label lblCardDisplayVal;
        private Label lblCardDisplaySub;
        private Label lblCardHealthVal;
        private Label lblCardHealthSub;
        private Label lblStatusTitle;
        private Label lblStatusDetail;
        private ProgressBar progressBar;
        private Button btnStart;
        private Button btnPrepareQuick;
        private Button btnStop;
        private TextBox txtLog;

        // --- Settings Controls ---
        private ComboBox cmbRes;
        private ComboBox cmbFps;
        private ComboBox cmbConsole;
        private CheckBox chkNoMotionBlur;
        private CheckBox chkHdr;
        private CheckBox chkSkipIntro;
        private CheckBox chkPerfOverlay;
        private GraphicsDetailController gfxDetail;

        private ComboBox cmbUpscaler;
        private ComboBox cmbScale;
        private ComboBox cmbFg;
        private ComboBox cmbSharp;
        private CheckBox chkStreamline;

        private ComboBox cmbGpu;
        private ComboBox cmbArchMode;
        private ComboBox cmbBudget;
        private CheckBox chkDred;
        private CheckBox chkWave32;
        private CheckBox chkRtOff;
        private Label lblPagefileInfo;
        private readonly Dictionary<string, long> gpuVramMb = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
        private int healthScanRunning = 0;

        private TextBox txtExe;
        private TextBox txtCacheDir;
        private CheckBox chkPrepare;
        private Label lblCacheStats;

        // --- Profiles Controls ---
        private ListBox lstProfiles;
        private Label lblProfileDetail;

        // --- Runtime state ---
        private Process activeProcess;
        private System.Windows.Forms.Timer pollTimer;
        private long lastLogLen = 0;
        private string activeLogFile;
        private bool isPreparingOnly = false;
        private bool launchAfterPrepare = false;

        public MainForm()
        {
            baseDir = AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\');
            binDir = Path.Combine(baseDir, "bin");
            cacheDir = Path.Combine(baseDir, "cache");
            dataDir = Path.Combine(baseDir, "data");
            logsDir = Path.Combine(baseDir, "logs");
            configPath = Path.Combine(baseDir, "launcher.ini");
            gameDirPath = Path.Combine(baseDir, "game-dir.txt");
            progressPath = Path.Combine(logsDir, "prepare.progress");
            prewarmStampPath = Path.Combine(cacheDir, ".prewarm-stamp");
            titleSettingsPath = Path.Combine(dataDir, "7952987A", "settings.ini");
            LauncherI18n.Init(configPath);

            using (Graphics g = CreateGraphics())
            {
                dpiScale = Math.Max(1.0f, g.DpiX / 96.0f);
            }

            AutoScaleMode = AutoScaleMode.None;
            Text = LauncherI18n.Tr("GTA VI · larp NVIDIA 优化中文启动器");
            ClientSize = new Size(S(980), S(680));
            MinimumSize = Size;
            MaximumSize = Size;
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = BgRoot;
            ForeColor = TextMain;
            DoubleBuffered = true;

            BuildUi();
            LauncherI18n.ApplyToTree(this);
            PopulateGpus();
            LoadConfig();
            RefreshProfiles();
            UpdateHomeSummary();

            if (LauncherI18n.HasNonAscii(baseDir))
            {
                AppendLog(LauncherI18n.T(
                    "[警告] 检测到当前启动器路径包含中文/非 ASCII 字符！NVIDIA NGX (DLSS / 帧生成) 会因此初始化失败 (-1160773628)，请将文件夹移至纯英文路径（例如 D:\\gta\\larp-nvidia）！",
                    "[WARNING] Launcher folder contains non-ASCII characters! NVIDIA NGX (DLSS / Frame Gen) will fail to initialize (-1160773628). Move this folder to an ASCII-only path (e.g. D:\\gta\\larp-nvidia)!"));
            }

            Shown += (s, e) => RefreshHealthInfoAsync();

            pollTimer = new System.Windows.Forms.Timer();
            pollTimer.Interval = 400;
            pollTimer.Tick += PollTimer_Tick;

            FormClosing += MainForm_FormClosing;
        }

        // =====================================================================
        // UI Construction (DPI-safe, ReVIctory 3-Tab + Sub-Tab Architecture)
        // =====================================================================
        private void BuildUi()
        {
            // 1. Top Navigation Bar
            int topH = S(54);
            var topBar = new DoubleBufferedPanel
            {
                Location = new Point(0, 0),
                Size = new Size(ClientSize.Width, topH),
                BackColor = BgTopBar
            };
            topBar.Paint += (s, e) =>
            {
                using (var pen = new Pen(BorderCol, 1))
                    e.Graphics.DrawLine(pen, 0, topBar.Height - 1, topBar.Width, topBar.Height - 1);
            };
            Controls.Add(topBar);

            var lblBrand = new Label
            {
                Text = "LARP · NVIDIA",
                Font = F(13f, FontStyle.Bold),
                ForeColor = TextMain,
                Location = new Point(S(22), S(14)),
                AutoSize = true
            };
            topBar.Controls.Add(lblBrand);

            var lblBadge = new Label
            {
                Text = "RTX / GTX · DLSS · XeFG",
                Font = F(8f, FontStyle.Bold),
                ForeColor = Accent,
                Location = new Point(S(152), S(18)),
                AutoSize = true
            };
            topBar.Controls.Add(lblBadge);

            string[] tabTitles = { "开始游戏", "设置", "存档配置" };
            navTabs = new Button[tabTitles.Length];
            int tabX = S(300);
            for (int i = 0; i < tabTitles.Length; i++)
            {
                int idx = i;
                var b = new Button
                {
                    Text = tabTitles[i],
                    Font = F(10f, FontStyle.Bold),
                    Location = new Point(tabX, 0),
                    Size = new Size(S(130), topH - 1),
                    FlatStyle = FlatStyle.Flat,
                    BackColor = BgTopBar,
                    ForeColor = TextSub,
                    Cursor = Cursors.Hand
                };
                b.FlatAppearance.BorderSize = 0;
                b.FlatAppearance.MouseOverBackColor = BgCardHover;
                b.Click += (s, e) => SwitchTab(idx);
                topBar.Controls.Add(b);
                navTabs[i] = b;
                tabX += S(136);
            }

            var lblHintTop = new Label
            {
                Text = "游戏内: F10 菜单 · F9 监控 · Alt+Enter 全屏",
                Font = F(8.2f),
                ForeColor = TextMuted,
                Location = new Point(S(600), S(18)),
                Size = new Size(S(280), S(20)),
                TextAlign = ContentAlignment.MiddleRight
            };
            topBar.Controls.Add(lblHintTop);

            var btnLang = new Button
            {
                Text = LauncherI18n.IsEn ? "简体中文" : "English",
                Font = F(8.2f, FontStyle.Bold),
                Location = new Point(S(890), S(13)),
                Size = new Size(S(74), S(28)),
                FlatStyle = FlatStyle.Flat,
                BackColor = BgInput,
                ForeColor = TextMain,
                Cursor = Cursors.Hand
            };
            btnLang.FlatAppearance.BorderColor = BorderCol;
            btnLang.FlatAppearance.BorderSize = 1;
            btnLang.Click += (s, e) =>
            {
                SaveConfig();
                LauncherI18n.SaveLangPref(configPath, !LauncherI18n.IsEn);
                try { Application.Restart(); } catch { }
                Environment.Exit(0);
            };
            topBar.Controls.Add(btnLang);

            // 2. Tab Pages Container
            int bodyY = topH;
            int bodyH = ClientSize.Height - topH;
            tabPages = new Panel[3];
            for (int i = 0; i < 3; i++)
            {
                tabPages[i] = new DoubleBufferedPanel
                {
                    Location = new Point(0, bodyY),
                    Size = new Size(ClientSize.Width, bodyH),
                    BackColor = BgRoot,
                    Visible = (i == 0)
                };
                Controls.Add(tabPages[i]);
            }

            BuildPlayTab(tabPages[0]);
            BuildSettingsTab(tabPages[1]);
            BuildProfilesTab(tabPages[2]);

            activeTab = -1;
            SwitchTab(0);
        }

        private void SwitchTab(int idx)
        {
            if (idx == activeTab) return;
            SuspendLayout();
            activeTab = idx;
            for (int i = 0; i < tabPages.Length; i++)
            {
                bool on = (i == idx);
                if (tabPages[i].Visible != on) tabPages[i].Visible = on;
                navTabs[i].ForeColor = on ? TextMain : TextSub;
                navTabs[i].BackColor = on ? BgCard : BgTopBar;
            }
            ResumeLayout(false);
            if (idx == 0)
            {
                UpdateHomeSummary();
            }
            else if (idx == 2)
            {
                RefreshProfiles();
            }
        }

        // ---------------------------------------------------------------------
        // TAB 0: PLAY (ReVIctory Hero + 3 Telemetry Cards + Command Bar + Log)
        // ---------------------------------------------------------------------
        private void BuildPlayTab(Panel root)
        {
            int pad = S(24);
            int fullW = root.Width - pad * 2;

            // Hero Banner
            var hero = new DoubleBufferedPanel
            {
                Location = new Point(pad, S(18)),
                Size = new Size(fullW, S(128)),
                BackColor = BgCard
            };
            hero.Paint += (s, e) =>
            {
                using (var br = new LinearGradientBrush(hero.ClientRectangle,
                    Color.FromArgb(34, 24, 44), Color.FromArgb(20, 26, 40), 15f))
                {
                    e.Graphics.FillRectangle(br, hero.ClientRectangle);
                }
                using (var brAccent = new SolidBrush(Accent))
                {
                    e.Graphics.FillRectangle(brAccent, 0, 0, S(5), hero.Height);
                }
                using (var pen = new Pen(BorderCol, 1))
                {
                    e.Graphics.DrawRectangle(pen, 0, 0, hero.Width - 1, hero.Height - 1);
                }
            };
            root.Controls.Add(hero);

            var lblHeroTitle = new Label
            {
                Text = "Grand Theft Auto VI",
                Font = F(20f, FontStyle.Bold),
                ForeColor = TextMain,
                BackColor = Color.Transparent,
                Location = new Point(S(24), S(18)),
                AutoSize = true
            };
            hero.Controls.Add(lblHeroTitle);

            var lblHeroTag = new Label
            {
                Text = "larp NVIDIA 专属优化中文版 · 100万描述符堆 + 85光追着色器 + DLSS / DLSS-FG + XeFG",
                Font = F(9.5f),
                ForeColor = Accent,
                BackColor = Color.Transparent,
                Location = new Point(S(26), S(58)),
                Size = new Size(fullW - S(50), S(24))
            };
            hero.Controls.Add(lblHeroTag);

            lblHeroSub = new Label
            {
                Text = "正在检测显卡与游戏环境...",
                Font = F(9f),
                ForeColor = TextSub,
                BackColor = Color.Transparent,
                Location = new Point(S(26), S(86)),
                Size = new Size(fullW - S(50), S(24))
            };
            hero.Controls.Add(lblHeroSub);

            // 3 Telemetry Cards Row
            int cardY = S(162);
            int cardH = S(126);
            int gap = S(14);
            int cardW = (fullW - gap * 2) / 3;

            // Card 1: Save Profile Quick Switch
            var cardProf = MakeCard(pad, cardY, cardW, cardH);
            root.Controls.Add(cardProf);
            cardProf.Controls.Add(MakeSectionHeader("存档配置", S(16), S(14), AccentBlue));
            var lnkProf = MakeLinkLabel("管理存档 →", cardW - S(92), S(14), S(78));
            lnkProf.Click += (s, e) => SwitchTab(2);
            cardProf.Controls.Add(lnkProf);

            cmbHomeProfile = MakeCombo(S(16), S(46), cardW - S(32));
            cmbHomeProfile.SelectedIndexChanged += (s, e) =>
            {
                if (cmbHomeProfile.Focused && cmbHomeProfile.SelectedIndex >= 0)
                {
                    SwitchToProfileByIndex(cmbHomeProfile.SelectedIndex);
                }
            };
            cardProf.Controls.Add(cmbHomeProfile);

            var lblProfHint = new Label
            {
                Text = "支持多存档隔离与一键备份恢复",
                Font = F(8.5f),
                ForeColor = TextMuted,
                Location = new Point(S(16), S(88)),
                Size = new Size(cardW - S(32), S(22))
            };
            cardProf.Controls.Add(lblProfHint);

            // Card 2: Display & Upscaling Summary
            var cardDisp = MakeCard(pad + cardW + gap, cardY, cardW, cardH);
            cardDisp.Cursor = Cursors.Hand;
            cardDisp.Click += (s, e) => { SwitchTab(1); SwitchSubTab(0); };
            root.Controls.Add(cardDisp);
            cardDisp.Controls.Add(MakeSectionHeader("显示与超分", S(16), S(14), Accent));
            var lnkDisp = MakeLinkLabel("修改设置 →", cardW - S(92), S(14), S(78));
            lnkDisp.Click += (s, e) => { SwitchTab(1); SwitchSubTab(0); };
            cardDisp.Controls.Add(lnkDisp);

            lblCardDisplayVal = new Label
            {
                Text = "2560×1440 · 不限帧率",
                Font = F(10.5f, FontStyle.Bold),
                ForeColor = TextMain,
                Location = new Point(S(16), S(44)),
                Size = new Size(cardW - S(32), S(26))
            };
            lblCardDisplayVal.Click += (s, e) => { SwitchTab(1); SwitchSubTab(0); };
            cardDisp.Controls.Add(lblCardDisplayVal);

            lblCardDisplaySub = new Label
            {
                Text = "AMD FSR 4 质量 · XeFG 2x · 硬件光追",
                Font = F(8.5f),
                ForeColor = TextSub,
                Location = new Point(S(16), S(74)),
                Size = new Size(cardW - S(32), S(40))
            };
            lblCardDisplaySub.Click += (s, e) => { SwitchTab(1); SwitchSubTab(1); };
            cardDisp.Controls.Add(lblCardDisplaySub);

            // Card 3: Shader Cache & System Health
            var cardHealth = MakeCard(pad + (cardW + gap) * 2, cardY, cardW, cardH);
            cardHealth.Cursor = Cursors.Hand;
            cardHealth.Click += (s, e) => { SwitchTab(1); SwitchSubTab(3); };
            root.Controls.Add(cardHealth);
            cardHealth.Controls.Add(MakeSectionHeader("缓存与系统状态", S(16), S(14), AccentGreen));
            var lnkHealth = MakeLinkLabel("缓存管理 →", cardW - S(92), S(14), S(78));
            lnkHealth.Click += (s, e) => { SwitchTab(1); SwitchSubTab(3); };
            cardHealth.Controls.Add(lnkHealth);

            lblCardHealthVal = new Label
            {
                Text = "着色器缓存就绪",
                Font = F(10.5f, FontStyle.Bold),
                ForeColor = AccentGreen,
                Location = new Point(S(16), S(44)),
                Size = new Size(cardW - S(32), S(26))
            };
            lblCardHealthVal.Click += (s, e) => { SwitchTab(1); SwitchSubTab(3); };
            cardHealth.Controls.Add(lblCardHealthVal);

            lblCardHealthSub = new Label
            {
                Text = "正在统计缓存与虚拟内存...",
                Font = F(8.5f),
                ForeColor = TextSub,
                Location = new Point(S(16), S(74)),
                Size = new Size(cardW - S(32), S(40))
            };
            lblCardHealthSub.Click += (s, e) => { SwitchTab(1); SwitchSubTab(2); };
            cardHealth.Controls.Add(lblCardHealthSub);

            // Live Log Panel
            int logY = S(304);
            int logH = S(186);
            var cardLog = MakeCard(pad, logY, fullW, logH);
            root.Controls.Add(cardLog);

            var lblLogTitle = new Label
            {
                Text = "实时运行与预编译日志",
                Font = F(9f, FontStyle.Bold),
                ForeColor = TextSub,
                Location = new Point(S(14), S(10)),
                AutoSize = true
            };
            cardLog.Controls.Add(lblLogTitle);

            var btnOpenLog = MakeSmallButton("打开日志文件夹", fullW - S(136), S(6), S(122), S(26));
            btnOpenLog.Click += (s, e) => OpenFolder(logsDir);
            cardLog.Controls.Add(btnOpenLog);

            txtLog = new TextBox
            {
                Location = new Point(S(14), S(38)),
                Size = new Size(fullW - S(28), logH - S(50)),
                Multiline = true,
                ReadOnly = true,
                ScrollBars = ScrollBars.Vertical,
                BackColor = Color.FromArgb(14, 16, 22),
                ForeColor = Color.FromArgb(182, 198, 220),
                BorderStyle = BorderStyle.FixedSingle,
                Font = new Font("Consolas", 8.5f, FontStyle.Regular, GraphicsUnit.Point),
                Text = "就绪。点击下方「开始游戏」将自动检查缓存并全屏启动。\r\n"
            };
            cardLog.Controls.Add(txtLog);

            // Bottom Command Bar (ReVIctory Style)
            int cmdY = S(506);
            int cmdH = S(104);
            var cmdBar = MakeCard(pad, cmdY, fullW, cmdH);
            root.Controls.Add(cmdBar);

            lblStatusTitle = new Label
            {
                Text = "准备就绪",
                Font = F(10.5f, FontStyle.Bold),
                ForeColor = TextMain,
                Location = new Point(S(18), S(14)),
                Size = new Size(S(500), S(24))
            };
            cmdBar.Controls.Add(lblStatusTitle);

            lblStatusDetail = new Label
            {
                Text = "着色器与管线已就绪，可直接启动游戏",
                Font = F(8.5f),
                ForeColor = TextSub,
                Location = new Point(S(18), S(40)),
                Size = new Size(S(500), S(20))
            };
            cmdBar.Controls.Add(lblStatusDetail);

            progressBar = new ProgressBar
            {
                Location = new Point(S(18), S(68)),
                Size = new Size(S(500), S(18)),
                Style = ProgressBarStyle.Continuous,
                Maximum = 1000,
                Value = 0
            };
            cmdBar.Controls.Add(progressBar);

            btnPrepareQuick = MakeSecondaryButton("仅预编译", fullW - S(390), S(24), S(104), S(54));
            btnPrepareQuick.Click += (s, e) => StartWorkflow(true, false);
            cmdBar.Controls.Add(btnPrepareQuick);

            btnStop = MakeSecondaryButton("■ 停止", fullW - S(276), S(24), S(86), S(54));
            btnStop.Enabled = false;
            btnStop.Click += (s, e) => StopActiveProcess("已手动停止。");
            cmdBar.Controls.Add(btnStop);

            btnStart = new Button
            {
                Text = "▶  启动游戏",
                Font = F(12f, FontStyle.Bold),
                Location = new Point(fullW - S(180), S(24)),
                Size = new Size(S(162), S(54)),
                FlatStyle = FlatStyle.Flat,
                BackColor = Accent,
                ForeColor = Color.White,
                Cursor = Cursors.Hand
            };
            btnStart.FlatAppearance.BorderSize = 0;
            btnStart.FlatAppearance.MouseOverBackColor = AccentHover;
            btnStart.Click += (s, e) =>
            {
                if (chkPrepare.Checked && IsCacheAlreadyWarmed())
                {
                    StartWorkflow(false, true, true);
                }
                else
                {
                    StartWorkflow(chkPrepare.Checked, true, false);
                }
            };
            cmdBar.Controls.Add(btnStart);
        }

        // ---------------------------------------------------------------------
        // TAB 1: SETTINGS (Left Sub-Tab Sidebar + Right Content Pane)
        // ---------------------------------------------------------------------
        private void BuildSettingsTab(Panel root)
        {
            int sideW = S(210);
            var side = new Panel
            {
                Location = new Point(0, 0),
                Size = new Size(sideW, root.Height),
                BackColor = BgSide
            };
            side.Paint += (s, e) =>
            {
                using (var pen = new Pen(BorderCol, 1))
                    e.Graphics.DrawLine(pen, side.Width - 1, 0, side.Width - 1, side.Height);
            };
            root.Controls.Add(side);

            string[] subTitles = { "显示与输出", "超分与帧生成", "显存与系统", "游戏与缓存", "详细画质" };
            subTabs = new Button[subTitles.Length];
            subPages = new Panel[subTitles.Length];

            int sy = S(24);
            for (int i = 0; i < subTitles.Length; i++)
            {
                int idx = i;
                var b = new Button
                {
                    Text = "   " + subTitles[i],
                    TextAlign = ContentAlignment.MiddleLeft,
                    Font = F(10f, FontStyle.Bold),
                    Location = new Point(S(12), sy),
                    Size = new Size(sideW - S(24), S(42)),
                    FlatStyle = FlatStyle.Flat,
                    BackColor = BgSide,
                    ForeColor = TextSub,
                    Cursor = Cursors.Hand
                };
                b.FlatAppearance.BorderSize = 0;
                b.FlatAppearance.MouseOverBackColor = BgCardHover;
                b.Click += (s, e) => SwitchSubTab(idx);
                side.Controls.Add(b);
                subTabs[i] = b;
                sy += S(48);

                var page = new DoubleBufferedPanel
                {
                    Location = new Point(sideW, 0),
                    Size = new Size(root.Width - sideW, root.Height),
                    BackColor = BgRoot,
                    Visible = (i == 0),
                    AutoScroll = true
                };
                root.Controls.Add(page);
                subPages[i] = page;
            }

            BuildSubDisplay(subPages[0]);
            BuildSubUpscaling(subPages[1]);
            BuildSubSystem(subPages[2]);
            BuildSubGameCache(subPages[3]);
            gfxDetail = new GraphicsDetailController(
                titleSettingsPath, S, F, BgRoot, BgCard, BgInput, BorderCol, TextMain, TextSub, TextMuted, Accent,
                (off) => { if (chkNoMotionBlur != null && chkNoMotionBlur.Checked != off) chkNoMotionBlur.Checked = off; }
            );
            gfxDetail.BuildUI(subPages[4]);

            activeSubTab = -1;
            SwitchSubTab(0);
        }

        private void SwitchSubTab(int idx)
        {
            if (idx == activeSubTab) return;
            SuspendLayout();
            activeSubTab = idx;
            for (int i = 0; i < subPages.Length; i++)
            {
                bool on = (i == idx);
                if (subPages[i].Visible != on) subPages[i].Visible = on;
                subTabs[i].BackColor = on ? BgCard : BgSide;
                subTabs[i].ForeColor = on ? TextMain : TextSub;
            }
            ResumeLayout(false);
        }

        private void BuildSubDisplay(Panel p)
        {
            int pad = S(28);
            int w = p.Width - pad * 2;
            p.Controls.Add(MakePageTitle("显示与输出", "设置渲染输出分辨率、帧率上限与主机目标模式", pad, S(22)));

            var card = MakeCard(pad, S(84), w, S(428));
            p.Controls.Add(card);

            int y = S(20);
            int lblW = S(260);
            int ctrlX = S(290);
            int ctrlW = w - ctrlX - S(24);

            AddSettingRow(card, "输出分辨率", "选 4K + 质量档即 1440p 内部渲染超分到 4K", y, lblW);
            cmbRes = MakeCombo(ctrlX, y + S(4), ctrlW);
            cmbRes.Items.AddRange(new object[] {
                "3840x2160 (4K 推荐 · 配合质量档=1440p→4K)",
                "2560x1440 (2K)",
                "1920x1080 (1080p)",
                "1664x936",
                "1280x720",
                "游戏默认"
            });
            card.Controls.Add(cmbRes);

            y += S(68);
            AddSettingRow(card, "目标帧率上限", "解除上限可充分发挥显卡与帧生成性能", y, lblW);
            cmbFps = MakeCombo(ctrlX, y + S(4), ctrlW);
            cmbFps.Items.AddRange(new object[] {
                "不限帧率 (240 FPS)",
                "120 FPS",
                "60 FPS",
                "40 FPS",
                "30 FPS (主机原版)"
            });
            card.Controls.Add(cmbFps);

            y += S(68);
            AddSettingRow(card, "模拟主机型号", "12GB+ 显存选 Series X，8GB 显存选 Series S", y, lblW);
            cmbConsole = MakeCombo(ctrlX, y + S(4), ctrlW);
            cmbConsole.Items.AddRange(new object[] {
                "Xbox Series X (高画质推荐)",
                "Xbox Series S (低显存模式)"
            });
            card.Controls.Add(cmbConsole);

            y += S(76);
            chkNoMotionBlur = MakeCheck("关闭游戏自带动态模糊（消除转动视角发糊，推荐开启）", S(20), y, w - S(40));
            card.Controls.Add(chkNoMotionBlur);

            y += S(38);
            chkHdr = MakeCheck("启用 HDR10 高动态范围输出（需先在 Windows 中开启 HDR，关闭时自动回退 SDR）", S(20), y, w - S(40));
            card.Controls.Add(chkHdr);

            y += S(38);
            chkSkipIntro = MakeCheck("跳过开场动画 (-skipToIIS，直接进入主菜单)", S(20), y, w - S(40));
            card.Controls.Add(chkSkipIntro);

            y += S(38);
            chkPerfOverlay = MakeCheck("启动时默认显示 F9 性能与显存监控面板", S(20), y, w - S(40));
            card.Controls.Add(chkPerfOverlay);
        }

        private void BuildSubUpscaling(Panel p)
        {
            int pad = S(28);
            int w = p.Width - pad * 2;
            p.Controls.Add(MakePageTitle("超分与帧生成", "配置 NVIDIA DLSS 超分辨率 / DLSS 帧生成 (2x/3x/4x) 与 XeFG 帧生成", pad, S(22)));

            var card = MakeCard(pad, S(84), w, S(346));
            p.Controls.Add(card);

            int y = S(20);
            int lblW = S(260);
            int ctrlX = S(290);
            int ctrlW = w - ctrlX - S(24);

            AddSettingRow(card, "超分辨率方案", "RTX 推荐 DLSS（含光线重建）；GTX 请选 FSR 3.1", y, lblW);
            cmbUpscaler = MakeCombo(ctrlX, y + S(4), ctrlW);
            cmbUpscaler.Items.AddRange(new object[] {
                "NVIDIA DLSS (RTX 推荐 · 超分 + 光线重建)",
                "AMD FSR 3.1 (GTX / 通用兼容)",
                "关闭 (游戏自带缩放)"
            });
            card.Controls.Add(cmbUpscaler);

            y += S(68);
            AddSettingRow(card, "超分辨率画质档位", "4K 输出时：质量=1440p渲染、平衡=1252p、性能=1080p", y, lblW);
            cmbScale = MakeCombo(ctrlX, y + S(4), ctrlW);
            cmbScale.Items.AddRange(new object[] {
                "质量 Quality (67% · 1440p→4K 推荐)",
                "超高质量 Ultra Quality (77% · 1664p→4K)",
                "原生抗锯齿 Native AA (100%)",
                "平衡 Balanced (58%)",
                "性能 Performance (50%)",
                "超级性能 Ultra Perf (33%)"
            });
            card.Controls.Add(cmbScale);

            y += S(68);
            AddSettingRow(card, "帧生成方案", "RTX 40/50 推荐 DLSS 帧生成；RTX 20/30 可选 XeFG", y, lblW);
            cmbFg = MakeCombo(ctrlX, y + S(4), ctrlW);
            cmbFg.Items.AddRange(new object[] {
                "DLSS 帧生成 2x (RTX 40/50 推荐)",
                "DLSS 多帧生成 3x (RTX 50 专属)",
                "DLSS 多帧生成 4x (RTX 50 专属)",
                "XeFG 2x (RTX 20/30/40/50 通用)",
                "XeFG 3x (Intel 多帧生成)",
                "关闭"
            });
            card.Controls.Add(cmbFg);

            y += S(68);
            AddSettingRow(card, "超分锐化强度", "消除画面轻微涂抹感（游戏内 F10 可实时调整）", y, lblW);
            cmbSharp = MakeCombo(ctrlX, y + S(4), ctrlW);
            cmbSharp.Items.AddRange(new object[] {
                "0.6 (清晰推荐)",
                "0.3 (柔和)",
                "0.5 (标准)",
                "0.8 (强锐化)",
                "1.0 (最大)",
                "关闭"
            });
            card.Controls.Add(cmbSharp);

            y += S(54);
            chkStreamline = MakeCheck("使用 NVIDIA Streamline + Reflex 帧生成后端（RTX 40/50 推荐，延迟更低、步调更稳）", S(20), y, w - S(40));
            card.Controls.Add(chkStreamline);

            // Note card
            var note = MakeCard(pad, S(444), w, S(104));
            p.Controls.Add(note);
            note.Controls.Add(MakeSectionHeader("硬件光追与优化说明", S(18), S(14), AccentGreen));
            var lblNote = new Label
            {
                Text = "· 硬件光线追踪（阴影 / 全局光照 / 反射）已默认启用，86 个替换着色器已按 NVIDIA 100 万描述符堆编译。\r\n" +
                       "· 内置 DLSS / DLSS-RR / Streamline + Reflex 与 XeFG；游戏中随时按 F10 调画质、F9 看性能、F7 切第一人称。",
                Font = F(8.8f),
                ForeColor = TextSub,
                Location = new Point(S(18), S(42)),
                Size = new Size(w - S(36), S(52))
            };
            note.Controls.Add(lblNote);
        }

        private void BuildSubSystem(Panel p)
        {
            int pad = S(28);
            int w = p.Width - pad * 2;
            p.Controls.Add(MakePageTitle("显存与系统", "锁定独立显卡、调整贴图流显存预算并检查 Windows 虚拟内存", pad, S(22)));

            var card = MakeCard(pad, S(84), w, S(374));
            p.Controls.Add(card);

            int y = S(20);
            int lblW = S(260);
            int ctrlX = S(290);
            int ctrlW = w - ctrlX - S(24);

            AddSettingRow(card, "渲染显卡锁定", "多显卡机器请锁定 NVIDIA 独立显卡（支持 RTX 20/30/40/50 & GTX）", y, lblW);
            cmbGpu = MakeCombo(ctrlX, y + S(4), ctrlW);
            cmbGpu.SelectedIndexChanged += (s, e) => UpdateHomeSummary();
            card.Controls.Add(cmbGpu);

            y += S(68);
            AddSettingRow(card, "NVIDIA 显卡代际模式", "自动识别 RTX 50/40/30/20/GTX，匹配 DLSS 与显存方案", y, lblW);
            int btnApplyW = S(116);
            cmbArchMode = MakeCombo(ctrlX, y + S(4), ctrlW - btnApplyW - S(8));
            cmbArchMode.Items.AddRange(new object[] {
                "自动识别 NVIDIA 显卡代际 (推荐)",
                "RTX 50 系 (DLSS + DLSS 帧生成 / 多帧生成)",
                "RTX 40 系 (DLSS + DLSS 帧生成 2x)",
                "RTX 30 系 (DLSS + 可选 XeFG)",
                "RTX 20 系 (DLSS + 轻量显存)",
                "GTX 16/10 系 (FSR 3.1 + 关光追)"
            });
            cmbArchMode.SelectedIndexChanged += (s, e) => UpdateHomeSummary();
            card.Controls.Add(cmbArchMode);

            var btnApplyPreset = MakeSecondaryButton("应用推荐配置", ctrlX + ctrlW - btnApplyW, y + S(2), btnApplyW, S(32));
            btnApplyPreset.Font = F(8.5f, FontStyle.Bold);
            btnApplyPreset.Click += (s, e) =>
            {
                string targetArch = GetEffectiveArch();
                ApplyRecommendedPreset(targetArch, GetSelectedGpuVramMb());
                SaveConfig();
                MessageBox.Show("已按 " + GetArchModeLabel(targetArch) + " 自动匹配推荐分辨率、DLSS/帧生成与显存预算。",
                    "已应用推荐配置", MessageBoxButtons.OK, MessageBoxIcon.Information);
            };
            card.Controls.Add(btnApplyPreset);

            y += S(68);
            AddSettingRow(card, "贴图流显存预算", "显存吃紧或溢出共享显存时可适当调低", y, lblW);
            cmbBudget = MakeCombo(ctrlX, y + S(4), ctrlW);
            cmbBudget.Items.AddRange(new object[] {
                "默认 (16GB+ 显存推荐)",
                "4000 MB (防止共享显存溢出)",
                "3000 MB (10~12GB 显存推荐)",
                "2000 MB (8GB 显存推荐)"
            });
            card.Controls.Add(cmbBudget);

            y += S(70);
            chkRtOff = MakeCheck("关闭硬件光线追踪 (GTX / 8GB 显存防爆显存与提升帧率)", S(20), y, w - S(40));
            card.Controls.Add(chkRtOff);

            y += S(36);
            chkWave32 = MakeCheck("强制 Wave32 着色器模式 (NVIDIA 默认即为 Warp32，一般无需勾选)", S(20), y, w - S(40));
            card.Controls.Add(chkWave32);

            y += S(36);
            chkDred = MakeCheck("启用 D3D12 DRED 硬件诊断（仅排查崩溃时开启，平时建议关闭）", S(20), y, w - S(40));
            card.Controls.Add(chkDred);

            // Pagefile & NVIDIA Driver Profile Card
            var cardPf = MakeCard(pad, S(474), w, S(156));
            p.Controls.Add(cardPf);
            cardPf.Controls.Add(MakeSectionHeader("Windows 页面文件 与 NVIDIA 驱动着色器堆 (0x001ABC0F)", S(18), S(14), AccentAmber));

            lblPagefileInfo = new Label
            {
                Text = "正在检测系统页面文件大小...",
                Font = F(9f),
                ForeColor = TextSub,
                Location = new Point(S(18), S(44)),
                Size = new Size(w - S(36), S(42))
            };
            cardPf.Controls.Add(lblPagefileInfo);

            var btnNvProf = MakeSecondaryButton("一键写入 N 卡着色器堆 (防闪退)", S(18), S(96), S(230), S(38));
            btnNvProf.Click += (s, e) => RunNvidiaProfileScript(false);
            cardPf.Controls.Add(btnNvProf);

            var btnNvUndo = MakeSmallButton("还原驱动配置", S(260), S(98), S(116), S(34));
            btnNvUndo.Click += (s, e) => RunNvidiaProfileScript(true);
            cardPf.Controls.Add(btnNvUndo);

            var btnPf = MakeSecondaryButton("打开虚拟内存设置", w - S(174), S(96), S(156), S(38));
            btnPf.Click += (s, e) =>
            {
                try { Process.Start("SystemPropertiesPerformance.exe"); }
                catch (Exception ex) { MessageBox.Show("无法打开系统性能设置：" + ex.Message); }
            };
            cardPf.Controls.Add(btnPf);
        }

        private void BuildSubGameCache(Panel p)
        {
            int pad = S(28);
            int w = p.Width - pad * 2;
            p.Controls.Add(MakePageTitle("游戏与缓存", "配置 GTA VI 主程序路径与着色器 / 管线预编译缓存", pad, S(22)));

            var cardPath = MakeCard(pad, S(84), w, S(148));
            p.Controls.Add(cardPath);
            cardPath.Controls.Add(MakeSectionHeader("游戏主程序 (game_scarlett_master.exe)", S(18), S(16), AccentBlue));

            txtExe = new TextBox
            {
                Location = new Point(S(18), S(50)),
                Size = new Size(w - S(146), S(32)),
                BackColor = BgInput,
                ForeColor = TextMain,
                BorderStyle = BorderStyle.FixedSingle,
                Font = F(9.5f)
            };
            cardPath.Controls.Add(txtExe);

            var btnBrowse = MakeSecondaryButton("浏览...", w - S(116), S(48), S(98), S(32));
            btnBrowse.Click += BtnBrowse_Click;
            cardPath.Controls.Add(btnBrowse);

            var btnOpenGame = MakeSmallButton("打开游戏目录", S(18), S(96), S(130), S(32));
            btnOpenGame.Click += (s, e) =>
            {
                if (!string.IsNullOrWhiteSpace(txtExe.Text) && File.Exists(txtExe.Text))
                    OpenFolder(Path.GetDirectoryName(txtExe.Text));
            };
            cardPath.Controls.Add(btnOpenGame);

            var btnOpenApp = MakeSmallButton("打开启动器目录", S(160), S(96), S(140), S(32));
            btnOpenApp.Click += (s, e) => OpenFolder(baseDir);
            cardPath.Controls.Add(btnOpenApp);

            // Cache card
            var cardCache = MakeCard(pad, S(248), w, S(268));
            p.Controls.Add(cardCache);
            cardCache.Controls.Add(MakeSectionHeader("着色器与管线缓存（支持自定义到其他空闲 SSD 盘）", S(18), S(16), AccentGreen));

            txtCacheDir = new TextBox
            {
                Location = new Point(S(18), S(48)),
                Size = new Size(w - S(234), S(32)),
                BackColor = BgInput,
                ForeColor = TextMain,
                BorderStyle = BorderStyle.FixedSingle,
                Font = F(9.2f),
                Text = cacheDir
            };
            cardCache.Controls.Add(txtCacheDir);

            var btnBrowseCache = MakeSecondaryButton("更改目录...", w - S(206), S(46), S(96), S(32));
            btnBrowseCache.Click += (s, e) =>
            {
                using (var dlg = new FolderBrowserDialog { Description = "选择着色器与管线缓存存放目录（建议选剩余空间充足的 SSD）", SelectedPath = Directory.Exists(cacheDir) ? cacheDir : baseDir })
                {
                    if (dlg.ShowDialog(this) == DialogResult.OK && !string.IsNullOrWhiteSpace(dlg.SelectedPath))
                    {
                        SetCacheDir(dlg.SelectedPath);
                        SaveConfig();
                        RefreshHealthInfoAsync();
                    }
                }
            };
            cardCache.Controls.Add(btnBrowseCache);

            var btnResetCache = MakeSmallButton("恢复默认", w - S(102), S(46), S(84), S(32));
            btnResetCache.Click += (s, e) =>
            {
                SetCacheDir(Path.Combine(baseDir, "cache"));
                SaveConfig();
                RefreshHealthInfoAsync();
            };
            cardCache.Controls.Add(btnResetCache);

            chkPrepare = MakeCheck("首次或更新后自动静默预编译着色器与管线（已预热时自动跳过，推荐）", S(18), S(90), w - S(36));
            cardCache.Controls.Add(chkPrepare);

            lblCacheStats = new Label
            {
                Text = "正在统计缓存大小...",
                Font = F(9f),
                ForeColor = TextSub,
                Location = new Point(S(18), S(128)),
                Size = new Size(w - S(36), S(36))
            };
            cardCache.Controls.Add(lblCacheStats);

            var btnWarm = MakeSecondaryButton("立即预编译缓存", S(18), S(196), S(150), S(40));
            btnWarm.Click += (s, e) => { SwitchTab(0); StartWorkflow(true, false); };
            cardCache.Controls.Add(btnWarm);

            var btnClear = MakeSecondaryButton("清理着色器缓存", S(182), S(196), S(150), S(40));
            btnClear.Click += BtnClearCache_Click;
            cardCache.Controls.Add(btnClear);

            var btnOpenLogs = MakeSecondaryButton("打开日志目录", S(346), S(196), S(140), S(40));
            btnOpenLogs.Click += (s, e) => OpenFolder(logsDir);
            cardCache.Controls.Add(btnOpenLogs);
        }

        // ---------------------------------------------------------------------
        // TAB 2: SAVE PROFILES (ReVIctory Multi-Profile Manager)
        // ---------------------------------------------------------------------
        private void BuildProfilesTab(Panel root)
        {
            int pad = S(28);
            int w = root.Width - pad * 2;
            root.Controls.Add(MakePageTitle("存档配置管理", "管理多个相互独立的 GTA VI 存档，支持一键备份、切换与打开目录", pad, S(20)));

            var card = MakeCard(pad, S(84), w, S(420));
            root.Controls.Add(card);

            lstProfiles = new ListBox
            {
                Location = new Point(S(20), S(20)),
                Size = new Size(w - S(40), S(270)),
                BackColor = BgInput,
                ForeColor = TextMain,
                BorderStyle = BorderStyle.FixedSingle,
                Font = F(10.5f),
                ItemHeight = S(30)
            };
            lstProfiles.SelectedIndexChanged += (s, e) => UpdateProfileDetail();
            card.Controls.Add(lstProfiles);

            lblProfileDetail = new Label
            {
                Text = "请选择一个存档配置查看详情",
                Font = F(9f),
                ForeColor = TextSub,
                Location = new Point(S(20), S(304)),
                Size = new Size(w - S(40), S(36))
            };
            card.Controls.Add(lblProfileDetail);

            int by = S(354);
            var btnBackup = MakeSecondaryButton("+ 备份当前存档为新配置", S(20), by, S(206), S(42));
            btnBackup.Click += BtnBackupProfile_Click;
            card.Controls.Add(btnBackup);

            var btnSwitch = MakeSecondaryButton("切换到选中配置", S(240), by, S(160), S(42));
            btnSwitch.Click += (s, e) =>
            {
                if (lstProfiles.SelectedIndex >= 0) SwitchToProfileByIndex(lstProfiles.SelectedIndex);
            };
            card.Controls.Add(btnSwitch);

            var btnOpenSaves = MakeSecondaryButton("打开存档目录", S(414), by, S(146), S(42));
            btnOpenSaves.Click += (s, e) => OpenFolder(GetActiveSavesDir());
            card.Controls.Add(btnOpenSaves);

            var btnDel = MakeSecondaryButton("删除选中备份", w - S(166), by, S(146), S(42));
            btnDel.Click += BtnDeleteProfile_Click;
            card.Controls.Add(btnDel);
        }

        // =====================================================================
        // Widget Factories
        // =====================================================================
        private Panel MakeCard(int x, int y, int w, int h)
        {
            var p = new DoubleBufferedPanel
            {
                Location = new Point(x, y),
                Size = new Size(w, h),
                BackColor = BgCard
            };
            p.Paint += (s, e) =>
            {
                using (var pen = new Pen(BorderCol, 1))
                    e.Graphics.DrawRectangle(pen, 0, 0, p.Width - 1, p.Height - 1);
            };
            return p;
        }

        private Panel MakePageTitle(string title, string sub, int x, int y)
        {
            var container = new DoubleBufferedPanel
            {
                Location = new Point(x, y),
                Size = new Size(S(680), S(54)),
                BackColor = BgRoot
            };
            container.Controls.Add(new Label
            {
                Text = title,
                Font = F(14.5f, FontStyle.Bold),
                ForeColor = TextMain,
                Location = new Point(0, 0),
                Size = new Size(S(680), S(28))
            });
            container.Controls.Add(new Label
            {
                Text = sub,
                Font = F(9f),
                ForeColor = TextSub,
                Location = new Point(0, S(30)),
                Size = new Size(S(680), S(22))
            });
            return container;
        }

        private Label MakeSectionHeader(string text, int x, int y, Color col)
        {
            return new Label
            {
                Text = text,
                Font = F(9.5f, FontStyle.Bold),
                ForeColor = col,
                Location = new Point(x, y),
                AutoSize = true
            };
        }

        private Label MakeLinkLabel(string text, int x, int y, int w)
        {
            var l = new Label
            {
                Text = text,
                Font = F(8.5f),
                ForeColor = TextSub,
                Location = new Point(x, y),
                Size = new Size(w, S(20)),
                TextAlign = ContentAlignment.MiddleRight,
                Cursor = Cursors.Hand
            };
            l.MouseEnter += (s, e) => l.ForeColor = TextMain;
            l.MouseLeave += (s, e) => l.ForeColor = TextSub;
            return l;
        }

        private void AddSettingRow(Panel parent, string title, string desc, int y, int lblW)
        {
            parent.Controls.Add(new Label
            {
                Text = title,
                Font = F(10f, FontStyle.Bold),
                ForeColor = TextMain,
                Location = new Point(S(20), y),
                Size = new Size(lblW, S(24))
            });
            parent.Controls.Add(new Label
            {
                Text = desc,
                Font = F(8.2f),
                ForeColor = TextMuted,
                Location = new Point(S(20), y + S(24)),
                Size = new Size(lblW, S(22))
            });
        }

        private ComboBox MakeCombo(int x, int y, int w)
        {
            return new ComboBox
            {
                Location = new Point(x, y),
                Size = new Size(w, S(32)),
                DropDownStyle = ComboBoxStyle.DropDownList,
                FlatStyle = FlatStyle.Flat,
                BackColor = BgInput,
                ForeColor = TextMain,
                Font = F(9.5f)
            };
        }

        private CheckBox MakeCheck(string text, int x, int y, int w)
        {
            return new CheckBox
            {
                Text = text,
                Location = new Point(x, y),
                Size = new Size(w, S(28)),
                ForeColor = TextMain,
                Font = F(9.5f),
                Cursor = Cursors.Hand
            };
        }

        private Button MakeSecondaryButton(string text, int x, int y, int w, int h)
        {
            var b = new Button
            {
                Text = text,
                Location = new Point(x, y),
                Size = new Size(w, h),
                FlatStyle = FlatStyle.Flat,
                BackColor = BgInput,
                ForeColor = TextMain,
                Font = F(9.5f, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            b.FlatAppearance.BorderColor = BorderCol;
            b.FlatAppearance.BorderSize = 1;
            b.FlatAppearance.MouseOverBackColor = BgCardHover;
            return b;
        }

        private Button MakeSmallButton(string text, int x, int y, int w, int h)
        {
            var b = new Button
            {
                Text = text,
                Location = new Point(x, y),
                Size = new Size(w, h),
                FlatStyle = FlatStyle.Flat,
                BackColor = BgInput,
                ForeColor = TextSub,
                Font = F(8.5f),
                Cursor = Cursors.Hand
            };
            b.FlatAppearance.BorderColor = BorderCol;
            b.FlatAppearance.BorderSize = 1;
            b.FlatAppearance.MouseOverBackColor = BgCardHover;
            return b;
        }

        // =====================================================================
        // Hardware & System Probing
        // =====================================================================
        private void PopulateGpus()
        {
            cmbGpu.Items.Clear();
            gpuVramMb.Clear();
            cmbGpu.Items.Add("自动选择 (优先高性能独立显卡)");

            // Read accurate 64-bit VRAM sizes from display adapter registry keys
            try
            {
                using (var baseKey = Registry.LocalMachine.OpenSubKey(@"SYSTEM\ControlSet001\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}"))
                {
                    if (baseKey != null)
                    {
                        foreach (string subName in baseKey.GetSubKeyNames())
                        {
                            if (subName.Length != 4) continue;
                            try
                            {
                                using (var sub = baseKey.OpenSubKey(subName))
                                {
                                    if (sub == null) continue;
                                    string desc = (sub.GetValue("DriverDesc") ?? "").ToString().Trim();
                                    if (string.IsNullOrEmpty(desc)) continue;
                                    object qw = sub.GetValue("HardwareInformation.qwMemorySize");
                                    long bytes = 0;
                                    if (qw is long) bytes = (long)qw;
                                    else if (qw is byte[] && ((byte[])qw).Length >= 8) bytes = BitConverter.ToInt64((byte[])qw, 0);
                                    else if (qw != null) long.TryParse(qw.ToString(), out bytes);
                                    if (bytes > 0)
                                    {
                                        long mb = bytes / (1024L * 1024L);
                                        if (!gpuVramMb.ContainsKey(desc) || gpuVramMb[desc] < mb)
                                            gpuVramMb[desc] = mb;
                                    }
                                }
                            }
                            catch { }
                        }
                    }
                }
            }
            catch { }

            try
            {
                using (var searcher = new ManagementObjectSearcher("SELECT Name, AdapterRAM FROM Win32_VideoController"))
                {
                    foreach (ManagementObject obj in searcher.Get())
                    {
                        string name = (obj["Name"] ?? "").ToString().Trim();
                        if (string.IsNullOrEmpty(name)) continue;
                        if (name.IndexOf("Basic Display", StringComparison.OrdinalIgnoreCase) >= 0) continue;
                        if (!cmbGpu.Items.Contains(name))
                            cmbGpu.Items.Add(name);
                        if (!gpuVramMb.ContainsKey(name))
                        {
                            long ram = Convert.ToInt64(obj["AdapterRAM"] ?? 0);
                            if (ram > 0) gpuVramMb[name] = ram / (1024L * 1024L);
                        }
                    }
                }
            }
            catch { }

            int preferred = 0;
            for (int i = 1; i < cmbGpu.Items.Count; i++)
            {
                string n = cmbGpu.Items[i].ToString();
                if (n.IndexOf("RTX", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    n.IndexOf("GTX", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    n.IndexOf("GeForce", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    n.IndexOf("NVIDIA", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    preferred = i;
                    break;
                }
            }
            cmbGpu.SelectedIndex = preferred;
        }

        private string GetSelectedGpuName()
        {
            if (cmbGpu != null && cmbGpu.SelectedIndex > 0)
                return cmbGpu.SelectedItem.ToString();
            if (cmbGpu != null && cmbGpu.Items.Count > 1)
                return cmbGpu.Items[1].ToString();
            return "";
        }

        private long GetSelectedGpuVramMb()
        {
            string name = GetSelectedGpuName();
            long mb;
            if (!string.IsNullOrEmpty(name) && gpuVramMb.TryGetValue(name, out mb))
                return mb;
            return 0;
        }

        private static string DetectGpuArch(string name)
        {
            if (string.IsNullOrEmpty(name)) return "NVIDIA";
            if (Regex.IsMatch(name, @"RTX\s*50\d{2}", RegexOptions.IgnoreCase)) return "RTX50";
            if (Regex.IsMatch(name, @"RTX\s*40\d{2}", RegexOptions.IgnoreCase)) return "RTX40";
            if (Regex.IsMatch(name, @"RTX\s*30\d{2}", RegexOptions.IgnoreCase)) return "RTX30";
            if (Regex.IsMatch(name, @"RTX\s*20\d{2}", RegexOptions.IgnoreCase)) return "RTX20";
            if (Regex.IsMatch(name, @"GTX\s*\d{3,4}", RegexOptions.IgnoreCase)) return "GTX";
            if (name.IndexOf("NVIDIA", StringComparison.OrdinalIgnoreCase) >= 0 ||
                name.IndexOf("GeForce", StringComparison.OrdinalIgnoreCase) >= 0 ||
                name.IndexOf("RTX", StringComparison.OrdinalIgnoreCase) >= 0) return "RTX40";
            return "NVIDIA";
        }

        private void RefreshHealthInfoAsync()
        {
            if (Interlocked.CompareExchange(ref healthScanRunning, 1, 0) != 0)
                return;

            ThreadPool.QueueUserWorkItem(_ =>
            {
                int shaderFiles = 0;
                long totalBytes = 0;
                int replaceCount = 0;
                bool hasXefg = false;
                long pfTotalMb = 0;
                bool warmed = false;

                try
                {
                    if (Directory.Exists(cacheDir))
                    {
                        var di = new DirectoryInfo(cacheDir);
                        foreach (var fi in di.EnumerateFiles("*", SearchOption.AllDirectories))
                        {
                            try
                            {
                                totalBytes += fi.Length;
                                shaderFiles++;
                            }
                            catch { }
                        }
                    }
                }
                catch { }

                try
                {
                    string rdir = Path.Combine(binDir, "shader-replace");
                    if (Directory.Exists(rdir))
                        replaceCount = Directory.GetFiles(rdir, "*.dxil").Length;
                }
                catch { }

                hasXefg = File.Exists(Path.Combine(binDir, "dlss", "nvngx_dlss.dll"));

                try
                {
                    string cp = Path.Combine(cacheDir, "pipelines", "created-pipelines.bin");
                    if (File.Exists(cp) && new FileInfo(cp).Length > 100 * 1024)
                        warmed = true;
                }
                catch { }

                try
                {
                    using (var s = new ManagementObjectSearcher("SELECT AllocatedBaseSize FROM Win32_PageFileUsage"))
                    {
                        foreach (ManagementObject o in s.Get())
                        {
                            pfTotalMb += Convert.ToInt64(o["AllocatedBaseSize"] ?? 0);
                        }
                    }
                }
                catch { }

                Interlocked.Exchange(ref healthScanRunning, 0);

                if (IsDisposed || !IsHandleCreated) return;
                try
                {
                    BeginInvoke((Action)(() =>
                    {
                        if (IsDisposed) return;
                        double cacheGb = totalBytes / (1024.0 * 1024.0 * 1024.0);
                        double pfGb = pfTotalMb / 1024.0;

                        if (lblCacheStats != null)
                        {
                            lblCacheStats.Text = string.Format(
                                "缓存文件：{0} 个（约 {1:F2} GB）  |  替换光追着色器：{2} 个  |  DLSS：{3}",
                                shaderFiles, cacheGb, replaceCount, hasXefg ? "已就绪" : "未找到");
                        }

                        if (lblPagefileInfo != null)
                        {
                            if (pfTotalMb > 0)
                            {
                                bool ok = pfGb >= 30.0;
                                lblPagefileInfo.ForeColor = ok ? AccentGreen : AccentAmber;
                                lblPagefileInfo.Text = ok
                                    ? string.Format("当前系统页面文件约 {0:F1} GB（已满足 32 GB 推荐标准，流式加载稳定）。", pfGb)
                                    : string.Format("当前系统页面文件约 {0:F1} GB（低于 32 GB 推荐值，大场景长时间游玩可能卡顿或崩溃，建议调大）。", pfGb);
                            }
                            else
                            {
                                lblPagefileInfo.ForeColor = TextSub;
                                lblPagefileInfo.Text = "页面文件由 Windows 自动管理（推荐确保系统盘剩余空间 ≥ 40 GB）。";
                            }
                        }

                        if (lblCardHealthVal != null && lblCardHealthSub != null)
                        {
                            if (warmed || shaderFiles > 500)
                            {
                                lblCardHealthVal.Text = "缓存已预热 · 可秒进";
                                lblCardHealthVal.ForeColor = AccentGreen;
                            }
                            else
                            {
                                lblCardHealthVal.Text = "首次启动需预编译";
                                lblCardHealthVal.ForeColor = AccentAmber;
                            }
                            lblCardHealthSub.Text = string.Format(
                                "缓存 {0:F2} GB · 光追着色器 {1} 个\n页面文件 {2}",
                                cacheGb, replaceCount, pfTotalMb > 0 ? string.Format("{0:F1} GB", pfGb) : "系统管理");
                        }
                    }));
                }
                catch { }
            });
        }

        private string GetEffectiveArch()
        {
            if (cmbArchMode != null)
            {
                switch (cmbArchMode.SelectedIndex)
                {
                    case 1: return "RTX50";
                    case 2: return "RTX40";
                    case 3: return "RTX30";
                    case 4: return "RTX20";
                    case 5: return "GTX";
                }
            }
            return DetectGpuArch(GetSelectedGpuName());
        }

        private static string GetArchModeLabel(string arch)
        {
            switch (arch)
            {
                case "RTX50": return "RTX 50 满血 DLSS 模式";
                case "RTX40": return "RTX 40 DLSS-FG 模式";
                case "RTX30": return "RTX 30 DLSS 模式";
                case "RTX20": return "RTX 20 轻量 DLSS 模式";
                case "GTX": return "GTX 兼容模式 (FSR 3.1)";
                default: return "NVIDIA DLSS 模式";
            }
        }

        private void ApplyRecommendedPreset(string arch, long vramMb)
        {
            int defRes = 0, defConsole = 0, defUpscaler = 0, defFg = 0, defBudget = 0;
            bool defRtOff = false, defWave32 = false;

            if (arch == "RTX50" || arch == "RTX40")
            {
                defUpscaler = 0; // DLSS
                defFg = 0;       // DLSS FG 2x
                if (vramMb > 0 && vramMb <= 9000) { defRes = 2; defConsole = 1; defFg = 5; defBudget = 3; }
                else if (vramMb > 0 && vramMb <= 13000) { defRes = 1; defBudget = 2; }
            }
            else if (arch == "RTX30")
            {
                defUpscaler = 0; // DLSS
                defFg = 5;       // Off by default (user can enable XeFG 2x)
                if (vramMb > 0 && vramMb <= 9000) { defRes = 2; defConsole = 1; defBudget = 3; }
                else if (vramMb > 0 && vramMb <= 13000) { defRes = 1; defBudget = 2; }
            }
            else if (arch == "RTX20")
            {
                defUpscaler = 0; // DLSS
                defFg = 5;       // Off
                if (vramMb > 0 && vramMb <= 9000) { defRes = 2; defConsole = 1; defBudget = 3; }
                else { defRes = 1; defBudget = 2; }
            }
            else if (arch == "GTX")
            {
                defUpscaler = 1; // FSR 3.1
                defFg = 5;       // Off
                defRes = 2;
                defConsole = 1;
                defBudget = 3;
                defRtOff = true;
            }
            else
            {
                defUpscaler = 0;
                defFg = 5;
                if (vramMb > 0 && vramMb <= 9000) { defRes = 2; defConsole = 1; defBudget = 3; }
                else if (vramMb > 0 && vramMb <= 13000) { defRes = 1; defBudget = 2; }
            }

            cmbRes.SelectedIndex = defRes;
            cmbFps.SelectedIndex = 0;
            cmbConsole.SelectedIndex = defConsole;
            cmbUpscaler.SelectedIndex = defUpscaler;
            cmbScale.SelectedIndex = 0;
            cmbFg.SelectedIndex = defFg;
            cmbSharp.SelectedIndex = 0;
            cmbBudget.SelectedIndex = defBudget;
            chkRtOff.Checked = defRtOff;
            chkWave32.Checked = defWave32;
            chkDred.Checked = false;
        }

        private void UpdateHomeSummary()
        {
            if (lblHeroSub == null || cmbGpu == null || cmbConsole == null) return;
            string gpu = cmbGpu.SelectedIndex > 0 ? cmbGpu.SelectedItem.ToString() : "自动独立显卡";
            string arch = GetEffectiveArch();
            long vramMb = GetSelectedGpuVramMb();
            string vramText = vramMb >= 1024 ? string.Format(" · {0:F0}GB", vramMb / 1024.0) : "";
            string console = cmbConsole.SelectedIndex == 1 ? "Xbox Series S" : "Xbox Series X";
            lblHeroSub.Text = LauncherI18n.Tr(string.Format("显卡：{0}{1}   |   {2}   |   {3}", gpu, vramText, GetArchModeLabel(arch), console));

            string resText = LauncherI18n.Tr(GetResShort());
            string fpsText = LauncherI18n.Tr(GetFpsShort());
            lblCardDisplayVal.Text = resText + " · " + fpsText;

            string upText = cmbUpscaler.SelectedIndex == 0 ? "NVIDIA DLSS" :
                            cmbUpscaler.SelectedIndex == 1 ? "AMD FSR 3.1" : LauncherI18n.Tr("原版缩放");
            string scaleText = LauncherI18n.Tr(GetScaleShort());
            string fgText = LauncherI18n.Tr(GetFgShort());
            string rtText = LauncherI18n.Tr((chkRtOff != null && chkRtOff.Checked) || arch == "GTX" ? "光追关闭" : "硬件光追开启");
            lblCardDisplaySub.Text = LauncherI18n.Tr(string.Format("{0} ({1}) · {2}\n{3} · 锐化 {4}",
                upText, scaleText, fgText, rtText, GetSharpShort()));
        }

        // =====================================================================
        // Config Load / Save
        // =====================================================================
        private void LoadConfig()
        {
            var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            if (File.Exists(configPath))
            {
                foreach (var line in File.ReadAllLines(configPath, Encoding.UTF8))
                {
                    int eq = line.IndexOf('=');
                    if (eq <= 0) continue;
                    map[line.Substring(0, eq).Trim()] = line.Substring(eq + 1).Trim();
                }
            }

            string exe = map.ContainsKey("exe") ? map["exe"] : "";
            if (string.IsNullOrEmpty(exe) && File.Exists(gameDirPath))
            {
                string gd = File.ReadAllText(gameDirPath, Encoding.UTF8).Trim();
                if (!string.IsNullOrEmpty(gd))
                    exe = Path.Combine(gd, "game_scarlett_master.exe");
            }
            txtExe.Text = exe;

            string customCache = map.ContainsKey("cache_dir") ? map["cache_dir"] : "";
            SetCacheDir(!string.IsNullOrWhiteSpace(customCache) ? customCache : Path.Combine(baseDir, "cache"));

            if (map.ContainsKey("gpu"))
            {
                int idx = cmbGpu.Items.IndexOf(map["gpu"]);
                if (idx >= 0) cmbGpu.SelectedIndex = idx;
            }

            cmbArchMode.SelectedIndex = ParseIdx(map, "arch_mode", 0, cmbArchMode.Items.Count);

            // Smart GPU-aware defaults for first-time launch (when launcher.ini doesn't exist yet)
            string arch = GetEffectiveArch();
            long vramMb = GetSelectedGpuVramMb();
            ApplyRecommendedPreset(arch, vramMb);

            cmbRes.SelectedIndex = ParseIdx(map, "res", cmbRes.SelectedIndex, cmbRes.Items.Count);
            cmbFps.SelectedIndex = ParseIdx(map, "fps", cmbFps.SelectedIndex, cmbFps.Items.Count);
            cmbConsole.SelectedIndex = ParseIdx(map, "console", cmbConsole.SelectedIndex, cmbConsole.Items.Count);
            cmbUpscaler.SelectedIndex = ParseIdx(map, "upscaler", cmbUpscaler.SelectedIndex, cmbUpscaler.Items.Count);
            cmbScale.SelectedIndex = ParseIdx(map, "scale", cmbScale.SelectedIndex, cmbScale.Items.Count);
            cmbFg.SelectedIndex = ParseIdx(map, "fg", cmbFg.SelectedIndex, cmbFg.Items.Count);
            cmbSharp.SelectedIndex = ParseIdx(map, "sharp", cmbSharp.SelectedIndex, cmbSharp.Items.Count);
            cmbBudget.SelectedIndex = ParseIdx(map, "budget", cmbBudget.SelectedIndex, cmbBudget.Items.Count);

            chkNoMotionBlur.Checked = !map.ContainsKey("no_motion_blur") || map["no_motion_blur"] == "1";
            chkHdr.Checked = !map.ContainsKey("hdr") || map["hdr"] == "1";
            chkPrepare.Checked = !map.ContainsKey("prepare") || map["prepare"] == "1";
            chkSkipIntro.Checked = !map.ContainsKey("skip_intro") || map["skip_intro"] == "1";
            chkPerfOverlay.Checked = map.ContainsKey("perf_overlay") && map["perf_overlay"] == "1";
            chkDred.Checked = map.ContainsKey("dred") && map["dred"] == "1";
            if (map.ContainsKey("wave32")) chkWave32.Checked = map["wave32"] == "1";
            if (map.ContainsKey("rt_off")) chkRtOff.Checked = map["rt_off"] == "1";
            chkStreamline.Checked = !map.ContainsKey("streamline") || map["streamline"] == "1";
        }

        private void SetCacheDir(string dir)
        {
            string clean = string.IsNullOrWhiteSpace(dir) ? Path.Combine(baseDir, "cache") : dir.Trim().TrimEnd('\\');
            cacheDir = clean;
            prewarmStampPath = Path.Combine(cacheDir, ".prewarm-stamp");
            if (txtCacheDir != null && txtCacheDir.Text != cacheDir)
                txtCacheDir.Text = cacheDir;
        }

        private void RunNvidiaProfileScript(bool remove)
        {
            string script = Path.Combine(binDir, "nvidia-profile.ps1");
            if (!File.Exists(script))
            {
                MessageBox.Show("未找到 bin\\nvidia-profile.ps1 脚本。", "提示", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            try
            {
                string args = "-NoProfile -ExecutionPolicy Bypass -File \"" + script + "\"" + (remove ? " -Remove" : "");
                var p = Process.Start(new ProcessStartInfo
                {
                    FileName = "powershell.exe",
                    Arguments = args,
                    WorkingDirectory = baseDir,
                    UseShellExecute = true,
                    Verb = "runas"
                });
                if (p != null)
                {
                    p.WaitForExit();
                    if (p.ExitCode == 0)
                    {
                        MessageBox.Show(remove ? "已还原 NVIDIA 驱动配置。" : "已成功写入 NVIDIA 驱动着色器堆配置 (0x001ABC0F = 0x40000000)，重启游戏生效！",
                            "NVIDIA 驱动配置", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    }
                    else
                    {
                        MessageBox.Show("配置脚本返回错误码：" + p.ExitCode + "，请确认已安装 NVIDIA 显卡驱动并允许管理员权限。",
                            "配置未完成", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("未能执行驱动配置（可能取消了管理员授权）：" + ex.Message, "提示", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
        }

        private int ParseIdx(Dictionary<string, string> map, string key, int def, int count)
        {
            int v;
            if (map.ContainsKey(key) && int.TryParse(map[key], out v) && v >= 0 && v < count)
                return v;
            return def;
        }

        private void SaveConfig()
        {
            var sb = new StringBuilder();
            sb.AppendLine("exe=" + txtExe.Text.Trim());
            if (txtCacheDir != null && !string.IsNullOrWhiteSpace(txtCacheDir.Text))
                SetCacheDir(txtCacheDir.Text.Trim());
            string defCache = Path.Combine(baseDir, "cache");
            sb.AppendLine("cache_dir=" + (string.Equals(cacheDir, defCache, StringComparison.OrdinalIgnoreCase) ? "" : cacheDir));
            sb.AppendLine("gpu=" + (cmbGpu.SelectedIndex > 0 ? cmbGpu.SelectedItem.ToString() : ""));
            sb.AppendLine("arch_mode=" + cmbArchMode.SelectedIndex);
            sb.AppendLine("res=" + cmbRes.SelectedIndex);
            sb.AppendLine("fps=" + cmbFps.SelectedIndex);
            sb.AppendLine("console=" + cmbConsole.SelectedIndex);
            sb.AppendLine("upscaler=" + cmbUpscaler.SelectedIndex);
            sb.AppendLine("scale=" + cmbScale.SelectedIndex);
            sb.AppendLine("fg=" + cmbFg.SelectedIndex);
            sb.AppendLine("sharp=" + cmbSharp.SelectedIndex);
            sb.AppendLine("budget=" + cmbBudget.SelectedIndex);
            sb.AppendLine("no_motion_blur=" + (chkNoMotionBlur.Checked ? "1" : "0"));
            sb.AppendLine("hdr=" + (chkHdr.Checked ? "1" : "0"));
            sb.AppendLine("prepare=" + (chkPrepare.Checked ? "1" : "0"));
            sb.AppendLine("skip_intro=" + (chkSkipIntro.Checked ? "1" : "0"));
            sb.AppendLine("perf_overlay=" + (chkPerfOverlay.Checked ? "1" : "0"));
            sb.AppendLine("dred=" + (chkDred.Checked ? "1" : "0"));
            sb.AppendLine("wave32=" + (chkWave32.Checked ? "1" : "0"));
            sb.AppendLine("rt_off=" + (chkRtOff.Checked ? "1" : "0"));
            sb.AppendLine("streamline=" + (chkStreamline.Checked ? "1" : "0"));
            sb.AppendLine("ui_lang=" + LauncherI18n.LangPref);
            File.WriteAllText(configPath, sb.ToString(), Encoding.UTF8);

            if (!string.IsNullOrWhiteSpace(txtExe.Text) && File.Exists(txtExe.Text.Trim()))
            {
                File.WriteAllText(gameDirPath, Path.GetDirectoryName(txtExe.Text.Trim()), Encoding.UTF8);
            }

            SyncTitleSettingsIni();
            UpdateHomeSummary();
        }

        private void SyncTitleSettingsIni()
        {
            if (gfxDetail != null)
            {
                gfxDetail.SetMotionBlurFromMainTab(chkNoMotionBlur.Checked);
            }
        }

        // =====================================================================
        // Save Profile Manager
        // =====================================================================
        private string GetActiveSavesDir()
        {
            return Path.Combine(dataDir, "7952987A", "saves");
        }

        private string GetProfilesRoot()
        {
            return Path.Combine(dataDir, "7952987A", "save-profiles");
        }

        private void RefreshProfiles()
        {
            var items = new List<string> { "当前生效存档 (saves)" };
            string root = GetProfilesRoot();
            if (Directory.Exists(root))
            {
                foreach (var dir in Directory.GetDirectories(root).OrderBy(d => d))
                {
                    items.Add("备份配置: " + Path.GetFileName(dir));
                }
            }

            cmbHomeProfile.Items.Clear();
            lstProfiles.Items.Clear();
            foreach (var it in items)
            {
                cmbHomeProfile.Items.Add(it);
                lstProfiles.Items.Add(it);
            }
            cmbHomeProfile.SelectedIndex = 0;
            lstProfiles.SelectedIndex = 0;
            UpdateProfileDetail();
        }

        private void UpdateProfileDetail()
        {
            if (lstProfiles.SelectedIndex <= 0)
            {
                string active = GetActiveSavesDir();
                lblProfileDetail.Text = Directory.Exists(active)
                    ? "当前生效存档路径：" + active
                    : "尚未生成存档（首次进入游戏后自动创建）。";
            }
            else
            {
                string name = lstProfiles.SelectedItem.ToString().Replace("备份配置: ", "");
                string path = Path.Combine(GetProfilesRoot(), name);
                lblProfileDetail.Text = "备份配置路径：" + path + "（点击「切换到选中配置」可将当前存档自动备份并载入该存档）";
            }
        }

        private void BtnBackupProfile_Click(object sender, EventArgs e)
        {
            string active = GetActiveSavesDir();
            if (!Directory.Exists(active))
            {
                MessageBox.Show("当前还没有可备份的游戏存档。", "提示", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            string defName = "save-" + DateTime.Now.ToString("yyyyMMdd-HHmm");
            string name = PromptInput("备份当前存档", "请输入新存档配置名称（仅限字母、数字、下划线或短横线）：", defName);
            if (string.IsNullOrWhiteSpace(name)) return;
            foreach (char c in Path.GetInvalidFileNameChars()) name = name.Replace(c, '_');

            string dst = Path.Combine(GetProfilesRoot(), name.Trim());
            try
            {
                CopyDirectory(active, dst);
                RefreshProfiles();
                MessageBox.Show("已将当前存档备份为：" + name, "备份成功", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show("备份失败：" + ex.Message, "错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void SwitchToProfileByIndex(int idx)
        {
            if (idx <= 0) return;
            string name = lstProfiles.Items[idx].ToString().Replace("备份配置: ", "");
            string src = Path.Combine(GetProfilesRoot(), name);
            if (!Directory.Exists(src)) return;

            var res = MessageBox.Show(
                "确认切换到存档配置「" + name + "」？\n\n切换前会自动将当前存档备份为 auto-before-switch。",
                "切换存档配置", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
            if (res != DialogResult.Yes)
            {
                cmbHomeProfile.SelectedIndex = 0;
                return;
            }

            string active = GetActiveSavesDir();
            try
            {
                if (Directory.Exists(active))
                {
                    string autoBak = Path.Combine(GetProfilesRoot(), "auto-before-switch");
                    if (Directory.Exists(autoBak)) Directory.Delete(autoBak, true);
                    CopyDirectory(active, autoBak);
                    Directory.Delete(active, true);
                }
                CopyDirectory(src, active);
                RefreshProfiles();
                AppendLog("已切换到存档配置：" + name);
                MessageBox.Show("已切换到存档配置：" + name, "切换成功", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show("切换失败：" + ex.Message, "错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void BtnDeleteProfile_Click(object sender, EventArgs e)
        {
            if (lstProfiles.SelectedIndex <= 0)
            {
                MessageBox.Show("「当前生效存档」受保护，不可直接删除。", "提示", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            string name = lstProfiles.SelectedItem.ToString().Replace("备份配置: ", "");
            if (MessageBox.Show("确定永久删除备份配置「" + name + "」吗？", "确认删除",
                MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
            try
            {
                Directory.Delete(Path.Combine(GetProfilesRoot(), name), true);
                RefreshProfiles();
            }
            catch (Exception ex)
            {
                MessageBox.Show("删除失败：" + ex.Message, "错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        // =====================================================================
        // Process & Precompile Orchestration
        // =====================================================================
        private string GetExpectedPrewarmStamp()
        {
            string larpExe = Path.Combine(binDir, "larp.exe");
            long len = 0;
            long ticks = 0;
            try
            {
                var fi = new FileInfo(larpExe);
                if (fi.Exists) { len = fi.Length; ticks = fi.LastWriteTimeUtc.Ticks; }
            }
            catch { }
            return string.Format("{0}|{1}|{2}|{3}|w{4}|rt{5}",
                len, ticks, GetSelectedGpuName(), GetEffectiveArch(),
                chkWave32.Checked ? "1" : "0",
                chkRtOff.Checked ? "1" : "0");
        }

        private bool IsCacheAlreadyWarmed()
        {
            try
            {
                if (!File.Exists(prewarmStampPath)) return false;
                string cp = Path.Combine(cacheDir, "pipelines", "created-pipelines.bin");
                if (!File.Exists(cp) || new FileInfo(cp).Length < 100 * 1024) return false;
                return File.ReadAllText(prewarmStampPath, Encoding.UTF8).Trim() == GetExpectedPrewarmStamp();
            }
            catch { return false; }
        }

        private void WritePrewarmStamp()
        {
            try
            {
                Directory.CreateDirectory(cacheDir);
                File.WriteAllText(prewarmStampPath, GetExpectedPrewarmStamp(), Encoding.UTF8);
            }
            catch { }
        }

        private void StartWorkflow(bool doPrepare, bool doLaunch, bool skippedPrewarm = false)
        {
            string exe = txtExe.Text.Trim();
            if (string.IsNullOrEmpty(exe) || !File.Exists(exe))
            {
                MessageBox.Show("请先在「设置 → 游戏与缓存」中选择 game_scarlett_master.exe！",
                    "未配置游戏路径", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                SwitchTab(1);
                SwitchSubTab(3);
                return;
            }
            string larpExe = Path.Combine(binDir, "larp.exe");
            if (!File.Exists(larpExe))
            {
                MessageBox.Show("未找到 bin\\larp.exe！", "错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            SaveConfig();
            Directory.CreateDirectory(cacheDir);
            Directory.CreateDirectory(dataDir);
            Directory.CreateDirectory(logsDir);

            txtLog.Clear();
            if (skippedPrewarm)
            {
                AppendLog("=== 检测到当前版本着色器与管线缓存已预热，自动复用缓存并直接启动游戏 ===");
            }
            launchAfterPrepare = doPrepare && doLaunch;
            if (doPrepare)
            {
                LaunchLarp(true);
            }
            else if (doLaunch)
            {
                LaunchLarp(false);
            }
        }

        private void LaunchLarp(bool prepareOnly)
        {
            isPreparingOnly = prepareOnly;
            string larpExe = Path.Combine(binDir, "larp.exe");
            string gameExe = txtExe.Text.Trim();
            activeLogFile = Path.Combine(logsDir, prepareOnly ? "prepare.log" : "play.log");
            lastLogLen = 0;

            try { if (File.Exists(progressPath)) File.Delete(progressPath); } catch { }
            try { File.WriteAllText(activeLogFile, "", Encoding.UTF8); } catch { }

            var args = new StringBuilder();
            args.Append("run \"").Append(gameExe).Append("\" --execute");
            if (cmbConsole.SelectedIndex == 1) args.Append(" --console series-s");
            string budget = GetBudgetArg();
            if (!string.IsNullOrEmpty(budget)) args.Append(" --stream-budget ").Append(budget);
            string cardBudget = GetCardBudgetArg();
            if (!string.IsNullOrEmpty(cardBudget)) args.Append(" --card-budget ").Append(cardBudget);
            args.Append(" --");
            if (chkSkipIntro.Checked || prepareOnly) args.Append(" -skipToIIS");

            var psi = new ProcessStartInfo
            {
                FileName = larpExe,
                Arguments = args.ToString(),
                WorkingDirectory = baseDir,
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            };

            psi.EnvironmentVariables["LARP_CACHE_DIR"] = cacheDir;
            psi.EnvironmentVariables["LARP_DATA_DIR"] = dataDir;
            psi.EnvironmentVariables["LARP_DLSS_PATH"] = Path.Combine(binDir, "dlss");
            psi.EnvironmentVariables["LARP_FSR_PATH"] = Path.Combine(binDir, "fsr");
            psi.EnvironmentVariables["LARP_XEFG_PATH"] = Path.Combine(binDir, "xefg");

            if (cmbGpu.SelectedIndex > 0)
                psi.EnvironmentVariables["LARP_ADAPTER"] = cmbGpu.SelectedItem.ToString();

            string resArg = GetResArg();
            if (!string.IsNullOrEmpty(resArg))
                psi.EnvironmentVariables["LARP_RESOLUTION"] = resArg;

            psi.EnvironmentVariables["LARP_FRAME_RATE"] = GetFpsArg();
            string upscalerArg = GetUpscalerArg();
            psi.EnvironmentVariables["LARP_UPSCALER"] = upscalerArg;
            psi.EnvironmentVariables["LARP_UPSCALER_SCALE"] = GetScaleArg();
            psi.EnvironmentVariables["LARP_SHARPENING"] = GetSharpArg();
            psi.EnvironmentVariables["LARP_LANGUAGE"] = LauncherI18n.LarpLanguageCode();
            psi.EnvironmentVariables["LARP_ALIAS_SHARE"] = "1";
            psi.EnvironmentVariables["LARP_HDR"] = chkHdr.Checked ? "1" : "0";

            // Auto-match NVIDIA generation parameters
            string gpuArch = GetEffectiveArch();
            bool useWave32 = chkWave32.Checked;
            bool useRtOff = chkRtOff.Checked || gpuArch == "GTX";

            if (upscalerArg == "fsr")
            {
                psi.EnvironmentVariables["LARP_FSR_VERSION"] = "3";
            }

            if (useWave32)
                psi.EnvironmentVariables["LARP_HOST_MAX_WAVE"] = "32";

            if (useRtOff)
                psi.EnvironmentVariables["LARP_RT_OFF"] = "1";

            switch (cmbFg.SelectedIndex)
            {
                case 0:
                    psi.EnvironmentVariables["LARP_FRAME_GENERATOR"] = "dlss";
                    psi.EnvironmentVariables["LARP_FRAME_GENERATION"] = "2";
                    if (chkStreamline != null && chkStreamline.Checked && File.Exists(Path.Combine(binDir, "streamline", "sl.interposer.dll")))
                        psi.EnvironmentVariables["LARP_FG_BACKEND"] = "streamline";
                    break;
                case 1:
                    psi.EnvironmentVariables["LARP_FRAME_GENERATOR"] = "dlss";
                    psi.EnvironmentVariables["LARP_FRAME_GENERATION"] = "3";
                    if (chkStreamline != null && chkStreamline.Checked && File.Exists(Path.Combine(binDir, "streamline", "sl.interposer.dll")))
                        psi.EnvironmentVariables["LARP_FG_BACKEND"] = "streamline";
                    break;
                case 2:
                    psi.EnvironmentVariables["LARP_FRAME_GENERATOR"] = "dlss";
                    psi.EnvironmentVariables["LARP_FRAME_GENERATION"] = "4";
                    if (chkStreamline != null && chkStreamline.Checked && File.Exists(Path.Combine(binDir, "streamline", "sl.interposer.dll")))
                        psi.EnvironmentVariables["LARP_FG_BACKEND"] = "streamline";
                    break;
                case 3:
                    psi.EnvironmentVariables["LARP_FRAME_GENERATOR"] = "xefg";
                    psi.EnvironmentVariables["LARP_FRAME_GENERATION"] = "2";
                    break;
                case 4:
                    psi.EnvironmentVariables["LARP_FRAME_GENERATOR"] = "xefg";
                    psi.EnvironmentVariables["LARP_FRAME_GENERATION"] = "3";
                    break;
                default:
                    psi.EnvironmentVariables["LARP_FRAME_GENERATION"] = "off";
                    psi.EnvironmentVariables["LARP_FRAME_GENERATOR"] = cmbUpscaler.SelectedIndex == 0 ? "dlss" : "fsr";
                    break;
            }

            if (chkDred.Checked)
                psi.EnvironmentVariables["LARP_D3D12_DRED"] = "1";

            if (chkPerfOverlay.Checked && !prepareOnly)
                psi.EnvironmentVariables["LARP_PERF_OVERLAY"] = "1";

            if (prepareOnly)
            {
                psi.EnvironmentVariables["LARP_PREPARE_ONLY"] = "1";
                psi.EnvironmentVariables["LARP_PROGRESS_FILE"] = progressPath;
            }

            try
            {
                activeProcess = new Process { StartInfo = psi, EnableRaisingEvents = true };
                var logLock = new object();
                var logStream = new StreamWriter(activeLogFile, false, Encoding.UTF8) { AutoFlush = true };

                activeProcess.OutputDataReceived += (s, ev) =>
                {
                    if (ev.Data != null) lock (logLock) { try { logStream.WriteLine(ev.Data); } catch { } }
                };
                activeProcess.ErrorDataReceived += (s, ev) =>
                {
                    if (ev.Data != null) lock (logLock) { try { logStream.WriteLine(ev.Data); } catch { } }
                };
                activeProcess.Exited += (s, ev) =>
                {
                    lock (logLock) { try { logStream.Dispose(); } catch { } }
                };

                activeProcess.Start();
                activeProcess.BeginOutputReadLine();
                activeProcess.BeginErrorReadLine();

                SetBusy(true, prepareOnly);
                lblStatusTitle.Text = prepareOnly ? "正在后台预编译着色器与管线..." : "游戏正在运行中";
                lblStatusDetail.Text = prepareOnly
                    ? "请稍候，编译完成后将自动启动全屏游戏"
                    : "F10 中文菜单 · F9 性能监控 · Alt+Enter 全屏切换";
                progressBar.Style = prepareOnly ? ProgressBarStyle.Continuous : ProgressBarStyle.Marquee;
                progressBar.Value = 0;

                AppendLog(string.Format("[架构匹配] {0} | Wave={1} | 光追={2} | 并发编译={3}",
                    GetArchModeLabel(gpuArch),
                    useWave32 ? "Wave32" : "原生Wave64",
                    useRtOff ? "关" : "开",
                    psi.EnvironmentVariables.ContainsKey("LARP_PRELOAD_THREADS") ? psi.EnvironmentVariables["LARP_PRELOAD_THREADS"] : "默认"));
                AppendLog(prepareOnly
                    ? "=== 开始后台静默预编译着色器与管线 ==="
                    : "=== 启动 GTA VI (" + GetResShort() + " · " + GetFpsShort() + " · " + GetFgShort() + ") ===");

                pollTimer.Start();
            }
            catch (Exception ex)
            {
                MessageBox.Show("启动失败：" + ex.Message, "错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
                SetBusy(false, false);
            }
        }

        private void PollTimer_Tick(object sender, EventArgs e)
        {
            // Tail log file
            try
            {
                if (!string.IsNullOrEmpty(activeLogFile) && File.Exists(activeLogFile))
                {
                    using (var fs = new FileStream(activeLogFile, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                    {
                        if (fs.Length > lastLogLen)
                        {
                            fs.Seek(lastLogLen, SeekOrigin.Begin);
                            using (var sr = new StreamReader(fs, Encoding.UTF8))
                            {
                                string chunk = sr.ReadToEnd();
                                lastLogLen = fs.Position;
                                foreach (var raw in chunk.Split(new[] { "\r\n", "\n" }, StringSplitOptions.RemoveEmptyEntries))
                                {
                                    if (raw.Contains("WARN") || raw.Contains("ERROR") || raw.Contains("XeFG") ||
                                        raw.Contains("pipelines:") || raw.Contains("fps,") || raw.Contains("swap chain:") ||
                                        raw.Contains("host device:"))
                                    {
                                        AppendLog(StripAnsi(raw));
                                    }
                                }
                            }
                        }
                    }
                }
            }
            catch { }

            // Update precompile progress
            if (isPreparingOnly && File.Exists(progressPath))
            {
                try
                {
                    string[] parts = File.ReadAllText(progressPath).Trim().Split('/');
                    long made, total;
                    if (parts.Length >= 2 && long.TryParse(parts[0], out made) && long.TryParse(parts[1], out total) && total > 0)
                    {
                        int pct = (int)Math.Min(1000, made * 1000 / total);
                        progressBar.Value = pct;
                        lblStatusDetail.Text = string.Format("正在编译管线：{0} / {1} ({2:F1}%)", made, total, pct / 10.0);
                    }
                }
                catch { }
            }

            // Check exit
            if (activeProcess != null && activeProcess.HasExited)
            {
                int code = activeProcess.ExitCode;
                pollTimer.Stop();
                activeProcess = null;

                if (isPreparingOnly)
                {
                    progressBar.Value = 1000;
                    if (code == 0) WritePrewarmStamp();
                    RefreshHealthInfoAsync();
                    if (code == 0 && launchAfterPrepare)
                    {
                        launchAfterPrepare = false;
                        AppendLog("=== 预编译完成，正在启动全屏游戏 ===");
                        LaunchLarp(false);
                        return;
                    }
                    SetBusy(false, false);
                    lblStatusTitle.Text = code == 0 ? "预编译完成" : "预编译异常退出 (代码 " + code + ")";
                    lblStatusDetail.Text = code == 0 ? "所有管线已缓存，后续启动将自动跳过预编译" : "请查看 logs\\prepare.log";
                }
                else
                {
                    if (code == 0)
                    {
                        try
                        {
                            string cp = Path.Combine(cacheDir, "pipelines", "created-pipelines.bin");
                            if (File.Exists(cp) && new FileInfo(cp).Length > 100 * 1024)
                                WritePrewarmStamp();
                        }
                        catch { }
                    }
                    SetBusy(false, false);
                    progressBar.Style = ProgressBarStyle.Continuous;
                    progressBar.Value = 0;
                    lblStatusTitle.Text = "游戏已退出 (退出码 " + code + ")";
                    lblStatusDetail.Text = "准备就绪，随时可再次启动";
                    RefreshHealthInfoAsync();
                }
            }
        }

        private void StopActiveProcess(string msg)
        {
            launchAfterPrepare = false;
            pollTimer.Stop();
            if (activeProcess != null && !activeProcess.HasExited)
            {
                try { activeProcess.Kill(); } catch { }
            }
            activeProcess = null;
            SetBusy(false, false);
            progressBar.Style = ProgressBarStyle.Continuous;
            progressBar.Value = 0;
            lblStatusTitle.Text = msg;
            AppendLog("=== " + msg + " ===");
        }

        private void SetBusy(bool busy, bool prepareOnly)
        {
            btnStart.Enabled = !busy;
            btnPrepareQuick.Enabled = !busy;
            btnStop.Enabled = busy;
            cmbHomeProfile.Enabled = !busy;
            btnStop.Text = prepareOnly ? "■ 停止" : "■ 结束";
        }

        private void BtnBrowse_Click(object sender, EventArgs e)
        {
            using (var dlg = new OpenFileDialog())
            {
                dlg.Title = "选择 GTA VI 主程序 (game_scarlett_master.exe)";
                dlg.Filter = "GTA VI 主程序|game_scarlett_master.exe|所有可执行文件|*.exe";
                if (dlg.ShowDialog() == DialogResult.OK)
                {
                    txtExe.Text = dlg.FileName;
                    SaveConfig();
                }
            }
        }

        private void BtnClearCache_Click(object sender, EventArgs e)
        {
            if (MessageBox.Show("确定清理着色器与管线缓存吗？\n下次启动将重新预编译（约需 1~3 分钟）。",
                "确认清理", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
            try
            {
                foreach (var sub in new[] { "shaders", "pipelines" })
                {
                    string p = Path.Combine(cacheDir, sub);
                    if (Directory.Exists(p)) Directory.Delete(p, true);
                }
                try { if (File.Exists(prewarmStampPath)) File.Delete(prewarmStampPath); } catch { }
                RefreshHealthInfoAsync();
                AppendLog("已清理着色器与管线缓存。");
                MessageBox.Show("缓存已清理完成。", "完成", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show("清理失败：" + ex.Message, "错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void MainForm_FormClosing(object sender, FormClosingEventArgs e)
        {
            SaveConfig();
            if (activeProcess != null && !activeProcess.HasExited && isPreparingOnly)
            {
                StopActiveProcess("启动器关闭，已停止预编译。");
            }
        }

        // =====================================================================
        // Argument Mappers & Utilities
        // =====================================================================
        private string GetResArg()
        {
            switch (cmbRes.SelectedIndex)
            {
                case 0: return "3840x2160";
                case 1: return "2560x1440";
                case 2: return "1920x1080";
                case 3: return "1664x936";
                case 4: return "1280x720";
                default: return "";
            }
        }
        private string GetResShort()
        {
            string r = GetResArg();
            return string.IsNullOrEmpty(r) ? "默认分辨率" : r;
        }

        private string GetFpsArg()
        {
            switch (cmbFps.SelectedIndex)
            {
                case 0: return "240";
                case 1: return "120";
                case 2: return "60";
                case 3: return "40";
                case 4: return "30";
                default: return "240";
            }
        }
        private string GetFpsShort()
        {
            return cmbFps.SelectedIndex == 0 ? "不限帧率" : GetFpsArg() + " FPS";
        }

        private string GetUpscalerArg()
        {
            switch (cmbUpscaler.SelectedIndex)
            {
                case 1: return "fsr";
                case 2: return "off";
                default: return "dlss";
            }
        }

        private string GetScaleArg()
        {
            switch (cmbScale.SelectedIndex)
            {
                case 0: return "0.6667";
                case 1: return "0.77";
                case 2: return "1.0";
                case 3: return "0.58";
                case 4: return "0.5";
                case 5: return "0.3333";
                default: return "0.6667";
            }
        }
        private string GetScaleShort()
        {
            switch (cmbScale.SelectedIndex)
            {
                case 0: return "质量 67%";
                case 1: return "超高质量 77%";
                case 2: return "原生 100%";
                case 3: return "平衡 58%";
                case 4: return "性能 50%";
                case 5: return "超高性能 33%";
                default: return "质量";
            }
        }

        private string GetFgShort()
        {
            switch (cmbFg.SelectedIndex)
            {
                case 0: return "DLSS-FG 2x";
                case 1: return "DLSS-FG 3x";
                case 2: return "DLSS-FG 4x";
                case 3: return "XeFG 2x";
                case 4: return "XeFG 3x";
                default: return "帧生成关";
            }
        }

        private string GetSharpArg()
        {
            switch (cmbSharp.SelectedIndex)
            {
                case 0: return "0.6";
                case 1: return "0.3";
                case 2: return "0.5";
                case 3: return "0.8";
                case 4: return "1.0";
                default: return "off";
            }
        }
        private string GetSharpShort()
        {
            string s = GetSharpArg();
            return s == "off" ? "关" : s;
        }

        private string GetBudgetArg()
        {
            switch (cmbBudget.SelectedIndex)
            {
                case 1: return "4000";
                case 2: return "3000";
                case 3: return "2000";
                default: return "";
            }
        }

        private string GetCardBudgetArg()
        {
            long vramMb = GetSelectedGpuVramMb();
            if (vramMb <= 0) return "";
            if (vramMb >= 22000) return (vramMb - 2560).ToString();
            if (vramMb >= 14000) return "13500";
            if (vramMb >= 10000) return "10200";
            if (vramMb >= 7000) return "6800";
            return "";
        }

        private void AppendLog(string line)
        {
            if (InvokeRequired) { BeginInvoke(new Action<string>(AppendLog), line); return; }
            if (txtLog.TextLength > 24000) txtLog.Clear();
            txtLog.AppendText(LauncherI18n.Tr(line) + "\r\n");
        }

        private static string StripAnsi(string s)
        {
            return System.Text.RegularExpressions.Regex.Replace(s, @"\x1B\[[0-9;]*[A-Za-z]", "");
        }

        private static void OpenFolder(string path)
        {
            try
            {
                Directory.CreateDirectory(path);
                Process.Start("explorer.exe", path);
            }
            catch { }
        }

        private static void CopyDirectory(string src, string dst)
        {
            Directory.CreateDirectory(dst);
            foreach (var f in Directory.GetFiles(src))
                File.Copy(f, Path.Combine(dst, Path.GetFileName(f)), true);
            foreach (var d in Directory.GetDirectories(src))
                CopyDirectory(d, Path.Combine(dst, Path.GetFileName(d)));
        }

        private string PromptInput(string title, string prompt, string defaultVal)
        {
            using (var f = new Form())
            {
                f.Text = title;
                f.ClientSize = new Size(S(420), S(156));
                f.FormBorderStyle = FormBorderStyle.FixedDialog;
                f.StartPosition = FormStartPosition.CenterParent;
                f.MaximizeBox = false;
                f.MinimizeBox = false;
                f.BackColor = BgCard;
                f.ForeColor = TextMain;

                var lbl = new Label { Text = prompt, Location = new Point(S(18), S(16)), Size = new Size(S(384), S(40)), Font = F(9f), ForeColor = TextSub };
                var tb = new TextBox { Text = defaultVal, Location = new Point(S(18), S(60)), Size = new Size(S(384), S(28)), BackColor = BgInput, ForeColor = TextMain, Font = F(9.5f) };
                var ok = new Button { Text = "确定", DialogResult = DialogResult.OK, Location = new Point(S(220), S(104)), Size = new Size(S(86), S(34)), FlatStyle = FlatStyle.Flat, BackColor = Accent, ForeColor = Color.White, Font = F(9.5f, FontStyle.Bold) };
                ok.FlatAppearance.BorderSize = 0;
                var cancel = MakeSecondaryButton("取消", S(316), S(104), S(86), S(34));
                cancel.DialogResult = DialogResult.Cancel;

                f.Controls.AddRange(new Control[] { lbl, tb, ok, cancel });
                f.AcceptButton = ok;
                f.CancelButton = cancel;
                return f.ShowDialog(this) == DialogResult.OK ? tb.Text : null;
            }
        }
    }
}
