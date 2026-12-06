using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;

namespace LarpLauncher
{
    internal sealed class GfxOptionDef
    {
        public string Key;
        public string Section; // "picture" or "untested"
        public string Category;
        public string Label;
        public string Desc;
        public string[] Values;

        public GfxOptionDef(string key, string section, string category, string label, string desc, string[] values)
        {
            Key = key;
            Section = section;
            Category = category;
            Label = label;
            Desc = desc;
            Values = values;
        }
    }

    internal sealed class GraphicsDetailController
    {
        private readonly string settingsPath;
        private readonly Func<int, int> S;
        private readonly Func<float, FontStyle, Font> F;
        private readonly Color bgRoot;
        private readonly Color bgCard;
        private readonly Color bgInput;
        private readonly Color borderCol;
        private readonly Color textMain;
        private readonly Color textSub;
        private readonly Color textMuted;
        private readonly Color accent;
        private readonly Action<bool> onMotionBlurChanged;

        private readonly List<GfxOptionDef> defs;
        private readonly Dictionary<string, string> values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, ComboBox> combos = new Dictionary<string, ComboBox>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, Label> titleLabels = new Dictionary<string, Label>(StringComparer.OrdinalIgnoreCase);

        private ComboBox cmbCategory;
        private TextBox txtSearch;
        private Label lblStatus;
        private Panel listHost;
        private bool suppressEvents;

        private static readonly string[] V_LMHU = { "default", "low", "medium", "high", "ultra" };
        private static readonly string[] V_OFF_ON = { "default", "off", "on" };
        private static readonly string[] V_0_3 = { "default", "0", "1", "2", "3" };
        private static readonly string[] V_0_4 = { "default", "0", "1", "2", "3", "4" };
        private static readonly string[] V_SCALE_4 = { "default", "0.25", "0.5", "0.75", "1", "1.5", "2", "4" };

        private static readonly string[] CATEGORIES_ZH = {
            "全部分类",
            "抗锯齿与后处理",
            "纹理与流式加载",
            "光照、光追与阴影",
            "反射与水面",
            "体积、天气与粒子",
            "植被、毛发与载具",
            "视距与纹理 LOD",
            "渲染管线与底层"
        };

        private static readonly string[] CATEGORIES_EN = {
            "All Categories",
            "Anti-Aliasing & Post",
            "Textures & Streaming",
            "Lighting, RT & Shadows",
            "Reflections & Water",
            "Volumetrics, Weather & FX",
            "Foliage, Hair & Vehicles",
            "Draw Distance & Tex LOD",
            "Pipeline & Low-Level"
        };

        private static string FormatCategoryEn(string zhCat)
        {
            int idx = Array.IndexOf(CATEGORIES_ZH, zhCat);
            return (idx >= 0 && idx < CATEGORIES_EN.Length) ? CATEGORIES_EN[idx] : zhCat;
        }

        private static string HumanizeKey(string key)
        {
            var parts = key.Split('_');
            for (int i = 0; i < parts.Length; i++)
            {
                string w = parts[i];
                if (w.Length == 0) continue;
                string upper = w.ToUpperInvariant();
                if (upper == "RT" || upper == "GI" || upper == "SSR" || upper == "AO" ||
                    upper == "MSAA" || upper == "TAA" || upper == "LOD" || upper == "GPU" ||
                    upper == "VRS" || upper == "HD" || upper == "UI" || upper == "FPS" ||
                    upper == "SLOD1" || upper == "SLOD2" || upper == "SLOD3" || upper == "SLOD4")
                {
                    parts[i] = upper;
                }
                else
                {
                    parts[i] = char.ToUpperInvariant(w[0]) + w.Substring(1);
                }
            }
            return string.Join(" ", parts);
        }

        public GraphicsDetailController(
            string settingsPath,
            Func<int, int> scale,
            Func<float, FontStyle, Font> font,
            Color bgRoot,
            Color bgCard,
            Color bgInput,
            Color borderCol,
            Color textMain,
            Color textSub,
            Color textMuted,
            Color accent,
            Action<bool> onMotionBlurChanged)
        {
            this.settingsPath = settingsPath;
            this.S = scale;
            this.F = font;
            this.bgRoot = bgRoot;
            this.bgCard = bgCard;
            this.bgInput = bgInput;
            this.borderCol = borderCol;
            this.textMain = textMain;
            this.textSub = textSub;
            this.textMuted = textMuted;
            this.accent = accent;
            this.onMotionBlurChanged = onMotionBlurChanged;
            this.defs = BuildDefs();
            foreach (var d in defs) values[d.Key] = "default";
        }

        private static string[] MakeRange(int min, int max)
        {
            var list = new List<string>();
            list.Add("default");
            for (int i = min; i <= max; i++) list.Add(i.ToString());
            return list.ToArray();
        }

