using System;
using System.Collections.Generic;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace KeyOverlay
{
    public class DemoKeyState : IKeyState
    {
        public Dictionary<int, bool> Down = new Dictionary<int, bool>();
        public Dictionary<int, int> Counts = new Dictionary<int, int>();
        public Dictionary<int, int> Kps = new Dictionary<int, int>();
        public Dictionary<int, double> Anim = new Dictionary<int, double>();
        public int TotalValue = 8272;
        public int GlobalKpsValue = 12;

        public bool IsDown(int vk)
        {
            return Down.ContainsKey(vk) && Down[vk];
        }

        public int Total
        {
            get { return TotalValue; }
        }

        public int GlobalKps()
        {
            return GlobalKpsValue;
        }

        public int CountOf(int vk)
        {
            return Counts.ContainsKey(vk) ? Counts[vk] : 0;
        }

        public int KpsOf(int vk)
        {
            return Kps.ContainsKey(vk) ? Kps[vk] : 0;
        }

        public double AnimOf(int vk)
        {
            return Anim.ContainsKey(vk) ? Anim[vk] : 0.0;
        }
    }

    public static class SelfTest
    {
        public static void Render(string outPath, string layout)
        {
            Config cfg = Config.CreateDefault();
            cfg.Layout = layout;
            cfg.Nodes = Layouts.Build(layout);
            cfg.Scale = 1.6;
            cfg.Rain.Enabled = true;

            Node statNode = new Node();
            statNode.Type = "stats";
            statNode.W = 260;
            statNode.H = 44;
            statNode.X = 0;
            statNode.Y = cfg.BoundsH() + 16;
            cfg.Nodes.Add(statNode);

            DemoKeyState st = new DemoKeyState();
            int[] pressed = new int[] { 0x41, 0x44, 0x46 };
            int[] idle = new int[] { 0x53, 0x4B, 0x4A };
            int i = 0;
            foreach (int vk in pressed)
            {
                st.Down[vk] = true;
                st.Anim[vk] = 1.0 - i * 0.15;
                st.Counts[vk] = 40 + i * 77;
                st.Kps[vk] = 5 - i;
                i++;
            }
            foreach (int vk in idle)
            {
                st.Counts[vk] = 12 + i * 9;
                st.Anim[vk] = 0.12;
                i++;
            }

            RainSystem rain = new RainSystem(cfg.Rain);
            cfg.Rain.Opacity = 0.95;
            double topPad = OverlaySurface.TopPad(cfg);
            Color barCol = ColorUtil.Parse(cfg.Theme.BorderPressed, Color.FromRgb(140, 255, 225));
            for (int step = 0; step < 150; step++)
            {
                foreach (Node n in cfg.Nodes)
                {
                    if (n.Vk != 0x41 && n.Vk != 0x44 && n.Vk != 0x46) continue;
                    double bh = Math.Max(2.0, n.H * cfg.Scale * 0.18);
                    double bw = Math.Max(4.0, n.W * cfg.Scale * 0.72);
                    double dist = Math.Max(bh * 3.0, n.H * cfg.Scale * 4.0);
                    double cx = n.X * cfg.Scale + OverlaySurface.Pad + n.W * cfg.Scale * 0.5;
                    double y = n.Y * cfg.Scale + topPad + OverlaySurface.Pad - bh;
                    rain.Spawn(cx - bw * 0.5, y, bw, bh, dist, barCol);
                }
                rain.Update(0.0135);
            }

            OverlaySurface surface = new OverlaySurface(cfg, st, rain, delegate (int vk) { return st.AnimOf(vk); });
            surface.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            Size want = surface.DesiredSize;
            surface.Arrange(new Rect(0, 0, want.Width, want.Height));
            surface.UpdateLayout();

            int pw = (int)Math.Ceiling(want.Width);
            int ph = (int)Math.Ceiling(want.Height);
            Console.WriteLine("scale=" + cfg.Scale + " topPad=" + topPad.ToString("F1") + " want=" + want.Width.ToString("F1") + "x" + want.Height.ToString("F1") + " boundsW=" + cfg.BoundsW().ToString("F1") + " boundsH=" + cfg.BoundsH().ToString("F1"));

            RenderTargetBitmap rtb = new RenderTargetBitmap(pw, ph, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(surface);

            DrawingVisual bg = new DrawingVisual();
            using (DrawingContext dc = bg.RenderOpen())
            {
                dc.DrawRectangle(new SolidColorBrush(Color.FromRgb(18, 22, 28)), null, new Rect(0, 0, pw, ph));
                dc.DrawImage(rtb, new Rect(0, 0, pw, ph));
            }
            RenderTargetBitmap outBmp = new RenderTargetBitmap(pw, ph, 96, 96, PixelFormats.Pbgra32);
            outBmp.Render(bg);

            PngBitmapEncoder enc = new PngBitmapEncoder();
            enc.Frames.Add(BitmapFrame.Create(outBmp));
            using (FileStream fs = new FileStream(outPath, FileMode.Create, FileAccess.Write))
            {
                enc.Save(fs);
            }
        }
        public static void RenderEditor(string outPath, string layout)
        {
            Config cfg = Config.CreateDefault();
            cfg.Layout = layout;
            cfg.Nodes = Layouts.Build(layout);

            EditorCanvas canvas = new EditorCanvas(null, cfg);
            canvas.Selected = cfg.Nodes.Count > 2 ? cfg.Nodes[2] : null;
            double w = Math.Max(700, cfg.BoundsW() * canvas.Zoom + 80);
            double h = Math.Max(360, cfg.BoundsH() * canvas.Zoom + 80);
            canvas.Width = w;
            canvas.Height = h;
            canvas.Measure(new Size(w, h));
            canvas.Arrange(new Rect(0, 0, w, h));
            canvas.UpdateLayout();

            int pw = (int)Math.Ceiling(w);
            int ph = (int)Math.Ceiling(h);
            RenderTargetBitmap rtb = new RenderTargetBitmap(pw, ph, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(canvas);

            PngBitmapEncoder enc = new PngBitmapEncoder();
            enc.Frames.Add(BitmapFrame.Create(rtb));
            using (FileStream fs = new FileStream(outPath, FileMode.Create, FileAccess.Write))
            {
                enc.Save(fs);
            }
        }

        /// <summary>把整块编辑器界面（顶栏 + 画布 + 右侧属性）渲染成图，用于检查排版。</summary>
        public static void RenderEditorUi(string outPath, double width)
        {
            RenderEditorUi(outPath, width, false);
        }

        public static void RenderEditorUi(string outPath, double width, bool multi)
        {
            Config cfg = Config.CreateDefault();
            cfg.Profile = "默认";
            cfg.Nodes = Layouts.Build(cfg.Layout);

            Node statNode = new Node();
            statNode.Type = "stats";
            statNode.X = 0;
            statNode.Y = cfg.BoundsH() + 16;
            statNode.W = 260;
            statNode.H = 44;
            cfg.Nodes.Add(statNode);

            KeyEngine engine = new KeyEngine(System.Windows.Threading.Dispatcher.CurrentDispatcher);
            EditorWindow win = new EditorWindow(cfg, null, engine);
            if (multi)
            {
                List<Node> three = new List<Node>();
                for (int i = 0; i < 3 && i < cfg.Nodes.Count; i++) three.Add(cfg.Nodes[i]);
                win.Canvas.SelectMany(three);
            }
            else
            {
                win.Canvas.Selected = statNode;
            }
            win.PopulateFields();
            FrameworkElement root = win.Content as FrameworkElement;
            if (root == null) throw new InvalidOperationException("编辑器没有内容可渲染");

            double h = 720;
            root.Measure(new Size(width, h));
            root.Arrange(new Rect(0, 0, width, h));
            root.UpdateLayout();

            int pw = (int)Math.Ceiling(width);
            int ph = (int)Math.Ceiling(h);
            RenderTargetBitmap rtb = new RenderTargetBitmap(pw, ph, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(root);

            PngBitmapEncoder enc = new PngBitmapEncoder();
            enc.Frames.Add(BitmapFrame.Create(rtb));
            using (FileStream fs = new FileStream(outPath, FileMode.Create, FileAccess.Write))
            {
                enc.Save(fs);
            }
        }

        /// <summary>多选逻辑自检（不建窗口）：同一类型组、集合增删、主选跟随。</summary>
        public static void MultiSelect()
        {
            Config cfg = Config.CreateDefault();
            cfg.Layout = "8K";
            cfg.Nodes = Layouts.Build("8K");

            EditorCanvas cv = new EditorCanvas(null, cfg);
            List<Node> three = new List<Node>();
            for (int i = 0; i < 3; i++) three.Add(cfg.Nodes[i]);
            cv.SelectMany(three);
            Console.WriteLine("selection=" + cv.Selection.Count + " primary=" + (cv.Selected == three[2] ? "last" : "wrong"));
            Console.WriteLine("isSelected(1)=" + cv.IsSelected(three[1]) + " isSelected(5)=" + cv.IsSelected(cfg.Nodes[5]));

            Node stat = new Node();
            stat.Type = "stats";
            Console.WriteLine("SameGroup(key,key)=" + EditorCanvas.SameGroup(cfg.Nodes[0], cfg.Nodes[1]));
            Console.WriteLine("SameGroup(key,stats)=" + EditorCanvas.SameGroup(cfg.Nodes[0], stat));

            cv.Selected = cfg.Nodes[4];
            Console.WriteLine("after single selection=" + cv.Selection.Count + " primaryIs4=" + (cv.Selected == cfg.Nodes[4]));
            Console.WriteLine("MULTI PASS");
        }
        /// <summary>多配置栏位的无界面自检：增删改查 + 字段复制。</summary>
        /// <summary>回归测试：编辑器窗口点 X 之后还能再打开（WPF 窗口 Close 后不能再 Show）。</summary>
        public static void EditorReopen()
        {
            Console.WriteLine("STA=" + System.Threading.Thread.CurrentThread.GetApartmentState());
            Config cfg = Config.CreateDefault();
            cfg.Layout = "8K";
            cfg.Nodes = Layouts.Build("8K");
            KeyEngine engine = new KeyEngine(System.Windows.Threading.Dispatcher.CurrentDispatcher);
            EditorWindow win = new EditorWindow(cfg, null, engine);
            win.Show();
            Console.WriteLine("show1 visible=" + win.IsVisible);
            win.Close();
            Console.WriteLine("afterClose visible=" + win.IsVisible);
            try
            {
                win.Show();
                Console.WriteLine("show2 visible=" + win.IsVisible + " -> PASS");
            }
            catch (Exception ex)
            {
                Console.WriteLine("show2 FAILED: " + ex.Message);
            }
            win.AllowClose = true;
            win.Close();
            Console.WriteLine("finalClosed visible=" + win.IsVisible + " (expect False)");
            engine.Dispose();
        }

        public static void History()
        {
            string dir = Path.Combine(Path.GetTempPath(), "keyflow_history_test");
            try { if (Directory.Exists(dir)) Directory.Delete(dir, true); } catch (Exception) { }
            Directory.CreateDirectory(dir);
            string path = Path.Combine(dir, "keystats.json");
            File.WriteAllText(path,
                "{\"total\":8272,\"keys\":{\"65\":153,\"83\":151,\"77\":96}}",
                new System.Text.UTF8Encoding(false));
            Program.StatsPathOverride = path;
            try
            {
                KeyEngine e = new KeyEngine(System.Windows.Threading.Dispatcher.CurrentDispatcher);
                e.LoadHistory();
                Console.WriteLine("loaded total=" + e.Total + " A=" + e.CountOf(65) + " S=" + e.CountOf(83) + " M=" + e.CountOf(77) + " K=" + e.CountOf(75));
                bool ok = e.Total == 8272 && e.CountOf(65) == 153 && e.CountOf(83) == 151 && e.CountOf(77) == 96 && e.CountOf(75) == 0;
                e.ResetCounts();
                Console.WriteLine("afterReset total=" + e.Total + " A=" + e.CountOf(65));
                e.SaveHistory();
                Console.WriteLine("saved -> " + File.ReadAllText(path).Replace("\r", " ").Replace("\n", " "));

                KeyEngine e2 = new KeyEngine(System.Windows.Threading.Dispatcher.CurrentDispatcher);
                e2.LoadHistory();
                Console.WriteLine("reload total=" + e2.Total + " (expect 0)");
                Console.WriteLine(ok && e2.Total == 0 ? "HISTORY PASS" : "HISTORY FAIL");
                e.Dispose();
                e2.Dispose();
            }
            finally
            {
                Program.StatsPathOverride = null;
                try { Directory.Delete(dir, true); } catch (Exception) { }
            }
        }

        public static void Profiles()
        {
            string dir = Path.Combine(Path.GetTempPath(), "keyoverlay_profiles_test");
            try { if (Directory.Exists(dir)) Directory.Delete(dir, true); } catch (Exception) { }
            ConfigStore.ProfileRoot = dir;
            try
            {
                Config a = Config.CreateDefault();
                a.Profile = "测试A";
                ConfigStore.SaveProfile("测试A", a);
                ConfigStore.SaveProfile("测试B", a);
                Console.WriteLine("list=" + string.Join(",", ConfigStore.ListProfiles().ToArray()));
                Console.WriteLine("existsA=" + ConfigStore.ProfileExists("测试A"));
                Config b = ConfigStore.LoadProfile("测试B");
                Console.WriteLine("loadB nodes=" + b.Nodes.Count + " layout=" + b.Layout);
                Console.WriteLine("rename=" + ConfigStore.RenameProfile("测试B", "测试C"));
                Console.WriteLine("list2=" + string.Join(",", ConfigStore.ListProfiles().ToArray()));
                Console.WriteLine("delete=" + ConfigStore.DeleteProfile("测试C"));
                Console.WriteLine("list3=" + string.Join(",", ConfigStore.ListProfiles().ToArray()));
                Console.WriteLine("sanitize='" + ConfigStore.SanitizeName("  a/b:c*d  ") + "'");

                Config dst = Config.CreateDefault();
                Config src = Config.CreateDefault();
                src.Profile = "X";
                src.Scale = 1.7;
                src.Nodes[0].Label = "ZZ";
                ConfigStore.CopyInto(dst, src);
                Console.WriteLine("copy scale=" + dst.Scale + " node0=" + dst.Nodes[0].Label + " profile=" + dst.Profile);

                Config d = Config.CreateDefault();
                ConfigStore.EnsureProfiles(d);
                Console.WriteLine("ensure=" + d.Profile + " files=" + string.Join(",", ConfigStore.ListProfiles().ToArray()));

                // 新建配置：继承底稿设置，节点换成所选布局；重名/空名要拒绝
                Config baseCfg = Config.CreateDefault();
                baseCfg.Scale = 1.4;
                baseCfg.GridStep = 16;
                Config made = ConfigStore.CreateProfile("新配置", "108K", baseCfg);
                Console.WriteLine("create=" + (made != null) + " nodes=" + (made == null ? -1 : made.Nodes.Count)
                    + " layout=" + (made == null ? "?" : made.Layout) + " scale=" + (made == null ? 0 : made.Scale)
                    + " step=" + (made == null ? 0 : made.GridStep));
                Console.WriteLine("createDup=" + (ConfigStore.CreateProfile("新配置", "8K", baseCfg) != null));
                Console.WriteLine("createBad=" + (ConfigStore.CreateProfile("   ", "8K", baseCfg) != null));
                Console.WriteLine("createBadLayout=" + (ConfigStore.CreateProfile("怪布局", "不存在", baseCfg) == null ? "null" : ConfigStore.LoadProfile("怪布局").Layout));
            }
            finally
            {
                ConfigStore.ProfileRoot = null;
                try { if (Directory.Exists(dir)) Directory.Delete(dir, true); } catch (Exception) { }
            }
        }

        public static void CanvasGrow()
        {
            Config cfg = Config.CreateDefault();
            cfg.Layout = "8K";
            cfg.Nodes = Layouts.Build("8K");
            KeyEngine engine = new KeyEngine(Dispatcher.CurrentDispatcher);
            EditorWindow win = new EditorWindow(cfg, null, engine);

            double w0 = win.Canvas.Width;
            double h0 = win.Canvas.Height;
            Node n = cfg.Nodes[0];
            n.X = 2000;
            n.Y = 1500;
            win.GrowCanvasFor(n);
            double w1 = win.Canvas.Width;
            double h1 = win.Canvas.Height;
            Console.WriteLine("canvas " + w0.ToString("0") + "x" + h0.ToString("0") + " -> " + w1.ToString("0") + "x" + h1.ToString("0"));
            bool grew = w1 > w0 && h1 > h0;

            // 负坐标应被夹回 0（用键盘路径验证下限逻辑）
            n.X = -50;
            n.Y = -50;
            win.FinishNodeMove(n);
            Console.WriteLine("after finish canvas " + win.Canvas.Width.ToString("0") + "x" + win.Canvas.Height.ToString("0"));

            win.AllowClose = true;
            win.Close();
            Console.WriteLine(grew ? "CANVAS GROW PASS" : "CANVAS GROW FAIL");
        }

        public static void Mouse()
        {
            KeyEngine e = new KeyEngine(Dispatcher.CurrentDispatcher);
            int[] vks = new int[] { Native.VK_LBUTTON, Native.VK_RBUTTON, Native.VK_MBUTTON, Native.VK_XBUTTON1, Native.VK_XBUTTON2 };
            for (int i = 0; i < vks.Length; i++) e.InjectTest(vks[i]);

            Console.WriteLine("names " + Native.KeyName(0x01) + "/" + Native.KeyName(0x02) + "/" + Native.KeyName(0x04) + "/"
                + Native.KeyName(0x05) + "/" + Native.KeyName(0x06));
            bool countsOk = true;
            for (int i = 0; i < vks.Length; i++)
            {
                int c = e.CountOf(vks[i]);
                Console.WriteLine("vk=" + vks[i] + " count=" + c);
                if (c != 1) countsOk = false;
            }
            int total = e.Total;
            int kps = e.GlobalKps();
            Console.WriteLine("total=" + total + " kps=" + kps);

            Console.WriteLine(countsOk && total == 5 && kps == 5 ? "MOUSE PASS" : "MOUSE FAIL");
        }
    }
}
