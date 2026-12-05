using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Threading;

namespace KeyOverlay
{
    public interface IKeyState
    {
        bool IsDown(int vk);
        int CountOf(int vk);
        int KpsOf(int vk);
        int Total { get; }
        int GlobalKps();
    }

    public class KeyStat
    {
        public int Count;
        public List<long> Stamps = new List<long>();
    }

    public class KeyEngine : IDisposable, IKeyState
    {
        private IntPtr hook;
        private Native.LowLevelKeyboardProc proc;
        private IntPtr mouseHook;
        private Native.LowLevelMouseProc mouseProc;
        private Dispatcher dispatcher;
        private bool[] down = new bool[256];
        private Dictionary<int, KeyStat> stats = new Dictionary<int, KeyStat>();
        private List<long> globalStamps = new List<long>();
        private int total;

        public event Action<int> KeyPressed;
        public event Action<int> KeyReleased;

        private static readonly long[] Empty = new long[0];

        public KeyEngine(Dispatcher d)
        {
            dispatcher = d;
        }

        public void Start()
        {
            proc = HookProc;
            IntPtr hmod = Native.GetModuleHandle(null);
            hook = Native.SetWindowsHookEx(Native.WH_KEYBOARD_LL, proc, hmod, 0);
            Program.Log("HOOK install hmod=" + hmod + " hook=" + hook + " err=" + Marshal.GetLastWin32Error());

            // 鼠标键（左/右/中/侧1/侧2）走同一个计数通道
            mouseProc = MouseHookProc;
            mouseHook = Native.SetWindowsHookEx(Native.WH_MOUSE_LL, mouseProc, hmod, 0);
            Program.Log("MOUSEHOOK install hook=" + mouseHook + " err=" + Marshal.GetLastWin32Error());
        }

        public void Stop()
        {
            if (hook != IntPtr.Zero)
            {
                Native.UnhookWindowsHookEx(hook);
                hook = IntPtr.Zero;
            }
            if (mouseHook != IntPtr.Zero)
            {
                Native.UnhookWindowsHookEx(mouseHook);
                mouseHook = IntPtr.Zero;
            }
        }

        public void Dispose()
        {
            Stop();
        }

        private int hookHits;
        private int mouseHits;

        private static int MouseVk(int msg, IntPtr lParam)
        {
            if (msg == Native.WM_LBUTTONDOWN || msg == Native.WM_LBUTTONUP) return Native.VK_LBUTTON;
            if (msg == Native.WM_RBUTTONDOWN || msg == Native.WM_RBUTTONUP) return Native.VK_RBUTTON;
            if (msg == Native.WM_MBUTTONDOWN || msg == Native.WM_MBUTTONUP) return Native.VK_MBUTTON;
            if (msg == Native.WM_XBUTTONDOWN || msg == Native.WM_XBUTTONUP)
            {
                Native.MSLLHOOKSTRUCT mi = (Native.MSLLHOOKSTRUCT)Marshal.PtrToStructure(lParam, typeof(Native.MSLLHOOKSTRUCT));
                uint btn = (mi.mouseData >> 16) & 0xFFFF;
                if (btn == 1) return Native.VK_XBUTTON1;
                if (btn == 2) return Native.VK_XBUTTON2;
            }
            return 0;
        }

        private static bool IsMouseDownMsg(int msg)
        {
            return msg == Native.WM_LBUTTONDOWN || msg == Native.WM_RBUTTONDOWN
                || msg == Native.WM_MBUTTONDOWN || msg == Native.WM_XBUTTONDOWN;
        }

        private IntPtr MouseHookProc(int nCode, IntPtr wParam, IntPtr lParam)
        {
            if (nCode >= 0)
            {
                int msg = wParam.ToInt32();
                // 鼠标移动/滚轮直接放行，不做任何处理（移动事件最频繁）
                if (msg == Native.WM_LBUTTONDOWN || msg == Native.WM_LBUTTONUP
                    || msg == Native.WM_RBUTTONDOWN || msg == Native.WM_RBUTTONUP
                    || msg == Native.WM_MBUTTONDOWN || msg == Native.WM_MBUTTONUP
                    || msg == Native.WM_XBUTTONDOWN || msg == Native.WM_XBUTTONUP)
                {
                    int vk = MouseVk(msg, lParam);
                    if (vk > 0)
                    {
                        if (IsMouseDownMsg(msg))
                        {
                            if (mouseHits < 5) { mouseHits++; Program.Log("MOUSE down vk=" + vk); }
                            dispatcher.BeginInvoke(new Action<int>(PressKey), vk);
                        }
                        else
                        {
                            dispatcher.BeginInvoke(new Action<int>(ReleaseKey), vk);
                        }
                    }
                }
            }
            return Native.CallNextHookEx(mouseHook, nCode, wParam, lParam);
        }

