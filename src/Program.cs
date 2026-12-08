using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Security.Principal;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using WinForms = System.Windows.Forms;

namespace KeyOverlay
{
    internal static class Program
    {
        private static TrayIcon tray;
        private static HandleWindow handle;
        private static IntPtr trayHandle;
        private static System.Drawing.Bitmap trayBitmap;
        private static System.Windows.Controls.ContextMenu trayMenu;

        /// <summary>现画一个键帽图标，免得和系统默认图标混在一起（也方便在 ^ 溢出区里认出来）。</summary>
        private static IntPtr MakeTrayIcon()
        {
            System.Drawing.Bitmap bmp = new System.Drawing.Bitmap(32, 32);
            using (System.Drawing.Graphics g = System.Drawing.Graphics.FromImage(bmp))
            {
                g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                g.Clear(System.Drawing.Color.Transparent);
                System.Drawing.Drawing2D.GraphicsPath path = new System.Drawing.Drawing2D.GraphicsPath();
                int m = 3;
                int r = 9;
                path.AddArc(m, m, r, r, 180, 90);
                path.AddArc(32 - m - r, m, r, r, 270, 90);
                path.AddArc(32 - m - r, 32 - m - r, r, r, 0, 90);
                path.AddArc(m, 32 - m - r, r, r, 90, 90);
                path.CloseFigure();
                using (System.Drawing.SolidBrush bg = new System.Drawing.SolidBrush(System.Drawing.Color.FromArgb(56, 225, 176)))
                using (System.Drawing.Pen edge = new System.Drawing.Pen(System.Drawing.Color.FromArgb(20, 60, 45), 2f))
                {
                    g.FillPath(bg, path);
                    g.DrawPath(edge, path);
                }
                using (System.Drawing.Font f = new System.Drawing.Font("Segoe UI", 14f, System.Drawing.FontStyle.Bold, System.Drawing.GraphicsUnit.Pixel))
                using (System.Drawing.SolidBrush fg = new System.Drawing.SolidBrush(System.Drawing.Color.FromArgb(8, 20, 15)))
                using (System.Drawing.StringFormat sf = new System.Drawing.StringFormat())
                {
                    sf.Alignment = System.Drawing.StringAlignment.Center;
                    sf.LineAlignment = System.Drawing.StringAlignment.Center;
                    g.DrawString("K", f, fg, new System.Drawing.RectangleF(0, 1, 32, 30), sf);
                }
            }
            trayBitmap = bmp;
            trayHandle = bmp.GetHicon();
            return trayHandle;
        }
        private static HwndSource hotkeySource;
        private static KeyEngine engine;
        private static App app;
        private static System.Threading.Mutex instanceMutex;

        public static string LogPath
        {
            get { return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "keyflow.log"); }
        }

        public static string StatsPathOverride;

