using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Text;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace KeyOverlay
{
    public class OverlayWindow : Window
    {
        private Config cfg;
        private KeyEngine engine;
        private RainSystem rain;
        private OverlaySurface surface;
        private double[] anim = new double[256];
        private DateTime lastFrame = DateTime.UtcNow;
        private DateTime lastActivity = DateTime.UtcNow;
        private bool interactive;
        private bool rendering;

        public OverlayWindow(Config c, KeyEngine e)
        {
            cfg = c;
            engine = e;
            rain = new RainSystem(cfg.Rain);

            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            Topmost = true;
            ShowInTaskbar = false;
            Title = "KeyFlow Overlay";
            ResizeMode = ResizeMode.NoResize;
            WindowStartupLocation = WindowStartupLocation.Manual;
            SnapsToDevicePixels = false;
            UseLayoutRounding = false;

            surface = new OverlaySurface(cfg, engine, rain, delegate (int vk) { return AnimOf(vk); });
            Content = surface;

            engine.KeyPressed += OnKeyPressed;
            SourceInitialized += OnSourceInitialized;
            Loaded += OnLoaded;
            Closed += OnClosed;
            MouseLeftButtonDown += OnOverlayMouseDown;
        }

        public Config ConfigRef
        {
            get { return cfg; }
        }

        public bool Interactive
        {
            get { return interactive; }
            set
            {
                interactive = value;
                ApplyClickThrough(!interactive);
            }
        }

        private void OnOverlayMouseDown(object sender, MouseButtonEventArgs e)
        {
            if (!interactive) return;
            try
            {
                DragMove();
                SavePosition();
            }
            catch (Exception) { }
        }

        private void OnSourceInitialized(object sender, EventArgs e)
        {
            ApplyClickThrough(!interactive);
            LogWindowInfo();
        }

        private void LogWindowInfo()
        {
            IntPtr hwnd = new WindowInteropHelper(this).Handle;
            if (hwnd == IntPtr.Zero) return;

            StringBuilder cls = new StringBuilder(256);
            Native.GetClassName(hwnd, cls, cls.Capacity);

            int ex = Native.GetWindowLong(hwnd, Native.GWL_EXSTYLE);
            uint affinity = 0;
            Native.GetWindowDisplayAffinity(hwnd, out affinity);
            Native.RECT r = new Native.RECT();
            Native.GetWindowRect(hwnd, out r);

            Program.Log("WINDOW title=" + Title + " class=" + cls.ToString()
                + " hwnd=0x" + hwnd.ToInt64().ToString("X")
                + " ex=0x" + ex.ToString("X8")
                + " affinity=" + affinity
                + " rect=" + r.Left + "," + r.Top + "," + (r.Right - r.Left) + "x" + (r.Bottom - r.Top));
        }

        private void OnLoaded(object sender, RoutedEventArgs e)
        {
            LayoutWindow();
            StartRendering();
        }

        private void OnClosed(object sender, EventArgs e)
        {
            StopRendering();
            engine.KeyPressed -= OnKeyPressed;
        }

        private void ApplyClickThrough(bool through)
        {
            IntPtr hwnd = new WindowInteropHelper(this).Handle;
            if (hwnd == IntPtr.Zero) return;
            int ex = Native.GetWindowLong(hwnd, Native.GWL_EXSTYLE);
            // 临时（H2b）：去掉 TOOLWINDOW，否则 OBS 的窗口列表会过滤掉这个窗口。
            // 副作用：Alt+Tab / 任务栏可能多出一项，验证完再决定去留。
            ex &= ~Native.WS_EX_TOOLWINDOW;
            if (through)
            {
                ex |= Native.WS_EX_TRANSPARENT | Native.WS_EX_NOACTIVATE;
            }
            else
            {
                ex &= ~(Native.WS_EX_TRANSPARENT | Native.WS_EX_NOACTIVATE);
            }
            Native.SetWindowLong(hwnd, Native.GWL_EXSTYLE, ex);
        }

        public void LayoutWindow()
        {
            double w = Math.Max(1, cfg.BoundsW() * cfg.Scale + 2 * OverlaySurface.Pad);
            double h = Math.Max(1, cfg.BoundsH() * cfg.Scale + 2 * OverlaySurface.Pad + OverlaySurface.TopPad(cfg));
            Width = w;
            Height = h;
            Opacity = cfg.Opacity;

            double x = cfg.WindowX;
            double y = cfg.WindowY;
            if (x == double.MinValue) x = (SystemParameters.PrimaryScreenWidth - w) / 2;
            if (y == double.MinValue) y = SystemParameters.WorkArea.Bottom - h - 8;

            // 防止配置里的旧坐标把窗口丢到屏幕外（拔掉副屏、改分辨率都会出现）
            double vl = SystemParameters.VirtualScreenLeft;
            double vt = SystemParameters.VirtualScreenTop;
            double vr = vl + SystemParameters.VirtualScreenWidth;
            double vb = vt + SystemParameters.VirtualScreenHeight;
            if (x > vr - 60 || x + w < vl + 60 || y > vb - 40 || y + h < vt + 40)
            {
                x = (SystemParameters.PrimaryScreenWidth - w) / 2;
                y = SystemParameters.WorkArea.Bottom - h - 8;
            }

            // 窗口比之前高了（键雨上升区）时，旧坐标会把按键顶到屏幕外面：强制整窗收回屏幕内
            double limitBottom = Math.Min(vb, SystemParameters.WorkArea.Bottom);
            if (y + h > limitBottom - 4) y = limitBottom - h - 4;
            if (y < vt + 4) y = vt + 4;
            if (x + w > vr - 4) x = vr - w - 4;
            if (x < vl + 4) x = vl + 4;

            Left = x;
            Top = y;

            surface.InvalidateVisual();
        }

        public void SavePosition()
        {
            cfg.WindowX = Left;
            cfg.WindowY = Top;
        }

        public void ReloadFromConfig()
        {
            rain.SetSettings(cfg.Rain);
            rain.Clear();
            Array.Clear(anim, 0, anim.Length);
            surface.ClearCaches();
            LayoutWindow();
            surface.InvalidateVisual();
        }

        public void SimulatePress(int vk)
        {
            OnKeyPressed(vk);
        }

        /// <summary>启动收尾：所有键同时亮一下（随后自然回落到未按下状态）。</summary>
        public void FlashAll()
        {
            foreach (Node n in cfg.Nodes)
            {
                if (n.Vk > 0 && n.Vk < 256) anim[n.Vk] = 1.0;
            }
        }

        private void OnKeyPressed(int vk)
        {
            if (vk < 0 || vk >= 256) return;
            anim[vk] = 1.0;
            lastActivity = DateTime.UtcNow;
            // T4：空闲停帧后，按键要把渲染叫起来
            if (!rendering) StartRendering();
        }

        private double[] emitAcc = new double[256];

        /// <summary>
        /// 按住按键时按固定间距补发横条，形成一条连续的长条；松开即停，已发出的继续上浮。
        /// </summary>
        private void EmitRain(double dt)
        {
            if (!cfg.Rain.Enabled) return;
            Color col = ColorUtil.Parse(cfg.Rain.Color, ColorUtil.Parse(cfg.Theme.BorderPressed, Color.FromRgb(140, 255, 225)));
            double topPad = OverlaySurface.TopPad(cfg);
            foreach (Node n in cfg.Nodes)
            {
                if (n.Vk <= 0) continue;
                if (!engine.IsDown(n.Vk))
                {
                    emitAcc[n.Vk] = 0;
                    continue;
                }
                double bh = Math.Max(2.0, n.H * cfg.Scale * 0.18);
                double bw = Math.Max(4.0, n.W * cfg.Scale * 0.72);
                double dist = Math.Max(bh * 3.0, n.H * cfg.Scale * 4.0);
                double life = cfg.Rain.Life > 0.05 ? cfg.Rain.Life : 1.0;
                double speed = dist / life;
                double interval = bh * 0.30 / speed;
                if (interval < 0.010) interval = 0.010;
                emitAcc[n.Vk] += dt;
                int guard = 0;
                while (emitAcc[n.Vk] >= interval && guard < 6)
                {
                    emitAcc[n.Vk] -= interval;
                    guard++;
                    double cx = n.X * cfg.Scale + OverlaySurface.Pad + n.W * cfg.Scale * 0.5;
                    double y = n.Y * cfg.Scale + topPad + OverlaySurface.Pad - bh;
                    rain.Spawn(cx - bw * 0.5, y, bw, bh, dist, col);
                }
                if (guard >= 6) emitAcc[n.Vk] = 0;
            }
        }

        private readonly System.Diagnostics.Stopwatch frameWatch = new System.Diagnostics.Stopwatch();
        private long statFrames;
        private double statMsSum;
        private double statMsMax;
        private DateTime statSince = DateTime.UtcNow;

        private void StartRendering()
        {
            if (rendering) return;
            rendering = true;
            lastFrame = DateTime.UtcNow;
            CompositionTarget.Rendering += OnFrame;
        }

        private void StopRendering()
        {
            if (!rendering) return;
            rendering = false;
            CompositionTarget.Rendering -= OnFrame;
        }

        private void OnFrame(object sender, EventArgs e)
        {
            DateTime now = DateTime.UtcNow;
            double dt = (now - lastFrame).TotalSeconds;
            if (dt <= 0) return;
            if (dt > 0.25) dt = 0.25;
            lastFrame = now;

            if (cfg.FrameStats) frameWatch.Restart();

            double k = Math.Min(1.0, dt * 16.0);
            for (int i = 0; i < 256; i++)
            {
                double target = engine.IsDown(i) ? 1.0 : 0.0;
                anim[i] += (target - anim[i]) * k;
                if (anim[i] < 0.002) anim[i] = 0;
            }
            rain.Update(dt);
            EmitRain(dt);
            engine.Prune();

            if (cfg.FrameStats)
            {
                frameWatch.Stop();
                LogFrameStats(now);
            }

            // T4（B3）：有动画/键流就跟着屏幕刷新率画，全部静止 1.5 秒后停掉渲染
            bool active = rain.Drops.Count > 0;
            if (!active)
            {
                for (int i = 0; i < 256; i++)
                {
                    if (anim[i] > 0.002) { active = true; break; }
                }
            }
            if (active) lastActivity = now;
            else if ((now - lastActivity).TotalSeconds > 1.5)
            {
                surface.InvalidateVisual();
                StopRendering();
                return;
            }

            surface.InvalidateVisual();
        }

        // T5：开启 frameStats 后每 5 秒写一行，用来对比优化前后
        private void LogFrameStats(DateTime now)
        {
            statFrames++;
            double handlerMs = frameWatch.Elapsed.TotalMilliseconds;
            statMsSum += handlerMs;
            if (handlerMs > statMsMax) statMsMax = handlerMs;

            double secs = (now - statSince).TotalSeconds;
            if (secs < 5.0 || statFrames <= 0) return;

            double fps = statFrames / secs;
            double avg = statMsSum / statFrames;
            Program.Log("FRAME fps=" + fps.ToString("F1")
                + " handlerAvg=" + avg.ToString("F2") + "ms"
                + " handlerMax=" + statMsMax.ToString("F2") + "ms"
                + " frames=" + statFrames
                + " keys=" + (cfg.Nodes != null ? cfg.Nodes.Count : 0));

            statFrames = 0;
            statMsSum = 0;
            statMsMax = 0;
            statSince = now;
        }

        public double AnimOf(int vk)
        {
            if (vk < 0 || vk >= 256) return 0;
            return anim[vk];
        }
    }

    public class OverlaySurface : FrameworkElement
    {
        public const double Pad = 12;

        // 按键上方留给“上浮横条”的额外高度：约 4 个键高 + 余量
        public static double TopPad(Config c)
        {
            if (c.Rain == null || !c.Rain.Enabled) return 0;
            double maxH = 0;
            foreach (Node n in c.Nodes)
            {
                if (n.H > maxH) maxH = n.H;
            }
            if (maxH <= 0) maxH = 64;
            return maxH * c.Scale * 4.0 + maxH * c.Scale * 0.30 + 8;
        }

        private Config cfg;
        private IKeyState keys;
        private RainSystem rain;
        private Func<int, double> animOf;
        private Dictionary<string, FormattedText> textCache = new Dictionary<string, FormattedText>();
        private Dictionary<string, BitmapImage> imageCache = new Dictionary<string, BitmapImage>();
        private static Typeface face = new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal);

        public OverlaySurface(Config c, IKeyState e, RainSystem r, Func<int, double> anim)
        {
            cfg = c;
            keys = e;
            rain = r;
            animOf = anim;
            IsHitTestVisible = false;
            SnapsToDevicePixels = false;
        }

        public void ClearCaches()
        {
            textCache.Clear();
            imageCache.Clear();
        }

        public static double PixelsPerDip(Visual v)
        {
            try
            {
                return VisualTreeHelper.GetDpi(v).PixelsPerDip;
            }
            catch (Exception) { return 1.0; }
        }

        private FormattedText BuildText(string s, double size, Brush brush, double maxWidth)
        {
            string key = s + "|" + size.ToString("F2") + "|" + ((SolidColorBrush)brush).Color.ToString() + "|" + maxWidth.ToString("F1");
            FormattedText ft;
            if (textCache.TryGetValue(key, out ft)) return ft;
            if (textCache.Count > 1200) textCache.Clear();
            ft = new FormattedText(s, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, face, size, brush, PixelsPerDip(this));
            textCache[key] = ft;
            return ft;
        }

        private FormattedText GetCenteredText(string s, double size, Brush brush, double maxWidth)
        {
            FormattedText ft = BuildText(s, size, brush, maxWidth);
            if (ft.Width > maxWidth && ft.Width > 0 && size > 4)
            {
                double shrunk = size * (maxWidth / ft.Width) * 0.97;
                if (shrunk < 4) shrunk = 4;
                ft = BuildText(s, shrunk, brush, maxWidth);
            }
            ft.MaxTextWidth = Math.Max(1.0, maxWidth);
            ft.TextAlignment = TextAlignment.Center;
            ft.Trimming = TextTrimming.CharacterEllipsis;
            return ft;
        }

        private BitmapImage LoadImage(string path)
        {
            if (string.IsNullOrEmpty(path)) return null;
            BitmapImage bmp;
            if (imageCache.TryGetValue(path, out bmp)) return bmp;
            try
            {
                string full = path;
                if (!System.IO.Path.IsPathRooted(full))
                    full = System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, path);
                bmp = new BitmapImage();
                bmp.BeginInit();
                bmp.CacheOption = BitmapCacheOption.OnLoad;
                bmp.UriSource = new Uri(full, UriKind.Absolute);
                bmp.EndInit();
                bmp.Freeze();
            }
            catch (Exception)
            {
                bmp = null;
            }
            imageCache[path] = bmp;
            return bmp;
        }

        protected override Size MeasureOverride(Size availableSize)
        {
            return new Size(cfg.BoundsW() * cfg.Scale + 2 * Pad, cfg.BoundsH() * cfg.Scale + 2 * Pad + TopPad(cfg));
        }

        private FormattedText MakeText(string s, double size, Brush brush)
        {
            return new FormattedText(s, CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
                face, size, brush, PixelsPerDip(this));
        }

        /// <summary>统计条：整体 KPS │ 总按键数（统计全部按键，不只是摆在布局里的）。</summary>
        private void DrawStats(DrawingContext dc, Node n, Rect rect, double radius, double scale,
            Theme th, Color cBg, Color cBorder, Color cText, Color cCount)
        {
            Color bg = ColorUtil.Parse(n.Bg, cBg);
            Color bc = ColorUtil.Parse(n.Border, cBorder);
            Pen pen = new Pen(ColorUtil.BrushOf(bc), Math.Max(1.0, scale));
            pen.Freeze();
            dc.DrawRoundedRectangle(ColorUtil.BrushOf(bg), pen, rect, radius, radius);

            double padx = 6 * scale;
            double avail = Math.Max(8.0, rect.Width - padx * 2);
            double fs = n.Font > 0 ? n.Font * scale : rect.Height * 0.34;
            if (fs < 5) fs = 5;

            Color kc = ColorUtil.Parse(n.TextColor, cText);
            Color tc = ColorUtil.Parse(n.CountColor, cCount);
            double gap = Math.Max(4.0, 9 * scale);

            for (int attempt = 0; attempt < 3; attempt++)
            {
                FormattedText fPre = string.IsNullOrEmpty(n.Prefix) ? null : MakeText(n.Prefix, fs, ColorUtil.BrushOf(kc));
                FormattedText fL = n.ShowStatsKps ? MakeText("KPS " + keys.GlobalKps().ToString(), fs, ColorUtil.BrushOf(kc)) : null;
                FormattedText fR = n.ShowStatsTotal ? MakeText("Total " + keys.Total.ToString(), fs, ColorUtil.BrushOf(tc)) : null;
                bool both = fL != null && fR != null;
                FormattedText fDiv = both ? MakeText("│", fs, ColorUtil.BrushOf(ColorUtil.Lerp(cText, bg, 0.55))) : null;

                double w = 0;
                if (fPre != null) w += fPre.Width + gap;
                if (fL != null) w += fL.Width;
                if (both) w += gap + fDiv.Width + gap;
                if (fR != null) w += fR.Width;

                if (w > avail && fs > 6)
                {
                    fs = Math.Max(6.0, fs * (avail / w) * 0.97);
                    continue;
                }

                double hh = 0;
                if (fPre != null && fPre.Height > hh) hh = fPre.Height;
                if (fL != null && fL.Height > hh) hh = fL.Height;
                if (fR != null && fR.Height > hh) hh = fR.Height;

                double x = rect.X + (rect.Width - w) / 2;
                double y = rect.Y + (rect.Height - hh) / 2;

                if (fPre != null) { dc.DrawText(fPre, new Point(x, y)); x += fPre.Width + gap; }
                if (fL != null) { dc.DrawText(fL, new Point(x, y)); x += fL.Width; }
                if (both)
                {
                    x += gap;
                    dc.DrawText(fDiv, new Point(x, y));
                    x += fDiv.Width + gap;
                }
                if (fR != null) dc.DrawText(fR, new Point(x, y));
                return;
            }
        }

        protected override void OnRender(DrawingContext dc)
        {
            base.OnRender(dc);
            double scale = cfg.Scale;
            Theme th = cfg.Theme;
            Color cBg = ColorUtil.Parse(th.Bg, Color.FromArgb(184, 26, 31, 38));
            Color cBgP = ColorUtil.Parse(th.BgPressed, Color.FromRgb(56, 225, 176));
            Color cBorder = ColorUtil.Parse(th.Border, Color.FromArgb(51, 255, 255, 255));
            Color cBorderP = ColorUtil.Parse(th.BorderPressed, Color.FromRgb(140, 255, 225));
            Color cText = ColorUtil.Parse(th.Text, Colors.White);
            Color cTextP = ColorUtil.Parse(th.TextPressed, Color.FromRgb(8, 20, 15));
            Color cCount = ColorUtil.Parse(th.Count, Color.FromRgb(169, 183, 198));

            double topPad = TopPad(cfg);
            foreach (Node n in cfg.Nodes)
            {
                double a = animOf(n.Vk);
                Rect rect = new Rect(n.X * scale + Pad, n.Y * scale + topPad + Pad, n.W * scale, n.H * scale);
                double radius = (n.Radius >= 0 ? n.Radius : th.Radius) * scale;
                if (radius < 0) radius = 0;
                if (radius > rect.Width / 2) radius = rect.Width / 2;
                if (radius > rect.Height / 2) radius = rect.Height / 2;

                Color bg = ColorUtil.Lerp(ColorUtil.Parse(n.Bg, cBg), ColorUtil.Parse(n.BgPressed, cBgP), a);
                Color bc = ColorUtil.Lerp(ColorUtil.Parse(n.Border, cBorder), ColorUtil.Parse(n.BorderPressed, cBorderP), a);
                Pen pen = new Pen(ColorUtil.BrushOf(bc), Math.Max(1.0, scale));
                pen.Freeze();

                if (n.Type == "stats")
                {
                    DrawStats(dc, n, rect, radius, scale, th, cBg, cBorder, cText, cCount);
                    continue;
                }

                bool hasImage = !string.IsNullOrEmpty(n.Image);
                if (hasImage)
                {
                    BitmapImage img = LoadImage(keys.IsDown(n.Vk) && !string.IsNullOrEmpty(n.ImagePressed) ? n.ImagePressed : n.Image);
                    if (img != null) dc.DrawImage(img, rect);
                    else hasImage = false;
                }
                if (!hasImage)
                {
                    dc.DrawRoundedRectangle(ColorUtil.BrushOf(bg), pen, rect, radius, radius);
                }

                bool showCount = n.ShowCount && n.Type == "key";
                double innerW = Math.Max(1.0, rect.Width - 6 * scale);

                string label = n.Label;
                if (!string.IsNullOrEmpty(label))
                {
                    double fs = n.Font > 0 ? n.Font * scale : Math.Min(rect.Width, rect.Height) * th.FontScale * (showCount ? 0.62 : 1.0);
                    if (fs < 4) fs = 4;
                    Brush tb = ColorUtil.BrushOf(ColorUtil.Lerp(ColorUtil.Parse(n.TextColor, cText), ColorUtil.Parse(n.TextPressed, cTextP), a));
                    FormattedText ft = GetCenteredText(label, fs, tb, innerW);
                    double avail = showCount ? rect.Height * 0.70 : rect.Height;
                    double ty = rect.Y + (avail - ft.Height) / 2;
                    if (ty < rect.Y + 1) ty = rect.Y + 1;
                    dc.DrawText(ft, new Point(rect.X + 3 * scale, ty));
                }

                if (showCount)
                {
                    int count = keys.CountOf(n.Vk);
                    if (count > 0)
                    {
                        double cs = Math.Max(7.0, Math.Min(rect.Height * 0.26, rect.Width * 0.30)) * scale;
                        Brush cb = ColorUtil.BrushOf(ColorUtil.Lerp(ColorUtil.Parse(n.CountColor, cCount), ColorUtil.Parse(n.TextPressed, cTextP), a));
                        FormattedText ct = GetCenteredText(count.ToString(), cs, cb, innerW);
                        double cy = rect.Bottom - ct.Height;
                        dc.DrawText(ct, new Point(rect.X + 3 * scale, cy));
                    }
                }


            }

            if (rain.Drops.Count > 0)
            {
                // 整体套一层自上而下淡出的蒙版：比逐条改透明度更平滑（不会出现叠加条纹）
                double maxH = 0;
                foreach (Node n in cfg.Nodes) if (n.H > maxH) maxH = n.H;
                if (maxH <= 0) maxH = 64;
                double rainTop = Pad + topPad - maxH * scale * 4.0 - 24;
                double rainBottom = Pad + topPad;
                double op = Math.Max(0.0, Math.Min(1.0, cfg.Rain.Opacity));
                byte full = (byte)(255 * op);
                GradientStopCollection stops = new GradientStopCollection();
                stops.Add(new GradientStop(Color.FromArgb(0, 255, 255, 255), 0.0));
                stops.Add(new GradientStop(Color.FromArgb((byte)(full * 0.45), 255, 255, 255), 0.10));
                stops.Add(new GradientStop(Color.FromArgb(full, 255, 255, 255), 0.26));
                stops.Add(new GradientStop(Color.FromArgb(full, 255, 255, 255), 1.0));
                LinearGradientBrush mask = new LinearGradientBrush(stops, new Point(0, rainTop), new Point(0, rainBottom));
                mask.MappingMode = BrushMappingMode.Absolute;
                mask.Freeze();
                dc.PushOpacityMask(mask);
                foreach (Drop d in rain.Drops)
                {
                    double r = d.H / 2.0;
                    dc.DrawRoundedRectangle(ColorUtil.BrushOf(d.Color), null, new Rect(d.X, d.Y, d.W, d.H), r, r);
                }
                dc.Pop();
            }
        }
    }
}