        private IntPtr HookProc(int nCode, IntPtr wParam, IntPtr lParam)
        {
            if (nCode >= 0)
            {
                int msg = wParam.ToInt32();
                if (msg == Native.WM_KEYDOWN || msg == Native.WM_SYSKEYDOWN)
                {
                    Native.KBDLLHOOKSTRUCT info = (Native.KBDLLHOOKSTRUCT)Marshal.PtrToStructure(lParam, typeof(Native.KBDLLHOOKSTRUCT));
                    int vk = (int)(info.vkCode & 0xFF);
                    if (hookHits < 5) { hookHits++; Program.Log("HOOK down vk=" + vk); }
                    dispatcher.BeginInvoke(new Action<int>(PressKey), vk);
                }
                else if (msg == Native.WM_KEYUP || msg == Native.WM_SYSKEYUP)
                {
                    Native.KBDLLHOOKSTRUCT info = (Native.KBDLLHOOKSTRUCT)Marshal.PtrToStructure(lParam, typeof(Native.KBDLLHOOKSTRUCT));
                    int vk = (int)(info.vkCode & 0xFF);
                    dispatcher.BeginInvoke(new Action<int>(ReleaseKey), vk);
                }
            }
            return Native.CallNextHookEx(hook, nCode, wParam, lParam);
        }

        private void PressKey(int vk)
        {
            if (vk < 0 || vk > 255) return;
            if (down[vk]) return;
            down[vk] = true;
            long now = Now();
            KeyStat st;
            if (!stats.TryGetValue(vk, out st))
            {
                st = new KeyStat();
                stats[vk] = st;
            }
            st.Count++;
            st.Stamps.Add(now);
            globalStamps.Add(now);
            total++;
            if (KeyPressed != null) KeyPressed(vk);
        }

        private void ReleaseKey(int vk)
        {
            if (vk < 0 || vk > 255) return;
            down[vk] = false;
            if (KeyReleased != null) KeyReleased(vk);
        }

        private static long Now()
        {
            return (long)(DateTime.UtcNow - DateTime.UtcNow.Date).TotalMilliseconds + (long)(DateTime.UtcNow.Date.Ticks / TimeSpan.TicksPerMillisecond);
        }

        public bool IsDown(int vk)
        {
            return vk >= 0 && vk < 256 && down[vk];
        }

        public int CountOf(int vk)
        {
            KeyStat st;
            if (stats.TryGetValue(vk, out st)) return st.Count;
            return 0;
        }

        public int Total
        {
            get { return total; }
        }

        public int KpsOf(int vk)
        {
            KeyStat st;
            if (!stats.TryGetValue(vk, out st)) return 0;
            long now = Now();
            int n = 0;
            for (int i = st.Stamps.Count - 1; i >= 0; i--)
            {
                if (now - st.Stamps[i] > 1000) break;
                n++;
            }
            return n;
        }

        public int GlobalKps()
        {
            long now = Now();
            int n = 0;
            for (int i = globalStamps.Count - 1; i >= 0; i--)
            {
                if (now - globalStamps[i] > 1000) break;
                n++;
            }
            return n;
        }

        public void Prune()
        {
            long now = Now();
            foreach (KeyValuePair<int, KeyStat> kv in stats)
            {
                List<long> l = kv.Value.Stamps;
                int cut = 0;
                while (cut < l.Count && now - l[cut] > 1050) cut++;
                if (cut > 0) l.RemoveRange(0, cut);
            }
            int gcut = 0;
            while (gcut < globalStamps.Count && now - globalStamps[gcut] > 1050) gcut++;
            if (gcut > 0) globalStamps.RemoveRange(0, gcut);
        }


