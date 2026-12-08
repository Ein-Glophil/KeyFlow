using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;

namespace KeyOverlay
{
    public class EditorWindow : Window
    {
        private Config cfg;
        private OverlayWindow overlay;
        private KeyEngine engine;
        private EditorCanvas canvas;
        private ScrollViewer canvasScroll;
        private TextBox tbX, tbY, tbW, tbH, tbVk, tbLabel, tbFont, tbRadius;
        private TextBox tbBg, tbBgP, tbBorder, tbText, tbTextP, tbCountColor, tbImage, tbImageP, tbPrefix;
        private CheckBox cbCount, cbStatsKps, cbStatsTotal, cbSnap;
        private ComboBox cbStep, cbProfile;
        private Button btnMoveLock;
        private TextBox tbScale;
        private TextBlock selHeader;
        private Button btnApply;
        private Button btnCapture;
        private bool loadingProfile;
        private TextBlock status;
        private bool captureMode;

        public static Action ExitHandler;

        public EditorCanvas Canvas
        {
            get { return canvas; }
        }

        /// <summary>真正允许销毁窗口（退出程序时用）；平时点 X 只是隐藏，方便反复打开。</summary>
        public bool AllowClose;

        public EditorWindow(Config c, OverlayWindow ov, KeyEngine e)
        {
            cfg = c;
            overlay = ov;
            engine = e;

            Title = "KeyFlow — 布局编辑器";
            Width = 1180;
            Height = 720;
            MinWidth = 1040;
            MinHeight = 620;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            Background = new SolidColorBrush(Color.FromRgb(245, 246, 248));

            DockPanel root = new DockPanel();

            Border top = new Border();
            top.Background = new SolidColorBrush(Color.FromRgb(255, 255, 255));
            top.Padding = new Thickness(10, 6, 10, 6);
            top.BorderBrush = new SolidColorBrush(Color.FromRgb(220, 223, 228));
            top.BorderThickness = new Thickness(0, 0, 0, 1);
            StackPanel toolbar = new StackPanel();
            toolbar.Orientation = Orientation.Vertical;

            cbProfile = new ComboBox();
            cbProfile.Width = 170;
            cbProfile.Margin = new Thickness(0, 0, 6, 0);
            cbProfile.VerticalAlignment = VerticalAlignment.Center;
            cbProfile.ToolTip = "选一个已保存的配置，选中即切换（会先把当前配置存盘）";
            cbProfile.SelectionChanged += delegate
            {
                if (loadingProfile) return;
                string picked = cbProfile.SelectedItem as string;
                if (string.IsNullOrEmpty(picked) || picked == cfg.Profile) return;
                SwitchToProfile(picked);
            };

            tbScale = new TextBox();
            tbScale.Width = 52;
            tbScale.Text = cfg.Scale.ToString("0.##");
            tbScale.Margin = new Thickness(0, 0, 6, 0);
            tbScale.VerticalContentAlignment = VerticalAlignment.Center;
            tbScale.LostFocus += delegate { ApplyScale(); };

            StackPanel row1Left = ToolRow();
            row1Left.Children.Add(LabelBlock("配置"));
            row1Left.Children.Add(cbProfile);
            row1Left.Children.Add(Btn("新建配置", delegate { NewProfile(); }));
            row1Left.Children.Add(Btn("另存为", delegate { SaveAsProfile(); }));
            row1Left.Children.Add(Btn("重命名", delegate { RenameProfile(); }));
            row1Left.Children.Add(Btn("删除配置", delegate { DeleteProfile(); }));
            row1Left.Children.Add(Sep());
            row1Left.Children.Add(LabelBlock("缩放"));
            row1Left.Children.Add(tbScale);
            row1Left.Children.Add(Sep());
            Button btnStats = Btn("＋ 统计条", delegate { AddOrSelectStats(); });
            btnStats.ToolTip = "显示整体 KPS 与总计（可加多条）；画布上已有时会选中那一条";
            row1Left.Children.Add(btnStats);

            StackPanel row1Right = ToolRow();
            Button btnExit = Btn("退出KeyFlow", delegate { if (ExitHandler != null) ExitHandler(); });
            btnExit.ToolTip = "关闭 KeyFlow（悬浮窗一起退出）";
            row1Right.Children.Add(btnExit);

            DockPanel row1 = new DockPanel();
            DockPanel.SetDock(row1Right, Dock.Right);
            row1.Children.Add(row1Right);
            row1.Children.Add(row1Left);
            toolbar.Children.Add(row1);

            cbSnap = new CheckBox();
            cbSnap.Content = "网格吸附";
            cbSnap.IsChecked = cfg.Snap;
            cbSnap.FontSize = 12;
            cbSnap.VerticalAlignment = VerticalAlignment.Center;
            cbSnap.Margin = new Thickness(0, 0, 10, 0);
            cbSnap.Checked += delegate { cfg.Snap = true; if (canvas != null) canvas.InvalidateVisual(); };
            cbSnap.Unchecked += delegate { cfg.Snap = false; if (canvas != null) canvas.InvalidateVisual(); };

            cbStep = new ComboBox();
            cbStep.Width = 62;
            cbStep.Margin = new Thickness(0, 0, 6, 0);
            int[] stepChoices = new int[] { 4, 8, 10, 16, 20, 32 };
            foreach (int s in stepChoices) cbStep.Items.Add(s.ToString());
            cbStep.SelectedItem = cfg.GridStep.ToString();
            if (cbStep.SelectedIndex < 0) cbStep.SelectedIndex = 1;
            cbStep.SelectionChanged += delegate
            {
                int v;
                if (cbStep.SelectedItem != null && int.TryParse(cbStep.SelectedItem.ToString(), out v) && v > 0)
                {
                    cfg.GridStep = v;
                    if (canvas != null) canvas.InvalidateVisual();
                }
            };

            StackPanel row2Left = ToolRow();
            row2Left.Children.Add(Btn("＋ 添加按键", delegate { AddNode(); }));
            Button btnMouse = Btn("＋ 鼠标键 ▾", null);
            btnMouse.Click += delegate
            {
                ContextMenu m = BuildMouseMenu();
                m.PlacementTarget = btnMouse;
                m.IsOpen = true;
            };
            row2Left.Children.Add(btnMouse);
            row2Left.Children.Add(Btn("－ 删除选中", delegate { DeleteNode(); }));
            row2Left.Children.Add(Btn("⧉ 复制选中", delegate { DuplicateNode(); }));
            row2Left.Children.Add(Sep());
            row2Left.Children.Add(cbSnap);
            row2Left.Children.Add(LabelBlock("步长"));
            row2Left.Children.Add(cbStep);
            row2Left.Children.Add(Sep());
            row2Left.Children.Add(Btn("⚡ 测试闪烁", delegate { TestFlash(); }));
            row2Left.Children.Add(Btn("清零", delegate
            {
                if (engine == null) return;
                if (!Program.ConfirmClear("把计数清零")) return;
                engine.ResetCounts();
                engine.SaveHistory();
                status.Text = "计数已清零（含历史）";
            }));

            StackPanel row2Right = ToolRow();
            btnMoveLock = Btn("移动悬浮窗", delegate { ToggleMoveLock(); });
            row2Right.Children.Add(btnMoveLock);
            row2Right.Children.Add(Btn("保存 Ctrl+S", delegate { Save(); }));
            row2Right.Children.Add(Btn("重新加载", delegate { Reload(); }));

            DockPanel row2 = new DockPanel();
            row2.Margin = new Thickness(0, 2, 0, 0);
            DockPanel.SetDock(row2Right, Dock.Right);
            row2.Children.Add(row2Right);
            row2.Children.Add(row2Left);
            toolbar.Children.Add(row2);

            top.Child = toolbar;
            DockPanel.SetDock(top, Dock.Top);
            root.Children.Add(top);

            Border right = new Border();
            right.Width = 260;
            right.Background = new SolidColorBrush(Color.FromRgb(255, 255, 255));
            right.Padding = new Thickness(12);
            right.BorderBrush = new SolidColorBrush(Color.FromRgb(220, 223, 228));
            right.BorderThickness = new Thickness(1, 0, 0, 0);
            ScrollViewer rightScroll = new ScrollViewer();
            rightScroll.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
            StackPanel props = new StackPanel();
            selHeader = Header("选中节点");
            props.Children.Add(selHeader);
            cbStatsKps = new CheckBox();
            cbStatsKps.Content = "显示 KPS";
            cbStatsKps.Margin = new Thickness(0, 10, 0, 0);
            props.Children.Add(cbStatsKps);
            cbStatsTotal = new CheckBox();
            cbStatsTotal.Content = "显示计数";
            cbStatsTotal.Margin = new Thickness(0, 6, 0, 0);
            props.Children.Add(cbStatsTotal);
            tbPrefix = Field(props, "前缀文字（可空）");
            tbLabel = Field(props, "显示文字");
            tbVk = Field(props, "虚拟键码 (VK)");
            btnCapture = Btn("按键捕获", delegate { StartCapture(); });
            props.Children.Add(btnCapture);
            tbX = Field(props, "X");
            tbY = Field(props, "Y");
            tbW = Field(props, "宽");
            tbH = Field(props, "高");
            tbFont = Field(props, "字号(0=自动)");
            tbRadius = Field(props, "圆角(-1=跟随主题)");
            tbBg = Field(props, "背景色 #AARRGGBB");
            tbBgP = Field(props, "按下背景色");
            tbBorder = Field(props, "边框色");
            tbText = Field(props, "文字色");
            tbTextP = Field(props, "按下文字色");
            tbCountColor = Field(props, "计数文字色");
            tbImage = Field(props, "图片路径（可选，皮肤）");
            tbImageP = Field(props, "按下图片路径（可选）");
            cbCount = new CheckBox();
            cbCount.Content = "显示计数";
            cbCount.Margin = new Thickness(0, 10, 0, 0);
            props.Children.Add(cbCount);


            btnApply = Btn("应用节点修改", delegate { ApplyFields(); });
            Button applyBtn = btnApply;
            applyBtn.FontSize = 13;
            applyBtn.Padding = new Thickness(10, 7, 10, 7);
            applyBtn.Margin = new Thickness(0, 0, 0, 0);
            applyBtn.HorizontalAlignment = HorizontalAlignment.Stretch;
            Border applyBar = new Border();
            applyBar.Background = new SolidColorBrush(Color.FromRgb(255, 255, 255));
            applyBar.BorderBrush = new SolidColorBrush(Color.FromRgb(220, 223, 228));
            applyBar.BorderThickness = new Thickness(0, 0, 0, 1);
            applyBar.Padding = new Thickness(12, 10, 12, 10);
            applyBar.Child = applyBtn;
            props.Children.Add(Header("整体"));
            props.Children.Add(Btn("窗口不透明度 −", delegate { cfg.Opacity = Math.Max(0.15, cfg.Opacity - 0.1); overlay.ReloadFromConfig(); }));
            props.Children.Add(Btn("窗口不透明度 +", delegate { cfg.Opacity = Math.Min(1.0, cfg.Opacity + 0.1); overlay.ReloadFromConfig(); }));
            props.Children.Add(Btn("键流开关", delegate
            {
                cfg.Rain.Enabled = !cfg.Rain.Enabled;
                overlay.ReloadFromConfig();
            }));
            rightScroll.Content = props;

            DockPanel rightRoot = new DockPanel();
            DockPanel.SetDock(applyBar, Dock.Top);
            rightRoot.Children.Add(applyBar);
            rightRoot.Children.Add(rightScroll);
            right.Child = rightRoot;
            DockPanel.SetDock(right, Dock.Right);
            root.Children.Add(right);

            Border bottom = new Border();
            bottom.Background = new SolidColorBrush(Color.FromRgb(250, 250, 251));
            bottom.Padding = new Thickness(12, 6, 12, 6);
            bottom.BorderBrush = new SolidColorBrush(Color.FromRgb(220, 223, 228));
            bottom.BorderThickness = new Thickness(0, 1, 0, 0);
            status = new TextBlock();
            status.Text = "就绪。选中左侧按键节点后可在右侧编辑；编辑即时预览。";
            status.FontSize = 12;
            status.Foreground = new SolidColorBrush(Color.FromRgb(90, 98, 108));
            bottom.Child = status;
            DockPanel.SetDock(bottom, Dock.Bottom);
            root.Children.Add(bottom);

            canvasScroll = new ScrollViewer();
            canvasScroll.Background = new SolidColorBrush(Color.FromRgb(236, 238, 242));
            canvasScroll.HorizontalScrollBarVisibility = ScrollBarVisibility.Auto;
            canvasScroll.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
            canvas = new EditorCanvas(this, cfg, engine);
            canvasScroll.Content = canvas;
            root.Children.Add(canvasScroll);

            Content = root;

            canvas.SelectionChanged += delegate { PopulateFields(); };
            engine.KeyPressed += OnGlobalKey;

            CanvasSize();
            RefreshProfiles();
            UpdateMoveLockText();

            Loaded += delegate { ClampToWorkArea(); };

            // 点右上角 X / Alt+F4 只隐藏窗口，不销毁：WPF 窗口一旦 Close 就不能再 Show，
            // 那样编辑器就变成「只能打开一次」。
            Closing += delegate (object sender, System.ComponentModel.CancelEventArgs ce)
            {
                if (AllowClose) return;
                ce.Cancel = true;
                Hide();
            };
        }

