using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Windows.Media;

namespace KeyOverlay
{
    public class Theme
    {
        public string Bg = "#B81A1F26";
        public string BgPressed = "#FF38E1B0";
        public string Border = "#33FFFFFF";
        public string BorderPressed = "#FF8CFFE1";
        public string Text = "#FFFFFFFF";
        public string TextPressed = "#FF08140F";
        public string Count = "#FFA9B7C6";
        public string Kps = "#FF6F8296";
        public double Radius = 12;
        public double FontScale = 0.40;
    }

    public class RainSettings
    {
        public bool Enabled = true;
        public double Speed = 420;
        public double Size = 4;
        public double Opacity = 1.0;
        public double Life = 1.0;
        public double Drift = 30;
        public int Max = 20000;
        public string Color = "";
    }

    public class Node
    {
        public string Type = "key";
        public double X;
        public double Y;
        public double W = 64;
        public double H = 64;
        public int Vk;
        public string Label = "";
        public string Image = "";
        public string ImagePressed = "";
        public double Font;
        public double Radius = -1;
        public string Bg = "";
        public string BgPressed = "";
        public string Border = "";
        public string BorderPressed = "";
        public string TextColor = "";
        public string TextPressed = "";
        public string CountColor = "";
        public bool ShowCount = true;
        public bool ShowKps = false;
        public bool ShowStatsKps = true;
        public bool ShowStatsTotal = true;
        public string Prefix = "";
        public bool Rain = true;

        public Node Clone()
        {
            Node n = (Node)MemberwiseClone();
            return n;
        }
    }

    public class Config
    {
        public string Layout = "8K";
        public double Scale = 1.0;
        public double WindowX = double.MinValue;
        public double WindowY = double.MinValue;
        public double Opacity = 1.0;
        public int GridStep = 8;
        public bool Snap = true;
        public bool BootFlash = true;
        public bool FrameStats = false;
        public string Profile = "";
        public Theme Theme = new Theme();
        public RainSettings Rain = new RainSettings();
        public List<Node> Nodes = new List<Node>();

        public double BoundsW()
        {
            double m = 0;
            foreach (Node n in Nodes) if (n.X + n.W > m) m = n.X + n.W;
            return m;
        }

        public double BoundsH()
        {
            double m = 0;
            foreach (Node n in Nodes) if (n.Y + n.H > m) m = n.Y + n.H;
            return m;
        }

        public static Config CreateDefault()
        {
            Config c = new Config();
            c.Layout = "8K";
            c.Nodes = Layouts.Build("8K");
            return c;
        }
    }

    public static class ConfigStore
    {
        public static string DefaultPath
        {
            get { return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "keyflow.json"); }
        }