        private int[] watch = new int[0];
        public int PollHits;

        public void SetWatch(int[] vks)
        {
            watch = vks == null ? new int[0] : vks;
        }

        // 后备通道：低级钩子在某些环境（低完整性/被安全软件拦）收不到事件时，
        // 用 GetAsyncKeyState 采样补齐，避免"按了没反应"。
        public void Poll()
        {
            for (int i = 0; i < watch.Length; i++)
            {
                int vk = watch[i];
                if (vk < 0 || vk > 255) continue;
                bool isDown = (Native.GetAsyncKeyState(vk) & 0x8000) != 0;
                if (isDown && !down[vk])
                {
                    if (PollHits < 5) { PollHits++; Program.Log("POLL down vk=" + vk); }
                    PressKey(vk);
                }
                else if (!isDown && down[vk])
                {
                    ReleaseKey(vk);
                }
            }
        }
        public void InjectTest(int vk)
        {
            if (vk < 0 || vk > 255) return;
            down[vk] = true;
            long now = Now();
            KeyStat st;
            if (!stats.TryGetValue(vk, out st))
            {
                st = new KeyStat();
                stats[vk] = st;
            }
            st.Count++;
            st.Stamps.Add(now);
            globalStamps.Add(now);
            total++;
            if (KeyPressed != null) KeyPressed(vk);
            DispatcherTimer t = new DispatcherTimer(DispatcherPriority.Normal, dispatcher);
            t.Interval = TimeSpan.FromMilliseconds(120);
            t.Tick += delegate { t.Stop(); ReleaseKey(vk); };
            t.Start();
        }

        public void ResetCounts()
        {
            total = 0;
            stats.Clear();
            globalStamps.Clear();
        }

        private static int ToInt(object o, int def)
        {
            if (o is double) return (int)(double)o;
            if (o is string)
            {
                int v;
                if (int.TryParse((string)o, out v)) return v;
            }
            return def;
        }

        public void LoadHistory()
        {
            string path = Program.StatsPath;
            try
            {
                if (!File.Exists(path))
                {
                    Program.Log("历史计数: 还没有 keystats.json，从 0 开始");
                    return;
                }
                object root = Json.Parse(File.ReadAllText(path, Encoding.UTF8));
                Dictionary<string, object> d = Json.AsDict(root);
                if (d == null)
                {
                    Program.Log("历史计数: 文件格式不对，忽略");
                    return;
                }
                total = ToInt(Json.Num(d, "total", 0), 0);
                object keysObj;
                if (d.TryGetValue("keys", out keysObj))
                {
                    Dictionary<string, object> keys = keysObj as Dictionary<string, object>;
                    if (keys != null)
                    {
                        foreach (KeyValuePair<string, object> kv in keys)
                        {
                            int vk;
                            if (!int.TryParse(kv.Key, out vk) || vk < 0 || vk > 255) continue;
                            int cnt = ToInt(kv.Value, 0);
                            if (cnt <= 0) continue;
                            KeyStat st;
                            if (!stats.TryGetValue(vk, out st))
                            {
                                st = new KeyStat();
                                stats[vk] = st;
                            }
                            st.Count = cnt;
                        }
                    }
                }
                Program.Log("历史计数已载入: 总计 " + total + " 次，覆盖 " + stats.Count + " 个键");
            }
            catch (Exception ex)
            {
                Program.Log("读取历史计数失败: " + ex.Message);
            }
        }

        public void SaveHistory()
        {
            string path = Program.StatsPath;
            try
            {
                Dictionary<string, object> d = new Dictionary<string, object>();
                d["total"] = total;
                Dictionary<string, object> keys = new Dictionary<string, object>();
                foreach (KeyValuePair<int, KeyStat> kv in stats)
                {
                    if (kv.Value.Count > 0) keys[kv.Key.ToString()] = kv.Value.Count;
                }
                d["keys"] = keys;
                File.WriteAllText(path, Json.Write(d, true), new UTF8Encoding(false));
                Program.Log("历史计数已写入: 总计 " + total + " 次");
            }
            catch (Exception ex)
            {
                Program.Log("保存历史计数失败: " + ex.Message);
            }
        }
    }
}