        private void OnGlobalKey(int vk)
        {
            if (!captureMode) return;
            captureMode = false;
            Node n = canvas.Selected;
            if (n != null)
            {
                n.Vk = vk;
                n.Label = Native.KeyName(vk);
                PopulateFields();
                overlay.ReloadFromConfig();
                status.Text = "已绑定按键 → VK " + vk + " (" + Native.KeyNameLong(vk) + ")";
            }
        }

        private void StartCapture()
        {
            if (canvas.Selection.Count > 1)
            {
                status.Text = "多选状态下不能捕获按键，请先只选中一个节点。";
                return;
            }
            if (canvas.Selected == null)
            {
                status.Text = "先选中一个节点再捕获按键。";
                return;
            }
            captureMode = true;
            status.Text = "请按下要绑定的按键…";
        }

        private static TextBlock LabelBlock(string s)
        {
            TextBlock t = new TextBlock();
            t.Text = s;
            t.VerticalAlignment = VerticalAlignment.Center;
            t.Margin = new Thickness(6, 0, 2, 0);
            t.FontSize = 12;
            t.Foreground = new SolidColorBrush(Color.FromRgb(90, 98, 108));
            return t;
        }

        private static StackPanel ToolRow()
        {
            StackPanel p = new StackPanel();
            p.Orientation = Orientation.Horizontal;
            p.Margin = new Thickness(0, 1, 0, 1);
            return p;
        }

