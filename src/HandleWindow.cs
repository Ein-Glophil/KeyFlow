using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace KeyOverlay
{
    /// <summary>
    /// 悬浮窗右上角的常驻小按钮。托盘图标在部分系统上注册不上（或被 Win11 藏起来），
    /// 这个按钮不依赖任何系统接口，点一下就能开菜单——顺便还能拖动整个悬浮窗。
    /// </summary>
    public class HandleWindow : Window
    {
        private readonly OverlayWindow target;
        private readonly HandleDot dot;
        private bool dragging;
        private Point dragStart;
        private double startLeft;
        private double startTop;
        private bool moved;

        public event Action Clicked;
        public event Action RightClicked;

        public HandleWindow(OverlayWindow overlay)
        {
            target = overlay;
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            Topmost = true;
            ShowInTaskbar = false;
            ResizeMode = ResizeMode.NoResize;
            WindowStartupLocation = WindowStartupLocation.Manual;
            Width = 22;
            Height = 22;
            Cursor = Cursors.Hand;

            dot = new HandleDot();
            Content = dot;

            target.LocationChanged += delegate { Follow(); };
            target.SizeChanged += delegate { Follow(); };
            target.IsVisibleChanged += delegate { Follow(); };

            MouseLeftButtonDown += OnMouseDown;
            MouseLeftButtonUp += OnMouseUp;
            MouseRightButtonUp += delegate { if (RightClicked != null) RightClicked(); };
            MouseMove += OnMouseMove;
        }

        public void Follow()
        {
            if (target == null) return;
            Visibility = target.IsVisible ? Visibility.Visible : Visibility.Hidden;
            double w = target.ActualWidth > 0 ? target.ActualWidth : target.Width;
            if (double.IsNaN(w) || w <= 0) return;
            Left = target.Left + w - Width - 6;
            Top = target.Top + 6;
        }

        private void OnMouseDown(object sender, MouseButtonEventArgs e)
        {
            dragging = true;
            moved = false;
            dragStart = PointToScreen(e.GetPosition(this));
            startLeft = target.Left;
            startTop = target.Top;
            CaptureMouse();
            e.Handled = true;
        }

        private void OnMouseMove(object sender, MouseEventArgs e)
        {
            if (!dragging) return;
            Point p = PointToScreen(e.GetPosition(this));
            double dx = p.X - dragStart.X;
            double dy = p.Y - dragStart.Y;
            if (!moved && (Math.Abs(dx) > 3 || Math.Abs(dy) > 3)) moved = true;
            if (!moved) return;
            target.Left = startLeft + dx;
            target.Top = startTop + dy;
            Follow();
        }

        private void OnMouseUp(object sender, MouseButtonEventArgs e)
        {
            if (!dragging) return;
            dragging = false;
            ReleaseMouseCapture();
            e.Handled = true;
            if (moved)
            {
                target.SavePosition();
            }
            else if (Clicked != null)
            {
                Clicked();
            }
        }

        private class HandleDot : FrameworkElement
        {
            private bool hot;

            public HandleDot()
            {
                MouseEnter += delegate { hot = true; InvalidateVisual(); };
                MouseLeave += delegate { hot = false; InvalidateVisual(); };
            }

            protected override void OnRender(DrawingContext dc)
            {
                base.OnRender(dc);
                double w = ActualWidth;
                double h = ActualHeight;
                double size = Math.Min(w, h) - 2;
                Rect r = new Rect((w - size) / 2, (h - size) / 2, size, size);
                Color bg = Color.FromArgb((byte)(hot ? 235 : 150), 0x38, 0xE1, 0xB0);
                Color fg = Color.FromArgb((byte)(hot ? 255 : 210), 0x08, 0x14, 0x0F);
                SolidColorBrush brush = new SolidColorBrush(bg);
                SolidColorBrush line = new SolidColorBrush(fg);
                brush.Freeze();
                line.Freeze();
                double rad = size * 0.32;
                dc.DrawRoundedRectangle(brush, null, r, rad, rad);
                // 三条横线，当菜单图标用
                double barW = size * 0.52;
                double barH = Math.Max(1.6, size * 0.09);
                double bx = r.X + (size - barW) / 2;
                double gap = size * 0.21;
                for (int i = 0; i < 3; i++)
                {
                    double by = r.Y + size / 2 - gap + i * gap - barH / 2;
                    dc.DrawRoundedRectangle(line, null, new Rect(bx, by, barW, barH), barH / 2, barH / 2);
                }
            }
        }
    }
}