        private static List<GfxOptionDef> BuildDefs()
        {
            var c1 = "抗锯齿与后处理";
            var c2 = "纹理与流式加载";
            var c3 = "光照、光追与阴影";
            var c4 = "反射与水面";
            var c5 = "体积、天气与粒子";
            var c6 = "植被、毛发与载具";
            var c7 = "视距与纹理 LOD";
            var c8 = "渲染管线与底层";

            return new List<GfxOptionDef>
            {
                // 1. 抗锯齿与后处理
                new GfxOptionDef("taa", "picture", c1, "时间抗锯齿 (TAA)", "0 为关闭，1 为默认，2 为增强抗锯齿", new[] { "default", "0", "1", "2" }),
                new GfxOptionDef("motion_blur", "picture", c1, "动态模糊", "开关游戏自带动态模糊（与显示页联动）", V_OFF_ON),
                new GfxOptionDef("motion_blur_limit", "picture", c1, "动态模糊上限", "动态模糊最大拖影长度（默认 16）", new[] { "default", "4", "8", "12", "16", "24", "32" }),
                new GfxOptionDef("motion_blur_scale", "picture", c1, "动态模糊强度", "动态模糊强度倍率（默认 1）", new[] { "default", "0.25", "0.5", "0.75", "1", "1.5", "2" }),
                new GfxOptionDef("gamma", "picture", c1, "伽马值 (Gamma)", "画面亮度伽马，默认 15 对应 2.4", MakeRange(0, 30)),
                new GfxOptionDef("scaling_mode", "picture", c1, "游戏内部渲染比例", "关闭超分时生效；开启 DLSS/FSR 时由超分档位接管", new[] { "default", "1/1", "1/2", "2/3", "3/4", "4/5", "5/6", "7/8", "9/10", "11/12", "14/15", "29/30" }),
                new GfxOptionDef("sharpen_intensity", "untested", c1, "锐化强度 (高级)", "游戏高级设置中的第二组锐化强度", new[] { "default", "0", "0.25", "0.5", "0.75", "1", "1.25", "1.5", "2" }),
                new GfxOptionDef("lens_flares_screen_res_div_exponent", "untested", c1, "镜头光晕降采样", "镜头光晕分辨率相对屏幕的 2 次幂缩小指数", V_0_4),
                new GfxOptionDef("map_msaa", "untested", c1, "地图多重采样 (MSAA)", "小地图与大地图的抗锯齿开关", V_OFF_ON),

                // 2. 纹理与流式加载
                new GfxOptionDef("texture_detail", "picture", c2, "流式纹理细节 (显存调节)", "每降 1 级可大幅减少近景纹理显存占用，适合 8-12GB 显卡", new[] { "default", "full", "1 level down", "2 levels down" }),
                new GfxOptionDef("texture_streaming_quality", "untested", c2, "纹理流式加载质量", "开放世界贴图流式传输与加载质量", V_LMHU),
                new GfxOptionDef("texture_quality", "untested", c2, "纹理质量", "全局基础纹理质量设置", V_LMHU),
                new GfxOptionDef("manual_mip_bias", "untested", c2, "手动纹理层级偏移 (Mip Bias)", "负值更锐利，正值更模糊", new[] { "default", "-2", "-1", "-0.5", "0", "0.5", "1" }),
                new GfxOptionDef("max_tex_upgrades_per_frame", "untested", c2, "每帧纹理升级上限", "流式加载器每帧最多执行的贴图精度升级次数", new[] { "default", "1", "2", "5", "10", "20", "40" }),
                new GfxOptionDef("ped_max_texture_quality", "untested", c2, "人物纹理上限", "NPC 与角色模型的最高纹理质量", V_LMHU),
                new GfxOptionDef("ped_prop_max_texture_quality", "untested", c2, "人物配饰纹理上限", "角色配饰道具的最高纹理质量", V_LMHU),
                new GfxOptionDef("vehicle_max_texture_quality", "untested", c2, "载具纹理上限", "载具模型的最高纹理质量", V_LMHU),
                new GfxOptionDef("weapon_max_texture_quality", "untested", c2, "武器纹理上限", "武器模型的最高纹理质量", V_LMHU),
                new GfxOptionDef("decoration_resolution_shift", "untested", c2, "装饰纹理降采样", "装饰物纹理分辨率的 2 次幂降级偏移量（0 最高）", V_0_3),
                new GfxOptionDef("pom_quality", "untested", c2, "视差遮挡贴图 (POM)", "地面砖石等立体凹凸材质的视差遮挡质量", V_LMHU),
                new GfxOptionDef("decal_quality", "untested", c2, "贴花质量", "地面弹孔、轮胎印、血迹等贴花效果质量", V_LMHU),
                new GfxOptionDef("deepsurface_quality", "untested", c2, "深层地表形变", "沙地、泥地、雪地等可形变地表的质量", V_LMHU),
                new GfxOptionDef("subsurface_scatter_quality", "untested", c2, "次表面散射", "人物皮肤、树叶等透光材质的次表面散射质量", V_LMHU),

                // 3. 光照、光追与阴影
                new GfxOptionDef("global_illumination_quality", "untested", c3, "全局光照质量 (RTGI)", "全局间接光照质量，对画面真实感影响极大", V_LMHU),
                new GfxOptionDef("lighting_quality", "untested", c3, "整体光照质量", "场景直接与间接整体光照质量", V_LMHU),
                new GfxOptionDef("bvh_quality", "untested", c3, "光追加速结构质量 (BVH)", "光线追踪 BVH 几何精度，影响光追开销与精细度", V_LMHU),
                new GfxOptionDef("rt_directional_shadows", "untested", c3, "光追太阳阴影", "太阳方向光的光线追踪阴影质量", V_LMHU),
                new GfxOptionDef("rt_local_shadows", "untested", c3, "光追局部阴影", "路灯、室内灯等局部光源的光追阴影质量", V_LMHU),
                new GfxOptionDef("rt_lod_light_shadows", "untested", c3, "光追远景光源阴影", "远处光源的光线追踪阴影开关", V_OFF_ON),
                new GfxOptionDef("rt_dynamic_shadows", "untested", c3, "光追动态物体阴影", "移动物体与角色的光线追踪阴影开关", V_OFF_ON),
                new GfxOptionDef("directional_shadow_quality", "untested", c3, "太阳阴影质量", "太阳方向光阴影贴图质量", V_LMHU),
                new GfxOptionDef("directional_screen_space_shadow_quality", "untested", c3, "太阳屏幕空间阴影", "太阳光的屏幕空间接触阴影质量", V_0_3),
                new GfxOptionDef("local_shadow_quality", "untested", c3, "局部光源阴影", "局部光源阴影贴图质量", V_LMHU),
                new GfxOptionDef("shadow_soft_shadows", "untested", c3, "柔和阴影", "阴影边缘柔和化滤波质量", V_LMHU),
                new GfxOptionDef("shadow_long_shadows", "untested", c3, "远距离长阴影", "日出/日落时的远距离长阴影效果", V_OFF_ON),
                new GfxOptionDef("shadow_alpha_shadow_quality", "untested", c3, "半透明阴影质量", "半透明物体（栅栏、树叶等）的投射阴影质量", V_LMHU),
                new GfxOptionDef("shadow_alpha_tinted_shadows", "untested", c3, "半透明染色阴影", "彩色玻璃等半透明表面的透射染色阴影", V_OFF_ON),
                new GfxOptionDef("shadow_grass_shadows", "untested", c3, "草地阴影", "草地植被投射阴影的渲染质量", V_LMHU),
                new GfxOptionDef("shadow_particle_shadows", "untested", c3, "粒子阴影", "烟雾、粒子特效的投射阴影开关", V_OFF_ON),
                new GfxOptionDef("world_height_shadow_quality", "untested", c3, "高度图阴影质量", "大世界远景地形高度图的阴影质量", V_0_3),

                // 4. 反射与水面
                new GfxOptionDef("reflection_quality", "untested", c4, "环境反射质量", "建筑玻璃、车身、路面等环境反射效果质量", V_LMHU),
                new GfxOptionDef("mirror_quality", "untested", c4, "镜面反射质量", "室内镜子与高光镜面反射效果质量", V_LMHU),
                new GfxOptionDef("ssro_sample_count", "untested", c4, "屏幕空间反射/遮挡采样数", "SSRO 采样次数（越高噪点越少，开销略增）", new[] { "default", "1", "2", "4", "8" }),
                new GfxOptionDef("water_quality", "untested", c4, "水面整体质量", "水体整体渲染质量", V_LMHU),
                new GfxOptionDef("water_lighting_quality", "untested", c4, "水面光照质量", "水面折射与光照计算质量", V_LMHU),
                new GfxOptionDef("water_reflection_ssr", "untested", c4, "水面屏幕空间反射 (SSR)", "水面 SSR 反射开关", V_OFF_ON),
                new GfxOptionDef("water_reflection_res_x", "untested", c4, "水面反射宽度", "水面反射纹理的水平分辨率", new[] { "default", "256", "512", "1024", "2048" }),
                new GfxOptionDef("water_reflection_res_y", "untested", c4, "水面反射高度", "水面反射纹理的垂直分辨率", new[] { "default", "128", "256", "512", "1024" }),
                new GfxOptionDef("water_simulation_quality", "untested", c4, "水面模拟质量", "水体物理模拟的计算质量", V_LMHU),
                new GfxOptionDef("water_surface_wave_sim_quality", "untested", c4, "水面波浪模拟", "水面动态波浪与涟漪模拟质量", V_LMHU),
                new GfxOptionDef("water_tessellation_quality", "untested", c4, "水面曲面细分", "水面网格几何曲面细分质量", V_LMHU),

                // 5. 体积、天气与粒子
                new GfxOptionDef("volumetrics_quality", "untested", c5, "体积效果质量", "体积云、体积雾、丁达尔光束质量", V_LMHU),
                new GfxOptionDef("volumetrics_lighting_quality", "untested", c5, "体积光照质量", "体积特效的光照散射计算质量", V_LMHU),
                new GfxOptionDef("volumetrics_raymarch_resolution_unclamped", "untested", c5, "体积光全分辨率", "解除体积光光线步进的分辨率限制（高画质但耗性能）", V_OFF_ON),
                new GfxOptionDef("timecycle_quality", "untested", c5, "昼夜时段与天气效果", "昼夜交替与动态天气循环的视觉质量", V_LMHU),
                new GfxOptionDef("particle_quality", "untested", c5, "粒子效果质量", "爆炸、火花、烟雾等粒子特效渲染质量", V_LMHU),
                new GfxOptionDef("alpha_transmission", "untested", c5, "薄表面透光质量", "树叶、布料等薄表面的光线透射质量", V_LMHU),

                // 6. 植被、毛发与载具
                new GfxOptionDef("tree_quality", "untested", c6, "树木质量", "树木与植被模型的渲染质量", V_LMHU),
                new GfxOptionDef("tree_tessellation_enabled", "untested", c6, "树木曲面细分", "开启或关闭树干与枝叶的曲面细分效果", V_OFF_ON),
                new GfxOptionDef("grass_lod", "untested", c6, "草地细节距离", "草地植被细节层次 (LOD) 的显示距离倍率", V_SCALE_4),
                new GfxOptionDef("tessellation", "untested", c6, "全局曲面细分", "地形与场景物体的曲面细分等级", V_LMHU),
                new GfxOptionDef("fur_display_quality", "untested", c6, "毛发显示质量", "动物及衣物毛发的渲染质量", V_LMHU),
                new GfxOptionDef("hair_gpu_memory_budget", "untested", c6, "头发显存预算", "角色头发渲染在显卡上的显存占用预算", V_LMHU),
                new GfxOptionDef("hair_simulation_quality", "untested", c6, "头发物理模拟", "角色头发动态物理模拟质量", V_LMHU),
                new GfxOptionDef("vehicle_hd_count", "untested", c6, "高精度载具数量上限", "同屏可同时保持高精度的载具数量上限", new[] { "default", "0", "1", "2", "3", "4", "6", "8" }),
                new GfxOptionDef("vehicle_lod_bias", "untested", c6, "载具细节偏移", "载具模型细节层次 (LOD) 的偏移量", new[] { "default", "-1", "-0.5", "0", "0.5", "1" }),
                new GfxOptionDef("damage_models_enabled", "untested", c6, "载具与物体损毁", "载具与场景物体的物理碰撞形变损毁模型", V_OFF_ON),
                new GfxOptionDef("imposter_quality", "untested", c6, "远景替身质量", "超远景扁平替代模型 (Imposter) 渲染质量", V_LMHU),

                // 7. 视距与纹理 LOD
                new GfxOptionDef("lod_scale", "untested", c7, "物体细节距离 (LOD Scale)", "场景物体细节层次显示距离倍率", V_SCALE_4),
                new GfxOptionDef("small_cull_threshold", "untested", c7, "小物体剔除阈值", "小于此尺寸的小物体将被剔除不予渲染（0 最精细）", new[] { "default", "0", "0.5", "1", "2", "4" }),
                new GfxOptionDef("tex_lod_scale_global", "untested", c7, "全局纹理距离", "全部纹理细节层次的显示距离倍率", V_SCALE_4),
                new GfxOptionDef("tex_lod_scale_mat_high", "untested", c7, "高精材质纹理距离", "高精度材质的纹理细节距离倍率", new[] { "default", "0.0625", "0.125", "0.1875", "0.25", "0.375", "0.5", "1" }),
                new GfxOptionDef("tex_lod_scale_mat_med", "untested", c7, "中精材质纹理距离", "中等精度材质的纹理细节距离倍率", new[] { "default", "0.125", "0.25", "0.375", "0.5", "0.75", "1", "2" }),
                new GfxOptionDef("tex_lod_scale_mat_low", "untested", c7, "低精材质纹理距离", "低精度材质的纹理细节距离倍率", V_SCALE_4),
                new GfxOptionDef("tex_lod_scale_buildings", "untested", c7, "建筑纹理距离", "建筑模型的纹理细节距离倍率", V_SCALE_4),
                new GfxOptionDef("tex_lod_scale_objects", "untested", c7, "物件纹理距离", "场景物件的纹理细节距离倍率", V_SCALE_4),
                new GfxOptionDef("tex_lod_scale_hd", "untested", c7, "高精度模型纹理距离", "高精度模型的纹理细节距离倍率", V_SCALE_4),
                new GfxOptionDef("tex_lod_scale_orphan_hd", "untested", c7, "独立高精模型距离", "无父级关联的高精度模型纹理距离倍率", V_SCALE_4),
                new GfxOptionDef("tex_lod_scale_lod", "untested", c7, "远景模型纹理距离", "远景模型的纹理细节距离倍率", new[] { "default", "0.5", "1", "1.5", "2", "3", "4", "8" }),
                new GfxOptionDef("tex_lod_scale_slod1", "untested", c7, "超远景纹理距离 1", "超远景模型（第 1 级）纹理细节距离倍率", new[] { "default", "1", "2", "3", "4", "6", "8", "16" }),
                new GfxOptionDef("tex_lod_scale_slod2", "untested", c7, "超远景纹理距离 2", "超远景模型（第 2 级）纹理细节距离倍率", new[] { "default", "2", "4", "6", "8", "12", "16", "32" }),
                new GfxOptionDef("tex_lod_scale_slod3", "untested", c7, "超远景纹理距离 3", "超远景模型（第 3 级）纹理细节距离倍率", new[] { "default", "4", "8", "12", "16", "24", "32", "64" }),
                new GfxOptionDef("tex_lod_scale_slod4", "untested", c7, "超远景纹理距离 4", "超远景模型（第 4 级）纹理细节距离倍率", new[] { "default", "8", "16", "24", "32", "48", "64", "128" }),

                // 8. 渲染管线与底层
                new GfxOptionDef("async_compute_enabled", "untested", c8, "异步计算 (Async Compute)", "允许游戏使用异步计算队列并行渲染", V_OFF_ON),
                new GfxOptionDef("transfer_queues_enabled", "untested", c8, "独立传输队列", "允许游戏使用独立的 GPU 复制/传输队列", V_OFF_ON),
                new GfxOptionDef("vrs_enabled", "untested", c8, "可变速率着色 (VRS)", "开启后可小幅提升帧率，略微降低边缘着色精度", V_OFF_ON),
                new GfxOptionDef("sync_interval", "picture", c8, "垂直同步间隔", "每帧等待显示器刷新次数（仅限帧率上限为 0 时）", new[] { "default", "1", "2", "3", "4" }),
                new GfxOptionDef("graphics_quality_preset", "untested", c8, "画质预设编号", "游戏内置画质预设编号 (0-3)", V_0_3),
                new GfxOptionDef("desired_fps", "untested", c8, "目标帧率 (保留项)", "游戏保留的目标帧率参数", new[] { "default", "30", "40", "60" })
            };
        }