        private static Border Sep()
        {
            Border b = new Border();
            b.Width = 1;
            b.Height = 18;
            b.Background = new SolidColorBrush(Color.FromRgb(226, 229, 234));
            b.Margin = new Thickness(8, 6, 14, 6);
            b.VerticalAlignment = VerticalAlignment.Center;
            return b;
        }

        private TextBlock Header(string s)
        {
            TextBlock t = new TextBlock();
            t.Text = s;
            t.FontSize = 13;
            t.FontWeight = FontWeights.SemiBold;
            t.Margin = new Thickness(0, 4, 0, 8);
            return t;
        }

        private Button Btn(string text, RoutedEventHandler h)
        {
            Button b = new Button();
            b.Content = text;
            b.Padding = new Thickness(10, 4, 10, 4);
            b.Margin = new Thickness(0, 3, 6, 3);
            if (h != null) b.Click += h;
            b.FontSize = 12;
            return b;
        }

        private TextBox Field(StackPanel host, string label)
        {
            TextBlock t = new TextBlock();
            t.Text = label;
            t.FontSize = 12;
            t.Foreground = new SolidColorBrush(Color.FromRgb(90, 98, 108));
            t.Margin = new Thickness(0, 6, 0, 2);
            TextBox tb = new TextBox();
            tb.FontSize = 12;
            tb.Padding = new Thickness(4, 3, 4, 3);
            host.Children.Add(t);
            host.Children.Add(tb);
            return tb;
        }

        private void CanvasSize()
        {
            double zoom = canvas.Zoom;
            canvas.Width = Math.Max(600, cfg.BoundsW() * zoom + 80);
            canvas.Height = Math.Max(400, cfg.BoundsH() * zoom + 80);
        }

        /// <summary>拖动/缩放过程中，节点越过画布右/下边界就即时把画布加长（只增不减）。</summary>
        public void GrowCanvasFor(Node n)
        {
            if (n == null || canvas == null) return;
            double zoom = canvas.Zoom;
            double needW = (n.X + n.W) * zoom + 20 + 140;
            double needH = (n.Y + n.H) * zoom + 20 + 140;
            if (needW > canvas.Width) canvas.Width = needW;
            if (needH > canvas.Height) canvas.Height = needH;
        }

        /// <summary>让悬浮窗按当前配置重算尺寸/位置（编辑时即时生效）。</summary>
        public void RefreshOverlay()
        {
            if (overlay != null) overlay.ReloadFromConfig();
        }

        /// <summary>拖动/缩放结束：画布收回内容边界、悬浮窗跟着变大小，并把该节点滚到视口中间。</summary>
        public void FinishNodeMove(Node n)
        {
            CanvasSize();
            RefreshOverlay();
            if (n == null || canvasScroll == null) return;
            double zoom = canvas.Zoom;
            double cx = (n.X + n.W * 0.5) * zoom + 20;
            double cy = (n.Y + n.H * 0.5) * zoom + 20;
            canvasScroll.ScrollToHorizontalOffset(Math.Max(0, cx - canvasScroll.ViewportWidth * 0.5));
            canvasScroll.ScrollToVerticalOffset(Math.Max(0, cy - canvasScroll.ViewportHeight * 0.5));
        }

        /// <summary>把窗口夹进工作区；屏幕不够大时优先保证整窗可见，必要时放宽最小尺寸。</summary>
        private void ClampToWorkArea()
        {
            Rect wa = SystemParameters.WorkArea;
            double availW = Math.Max(480, wa.Width - 60);
            double availH = Math.Max(360, wa.Height - 60);
            if (Width > availW)
            {
                MinWidth = Math.Min(MinWidth, availW);
                Width = availW;
            }
            if (Height > availH)
            {
                MinHeight = Math.Min(MinHeight, availH);
                Height = availH;
            }
            if (Left < wa.Left) Left = wa.Left;
            if (Top < wa.Top) Top = wa.Top;
            if (Left + Width > wa.Right) Left = Math.Max(wa.Left, wa.Right - Width);
            if (Top + Height > wa.Bottom) Top = Math.Max(wa.Top, wa.Bottom - Height);
        }

