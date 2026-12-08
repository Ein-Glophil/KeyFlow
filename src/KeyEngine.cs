using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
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

        private Thread hookThread;
        private uint hookThreadId;
        private DispatcherTimer drainTimer;
        private ConcurrentQueue<HookEvent> queue = new ConcurrentQueue<HookEvent>();

        private struct HookEvent
        {
            public int Vk;
            public bool Down;
        }

        public void Start()
        {
            if (hookThread != null) return;

            hookThread = new Thread(HookLoop);
            hookThread.IsBackground = true;
            hookThread.Name = "KeyFlow Hook";
            hookThread.Start();

            drainTimer = new DispatcherTimer(DispatcherPriority.Normal, dispatcher);
            drainTimer.Interval = TimeSpan.FromMilliseconds(16);
            drainTimer.Tick += OnDrainTick;
            drainTimer.Start();
        }

        public void Stop()
        {
            if (drainTimer != null)
            {
                drainTimer.Stop();
                drainTimer.Tick -= OnDrainTick;
                drainTimer = null;
            }
            if (hookThread != null)
            {
                if (hookThreadId != 0) Native.PostThreadMessage(hookThreadId, Native.WM_QUIT, IntPtr.Zero, IntPtr.Zero);
                hookThread.Join(1000);
                hookThread = null;
                hookThreadId = 0;
            }
        }

        private void HookLoop()
        {
            hookThreadId = (uint)Native.GetCurrentThreadId();
            proc = HookProc;
            mouseProc = MouseHookProc;
            IntPtr hmod = Native.GetModuleHandle(null);
            hook = Native.SetWindowsHookEx(Native.WH_KEYBOARD_LL, proc, hmod, 0);
            mouseHook = Native.SetWindowsHookEx(Native.WH_MOUSE_LL, mouseProc, hmod, 0);
            Program.Log("HOOK thread=" + hookThreadId + " key=" + hook + " mouse=" + mouseHook
                + " err=" + Marshal.GetLastWin32Error());

            Native.MSG msg;
            while (Native.GetMessage(out msg, IntPtr.Zero, 0, 0) > 0) { }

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
            Program.Log("HOOK 线程退出");
        }

        private void OnDrainTick(object sender, EventArgs e)
        {
            Drain();
        }

        private void Drain()
        {
            HookEvent ev;
            int guard = 0;
            while (guard++ < 512 && queue.TryDequeue(out ev))
            {
                if (ev.Down) PressKey(ev.Vk);
                else ReleaseKey(ev.Vk);
            }
        }

        private void Enqueue(int vk, bool down)
        {
            if (vk <= 0) return;
            if (queue.Count > 4096) return;
            HookEvent ev = new HookEvent();
            ev.Vk = vk;
            ev.Down = down;
            queue.Enqueue(ev);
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
                        bool dn = IsMouseDownMsg(msg);
                        if (dn && mouseHits < 5) { mouseHits++; Program.Log("MOUSE down vk=" + vk); }
                        Enqueue(vk, dn);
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
                    Enqueue(vk, true);
                }
                else if (msg == Native.WM_KEYUP || msg == Native.WM_SYSKEYUP)
                {
                    Native.KBDLLHOOKSTRUCT info = (Native.KBDLLHOOKSTRUCT)Marshal.PtrToStructure(lParam, typeof(Native.KBDLLHOOKSTRUCT));
                    int vk = (int)(info.vkCode & 0xFF);
                    Enqueue(vk, false);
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