        /// <summary>旧版配置文件名（KeyOverlay 时代），仅用于一次性迁移。</summary>
        public static string LegacyPath
        {
            get { return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "keyoverlay.json"); }
        }

        /// <summary>
        /// 旧版配置迁移：新版文件名还不存在、旧文件存在时，直接改名搬过来。
        /// 返回 true 表示这次真的迁移了，交给调用方记日志。
        /// </summary>
        public static bool MigrateLegacyConfig()
        {
            try
            {
                if (File.Exists(DefaultPath)) return false;
                if (!File.Exists(LegacyPath)) return false;
                File.Move(LegacyPath, DefaultPath);
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }

        public static Config Load(string path)
        {
            try
            {
                if (!File.Exists(path)) return Config.CreateDefault();
                object root = Json.Parse(File.ReadAllText(path));
                return FromDict(Json.AsDict(root));
            }
            catch (Exception)
            {
                try
                {
                    if (File.Exists(path)) File.Copy(path, path + ".bad", true);
                }
                catch (Exception) { }
                return Config.CreateDefault();
            }
        }

        public static void Save(string path, Config c)
        {
            string tmp = path + ".tmp";
            File.WriteAllText(tmp, Json.Write(ToDict(c), true));
            if (File.Exists(path)) File.Delete(path);
            File.Move(tmp, path);
        }

        // ===== 多配置栏位 =====

        /// <summary>测试用：改掉 profiles 目录位置。</summary>
        public static string ProfileRoot = null;

        public static string ProfileDir
        {
            get
            {
                if (ProfileRoot != null) return ProfileRoot;
                return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "profiles");
            }
        }

        public static string ProfilePath(string name)
        {
            return Path.Combine(ProfileDir, name + ".json");
        }

        public static List<string> ListProfiles()
        {
            List<string> list = new List<string>();
            try
            {
                if (!Directory.Exists(ProfileDir)) Directory.CreateDirectory(ProfileDir);
                string[] files = Directory.GetFiles(ProfileDir, "*.json");
                foreach (string f in files)
                {
                    string n = Path.GetFileNameWithoutExtension(f);
                    if (n.EndsWith(".tmp", StringComparison.OrdinalIgnoreCase)) continue;
                    if (!list.Contains(n)) list.Add(n);
                }
                list.Sort(StringComparer.CurrentCultureIgnoreCase);
            }
            catch (Exception) { }
            return list;
        }

        public static bool ProfileExists(string name)
        {
            if (string.IsNullOrEmpty(name)) return false;
            try { return File.Exists(ProfilePath(name)); }
            catch (Exception) { return false; }
        }

        public static void SaveProfile(string name, Config c)
        {
            if (string.IsNullOrEmpty(name)) return;
            if (!Directory.Exists(ProfileDir)) Directory.CreateDirectory(ProfileDir);
            Save(ProfilePath(name), c);
        }

        public static Config LoadProfile(string name)
        {
            return Load(ProfilePath(name));
        }

        /// <summary>
        /// 以当前配置为底新建一条：继承主题/缩放/位置等设置，但节点换成指定布局。
        /// 名字非法或重名返回 null（不写文件）。
        /// </summary>
        public static Config CreateProfile(string name, string layout, Config basedOn)
        {
            name = SanitizeName(name);
            if (name.Length == 0 || ProfileExists(name)) return null;
            if (string.IsNullOrEmpty(layout) || Array.IndexOf(Layouts.Names, layout) < 0) layout = "8K";
            Config nc = Config.CreateDefault();
            if (basedOn != null) CopyInto(nc, basedOn);
            nc.Profile = name;
            nc.Layout = layout;
            nc.Nodes = Layouts.Build(layout);
            SaveProfile(name, nc);
            return nc;
        }

        public static bool RenameProfile(string oldName, string newName)
        {
            try
            {
                if (string.IsNullOrEmpty(oldName) || string.IsNullOrEmpty(newName)) return false;
                if (!ProfileExists(oldName) || ProfileExists(newName)) return false;
                File.Move(ProfilePath(oldName), ProfilePath(newName));
                return true;
            }
            catch (Exception) { return false; }
        }

        public static bool DeleteProfile(string name)
        {
            try
            {
                if (!ProfileExists(name)) return false;
                File.Delete(ProfilePath(name));
                return true;
            }
            catch (Exception) { return false; }
        }

        /// <summary>去掉文件名非法字符、首尾空白和结尾的点，限制 40 字。</summary>
        public static string SanitizeName(string raw)
        {
            if (raw == null) return "";
            string s = raw.Trim();
            char[] bad = Path.GetInvalidFileNameChars();
            foreach (char b in bad) s = s.Replace(b.ToString(), "");
            s = s.Trim().TrimEnd('.');
            if (s.Length > 40) s = s.Substring(0, 40).Trim();
            return s;
        }

        /// <summary>把 src 的所有内容复制进 dst —— 保持对象引用不变（overlay/engine 都持有它）。</summary>
        public static void CopyInto(Config dst, Config src)
        {
            if (dst == null || src == null) return;
            dst.Layout = src.Layout;
            dst.Scale = src.Scale;
            dst.Opacity = src.Opacity;
            dst.WindowX = src.WindowX;
            dst.WindowY = src.WindowY;
            dst.GridStep = src.GridStep;
            dst.Snap = src.Snap;
        dst.FrameStats = src.FrameStats;
            dst.Profile = src.Profile;
            dst.Theme = src.Theme;
            dst.Rain = src.Rain;
            List<Node> nodes = new List<Node>();
            foreach (Node n in src.Nodes) nodes.Add(n.Clone());
            dst.Nodes = nodes;
        }

        /// <summary>启动时保证至少有一个配置，并把 profile 名与文件对齐。</summary>
        public static void EnsureProfiles(Config c)
        {
            List<string> list = ListProfiles();
            if (list.Count == 0)
            {
                if (string.IsNullOrEmpty(c.Profile)) c.Profile = "默认";
                SaveProfile(c.Profile, c);
                return;
            }
            if (string.IsNullOrEmpty(c.Profile)) { c.Profile = list[0]; return; }
            if (!list.Contains(c.Profile)) SaveProfile(c.Profile, c);
        }

        public static Dictionary<string, object> ToDict(Config c)
        {
            Dictionary<string, object> d = new Dictionary<string, object>();
            d["layout"] = c.Layout;
            d["scale"] = c.Scale;
            d["opacity"] = c.Opacity;
            d["gridStep"] = c.GridStep;
            d["snap"] = c.Snap;
            d["bootFlash"] = c.BootFlash;
        d["frameStats"] = c.FrameStats;
            if (!string.IsNullOrEmpty(c.Profile)) d["profile"] = c.Profile;
            if (c.WindowX != double.MinValue) d["windowX"] = c.WindowX;
            if (c.WindowY != double.MinValue) d["windowY"] = c.WindowY;

            Dictionary<string, object> t = new Dictionary<string, object>();
            t["bg"] = c.Theme.Bg;
            t["bgPressed"] = c.Theme.BgPressed;
            t["border"] = c.Theme.Border;
            t["borderPressed"] = c.Theme.BorderPressed;
            t["text"] = c.Theme.Text;
            t["textPressed"] = c.Theme.TextPressed;
            t["count"] = c.Theme.Count;
            t["kps"] = c.Theme.Kps;
            t["radius"] = c.Theme.Radius;
            t["fontScale"] = c.Theme.FontScale;
            d["theme"] = t;

            Dictionary<string, object> r = new Dictionary<string, object>();
            r["enabled"] = c.Rain.Enabled;
            r["speed"] = c.Rain.Speed;
            r["size"] = c.Rain.Size;
            r["opacity"] = c.Rain.Opacity;
            r["life"] = c.Rain.Life;
            r["drift"] = c.Rain.Drift;
            r["max"] = c.Rain.Max;
            r["color"] = c.Rain.Color;
            d["rain"] = r;

            List<object> arr = new List<object>();
            foreach (Node n in c.Nodes)
            {
                Dictionary<string, object> nd = new Dictionary<string, object>();
                nd["type"] = n.Type;
                nd["x"] = n.X;
                nd["y"] = n.Y;
                nd["w"] = n.W;
                nd["h"] = n.H;
                nd["vk"] = n.Vk;
                nd["label"] = n.Label;
                if (!string.IsNullOrEmpty(n.Image)) nd["image"] = n.Image;
                if (!string.IsNullOrEmpty(n.ImagePressed)) nd["imagePressed"] = n.ImagePressed;
                if (n.Font > 0) nd["font"] = n.Font;
                if (n.Radius >= 0) nd["radius"] = n.Radius;
                if (!string.IsNullOrEmpty(n.Bg)) nd["bg"] = n.Bg;
                if (!string.IsNullOrEmpty(n.BgPressed)) nd["bgPressed"] = n.BgPressed;
                if (!string.IsNullOrEmpty(n.Border)) nd["border"] = n.Border;
                if (!string.IsNullOrEmpty(n.BorderPressed)) nd["borderPressed"] = n.BorderPressed;
                if (!string.IsNullOrEmpty(n.TextColor)) nd["textColor"] = n.TextColor;
                if (!string.IsNullOrEmpty(n.TextPressed)) nd["textPressed"] = n.TextPressed;
                if (!string.IsNullOrEmpty(n.CountColor)) nd["countColor"] = n.CountColor;
                if (!n.ShowCount) nd["showCount"] = false;
                if (n.Type == "stats")
                {
                    if (!n.ShowStatsKps) nd["showStatsKps"] = false;
                    if (!n.ShowStatsTotal) nd["showStatsTotal"] = false;
                    if (!string.IsNullOrEmpty(n.Prefix)) nd["prefix"] = n.Prefix;
                }
                arr.Add(nd);
            }
            d["nodes"] = arr;
            return d;
        }

        public static Config FromDict(Dictionary<string, object> d)
        {
            Config c = new Config();
            if (d == null) { c.Nodes = Layouts.Build("8K"); return c; }
            c.Layout = Json.Str(d, "layout", "8K");
            c.Scale = Json.Num(d, "scale", 1.0);
            if (c.Scale <= 0) c.Scale = 1.0;
            c.Opacity = Json.Num(d, "opacity", 1.0);
            if (c.Opacity <= 0) c.Opacity = 1.0;
            c.WindowX = Json.Num(d, "windowX", double.MinValue);
            c.WindowY = Json.Num(d, "windowY", double.MinValue);
            c.GridStep = (int)Json.Num(d, "gridStep", 8);
            if (c.GridStep < 1) c.GridStep = 8;
            c.Snap = Json.Bool(d, "snap", true);
            c.BootFlash = Json.Bool(d, "bootFlash", true);
        c.FrameStats = Json.Bool(d, "frameStats", false);
            c.Profile = Json.Str(d, "profile", "");

            Dictionary<string, object> t = Json.AsDict(Get(d, "theme"));
            if (t != null)
            {
                c.Theme.Bg = Json.Str(t, "bg", c.Theme.Bg);
                c.Theme.BgPressed = Json.Str(t, "bgPressed", c.Theme.BgPressed);
                c.Theme.Border = Json.Str(t, "border", c.Theme.Border);
                c.Theme.BorderPressed = Json.Str(t, "borderPressed", c.Theme.BorderPressed);
                c.Theme.Text = Json.Str(t, "text", c.Theme.Text);
                c.Theme.TextPressed = Json.Str(t, "textPressed", c.Theme.TextPressed);
                c.Theme.Count = Json.Str(t, "count", c.Theme.Count);
                c.Theme.Kps = Json.Str(t, "kps", c.Theme.Kps);
                c.Theme.Radius = Json.Num(t, "radius", c.Theme.Radius);
                c.Theme.FontScale = Json.Num(t, "fontScale", c.Theme.FontScale);
            }

            Dictionary<string, object> r = Json.AsDict(Get(d, "rain"));
            if (r != null)
            {
                c.Rain.Enabled = Json.Bool(r, "enabled", c.Rain.Enabled);
                c.Rain.Speed = Json.Num(r, "speed", c.Rain.Speed);
                c.Rain.Size = Json.Num(r, "size", c.Rain.Size);
                c.Rain.Opacity = Json.Num(r, "opacity", c.Rain.Opacity);
                c.Rain.Life = Json.Num(r, "life", c.Rain.Life);
                c.Rain.Drift = Json.Num(r, "drift", c.Rain.Drift);
                c.Rain.Max = (int)Json.Num(r, "max", c.Rain.Max);
                c.Rain.Color = Json.Str(r, "color", c.Rain.Color);
            // 旧配置（下落雨滴时代 max=500/opacity=0.7）迁移到上浮横条的参数
            if (c.Rain.Max <= 500)
            {
                c.Rain.Max = 20000;
                if (c.Rain.Opacity < 0.9) c.Rain.Opacity = 0.9;
            }
            }

            List<object> arr = Get(d, "nodes") as List<object>;
            if (arr != null)
            {
                foreach (object o in arr)
                {
                    Dictionary<string, object> nd = Json.AsDict(o);
                    if (nd == null) continue;
                    Node n = new Node();
                    n.Type = Json.Str(nd, "type", "key");
                    n.X = Json.Num(nd, "x", 0);
                    n.Y = Json.Num(nd, "y", 0);
                    n.W = Json.Num(nd, "w", 64);
                    n.H = Json.Num(nd, "h", 64);
                    n.Vk = (int)Json.Num(nd, "vk", 0);
                    n.Label = Json.Str(nd, "label", "");
                    n.Image = Json.Str(nd, "image", "");
                    n.ImagePressed = Json.Str(nd, "imagePressed", "");
                    n.Font = Json.Num(nd, "font", 0);
                    n.Radius = Json.Num(nd, "radius", -1);
                    n.Bg = Json.Str(nd, "bg", "");
                    n.BgPressed = Json.Str(nd, "bgPressed", "");
                    n.Border = Json.Str(nd, "border", "");
                    n.BorderPressed = Json.Str(nd, "borderPressed", "");
                    n.TextColor = Json.Str(nd, "textColor", "");
                    n.TextPressed = Json.Str(nd, "textPressed", "");
                    n.CountColor = Json.Str(nd, "countColor", "");
                    n.ShowCount = Json.Bool(nd, "showCount", true);
                    n.ShowStatsKps = Json.Bool(nd, "showStatsKps", true);
                    n.ShowStatsTotal = Json.Bool(nd, "showStatsTotal", true);
                    n.Prefix = Json.Str(nd, "prefix", "");
                    // 单键 KPS 已取消（改为统计条），旧配置里的 "showKps" 直接忽略
                    // 键流改为全局开关（整体 → 键流开关），旧配置里的 per-node "rain" 一律忽略
                    n.Rain = true;
                    if (n.W < 4) n.W = 4;
                    if (n.H < 4) n.H = 4;
                    if (n.Label.Length == 0 && n.Type == "key") n.Label = Native.KeyName(n.Vk);
                    c.Nodes.Add(n);
                }
            }
            if (c.Nodes.Count == 0) c.Nodes = Layouts.Build(c.Layout);
            return c;
        }

        private static object Get(Dictionary<string, object> d, string key)
        {
            object v;
            if (d != null && d.TryGetValue(key, out v)) return v;
            return null;
        }
    }

    public static class ColorUtil
    {
        public static Color Parse(string hex, Color fallback)
        {
            if (string.IsNullOrEmpty(hex)) return fallback;
            string h = hex.Trim();
            if (h.StartsWith("#")) h = h.Substring(1);
            try
            {
                if (h.Length == 8)
                {
                    uint v = uint.Parse(h, NumberStyles.HexNumber);
                    return Color.FromArgb((byte)(v >> 24), (byte)(v >> 16), (byte)(v >> 8), (byte)v);
                }
                if (h.Length == 6)
                {
                    uint v = uint.Parse(h, NumberStyles.HexNumber);
                    return Color.FromArgb(255, (byte)(v >> 16), (byte)(v >> 8), (byte)v);
                }
            }
            catch (Exception) { }
            return fallback;
        }

        public static string ToHex(Color c)
        {
            return "#" + c.A.ToString("X2") + c.R.ToString("X2") + c.G.ToString("X2") + c.B.ToString("X2");
        }

        public static Color Lerp(Color a, Color b, double t)
        {
            if (t < 0) t = 0;
            if (t > 1) t = 1;
            return Color.FromArgb(
                (byte)(a.A + (b.A - a.A) * t),
                (byte)(a.R + (b.R - a.R) * t),
                (byte)(a.G + (b.G - a.G) * t),
                (byte)(a.B + (b.B - a.B) * t));
        }

        public static Brush BrushOf(Color c)
        {
            SolidColorBrush b = new SolidColorBrush(c);
            b.Freeze();
            return b;
        }
    }
}