        public void PopulateFields()
        {
            List<Node> selList = canvas.Selection;
            bool multi = selList.Count > 1;
            Node n = canvas.Selected;
            bool has = n != null;

            bool allStats = has;
            foreach (Node s in selList)
            {
                if (s.Type != "stats") allStats = false;
            }
            bool isStats = has && allStats;
            bool isKey = has && !allStats;

            // 多选时：显示文字、虚拟键码、坐标尺寸全部锁死；字号/圆角/配色/图片可批量改
            tbLabel.IsEnabled = isKey && !multi;
            tbVk.IsEnabled = isKey && !multi;
            tbX.IsEnabled = has && !multi;
            tbY.IsEnabled = has && !multi;
            tbW.IsEnabled = has && !multi;
            tbH.IsEnabled = has && !multi;
            tbFont.IsEnabled = has;
            tbRadius.IsEnabled = has;
            tbBg.IsEnabled = has; tbBgP.IsEnabled = has; tbBorder.IsEnabled = has;
            tbText.IsEnabled = has; tbTextP.IsEnabled = has; tbCountColor.IsEnabled = has;
            tbImage.IsEnabled = has; tbImageP.IsEnabled = has;
            cbCount.IsEnabled = isKey && !multi;
            cbStatsKps.IsEnabled = isStats && !multi;
            cbStatsTotal.IsEnabled = isStats && !multi;
            tbPrefix.IsEnabled = isStats && !multi;
            btnCapture.IsEnabled = isKey && !multi;
            if (!has)
            {
                tbLabel.Text = ""; tbVk.Text = ""; tbX.Text = ""; tbY.Text = ""; tbW.Text = ""; tbH.Text = "";
                tbFont.Text = ""; tbRadius.Text = "";
                tbBg.Text = ""; tbBgP.Text = ""; tbBorder.Text = ""; tbText.Text = ""; tbTextP.Text = ""; tbCountColor.Text = "";
                tbImage.Text = ""; tbImageP.Text = "";
                tbPrefix.Text = "";
                UpdateSelectionHeader(0);
                return;
            }
            tbLabel.Text = multi ? "多值" : n.Label;
            tbVk.Text = multi ? "多值" : n.Vk.ToString();
            tbX.Text = multi ? "多值" : n.X.ToString("0.##");
            tbY.Text = multi ? "多值" : n.Y.ToString("0.##");
            tbW.Text = multi ? "多值" : n.W.ToString("0.##");
            tbH.Text = multi ? "多值" : n.H.ToString("0.##");
            tbFont.Text = n.Font.ToString("0.##");
            tbRadius.Text = n.Radius.ToString("0.##");
            tbBg.Text = n.Bg;
            tbBgP.Text = n.BgPressed;
            tbBorder.Text = n.Border;
            tbText.Text = n.TextColor;
            tbTextP.Text = n.TextPressed;
            tbCountColor.Text = n.CountColor;
            tbImage.Text = n.Image;
            tbImageP.Text = n.ImagePressed;
            cbCount.IsChecked = n.ShowCount;
            cbStatsKps.IsChecked = n.ShowStatsKps;
            cbStatsTotal.IsChecked = n.ShowStatsTotal;
            tbPrefix.Text = multi ? "" : n.Prefix;
            UpdateSelectionHeader(selList.Count);
        }

        private void UpdateSelectionHeader(int count)
        {
            if (selHeader == null) return;
            if (count <= 1)
            {
                selHeader.Text = "选中节点";
                btnApply.Content = "应用节点修改";
            }
            else
            {
                selHeader.Text = "已选 " + count + " 个节点（批量）";
                btnApply.Content = "应用到 " + count + " 个选中";
            }
        }

        private static double Num(TextBox tb, double def)
        {
            double v;
            if (double.TryParse(tb.Text, NumberStyles.Float, CultureInfo.InvariantCulture, out v)) return v;
            return def;
        }

        private void ApplyFields()
        {
            List<Node> selList = canvas.Selection;
            if (selList.Count == 0) return;

            if (selList.Count > 1)
            {
                // 多选：只批量应用「同一套值能覆盖」的字段；文字/键码/坐标/尺寸保持各自原值
                foreach (Node t in selList)
                {
                    t.Font = Math.Max(0, Num(tbFont, t.Font));
                    t.Radius = Num(tbRadius, t.Radius);
                    t.Bg = tbBg.Text.Trim();
                    t.BgPressed = tbBgP.Text.Trim();
                    t.Border = tbBorder.Text.Trim();
                    t.TextColor = tbText.Text.Trim();
                    t.TextPressed = tbTextP.Text.Trim();
                    t.CountColor = tbCountColor.Text.Trim();
                    t.Image = tbImage.Text.Trim();
                    t.ImagePressed = tbImageP.Text.Trim();
                }
                overlay.ReloadFromConfig();
                canvas.InvalidateVisual();
                status.Text = "已应用到 " + selList.Count + " 个选中节点（字号/圆角/配色/图片）。";
                return;
            }

            Node n = canvas.Selected;
            if (n == null) return;
            int vk;
            if (int.TryParse(tbVk.Text, out vk) && vk >= 0 && vk <= 255) n.Vk = vk;
            n.Label = tbLabel.Text;
            n.X = Num(tbX, n.X);
            n.Y = Num(tbY, n.Y);
            n.W = Math.Max(4, Num(tbW, n.W));
            n.H = Math.Max(4, Num(tbH, n.H));
            n.Font = Math.Max(0, Num(tbFont, n.Font));
            n.Radius = Num(tbRadius, n.Radius);
            n.Bg = tbBg.Text.Trim();
            n.BgPressed = tbBgP.Text.Trim();
            n.Border = tbBorder.Text.Trim();
            n.TextColor = tbText.Text.Trim();
            n.TextPressed = tbTextP.Text.Trim();
            n.CountColor = tbCountColor.Text.Trim();
            n.Image = tbImage.Text.Trim();
            n.ImagePressed = tbImageP.Text.Trim();
            n.ShowCount = cbCount.IsChecked == true;
            n.ShowStatsKps = cbStatsKps.IsChecked == true;
            n.ShowStatsTotal = cbStatsTotal.IsChecked == true;
            n.Prefix = tbPrefix.Text.Trim();
            overlay.ReloadFromConfig();
            CanvasSize();
            canvas.InvalidateVisual();
            status.Text = "已应用节点修改。";
        }

        private void ApplyScale()
        {
            double s;
            if (double.TryParse(tbScale.Text, NumberStyles.Float, CultureInfo.InvariantCulture, out s) && s > 0.1 && s < 10)
            {
                cfg.Scale = s;
                overlay.ReloadFromConfig();
                canvas.InvalidateVisual();
                CanvasSize();
                status.Text = "缩放已设为 " + s.ToString("0.##");
            }
        }

        /// <summary>新建一条配置：先选名字和起始布局，不动现有配置。</summary>
        private void NewProfile()
        {
            string suggested = "配置" + (ConfigStore.ListProfiles().Count + 1);
            NewProfileDialog dlg = new NewProfileDialog(suggested, cfg.Layout);
            dlg.Owner = this;
            if (dlg.ShowDialog() != true) return;

            string name = ConfigStore.SanitizeName(dlg.ResultName);
            if (name.Length == 0)
            {
                status.Text = "配置名不能为空（不能只含空格或特殊字符）。";
                return;
            }
            if (ConfigStore.ProfileExists(name))
            {
                status.Text = "已有同名配置「" + name + "」，换个名字。";
                return;
            }
            string layout = dlg.ResultLayout;
            try
            {
                SaveCurrentProfile();
                Config nc = ConfigStore.CreateProfile(name, layout, cfg);
                if (nc == null)
                {
                    status.Text = "新建失败：名字非法或已存在。";
                    return;
                }
                ConfigStore.CopyInto(cfg, nc);
                overlay.ReloadFromConfig();
                ConfigStore.Save(ConfigStore.DefaultPath, cfg);
                canvas.Selected = null;
                canvas.InvalidateVisual();
                CanvasSize();
                PopulateFields();
                RefreshProfiles();
                status.Text = "已新建配置「" + name + "」（" + layout + "），保存后生效。";
            }
            catch (Exception ex)
            {
                status.Text = "新建配置失败：" + ex.Message;
            }
        }