        private static string FormatDisplayValue(string raw)
        {
            if (LauncherI18n.IsEn)
            {
                if (raw == "default") return "Default";
                if (raw == "off") return "Off";
                if (raw == "on") return "On";
                if (raw == "low") return "Low";
                if (raw == "medium") return "Medium";
                if (raw == "high") return "High";
                if (raw == "ultra") return "Ultra";
                if (raw == "full") return "Full (Native)";
                if (raw == "1 level down") return "1 Level Down (Save VRAM)";
                if (raw == "2 levels down") return "2 Levels Down (Low VRAM)";
                return raw;
            }
            if (raw == "default") return "游戏默认 (default)";
            if (raw == "off") return "关闭 (off)";
            if (raw == "on") return "开启 (on)";
            if (raw == "low") return "低 (low)";
            if (raw == "medium") return "中 (medium)";
            if (raw == "high") return "高 (high)";
            if (raw == "ultra") return "极致 (ultra)";
            if (raw == "full") return "完整原画 (full)";
            if (raw == "1 level down") return "降低 1 级 (省显存)";
            if (raw == "2 levels down") return "降低 2 级 (极低显存)";
            return raw;
        }

        public void BuildUI(Panel p)
        {
            p.AutoScroll = false;
            int pad = S(24);
            int w = p.Width - pad * 2;

            // Header
            var title = new Label
            {
                Text = LauncherI18n.IsEn
                    ? ("Detailed Graphics Settings (" + defs.Count + " Options)")
                    : ("详细画质设置（全部 " + defs.Count + " 项）"),
                Font = F(14f, FontStyle.Bold),
                ForeColor = textMain,
                Location = new Point(pad, S(14)),
                AutoSize = true
            };
            var sub = new Label
            {
                Text = LauncherI18n.IsEn
                    ? "Directly syncs with data\\7952987A\\settings.ini and the in-game F10 overlay; changes auto-save"
                    : "直接读写 data\\7952987A\\settings.ini，与游戏内 F10 菜单实时双向同步；修改即自动保存",
                Font = F(8.5f, FontStyle.Regular),
                ForeColor = textSub,
                Location = new Point(pad, S(42)),
                AutoSize = true
            };
            p.Controls.Add(title);
            p.Controls.Add(sub);

            // Filter + Preset Toolbar Card
            int barY = S(68);
            int barH = S(84);
            var bar = new DoubleBufferedPanel
            {
                Location = new Point(pad, barY),
                Size = new Size(w, barH),
                BackColor = bgCard
            };
            bar.Paint += (s, e) =>
            {
                using (var pen = new Pen(borderCol, 1))
                    e.Graphics.DrawRectangle(pen, 0, 0, bar.Width - 1, bar.Height - 1);
            };
            p.Controls.Add(bar);

            // Row 1: Category + Search + Modified count
            var lblCat = new Label
            {
                Text = LauncherI18n.T("分类:", "Category:"),
                Font = F(8.8f, FontStyle.Bold),
                ForeColor = textSub,
                Location = new Point(S(14), S(14)),
                AutoSize = true
            };
            bar.Controls.Add(lblCat);

            cmbCategory = new ComboBox
            {
                Location = new Point(LauncherI18n.IsEn ? S(82) : S(56), S(10)),
                Size = new Size(S(172), S(26)),
                DropDownStyle = ComboBoxStyle.DropDownList,
                FlatStyle = FlatStyle.Flat,
                BackColor = bgInput,
                ForeColor = textMain,
                Font = F(8.8f, FontStyle.Regular)
            };
            cmbCategory.Items.AddRange(LauncherI18n.IsEn ? CATEGORIES_EN : CATEGORIES_ZH);
            cmbCategory.SelectedIndex = 0;
            cmbCategory.SelectedIndexChanged += (s, e) => RebuildList();
            bar.Controls.Add(cmbCategory);

            var lblSearch = new Label
            {
                Text = LauncherI18n.T("搜索:", "Search:"),
                Font = F(8.8f, FontStyle.Bold),
                ForeColor = textSub,
                Location = new Point(LauncherI18n.IsEn ? S(264) : S(242), S(14)),
                AutoSize = true
            };
            bar.Controls.Add(lblSearch);

            txtSearch = new TextBox
            {
                Location = new Point(LauncherI18n.IsEn ? S(318) : S(284), S(11)),
                Size = new Size(S(170), S(24)),
                BackColor = bgInput,
                ForeColor = textMain,
                BorderStyle = BorderStyle.FixedSingle,
                Font = F(8.8f, FontStyle.Regular)
            };
            txtSearch.TextChanged += (s, e) => RebuildList();
            bar.Controls.Add(txtSearch);

            lblStatus = new Label
            {
                Text = LauncherI18n.T("已自定义 0 项", "0 customized"),
                Font = F(8.5f, FontStyle.Bold),
                ForeColor = accent,
                Location = new Point(S(494), S(14)),
                Size = new Size(w - S(508), S(22)),
                TextAlign = ContentAlignment.MiddleRight
            };
            bar.Controls.Add(lblStatus);

            // Row 2: One-click Presets
            var lblPreset = new Label
            {
                Text = LauncherI18n.T("快捷预设:", "Presets:"),
                Font = F(8.5f, FontStyle.Bold),
                ForeColor = textSub,
                Location = new Point(S(14), S(51)),
                AutoSize = true
            };
            bar.Controls.Add(lblPreset);

            int bx = S(84);
            int bw = S(108);
            int bh = S(26);
            bar.Controls.Add(MakeToolBtn(LauncherI18n.T("全部恢复默认", "Reset All"), bx, S(46), bw, bh, () => ApplyPreset("default")));
            bx += bw + S(8);
            bar.Controls.Add(MakeToolBtn(LauncherI18n.T("推荐均衡画质", "Balanced"), bx, S(46), bw, bh, () => ApplyPreset("balanced")));
            bx += bw + S(8);
            bar.Controls.Add(MakeToolBtn(LauncherI18n.T("拉满极致画质", "Ultra"), bx, S(46), bw, bh, () => ApplyPreset("ultra")));
            bx += bw + S(8);
            bar.Controls.Add(MakeToolBtn(LauncherI18n.T("省显存畅玩档", "Low VRAM"), bx, S(46), bw, bh, () => ApplyPreset("lowvram")));
            bx += bw + S(8);
            bar.Controls.Add(MakeToolBtn(LauncherI18n.T("刷新读取配置", "Reload INI"), bx, S(46), bw, bh, () => { LoadFromIni(); RebuildList(); }));

            // Scrollable Settings List
            int listY = barY + barH + S(10);
            int listH = p.Height - listY - S(14);
            listHost = new DoubleBufferedPanel
            {
                Location = new Point(pad, listY),
                Size = new Size(w, listH),
                BackColor = bgCard,
                AutoScroll = true
            };
            listHost.Paint += (s, e) =>
            {
                using (var pen = new Pen(borderCol, 1))
                    e.Graphics.DrawRectangle(pen, 0, 0, listHost.Width - 1, listHost.Height - 1);
            };
            p.Controls.Add(listHost);

            LoadFromIni();
            RebuildList();
        }

