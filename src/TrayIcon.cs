using System;
using System.Runtime.InteropServices;
using System.Windows.Interop;

namespace KeyOverlay
{
    /// <summary>
    /// 自己实现托盘图标：WinForms 的 NotifyIcon 会把 Shell_NotifyIcon 的失败吞掉，
    /// 这里每次操作都记日志，方便定位「注册成功但看不见」还是「根本没注册上」。
    /// </summary>
    internal sealed class TrayIcon : IDisposable
    {
        private const int WM_TRAYICON = 0x8000 + 1;

        private HwndSource source;
        private IntPtr hIcon;
        private bool added;
        private string tip;
        private uint taskbarCreatedMsg;

        public event Action LeftClick;
        public event Action RightClick;

        public bool Added { get { return added; } }
        public int LastError { get; private set; }

        public TrayIcon(IntPtr icon, string tooltip)
        {
            hIcon = icon;
            tip = tooltip;
            HwndSourceParameters p = new HwndSourceParameters("KeyFlowTray");
            p.Width = 0;
            p.Height = 0;
            p.WindowStyle = 0;
            p.ParentWindow = new IntPtr(-3);
            source = new HwndSource(p);
            source.AddHook(WndProc);
            taskbarCreatedMsg = Native.RegisterWindowMessage("TaskbarCreated");
        }

        public bool Add()
        {
            Native.NOTIFYICONDATA d = new Native.NOTIFYICONDATA();
            d.cbSize = Marshal.SizeOf(typeof(Native.NOTIFYICONDATA));
            d.hWnd = source.Handle;
            d.uID = 1;
            d.uFlags = Native.NIF_MESSAGE | Native.NIF_ICON | Native.NIF_TIP | Native.NIF_SHOWTIP;
            d.uCallbackMessage = WM_TRAYICON;
            d.hIcon = hIcon;
            d.szTip = tip;
            d.szInfo = string.Empty;
            d.szInfoTitle = string.Empty;
            added = Native.Shell_NotifyIcon(Native.NIM_ADD, ref d);
            LastError = Marshal.GetLastWin32Error();
            if (added)
            {
                // 让它跟随 Win11 的通知区版本（4），并允许气泡提示
                d.uTimeoutOrVersion = 4;
                Native.Shell_NotifyIcon(Native.NIM_MODIFY, ref d);
            }
            return added;
        }

        /// <summary>图标在屏幕上的位置；返回 false 表示系统里没有这个图标。</summary>
        public bool TryGetRect(out int left, out int top, out int width, out int height)
        {
            left = top = width = height = 0;
            if (source == null) return false;
            Native.NOTIFYICONIDENTIFIER id = new Native.NOTIFYICONIDENTIFIER();
            id.cbSize = Marshal.SizeOf(typeof(Native.NOTIFYICONIDENTIFIER));
            id.hWnd = source.Handle;
            id.uID = 1;
            Native.RECT r;
            int hr = Native.Shell_NotifyIconGetRect(ref id, out r);
            if (hr != 0) return false;
            left = r.Left;
            top = r.Top;
            width = r.Right - r.Left;
            height = r.Bottom - r.Top;
            return true;
        }

        private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (msg == WM_TRAYICON)
            {
                int evt = lParam.ToInt32() & 0xFFFF;
                if (evt == 0x0202) // WM_LBUTTONUP
                {
                    handled = true;
                    if (LeftClick != null) LeftClick();
                }
                else if (evt == 0x0205) // WM_RBUTTONUP
                {
                    handled = true;
                    if (RightClick != null) RightClick();
                }
                return IntPtr.Zero;
            }
            if (taskbarCreatedMsg != 0 && msg == (int)taskbarCreatedMsg)
            {
                // 资源管理器重启后托盘会被清空，需要重新加一次
                added = false;
                bool ok = Add();
                Program.Log("资源管理器重启，重新注册托盘: ok=" + ok + " err=" + LastError);
                handled = true;
                return IntPtr.Zero;
            }
            return IntPtr.Zero;
        }

        public void Dispose()
        {
            if (source != null && added)
            {
                Native.NOTIFYICONDATA d = new Native.NOTIFYICONDATA();
                d.cbSize = Marshal.SizeOf(typeof(Native.NOTIFYICONDATA));
                d.hWnd = source.Handle;
                d.uID = 1;
                Native.Shell_NotifyIcon(Native.NIM_DELETE, ref d);
                added = false;
            }
            if (source != null)
            {
                source.Dispose();
                source = null;
            }
        }
    }
}