        private void AddNode()
        {
            Node n = new Node();
            n.W = 64;
            n.H = 64;
            n.X = 10;
            n.Y = cfg.BoundsH() + 10;
            n.Vk = 0x41;
            n.Label = "A";
            cfg.Nodes.Add(n);
            canvas.Selected = n;
            overlay.ReloadFromConfig();
            canvas.InvalidateVisual();
            CanvasSize();
            PopulateFields();
        }

        private ContextMenu BuildMouseMenu()
        {
            ContextMenu m = new ContextMenu();
            MenuItem a = new MenuItem(); a.Header = "左右键（2 个）";
            a.Click += delegate { AddMouseNodes(2); }; m.Items.Add(a);
            MenuItem b = new MenuItem(); b.Header = "左中右键（3 个）";
            b.Click += delegate { AddMouseNodes(3); }; m.Items.Add(b);
            MenuItem c = new MenuItem(); c.Header = "左中右侧键（5 个）";
            c.Click += delegate { AddMouseNodes(5); }; m.Items.Add(c);
            return m;
        }

        private void AddMouseNodes(int count)
        {
            int[] vks;
            string[] labels;
            if (count == 2)
            {
                vks = new int[] { 0x01, 0x02 };
                labels = new string[] { "左", "右" };
            }
            else if (count == 3)
            {
                vks = new int[] { 0x01, 0x04, 0x02 };
                labels = new string[] { "左", "中", "右" };
            }
            else
            {
                vks = new int[] { 0x01, 0x04, 0x02, 0x05, 0x06 };
                labels = new string[] { "左", "中", "右", "侧1", "侧2" };
            }

            double y = 0;
            for (int i = 0; i < cfg.Nodes.Count; i++)
            {
                double bottom = cfg.Nodes[i].Y + cfg.Nodes[i].H;
                if (bottom > y) y = bottom;
            }
            y += 16;

            Node last = null;
            for (int i = 0; i < vks.Length; i++)
            {
                Node n = new Node();
                n.Type = "key";
                n.W = 64;
                n.H = 64;
                n.X = 10 + i * 74;
                n.Y = y;
                n.Vk = vks[i];
                n.Label = labels[i];
                cfg.Nodes.Add(n);
                last = n;
            }

            canvas.Selected = last;
            overlay.ReloadFromConfig();
            canvas.InvalidateVisual();
            CanvasSize();
            PopulateFields();
            status.Text = "已添加 " + vks.Length + " 个鼠标键（左/中/右/侧键），可拖动摆放或点「应用节点修改」调整。";
        }

        private void AddOrSelectStats()
        {
            Node exist = null;
            for (int i = 0; i < cfg.Nodes.Count; i++)
            {
                if (cfg.Nodes[i].Type == "stats") { exist = cfg.Nodes[i]; break; }
            }
            if (exist != null)
            {
                canvas.Selected = exist;
                canvas.InvalidateVisual();
                PopulateFields();
                status.Text = "画布上已经有统计条，已选中它；要再加一条就用「⧉ 复制选中」。";
                return;
            }

            Node n = new Node();
            n.Type = "stats";
            n.W = 260;
            n.H = 44;
            n.X = 10;
            n.Y = cfg.BoundsH() + 16;
            n.Vk = 0;
            n.Label = "";
            cfg.Nodes.Add(n);
            canvas.Selected = n;
            overlay.ReloadFromConfig();
            canvas.InvalidateVisual();
            CanvasSize();
            PopulateFields();
            status.Text = "已添加统计条：拖到想要的位置，再点「应用节点修改」微调显示项。";
        }

        private void DuplicateNode()
        {
            List<Node> selList = canvas.Selection;
            if (selList.Count == 0) return;
            List<Node> made = new List<Node>();
            foreach (Node s in selList)
            {
                Node n = s.Clone();
                n.X += 12;
                n.Y += 12;
                n.Vk = s.Vk;
                cfg.Nodes.Add(n);
                made.Add(n);
            }
            canvas.SelectMany(made);
            overlay.ReloadFromConfig();
            canvas.InvalidateVisual();
            CanvasSize();
            PopulateFields();
            status.Text = made.Count > 1
                ? "已复制 " + made.Count + " 个节点（各偏移 12px）。"
                : "已复制 1 个节点（偏移 12px）。";
        }

        private void DeleteNode()
        {
            List<Node> selList = canvas.Selection;
            if (selList.Count == 0) return;

            if (selList.Count > 1)
            {
                MessageBoxResult r = MessageBox.Show(
                    "确定删除选中的 " + selList.Count + " 个节点？此操作不可撤销。",
                    "KeyFlow", MessageBoxButton.OKCancel, MessageBoxImage.Warning);
                if (r != MessageBoxResult.OK) return;
            }

            Node[] arr = selList.ToArray();
            foreach (Node n in arr) cfg.Nodes.Remove(n);
            canvas.Selected = null;
            overlay.ReloadFromConfig();
            canvas.InvalidateVisual();
            CanvasSize();
            PopulateFields();
            status.Text = arr.Length > 1 ? "已删除 " + arr.Length + " 个节点。" : "已删除 1 个节点。";
        }

        private void TestFlash()
        {
            Node s = canvas.Selected;
            if (s == null) return;
            overlay.SimulatePress(s.Vk);
        }

        /// <summary>移动悬浮窗 / 锁定悬浮窗 二合一开关：解锁后可直接拖动悬浮窗。</summary>
        private void ToggleMoveLock()
        {
            if (overlay == null) return;
            overlay.Interactive = !overlay.Interactive;
            if (overlay.Interactive)
            {
                status.Text = "已解锁：直接拖动悬浮窗摆到想要的位置，摆好点「锁定悬浮窗」（否则它会挡住鼠标点击）。";
            }
            else
            {
                overlay.SavePosition();
                status.Text = "已锁定：悬浮窗恢复鼠标穿透，不会再挡住点击。";
            }
            UpdateMoveLockText();
        }

        private void UpdateMoveLockText()
        {
            if (btnMoveLock == null) return;
            bool unlocked = overlay != null && overlay.Interactive;
            btnMoveLock.Content = unlocked ? "锁定悬浮窗" : "移动悬浮窗";
            btnMoveLock.ToolTip = unlocked
                ? "点一下锁定：恢复鼠标穿透，悬浮窗不再挡住游戏点击"
                : "点一下解锁，然后用鼠标把悬浮窗拖到想要的位置，拖完记得锁定";
        }