        private Button MakeToolBtn(string text, int x, int y, int w, int h, Action onClick)
        {
            var btn = new Button
            {
                Text = text,
                Location = new Point(x, y),
                Size = new Size(w, h),
                FlatStyle = FlatStyle.Flat,
                BackColor = bgInput,
                ForeColor = textMain,
                Font = F(8.3f, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            btn.FlatAppearance.BorderColor = borderCol;
            btn.FlatAppearance.BorderSize = 1;
            btn.Click += (s, e) => onClick();
            return btn;
        }

        public void LoadFromIni()
        {
            foreach (var d in defs) values[d.Key] = "default";
            try
            {
                if (File.Exists(settingsPath))
                {
                    foreach (string rawLine in File.ReadAllLines(settingsPath, Encoding.UTF8))
                    {
                        string t = rawLine.Trim();
                        if (t.Length == 0 || t.StartsWith(";") || t.StartsWith("#") || t.StartsWith("[")) continue;
                        int eq = t.IndexOf('=');
                        if (eq <= 0) continue;
                        string k = t.Substring(0, eq).Trim();
                        string v = t.Substring(eq + 1).Trim();
                        if (values.ContainsKey(k))
                        {
                            GfxOptionDef def = defs.FirstOrDefault(x => x.Key.Equals(k, StringComparison.OrdinalIgnoreCase));
                            if (def != null && def.Values.Any(x => x.Equals(v, StringComparison.OrdinalIgnoreCase)))
                            {
                                values[def.Key] = def.Values.First(x => x.Equals(v, StringComparison.OrdinalIgnoreCase));
                            }
                        }
                    }
                }
            }
            catch { }
            UpdateStatusLabel();
        }

        public void SetMotionBlurFromMainTab(bool disableMotionBlur)
        {
            string target = disableMotionBlur ? "off" : "default";
            if (!values.ContainsKey("motion_blur") || values["motion_blur"] == target) return;
            values["motion_blur"] = target;
            if (combos.ContainsKey("motion_blur"))
            {
                suppressEvents = true;
                GfxOptionDef def = defs.First(x => x.Key == "motion_blur");
                int idx = Array.IndexOf(def.Values, target);
                if (idx >= 0) combos["motion_blur"].SelectedIndex = idx;
                if (titleLabels.ContainsKey("motion_blur"))
                    titleLabels["motion_blur"].ForeColor = (target != "default") ? accent : textMain;
                suppressEvents = false;
            }
            UpdateStatusLabel();
            SaveToIni();
        }

        private void ApplyPreset(string preset)
        {
            foreach (var d in defs) values[d.Key] = "default";

            if (preset == "balanced")
            {
                values["taa"] = "2";
                values["motion_blur"] = "off";
                values["fur_display_quality"] = "high";
                values["map_msaa"] = "on";
                values["timecycle_quality"] = "high";
                values["texture_detail"] = "full";
                values["shadow_soft_shadows"] = "high";
                values["water_quality"] = "high";
            }
            else if (preset == "ultra")
            {
                values["taa"] = "2";
                values["motion_blur"] = "off";
                values["texture_detail"] = "full";
                values["map_msaa"] = "on";
                values["shadow_long_shadows"] = "on";
                values["shadow_alpha_tinted_shadows"] = "on";
                values["shadow_particle_shadows"] = "on";
                values["tree_tessellation_enabled"] = "on";
                values["water_reflection_ssr"] = "on";
                values["volumetrics_raymarch_resolution_unclamped"] = "on";
                values["rt_lod_light_shadows"] = "on";
                values["rt_dynamic_shadows"] = "on";
                foreach (var d in defs)
                {
                    if (d.Values == V_LMHU) values[d.Key] = "ultra";
                }
            }
            else if (preset == "lowvram")
            {
                values["taa"] = "1";
                values["motion_blur"] = "off";
                values["texture_detail"] = "1 level down";
                values["hair_gpu_memory_budget"] = "low";
                values["fur_display_quality"] = "low";
                values["volumetrics_quality"] = "medium";
                values["volumetrics_lighting_quality"] = "medium";
                values["shadow_soft_shadows"] = "medium";
                values["directional_shadow_quality"] = "medium";
                values["local_shadow_quality"] = "medium";
                values["reflection_quality"] = "medium";
                values["water_quality"] = "medium";
                values["water_reflection_res_x"] = "512";
                values["water_reflection_res_y"] = "256";
                values["vehicle_hd_count"] = "2";
                values["vrs_enabled"] = "on";
            }

            if (onMotionBlurChanged != null)
                onMotionBlurChanged(values["motion_blur"] == "off");

            SaveToIni();
            RebuildList();
        }

        private void RebuildList()
        {
            if (listHost == null) return;
            string cat = (cmbCategory != null && cmbCategory.SelectedIndex > 0 && cmbCategory.SelectedIndex < CATEGORIES_ZH.Length)
                ? CATEGORIES_ZH[cmbCategory.SelectedIndex]
                : null;
            string q = txtSearch != null ? txtSearch.Text.Trim() : "";

            var filtered = new List<GfxOptionDef>();
            foreach (var d in defs)
            {
                if (cat != null && d.Category != cat) continue;
                if (q.Length > 0)
                {
                    bool hit = d.Label.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0
                        || d.Desc.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0
                        || d.Key.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0
                        || d.Category.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0
                        || FormatCategoryEn(d.Category).IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0
                        || HumanizeKey(d.Key).IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0;
                    if (!hit) continue;
                }
                filtered.Add(d);
            }

            listHost.SuspendLayout();
            listHost.Controls.Clear();
            combos.Clear();
            titleLabels.Clear();
            listHost.AutoScrollPosition = new Point(0, 0);

            int rowW = listHost.Width - SystemInformation.VerticalScrollBarWidth - S(10);
            int rowH = S(50);
            int y = S(6);
            int comboW = S(186);

            suppressEvents = true;
            for (int i = 0; i < filtered.Count; i++)
            {
                GfxOptionDef d = filtered[i];
                string curVal = values.ContainsKey(d.Key) ? values[d.Key] : "default";
                bool isCustom = (curVal != "default");

                var row = new Panel
                {
                    Location = new Point(S(4), y),
                    Size = new Size(rowW, rowH),
                    BackColor = (i % 2 == 0) ? bgCard : Color.FromArgb(
                        Math.Min(255, bgCard.R + 6),
                        Math.Min(255, bgCard.G + 7),
                        Math.Min(255, bgCard.B + 9))
                };

                var lblName = new Label
                {
                    Text = LauncherI18n.IsEn
                        ? (HumanizeKey(d.Key) + "  [" + d.Key + "]")
                        : (d.Label + "  [" + d.Key + "]"),
                    Font = F(9f, FontStyle.Bold),
                    ForeColor = isCustom ? accent : textMain,
                    Location = new Point(S(10), S(6)),
                    Size = new Size(rowW - comboW - S(26), S(20)),
                    AutoEllipsis = true
                };
                titleLabels[d.Key] = lblName;
                row.Controls.Add(lblName);

                var lblDesc = new Label
                {
                    Text = LauncherI18n.IsEn
                        ? ("[" + d.Section + "] " + FormatCategoryEn(d.Category))
                        : d.Desc,
                    Font = F(7.8f, FontStyle.Regular),
                    ForeColor = textMuted,
                    Location = new Point(S(10), S(27)),
                    Size = new Size(rowW - comboW - S(26), S(18)),
                    AutoEllipsis = true
                };
                row.Controls.Add(lblDesc);

                var cb = new ComboBox
                {
                    Location = new Point(rowW - comboW - S(10), S(12)),
                    Size = new Size(comboW, S(26)),
                    DropDownStyle = ComboBoxStyle.DropDownList,
                    FlatStyle = FlatStyle.Flat,
                    BackColor = bgInput,
                    ForeColor = textMain,
                    Font = F(8.6f, FontStyle.Regular)
                };
                foreach (string v in d.Values) cb.Items.Add(FormatDisplayValue(v));
                int selIdx = Array.IndexOf(d.Values, curVal);
                cb.SelectedIndex = selIdx >= 0 ? selIdx : 0;

                GfxOptionDef capturedDef = d;
                cb.SelectedIndexChanged += (s, e) =>
                {
                    if (suppressEvents) return;
                    int idx = cb.SelectedIndex;
                    if (idx < 0 || idx >= capturedDef.Values.Length) return;
                    string nv = capturedDef.Values[idx];
                    values[capturedDef.Key] = nv;
                    lblName.ForeColor = (nv != "default") ? accent : textMain;
                    if (capturedDef.Key == "motion_blur" && onMotionBlurChanged != null)
                        onMotionBlurChanged(nv == "off");
                    UpdateStatusLabel();
                    SaveToIni();
                };
                combos[d.Key] = cb;
                row.Controls.Add(cb);

                listHost.Controls.Add(row);
                y += rowH;
            }
            suppressEvents = false;

            if (filtered.Count == 0)
            {
                listHost.Controls.Add(new Label
                {
                    Text = LauncherI18n.T("未找到匹配的画质项，请尝试清空搜索词或切换分类。", "No matching graphics options found. Clear search or switch category."),
                    Font = F(9.5f, FontStyle.Regular),
                    ForeColor = textSub,
                    Location = new Point(S(18), S(24)),
                    AutoSize = true
                });
            }

            listHost.ResumeLayout(true);
            UpdateStatusLabel();
        }

        private void UpdateStatusLabel()
        {
            if (lblStatus == null) return;
            int custom = 0;
            foreach (var kv in values)
                if (kv.Value != "default") custom++;
            lblStatus.Text = LauncherI18n.IsEn
                ? ("Customized " + custom + " / " + defs.Count + " (Auto-saved)")
                : ("已自定义 " + custom + " / " + defs.Count + " 项（自动保存）");
        }

        public void SaveToIni()
        {
            try
            {
                string dir = Path.GetDirectoryName(settingsPath);
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);

                if (!File.Exists(settingsPath))
                {
                    // Fresh settings.ini: write clean [picture] + [untested] sections
                    var sb = new StringBuilder();
                    sb.AppendLine("; Generated by Larp Chinese Launcher (synced with in-game F10 menu)");
                    sb.AppendLine();
                    sb.AppendLine("[picture]");
                    foreach (var d in defs.Where(x => x.Section == "picture"))
                        sb.AppendLine(d.Key + " = " + values[d.Key]);
                    sb.AppendLine();
                    sb.AppendLine("[untested]");
                    foreach (var d in defs.Where(x => x.Section == "untested"))
                        sb.AppendLine(d.Key + " = " + values[d.Key]);
                    File.WriteAllText(settingsPath, sb.ToString(), new UTF8Encoding(false));
                    return;
                }

                // Existing settings.ini: update keys in-place while preserving all comments
                var lines = new List<string>(File.ReadAllLines(settingsPath, Encoding.UTF8));
                var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                bool changed = false;

                for (int i = 0; i < lines.Count; i++)
                {
                    string t = lines[i].Trim();
                    if (t.Length == 0 || t.StartsWith(";") || t.StartsWith("#") || t.StartsWith("[")) continue;
                    int eq = t.IndexOf('=');
                    if (eq <= 0) continue;
                    string k = t.Substring(0, eq).Trim();
                    if (values.ContainsKey(k))
                    {
                        seen.Add(k);
                        string next = k + " = " + values[k];
                        if (lines[i].Trim() != next)
                        {
                            lines[i] = next;
                            changed = true;
                        }
                    }
                }

                // Append any non-default keys missing from existing file into their section
                foreach (var d in defs)
                {
                    if (seen.Contains(d.Key) || values[d.Key] == "default") continue;
                    string secHeader = "[" + d.Section + "]";
                    int secIdx = -1;
                    for (int i = 0; i < lines.Count; i++)
                    {
                        if (lines[i].Trim().Equals(secHeader, StringComparison.OrdinalIgnoreCase))
                        {
                            secIdx = i;
                            break;
                        }
                    }
                    if (secIdx >= 0)
                    {
                        lines.Insert(secIdx + 1, d.Key + " = " + values[d.Key]);
                    }
                    else
                    {
                        lines.Add("");
                        lines.Add(secHeader);
                        lines.Add(d.Key + " = " + values[d.Key]);
                    }
                    changed = true;
                }

                if (changed)
                    File.WriteAllLines(settingsPath, lines.ToArray(), new UTF8Encoding(false));
            }
            catch { }
        }
    }
}