        public static string StatsPath
        {
            get
            {
                if (!string.IsNullOrEmpty(StatsPathOverride)) return StatsPathOverride;
                return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "keystats.json");
            }
        }

        public static bool ConfirmClear(string what)
        {
            return MessageBox.Show("确定要" + what + "吗？" + Environment.NewLine + Environment.NewLine +
                                   "这会连历史累计一起清空，清完无法恢复。",
                                   "KeyFlow", MessageBoxButton.OKCancel, MessageBoxImage.Warning) == MessageBoxResult.OK;
        }

        public static void Log(string msg)
        {
            try
            {
                File.AppendAllText(LogPath, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff") + "  " + msg + Environment.NewLine);
            }
            catch (Exception) { }
        }

        [STAThread]
        public static void Main(string[] args)
        {
            if (args.Length >= 2 && args[0] == "--render")
            {
                SelfTest.Render(args[1], args.Length >= 3 ? args[2] : "8K");
                return;
            }
            if (args.Length >= 2 && args[0] == "--render-editor")
            {
                SelfTest.RenderEditor(args[1], args.Length >= 3 ? args[2] : "8K");
                return;
            }
            if (args.Length >= 2 && args[0] == "--render-ui")
            {
                double rw = 1180;
                if (args.Length >= 3) double.TryParse(args[2], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out rw);
                bool multi = args.Length >= 4 && args[3] == "multi";
                SelfTest.RenderEditorUi(args[1], rw, multi);
                return;
            }
if (args.Length >= 1 && args[0] == "--selftest-multi")
            {
                SelfTest.MultiSelect();
                return;
            }
            if (args.Length >= 1 && args[0] == "--selftest-canvas")
            {
                SelfTest.CanvasGrow();
                return;
            }
            if (args.Length >= 1 && args[0] == "--selftest-reopen")
            {
                SelfTest.EditorReopen();
                return;
            }
            if (args.Length >= 1 && args[0] == "--selftest-history")
            {
                SelfTest.History();
                return;
            }
            if (args.Length >= 1 && args[0] == "--selftest-profiles")
            {
                SelfTest.Profiles();
                return;
            }
            if (args.Length >= 1 && args[0] == "--selftest-mouse")
            {
                SelfTest.Mouse();
                return;
            }

            bool created;
            instanceMutex = new System.Threading.Mutex(true, "Local\\KeyFlow.SingleInstance", out created);
            if (!created)
            {
                Log("已有实例在运行，本次启动直接退出（避免两个悬浮窗叠在一起）。");
                TryToastExisting();
                return;
            }

            // 过渡期保护：旧版 KeyOverlay.exe 可能还在跑（它用的是旧互斥体名），
            // 同时开两个会重复挂键盘钩子、叠出两套悬浮窗，所以检测到就提醒并退出。
            bool legacyRunning = false;
            try
            {
                System.Threading.Mutex legacy = System.Threading.Mutex.OpenExisting("Local\\KeyOverlay.SingleInstance");
                legacyRunning = true;
                legacy.Dispose();
            }
            catch (Exception) { legacyRunning = false; }
            if (legacyRunning)
            {
                Log("检测到旧版 KeyOverlay.exe 还在运行，本次启动退出。请先在旧版按 Ctrl+Alt+Q 退出，再启动 KeyFlow。");
                TryToastLegacy();
                return;
            }

            AppDomain.CurrentDomain.UnhandledException += delegate (object s, UnhandledExceptionEventArgs ea)
            {
                LogCrash(ea.ExceptionObject as Exception);
            };

            try
            {
                Log("=== 启动 === exe=" + System.Reflection.Assembly.GetExecutingAssembly().Location);
                Log("管理员权限: " + IsElevated() + "（非管理员时，前台是提权窗口的按键收不到）");
                Start(args);
            }
            catch (Exception ex)
            {
                LogCrash(ex);
                throw;
            }
            finally
            {
                try { instanceMutex.ReleaseMutex(); } catch (Exception) { }
            }
        }

        public static bool IsElevated()
        {
            try
            {
                WindowsIdentity id = WindowsIdentity.GetCurrent();
                WindowsPrincipal pr = new WindowsPrincipal(id);
                return pr.IsInRole(WindowsBuiltInRole.Administrator);
            }
            catch (Exception) { return false; }
        }

        /// <summary>没提权时手动重启到管理员（前台是提权程序时低权限钩子收不到键）。</summary>
        private static void RestartAsAdmin(OverlayWindow overlay, EditorWindow editor)
        {
            try
            {
                Shutdown(overlay, editor);
                System.Diagnostics.ProcessStartInfo si = new System.Diagnostics.ProcessStartInfo();
                si.FileName = System.Reflection.Assembly.GetExecutingAssembly().Location;
                si.UseShellExecute = true;
                si.Verb = "runas";
                System.Diagnostics.Process.Start(si);
            }
            catch (Exception ex) { Log("以管理员重启失败: " + ex.Message); }
        }

        private static void TryToastExisting()
        {
            Log("（第二个实例）请用已在运行的窗口：Ctrl+Alt+K 编辑器，Ctrl+Alt+Q 退出。");
        }

        private static void TryToastLegacy()
        {
            Log("（旧版占用）请先在旧版 KeyOverlay 上按 Ctrl+Alt+Q 退出，再双击 KeyFlow.exe。");
        }

        /// <summary>把某个配置加载进当前运行实例（先存当前配置，避免丢改动）。</summary>
        private static void SwitchProfile(OverlayWindow overlay, EditorWindow editor, string name)
        {
            try
            {
                if (string.IsNullOrEmpty(name)) return;
                Config cur = overlay.ConfigRef;
                if (!string.IsNullOrEmpty(cur.Profile) && cur.Profile != name)
                {
                    overlay.SavePosition();
                    ConfigStore.SaveProfile(cur.Profile, cur);
                }
                Config loaded = ConfigStore.LoadProfile(name);
                ConfigStore.CopyInto(cur, loaded);
                cur.Profile = name;
                overlay.ReloadFromConfig();
                ConfigStore.Save(ConfigStore.DefaultPath, cur);
                if (editor != null) editor.RefreshProfiles();
                Log("已切换配置: " + name);
            }
            catch (Exception ex) { Log("切换配置失败: " + ex.Message); }
        }

        /// <summary>托盘/悬浮窗共用的右键菜单。</summary>
        private static void ShowMenu(OverlayWindow overlay, EditorWindow editor)
        {
            if (trayMenu != null) { trayMenu.IsOpen = false; }
            System.Windows.Controls.ContextMenu cm = new System.Windows.Controls.ContextMenu();
            System.Windows.Controls.MenuItem miEditor = new System.Windows.Controls.MenuItem();
            miEditor.Header = "打开编辑器 (Ctrl+Alt+K)";
            miEditor.Click += delegate { ShowEditor(editor); };
            cm.Items.Add(miEditor);
            System.Windows.Controls.MenuItem miToggle = new System.Windows.Controls.MenuItem();
            miToggle.Header = "显示 / 隐藏悬浮窗 (Ctrl+Alt+H)";
            miToggle.Click += delegate { ToggleOverlay(overlay); };
            cm.Items.Add(miToggle);
            System.Windows.Controls.MenuItem miReset = new System.Windows.Controls.MenuItem();
            miReset.Header = "清零计数（含历史）";
            miReset.Click += delegate
            {
                if (engine == null) return;
                if (!ConfirmClear("把计数清零")) return;
                engine.ResetCounts();
                engine.SaveHistory();
                Log("计数已清零（含历史），已写入 keystats.json");
            };
            cm.Items.Add(miReset);

            System.Windows.Controls.MenuItem miProf = new System.Windows.Controls.MenuItem();
            miProf.Header = "配置";
            List<string> profiles = ConfigStore.ListProfiles();
            foreach (string name in profiles)
            {
                string nm = name;
                System.Windows.Controls.MenuItem it = new System.Windows.Controls.MenuItem();
                it.Header = (overlay.ConfigRef.Profile == name ? "✔ " : "") + name;
                it.Click += delegate { SwitchProfile(overlay, editor, nm); };
                miProf.Items.Add(it);
            }
            if (miProf.Items.Count == 0)
            {
                System.Windows.Controls.MenuItem none = new System.Windows.Controls.MenuItem();
                none.Header = "（还没有保存的配置）";
                none.IsEnabled = false;
                miProf.Items.Add(none);
            }
            cm.Items.Add(miProf);
            if (!IsElevated())
            {
                cm.Items.Add(new System.Windows.Controls.Separator());
                System.Windows.Controls.MenuItem miAdmin = new System.Windows.Controls.MenuItem();
                miAdmin.Header = "以管理员身份重启（当前收不到提权窗口的按键）";
                miAdmin.Click += delegate { RestartAsAdmin(overlay, editor); };
                cm.Items.Add(miAdmin);
            }
            cm.Items.Add(new System.Windows.Controls.Separator());
            System.Windows.Controls.MenuItem miExit = new System.Windows.Controls.MenuItem();
            miExit.Header = "退出KeyFlow (Ctrl+Alt+Q)";
            miExit.Click += delegate { Shutdown(overlay, editor); };
            cm.Items.Add(miExit);
            cm.Placement = System.Windows.Controls.Primitives.PlacementMode.MousePoint;
            trayMenu = cm;
            cm.IsOpen = true;
        }

        private static void Start(string[] args)
        {
            bool migrated = ConfigStore.MigrateLegacyConfig();
            if (migrated) Log("已把旧配置文件 keyoverlay.json 重命名为 keyflow.json");
            Config cfg = ConfigStore.Load(ConfigStore.DefaultPath);
            Log("配置: " + ConfigStore.DefaultPath + " 布局=" + cfg.Layout + " 节点数=" + cfg.Nodes.Count + " 缩放=" + cfg.Scale);
            ConfigStore.EnsureProfiles(cfg);
            Log("配置栏位: " + ConfigStore.ListProfiles().Count + " 个，当前=" + cfg.Profile);

            app = new App();
            app.DispatcherUnhandledException += delegate (object s, DispatcherUnhandledExceptionEventArgs ea)
            {
                LogCrash(ea.Exception);
                ea.Handled = true;
            };
            app.ShutdownMode = ShutdownMode.OnExplicitShutdown;
            app.InitializeComponent();

            engine = new KeyEngine(Dispatcher.CurrentDispatcher);
            engine.LoadHistory();

            OverlayWindow overlay = new OverlayWindow(cfg, engine);
            overlay.Show();
            Log("悬浮窗: " + (int)overlay.Left + "," + (int)overlay.Top + " " + (int)overlay.Width + "x" + (int)overlay.Height);

            EditorWindow editor = new EditorWindow(cfg, overlay, engine);
            EditorWindow.ExitHandler = delegate { Shutdown(overlay, editor); };

            handle = new HandleWindow(overlay);
            handle.Show();
            handle.Clicked += delegate { ShowMenu(overlay, editor); };
            handle.RightClicked += delegate { ShowMenu(overlay, editor); };
            handle.Follow();
            Log("屏幕控制点已显示（点它=菜单，拖动它=移动悬浮窗）");

            tray = new TrayIcon(MakeTrayIcon(), "KeyFlow — 按键悬浮窗");
            tray.LeftClick += delegate { ShowEditor(editor); };
            tray.RightClick += delegate { ShowMenu(overlay, editor); };
            bool trayOk = tray.Add();
            Log("托盘注册: ok=" + trayOk + " err=" + tray.LastError);
            if (trayOk)
            {
                int tl, tt, tw, th;
                if (tray.TryGetRect(out tl, out tt, out tw, out th))
                    Log("托盘图标屏幕位置: " + tl + "," + tt + " " + tw + "x" + th);
                else
                    Log("托盘已注册但取不到位置（多半被收进 ^ 溢出区）");
            }
            else
            {
                Log("托盘注册失败：热键仍然可用（Ctrl+Alt+K 编辑器 / Ctrl+Alt+H 显示隐藏 / Ctrl+Alt+Q 退出）");
            }

            if (cfg.BootFlash) BootFlash(overlay, cfg);
            else Log("启动动画已关闭（bootFlash=false）");

            SetupHotkeys(overlay, editor);
            engine.Start();
            Log("键盘钩子已启动");

            if (Array.IndexOf(args, "--demo") >= 0) StartDemo(cfg, engine);

            app.Run();
            Log("=== 退出 ===");
        }

        private static DispatcherTimer bootTimer;

        /// <summary>
        /// 启动动画：整排从左往右快速扫过，扫完整排同亮一下收尾（全程约 0.3 秒）。
        /// 键多时一次点亮一组，保证时长不随布局变大而变长。
        /// </summary>
        private static void BootFlash(OverlayWindow overlay, Config cfg)
        {
            int count = cfg.Nodes.Count;
            if (count == 0) return;
            int steps = Math.Min(count, 12);
            int chunk = (count + steps - 1) / steps;
            int i = 0;
            bootTimer = new DispatcherTimer();
            bootTimer.Interval = TimeSpan.FromMilliseconds(300.0 / steps);
            bootTimer.Tick += delegate
            {
                try
                {
                    if (i < steps)
                    {
                        int from = i * chunk;
                        int to = Math.Min(count, from + chunk);
                        for (int k = from; k < to; k++) overlay.SimulatePress(cfg.Nodes[k].Vk);
                        i++;
                        return;
                    }
                    bootTimer.Stop();
                    overlay.FlashAll();
                }
                catch (Exception ex)
                {
                    Log("启动动画异常: " + ex.Message);
                    bootTimer.Stop();
                }
            };

            // 等第一帧真正画出来再开始，避免布局大时动画在窗口可见前就扫完了
            EventHandler once = null;
            once = delegate
            {
                CompositionTarget.Rendering -= once;
                bootTimer.Start();
                Log("启动动画: " + steps + " 步 × " + chunk + " 键");
            };
            CompositionTarget.Rendering += once;
        }

        private static void StartDemo(Config cfg, KeyEngine engine)
        {
            Random rng = new Random();
            DispatcherTimer t = new DispatcherTimer();
            t.Interval = TimeSpan.FromMilliseconds(320);
            t.Tick += delegate
            {
                if (cfg.Nodes.Count == 0) return;
                Node n = cfg.Nodes[rng.Next(cfg.Nodes.Count)];
                engine.InjectTest(n.Vk);
            };
            t.Start();
        }

        private static void LogCrash(Exception ex)
        {
            try
            {
                string p = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "crash.log");
                string body = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + Environment.NewLine +
                              (ex == null ? "unknown" : ex.ToString()) + Environment.NewLine + Environment.NewLine;
                File.AppendAllText(p, body);
                Log("异常: " + (ex == null ? "unknown" : ex.Message));
            }
            catch (Exception) { }
        }

        private static void ShowEditor(EditorWindow editor)
        {
            if (editor == null) return;
            try
            {
                if (!editor.IsVisible) editor.Show();
                if (editor.WindowState == WindowState.Minimized) editor.WindowState = WindowState.Normal;
                editor.Activate();
            }
            catch (Exception ex) { Log("打开编辑器失败: " + ex.Message); }
        }

        private static void ToggleOverlay(OverlayWindow overlay)
        {
            overlay.Visibility = overlay.IsVisible ? Visibility.Hidden : Visibility.Visible;
            Log("悬浮窗 -> " + (overlay.IsVisible ? "显示" : "隐藏"));
        }

        private static void SetupHotkeys(OverlayWindow overlay, EditorWindow editor)
        {
            HwndSourceParameters p = new HwndSourceParameters("KeyFlowHotkey");
            p.Width = 0;
            p.Height = 0;
            p.WindowStyle = 0;
            p.ParentWindow = new IntPtr(-3);
            hotkeySource = new HwndSource(p);
            hotkeySource.AddHook(HotkeyHook);
            bool k = Native.RegisterHotKey(hotkeySource.Handle, 1, Native.MOD_CONTROL | Native.MOD_ALT, 0x4B);
            bool h = Native.RegisterHotKey(hotkeySource.Handle, 2, Native.MOD_CONTROL | Native.MOD_ALT, 0x48);
            bool q = Native.RegisterHotKey(hotkeySource.Handle, 3, Native.MOD_CONTROL | Native.MOD_ALT, 0x51);
            Log("热键注册: Ctrl+Alt+K=" + k + " Ctrl+Alt+H=" + h + " Ctrl+Alt+Q=" + q);
        }

        private static IntPtr HotkeyHook(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (msg == 0x0312)
            {
                int id = wParam.ToInt32();
                Log("热键 id=" + id);
                if (id == 1)
                {
                    foreach (Window w in System.Windows.Application.Current.Windows)
                    {
                        EditorWindow e = w as EditorWindow;
                        if (e != null) { ShowEditor(e); handled = true; return IntPtr.Zero; }
                    }
                }
                else if (id == 2)
                {
                    foreach (Window w in System.Windows.Application.Current.Windows)
                    {
                        OverlayWindow o = w as OverlayWindow;
                        if (o != null) { ToggleOverlay(o); handled = true; return IntPtr.Zero; }
                    }
                }
                else if (id == 3)
                {
                    foreach (Window w in System.Windows.Application.Current.Windows)
                    {
                        OverlayWindow o = w as OverlayWindow;
                        EditorWindow e = w as EditorWindow;
                        if (o != null && e != null) { Shutdown(o, e); handled = true; return IntPtr.Zero; }
                    }
                }
            }
            return IntPtr.Zero;
        }

        private static void Shutdown(OverlayWindow overlay, EditorWindow editor)
        {
            try
            {
                overlay.SavePosition();
                ConfigStore.Save(ConfigStore.DefaultPath, overlay.ConfigRef);
                if (engine != null) engine.SaveHistory();
                Log("配置与历史计数已保存，退出");
            }
            catch (Exception ex) { LogCrash(ex); }
            if (hotkeySource != null)
            {
                Native.UnregisterHotKey(hotkeySource.Handle, 1);
                Native.UnregisterHotKey(hotkeySource.Handle, 2);
                Native.UnregisterHotKey(hotkeySource.Handle, 3);
                hotkeySource.Dispose();
            }
            if (engine != null) engine.Stop();
            if (handle != null) { handle.Close(); handle = null; }
            if (tray != null) { tray.Dispose(); tray = null; }
            if (trayHandle != IntPtr.Zero) { Native.DestroyIcon(trayHandle); trayHandle = IntPtr.Zero; }
            if (trayBitmap != null) { trayBitmap.Dispose(); trayBitmap = null; }
            if (editor != null) editor.AllowClose = true;
            app.Shutdown();
        }
    }

    public class App : Application
    {
        public void InitializeComponent()
        {
        }
    }
}