        /// <summary>重新填充配置下拉框（切换/保存后调用）。</summary>
        public void RefreshProfiles()
        {
            if (cbProfile == null) return;
            loadingProfile = true;
            cbProfile.Items.Clear();
            foreach (string n in ConfigStore.ListProfiles()) cbProfile.Items.Add(n);
            cbProfile.SelectedIndex = string.IsNullOrEmpty(cfg.Profile) ? -1 : cbProfile.Items.IndexOf(cfg.Profile);
            loadingProfile = false;
        }

        private void SwitchToProfile(string name)
        {
            try
            {
                SaveCurrentProfile();
                Config loaded = ConfigStore.LoadProfile(name);
                ConfigStore.CopyInto(cfg, loaded);
                cfg.Profile = name;
                overlay.ReloadFromConfig();
                ConfigStore.Save(ConfigStore.DefaultPath, cfg);
                tbScale.Text = cfg.Scale.ToString("0.##");
                canvas.Selected = null;
                canvas.InvalidateVisual();
                CanvasSize();
                PopulateFields();
                RefreshProfiles();
                status.Text = "已切换到配置「" + name + "」。";
            }
            catch (Exception ex)
            {
                status.Text = "切换失败：" + ex.Message;
            }
        }

        /// <summary>把当前画面存回它所属的配置（未命名则跳过）。</summary>
        private void SaveCurrentProfile()
        {
            if (string.IsNullOrEmpty(cfg.Profile)) return;
            overlay.SavePosition();
            ConfigStore.SaveProfile(cfg.Profile, cfg);
        }

        private void SaveAsProfile()
        {
            string suggestion = string.IsNullOrEmpty(cfg.Profile)
                ? "配置" + (ConfigStore.ListProfiles().Count + 1)
                : cfg.Profile;
            TextPromptDialog dlg = new TextPromptDialog("另存为配置", "给当前画面起个配置名（最多 40 字）：", suggestion);
            dlg.Owner = this;
            if (dlg.ShowDialog() != true) return;
            string name = ConfigStore.SanitizeName(dlg.Value);
            if (name.Length == 0)
            {
                status.Text = "配置名不能为空（不能只含空格或特殊字符）。";
                return;
            }
            if (name != cfg.Profile && ConfigStore.ProfileExists(name))
            {
                status.Text = "已有同名配置「" + name + "」，换个名字或先删除它。";
                return;
            }
            try
            {
                overlay.SavePosition();
                cfg.Profile = name;
                ConfigStore.SaveProfile(name, cfg);
                ConfigStore.Save(ConfigStore.DefaultPath, cfg);
                RefreshProfiles();
                status.Text = "已保存配置「" + name + "」：" + ConfigStore.ProfilePath(name);
            }
            catch (Exception ex)
            {
                status.Text = "另存失败：" + ex.Message;
            }
        }

        private void RenameProfile()
        {
            if (string.IsNullOrEmpty(cfg.Profile))
            {
                status.Text = "当前还没有命名配置，先用「另存为」。";
                return;
            }
            string oldName = cfg.Profile;
            TextPromptDialog dlg = new TextPromptDialog("重命名配置", "配置「" + oldName + "」的新名字：", oldName);
            dlg.Owner = this;
            if (dlg.ShowDialog() != true) return;
            string name = ConfigStore.SanitizeName(dlg.Value);
            if (name.Length == 0) { status.Text = "名字不能为空。"; return; }
            if (name == oldName) { status.Text = "名字没有变化。"; return; }
            if (ConfigStore.ProfileExists(name)) { status.Text = "已有同名配置「" + name + "」。"; return; }
            if (!ConfigStore.RenameProfile(oldName, name))
            {
                status.Text = "重命名失败（文件可能被占用）。";
                return;
            }
            cfg.Profile = name;
            ConfigStore.Save(ConfigStore.DefaultPath, cfg);
            RefreshProfiles();
            status.Text = "配置「" + oldName + "」已重命名为「" + name + "」。";
        }

        private void DeleteProfile()
        {
            if (string.IsNullOrEmpty(cfg.Profile))
            {
                status.Text = "当前没有命名配置可删除。";
                return;
            }
            string name = cfg.Profile;
            MessageBoxResult r = MessageBox.Show(this,
                "确定删除配置「" + name + "」？\n只删除 profiles 文件夹里的这个文件，当前画面保持不变。",
                "删除配置", MessageBoxButton.OKCancel, MessageBoxImage.Warning);
            if (r != MessageBoxResult.OK) return;
            if (!ConfigStore.DeleteProfile(name))
            {
                status.Text = "删除失败（文件可能被占用）。";
                return;
            }
            cfg.Profile = "";
            RefreshProfiles();
            status.Text = "已删除配置「" + name + "」。当前画面还没归属配置，点「另存为」可再存一条。";
        }

        private void Save()
        {
            try
            {
                overlay.SavePosition();
                ConfigStore.Save(ConfigStore.DefaultPath, cfg);
                if (!string.IsNullOrEmpty(cfg.Profile)) ConfigStore.SaveProfile(cfg.Profile, cfg);
                status.Text = string.IsNullOrEmpty(cfg.Profile)
                    ? "已保存到 " + ConfigStore.DefaultPath
                    : "已保存配置「" + cfg.Profile + "」→ " + ConfigStore.ProfilePath(cfg.Profile);
            }
            catch (Exception ex)
            {
                status.Text = "保存失败：" + ex.Message;
            }
        }

