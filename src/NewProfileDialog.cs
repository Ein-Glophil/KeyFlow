using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace KeyOverlay
{
    /// <summary>新建配置的小对话框：填名字 + 选起始布局。</summary>
    public class NewProfileDialog : Window
    {
        private TextBox tbName;
        private ComboBox cbLayout;
        private TextBlock error;

        public string ResultName = "";
        public string ResultLayout = "8K";

        public NewProfileDialog(string suggestedName, string currentLayout)
        {
            Title = "新建配置";
            Width = 400;
            SizeToContent = SizeToContent.Height;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            ResizeMode = ResizeMode.NoResize;
            Background = new SolidColorBrush(Color.FromRgb(250, 251, 252));
            FontSize = 13;

            StackPanel root = new StackPanel();
            root.Margin = new Thickness(18);

            TextBlock hint = new TextBlock();
            hint.Text = "起个名字，再选一个起始布局。新配置不会改动你现有的配置。";
            hint.TextWrapping = TextWrapping.Wrap;
            hint.Foreground = new SolidColorBrush(Color.FromRgb(90, 98, 108));
            hint.Margin = new Thickness(0, 0, 0, 14);
            root.Children.Add(hint);

            root.Children.Add(SmallLabel("配置名"));
            tbName = new TextBox();
            tbName.Text = suggestedName;
            tbName.Height = 28;
            tbName.Padding = new Thickness(6, 4, 6, 4);
            tbName.Margin = new Thickness(0, 4, 0, 12);
            root.Children.Add(tbName);

            root.Children.Add(SmallLabel("起始布局"));
            cbLayout = new ComboBox();
            cbLayout.Height = 28;
            cbLayout.Margin = new Thickness(0, 4, 0, 0);
            foreach (string n in Layouts.Names) cbLayout.Items.Add(n);
            cbLayout.SelectedItem = currentLayout;
            if (cbLayout.SelectedIndex < 0) cbLayout.SelectedIndex = 2;
            root.Children.Add(cbLayout);

            error = new TextBlock();
            error.Foreground = new SolidColorBrush(Color.FromRgb(200, 60, 60));
            error.Margin = new Thickness(0, 10, 0, 0);
            error.TextWrapping = TextWrapping.Wrap;
            root.Children.Add(error);

            StackPanel row = new StackPanel();
            row.Orientation = Orientation.Horizontal;
            row.HorizontalAlignment = HorizontalAlignment.Right;
            row.Margin = new Thickness(0, 16, 0, 0);

            Button ok = new Button();
            ok.Content = "新建";
            ok.Width = 84;
            ok.Height = 30;
            ok.IsDefault = true;
            ok.Margin = new Thickness(0, 0, 8, 0);
            ok.Click += delegate { Accept(); };
            row.Children.Add(ok);

            Button cancel = new Button();
            cancel.Content = "取消";
            cancel.Width = 84;
            cancel.Height = 30;
            cancel.IsCancel = true;
            cancel.Click += delegate { DialogResult = false; };
            row.Children.Add(cancel);

            root.Children.Add(row);
            Content = root;

            Loaded += delegate { tbName.Focus(); tbName.SelectAll(); };
        }

        private static TextBlock SmallLabel(string text)
        {
            TextBlock t = new TextBlock();
            t.Text = text;
            t.FontSize = 12;
            t.Foreground = new SolidColorBrush(Color.FromRgb(120, 128, 138));
            return t;
        }

        private void Accept()
        {
            string name = ConfigStore.SanitizeName(tbName.Text);
            if (name.Length == 0)
            {
                error.Text = "名字不能为空（也不能只含特殊字符）。";
                return;
            }
            if (ConfigStore.ProfileExists(name))
            {
                error.Text = "已有同名配置「" + name + "」，换个名字。";
                return;
            }
            string layout = cbLayout.SelectedItem as string;
            if (layout == null) layout = "8K";
            ResultName = name;
            ResultLayout = layout;
            DialogResult = true;
        }
    }

    /// <summary>单行文本输入对话框（另存为 / 重命名共用）。</summary>
    public class TextPromptDialog : Window
    {
        private TextBox tb;

        public string Value = "";

        public TextPromptDialog(string title, string message, string initial)
        {
            Title = title;
            Width = 400;
            SizeToContent = SizeToContent.Height;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            ResizeMode = ResizeMode.NoResize;
            Background = new SolidColorBrush(Color.FromRgb(250, 251, 252));
            FontSize = 13;

            StackPanel root = new StackPanel();
            root.Margin = new Thickness(18);

            TextBlock hint = new TextBlock();
            hint.Text = message;
            hint.TextWrapping = TextWrapping.Wrap;
            hint.Foreground = new SolidColorBrush(Color.FromRgb(90, 98, 108));
            hint.Margin = new Thickness(0, 0, 0, 10);
            root.Children.Add(hint);

            tb = new TextBox();
            tb.Text = initial;
            tb.MaxLength = 40;
            tb.Height = 28;
            tb.Padding = new Thickness(6, 4, 6, 4);
            root.Children.Add(tb);

            StackPanel row = new StackPanel();
            row.Orientation = Orientation.Horizontal;
            row.HorizontalAlignment = HorizontalAlignment.Right;
            row.Margin = new Thickness(0, 16, 0, 0);

            Button ok = new Button();
            ok.Content = "确定";
            ok.Width = 84;
            ok.Height = 30;
            ok.IsDefault = true;
            ok.Margin = new Thickness(0, 0, 8, 0);
            ok.Click += delegate
            {
                Value = tb.Text;
                DialogResult = true;
            };
            row.Children.Add(ok);

            Button cancel = new Button();
            cancel.Content = "取消";
            cancel.Width = 84;
            cancel.Height = 30;
            cancel.IsCancel = true;
            cancel.Click += delegate { DialogResult = false; };
            row.Children.Add(cancel);

            root.Children.Add(row);
            Content = root;

            Loaded += delegate { tb.Focus(); tb.SelectAll(); };
        }
    }
}