        private void Reload()
        {
            string keep = cfg.Profile;
            string path = string.IsNullOrEmpty(keep) ? ConfigStore.DefaultPath : ConfigStore.ProfilePath(keep);
            Config fresh = ConfigStore.Load(path);
            ConfigStore.CopyInto(cfg, fresh);
            cfg.Profile = keep;
            overlay.ReloadFromConfig();
            tbScale.Text = cfg.Scale.ToString("0.##");
            canvas.Selected = null;
            canvas.InvalidateVisual();
            CanvasSize();
            PopulateFields();
            RefreshProfiles();
            status.Text = "已重新加载配置" + (string.IsNullOrEmpty(keep) ? "。" : "「" + keep + "」。");
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.Key == Key.S && (Keyboard.Modifiers & ModifierKeys.Control) != 0)
            {
                Save();
                e.Handled = true;
                return;
            }
            base.OnKeyDown(e);
        }
    }

    public class EditorCanvas : FrameworkElement
    {
        private EditorWindow host;
        private Config cfg;
        private IKeyState keys;
        private Node selected;                       // 主选：最后点中的那个，面板与右下角手柄以它为准
        private readonly List<Node> sel = new List<Node>();   // 当前选中的全部节点（同一类型组）
        private bool dragging;
        private bool resizing;
        private Point dragStart;
        private double origX, origY, origW, origH;
        private readonly Dictionary<Node, Point> origPos = new Dictionary<Node, Point>();
        private bool banding;                        // 正在拖框选
        private bool bandAdd;                        // 框选时是否追加到现有选择（Ctrl）
        private Point bandStart, bandEnd;
        private const double ZoomFactor = 0.75;

        public event Action SelectionChanged;

        public EditorCanvas(EditorWindow h, Config c) : this(h, c, null)
        {
        }

        public EditorCanvas(EditorWindow h, Config c, IKeyState keysState)
        {
            host = h;
            cfg = c;
            keys = keysState;
            Focusable = true;
            ClipToBounds = true;
        }

        public double Zoom
        {
            get { return ZoomFactor; }
        }

        public Node Selected
        {
            get { return selected; }
            set
            {
                selected = value;
                sel.Clear();
                if (value != null) sel.Add(value);
            }
        }

        /// <summary>当前选中的节点集合（只读视图，至少 1 个才代表有选中）。</summary>
        public List<Node> Selection
        {
            get { return sel; }
        }

        public bool IsSelected(Node n)
        {
            return n != null && sel.Contains(n);
        }

        /// <summary>整体替换选中集合（复制、框选后用）。</summary>
        public void SelectMany(List<Node> nodes)
        {
            sel.Clear();
            if (nodes != null)
            {
                foreach (Node n in nodes)
                {
                    if (n != null && !sel.Contains(n)) sel.Add(n);
                }
            }
            selected = sel.Count > 0 ? sel[sel.Count - 1] : null;
        }

        /// <summary>统计条与普通按键不混选：类型组一致才允许进同一个集合。</summary>
        public static bool SameGroup(Node a, Node b)
        {
            if (a == null || b == null) return false;
            bool sa = a.Type == "stats";
            bool sb = b.Type == "stats";
            return sa == sb;
        }

        private Rect NodeRect(Node n)
        {
            return new Rect(20 + n.X * Zoom, 20 + n.Y * Zoom, n.W * Zoom, n.H * Zoom);
        }

        private Rect BandRect()
        {
            double x1 = Math.Min(bandStart.X, bandEnd.X);
            double y1 = Math.Min(bandStart.Y, bandEnd.Y);
            double x2 = Math.Max(bandStart.X, bandEnd.X);
            double y2 = Math.Max(bandStart.Y, bandEnd.Y);
            return new Rect(20 + x1 * Zoom, 20 + y1 * Zoom, (x2 - x1) * Zoom, (y2 - y1) * Zoom);
        }

        private static bool Intersects(Rect a, Rect b)
        {
            return a.Left <= b.Right && a.Right >= b.Left && a.Top <= b.Bottom && a.Bottom >= b.Top;
        }

        private Point ToModel(Point p)
        {
            return new Point((p.X - 20) / Zoom, (p.Y - 20) / Zoom);
        }

        private double Step
        {
            get { return Math.Max(1, cfg.GridStep); }
        }

        private bool SnapActive
        {
            get { return cfg.Snap && (Keyboard.Modifiers & ModifierKeys.Alt) == 0; }
        }

        private double SnapVal(double v)
        {
            return Math.Round(v / Step) * Step;
        }

        protected override void OnRender(DrawingContext dc)
        {
            base.OnRender(dc);
            dc.DrawRectangle(new SolidColorBrush(Color.FromRgb(236, 238, 242)), null, new Rect(0, 0, Width, Height));
            Pen grid = new Pen(new SolidColorBrush(Color.FromRgb(224, 227, 232)), 1);
            Pen gridMajor = new Pen(new SolidColorBrush(Color.FromRgb(210, 215, 222)), 1);
            double stepPx = Step * Zoom;
            while (stepPx < 6) stepPx *= 2;
            int gi = 0;
            for (double x = 20; x < Width; x += stepPx, gi++)
                dc.DrawLine(gi % 5 == 0 ? gridMajor : grid, new Point(x, 0), new Point(x, Height));
            gi = 0;
            for (double y = 20; y < Height; y += stepPx, gi++)
                dc.DrawLine(gi % 5 == 0 ? gridMajor : grid, new Point(0, y), new Point(Width, y));

            Theme th = cfg.Theme;
            foreach (Node n in cfg.Nodes)
            {
                Rect r = new Rect(20 + n.X * Zoom, 20 + n.Y * Zoom, n.W * Zoom, n.H * Zoom);
                SolidColorBrush fill = new SolidColorBrush(Color.FromArgb(255, 42, 48, 58));
                dc.DrawRoundedRectangle(fill, null, r, 6, 6);

                if (n.Type == "stats")
                {
                    int gk = keys != null ? keys.GlobalKps() : 0;
                    int tt = keys != null ? keys.Total : 0;
                    string seg = (n.ShowStatsKps ? "KPS " + gk : "");
                    if (n.ShowStatsKps && n.ShowStatsTotal) seg += "   │   ";
                    if (n.ShowStatsTotal) seg += "Total " + tt;
                    if (!string.IsNullOrEmpty(n.Prefix)) seg = n.Prefix + "  " + seg;
                    FormattedText sf = new FormattedText(
                        seg, CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
                        new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal),
                        Math.Min(16, Math.Max(7, r.Height * 0.34)), Brushes.White, 1.0);
                    sf.TextAlignment = TextAlignment.Center;
                    sf.MaxTextWidth = Math.Max(4, r.Width - 8);
                    sf.Trimming = TextTrimming.CharacterEllipsis;
                    dc.DrawText(sf, new Point(r.X, r.Y + (r.Height - sf.Height) / 2));
                    DrawSelection(dc, n, r);
                    continue;
                }

                FormattedText ft = new FormattedText(
                    string.IsNullOrEmpty(n.Label) ? "?" : n.Label,
                    CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
                    new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal),
                    Math.Min(16, Math.Max(8, r.Height * 0.38)), Brushes.White, 1.0);
                ft.TextAlignment = TextAlignment.Center;
                ft.MaxTextWidth = Math.Max(4, r.Width - 4);
                ft.Trimming = TextTrimming.CharacterEllipsis;
                dc.DrawText(ft, new Point(r.X, r.Y + (r.Height - ft.Height) / 2));

                DrawSelection(dc, n, r);
            }

            FormattedText hint = new FormattedText(
                "拖动移动 · 右下角改大小 · Ctrl+单击多选 · 空白处拖框选 · 方向键微调(Shift=步长) · 按住 Alt 拖动不吸附",
                CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
                new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.Normal, FontStretches.Normal),
                11, new SolidColorBrush(Color.FromRgb(120, 128, 138)), 1.0);
            dc.DrawText(hint, new Point(20, Height - 18));

            if (banding)
            {
                Rect band = BandRect();
                dc.DrawRectangle(new SolidColorBrush(Color.FromArgb(38, 0, 122, 255)),
                    new Pen(new SolidColorBrush(Color.FromArgb(170, 0, 122, 255)), 1), band);
            }

            if (selected != null)
            {
                string head = sel.Count > 1
                    ? "已选 " + sel.Count + " 个 · 主选 "
                    : "";
                FormattedText info = new FormattedText(
                    head + "X=" + selected.X.ToString("0.##") + "  Y=" + selected.Y.ToString("0.##") +
                    "  W=" + selected.W.ToString("0.##") + "  H=" + selected.H.ToString("0.##") +
                    (cfg.Snap ? "  吸附 " + Step.ToString("0") + "px" : "  吸附关"),
                    CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
                    new Typeface(new FontFamily("Consolas"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal),
                    12, new SolidColorBrush(Color.FromRgb(0, 100, 210)), 1.0);
                dc.DrawText(info, new Point(20, Height - 40));
            }
        }

        private void DrawSelection(DrawingContext dc, Node n, Rect r)
        {
            if (!IsSelected(n)) return;
            Pen pen = new Pen(new SolidColorBrush(Color.FromRgb(0, 122, 255)), 2);
            dc.DrawRectangle(null, pen, r);
            if (n == selected)
                dc.DrawRectangle(new SolidColorBrush(Color.FromRgb(0, 122, 255)), null,
                    new Rect(r.Right - 5, r.Bottom - 5, 10, 10));
        }

        protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
        {
            base.OnMouseLeftButtonDown(e);
            Point p = e.GetPosition(this);
            Point m = ToModel(p);
            Focus();
            bool ctrl = (Keyboard.Modifiers & ModifierKeys.Control) != 0;
            Node hit = HitTest(m);

            if (hit != null)
            {
                if (ctrl)
                {
                    // Ctrl+单击：加/减选（不同类型组互斥）
                    if (IsSelected(hit))
                    {
                        sel.Remove(hit);
                        if (selected == hit) selected = sel.Count > 0 ? sel[sel.Count - 1] : null;
                    }
                    else
                    {
                        if (sel.Count > 0 && !SameGroup(sel[0], hit)) sel.Clear();
                        sel.Add(hit);
                        selected = hit;
                    }
                    if (SelectionChanged != null) SelectionChanged();
                    InvalidateVisual();
                    return;
                }

                if (!IsSelected(hit))
                {
                    sel.Clear();
                    sel.Add(hit);
                    selected = hit;
                }
                else if (selected == null)
                {
                    selected = hit;
                }

                Rect r = NodeRect(hit);
                bool handle = hit == selected && sel.Count == 1 &&
                              p.X >= r.Right - 10 && p.Y >= r.Bottom - 10;
                if (handle)
                {
                    resizing = true;
                }
                else
                {
                    dragging = true;
                }
                dragStart = m;
                origX = hit.X; origY = hit.Y; origW = hit.W; origH = hit.H;
                origPos.Clear();
                foreach (Node n in sel) origPos[n] = new Point(n.X, n.Y);
                CaptureMouse();
            }
            else
            {
                banding = true;
                bandAdd = ctrl;
                bandStart = m;
                bandEnd = m;
                if (!ctrl)
                {
                    sel.Clear();
                    selected = null;
                }
                CaptureMouse();
            }
            if (SelectionChanged != null) SelectionChanged();
            InvalidateVisual();
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            Point m = ToModel(e.GetPosition(this));

            if (banding)
            {
                bandEnd = m;
                InvalidateVisual();
                return;
            }
            if (selected == null) return;
            double dx = m.X - dragStart.X;
            double dy = m.Y - dragStart.Y;
            if (resizing)
            {
                double nw = origW + dx;
                double nh = origH + dy;
                if (SnapActive)
                {
                    nw = SnapVal(nw);
                    nh = SnapVal(nh);
                }
                double floor = SnapActive ? Step : 8;
                selected.W = Math.Max(floor, Math.Round(nw));
                selected.H = Math.Max(floor, Math.Round(nh));
                InvalidateVisual();
            }
            else if (dragging)
            {
                double nx, ny;
                if (SnapActive)
                {
                    nx = SnapVal(origX + dx);
                    ny = SnapVal(origY + dy);
                }
                else
                {
                    nx = Math.Round(origX + dx);
                    ny = Math.Round(origY + dy);
                }
                // 坐标不许为负：否则节点会跑到画布外，看不见也点不到。
                nx = Math.Max(0, nx);
                ny = Math.Max(0, ny);
                double ddx = nx - origX;
                double ddy = ny - origY;
                foreach (Node n in sel)
                {
                    Point o;
                    if (!origPos.TryGetValue(n, out o)) continue;
                    n.X = Math.Max(0, o.X + ddx);
                    n.Y = Math.Max(0, o.Y + ddy);
                    if (host != null) host.GrowCanvasFor(n);
                }
                InvalidateVisual();
            }
        }

        protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
        {
            base.OnMouseLeftButtonUp(e);

            if (banding)
            {
                banding = false;
                ReleaseMouseCapture();
                Rect band = BandRect();
                List<Node> inside = new List<Node>();
                foreach (Node n in cfg.Nodes)
                {
                    if (!Intersects(NodeRect(n), band)) continue;
                    if (sel.Count > 0 && !SameGroup(sel[0], n)) continue;
                    inside.Add(n);
                }
                if (!bandAdd) sel.Clear();
                foreach (Node n in inside)
                {
                    if (!sel.Contains(n)) sel.Add(n);
                }
                selected = sel.Count > 0 ? sel[sel.Count - 1] : null;
                if (SelectionChanged != null) SelectionChanged();
                InvalidateVisual();
                return;
            }

            if (dragging || resizing)
            {
                dragging = false;
                resizing = false;
                ReleaseMouseCapture();
                host.PopulateFields();
                host.FinishNodeMove(selected);
            }
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (selected == null) return;
            double d;
            if ((Keyboard.Modifiers & ModifierKeys.Shift) != 0) d = Step;
            else if ((Keyboard.Modifiers & ModifierKeys.Control) != 0) d = 10;
            else d = 1;
            double dx = 0, dy = 0;
            if (e.Key == Key.Left) dx = -d;
            else if (e.Key == Key.Right) dx = d;
            else if (e.Key == Key.Up) dy = -d;
            else if (e.Key == Key.Down) dy = d;
            else return;
            foreach (Node n in sel)
            {
                n.X = Math.Max(0, Math.Round(n.X + dx));
                n.Y = Math.Max(0, Math.Round(n.Y + dy));
                if (host != null) host.GrowCanvasFor(n);
            }
            if (host != null)
            {
                host.PopulateFields();
                host.RefreshOverlay();
            }
            InvalidateVisual();
            e.Handled = true;
        }

        private Node HitTest(Point m)
        {
            for (int i = cfg.Nodes.Count - 1; i >= 0; i--)
            {
                Node n = cfg.Nodes[i];
                if (m.X >= n.X && m.X <= n.X + n.W && m.Y >= n.Y && m.Y <= n.Y + n.H) return n;
            }
            return null;
        }
    }
}
