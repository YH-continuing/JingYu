using System;
using System.Linq;
using System.IO;
using System.Windows;
using System.Windows.Input;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Interop;
using System.Collections.Generic;

partial class Focus
{
    bool expandSetup;
    bool LightPalette
    {
        get {
            return data.Simple == 2 || (data.Simple == 0 && data.Theme == 2);
        }
    }
    static readonly string[][] quietColors = { new[] { "#151A1F", "#1D252A", "#EDF3F2", "#9FB3B6", "#29343A",
                                                       "#A5D4C7", "#15352F", "#29423F", "#334046" },
                                               new[] { "#F7F6F1", "#FFFefa", "#243432", "#596D69", "#ECECE5",
                                                       "#2F6D60", "#FFFFFF", "#DEEBE3", "#DEE3DC" } };
    static readonly string[] styleLabels = { "插画", "极简深色", "极简浅色" };
    void InitComfort()
    {
        using (var file = Resource("logo.png"))
        {
            var brand = new BitmapImage();
            brand.BeginInit();
            brand.CacheOption = BitmapCacheOption.OnLoad;
            brand.StreamSource = file;
            brand.EndInit();
            brand.Freeze();
            using (var ico = Resource("app.ico"))
            {
                var frames =
                    new IconBitmapDecoder(ico, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
                w.Icon = frames.Frames.OrderByDescending(frame => frame.PixelWidth).First();
            }
            Find<Image>("brand").Source = Find<Image>("brandLive").Source = brand;
        }
        Click("goals", GoalSettings);
        Click("archives", ArchiveMenu);
        Click("layout", WorkspaceMenu);
        Click("zenEdit", () =>
                         {
                             expandSetup = true;
                             Nav(0);
                         });
        Click("fromHero", delegate {
            if (data.Simple > 0)
            {
                expandSetup = false;
                Nav(0);
            }
            else
                SetStyle(data.Theme == 2 ? 2 : 1);
        });
        Click("zenToggle", () => SetStyle(data.Simple == 2 ? 1 : 2));
        Click("zenPick", PickTask);
        Click("zenPlan", Profiles);
        Click("zenMinus", () => Set(Minutes() - 5));
        Click("zenPlus", () => Set(Minutes() + 5));
        Click("zenStart", () => ConfirmStart(Minutes(), false));
        Click("zenTrial", () => ConfirmStart(1, true));
        Click("liveStyle", delegate {
            Dialog("界面风格", "切换外观不会改变本轮计时或应用清单。", "", null);
            for (int i = 0; i < styleLabels.Length; i++)
            {
                int n = i;
                var b = Make(styleLabels[i], delegate {
                    Dismiss();
                    SetStyle(n);
                }, i == DisplayStyle);
                b.Margin = new Thickness(0, 3, 0, 4);
                choices.Children.Add(b);
            }
        });
        var restore = Find<CheckBox>("restore");
        restore.IsChecked = data.Restore;
        restore.Click += delegate
        {
            data.Restore = restore.IsChecked == true;
            Save();
        };
        var t = Find<TextBox>("zenTime");
        var s = Find<TextBox>("zenTask");
        t.Text = minutes.Text;
        s.Text = subject.Text;
        Show("zenHint", s.Text.Length == 0);
        t.GotKeyboardFocus += delegate
        {
            t.SelectAll();
        };
        t.PreviewMouseLeftButtonDown += delegate(object sender, MouseButtonEventArgs e)
        {
            if (!t.IsKeyboardFocusWithin)
            {
                t.Focus();
                e.Handled = true;
            }
        };
        t.TextChanged += delegate
        {
            if (minutes.Text != t.Text)
                minutes.Text = t.Text;
        };
        minutes.TextChanged += delegate
        {
            if (t.Text != minutes.Text)
                t.Text = minutes.Text;
        };
        s.TextChanged += delegate
        {
            Show("zenHint", s.Text.Length == 0);
            if (subject.Text != s.Text)
                subject.Text = s.Text;
        };
        subject.TextChanged += delegate
        {
            if (s.Text != subject.Text)
                s.Text = subject.Text;
        };
    }
    void SetStyle(int i)
    {
        if (active)
            deepQuiet = false;
        data.Simple = i;
        expandSetup = false;
        SetTheme(data.Theme);
        Save();
    }
    void ChooseStrip(string name, string[] labels, int chosen, Action<int> set)
    {
        var holder = Get<UniformGrid>(name);
        holder.Children.Clear();
        for (int i = 0; i < labels.Length; i++)
        {
            int index = i;
            var b = Make(labels[i], () => set(index), chosen == i);
            b.FontSize = 15;
            b.Margin = new Thickness(3, 0, 3, 0);
            b.Padding = new Thickness(0);
            holder.Children.Add(b);
        }
    }
    void Appearance()
    {
        ChooseStrip("styleOptions", styleLabels, data.Simple, SetStyle);
        ChooseStrip("launchOptions", launchTitles, data.LaunchStyle, delegate(int k) {
            data.LaunchStyle = k;
            Appearance();
            Save();
        });
        T("launchHint").Text =
            new[] { "从专注页打开时，自动最大化可调整的主窗口。",
                    "打开一个应用时最大化，两个左右分屏，三到四个自动平铺。",
                    "沿用应用自己的窗口大小。需要分屏时，点击专注页的“窗口布局”。" }[data.LaunchStyle];
        T("styleHint").Text =
            data.Simple == 0 ? "点击上方图片可切换风景。" : "专注台和计时页都使用纯色。点选插画可恢复风景。";
        B("fromHero").Content = data.Simple > 0 ? "返回极简" : "极简模式";
        B("zenToggle").Content = data.Simple == 2 ? "切换深色" : "切换浅色";
    }
    void FreshZen()
    {
        bool zen = data.Simple != 0;
        if (tab == 0 && !active)
        {
            Show("home", !zen || expandSetup);
            Show("zen", zen && !expandSetup);
        }
        else
            Show("zen", false);
        if (!zen)
            return;
        var tools = Find<StackPanel>("zenApps");
        tools.Children.Clear();
        foreach (var p in paths.Take(7))
        {
            var row = TileContent(p, false);
            var b = Make("", QuickApps);
            if (row.Children.Count > 1)
            {
                var icon = (Image)row.Children[0];
                row.Children.Remove(icon);
                icon.Margin = new Thickness(0);
                icon.Width = 23;
                icon.Height = 23;
                b.Content = icon;
            }
            else
                b.Content = Name(p).Substring(0, 1);
            b.Width = 41;
            b.Height = 41;
            b.Padding = new Thickness(0);
            b.Margin = new Thickness(4, 0, 4, 0);
            b.ToolTip = Name(p) + "  ·  管理清单";
            tools.Children.Add(b);
        }
        var add = Make(paths.Count == 0  ? "＋  选择应用"
                       : paths.Count > 7 ? "另有 " + (paths.Count - 7) + " 个  ›"
                                         : "＋",
                       QuickApps);
        add.Padding = new Thickness(12, 6, 12, 6);
        add.ToolTip = "管理允许使用的应用";
        add.Margin = new Thickness(4, 0, 4, 0);
        add.Height = 41;
        add.Foreground = PaintOf("Muted");
        tools.Children.Add(add);
    }
    void QuickApps()
    {
        FormDialog("允许使用的应用", "取消勾选可移除，点击完成后生效。也可以把应用或快捷方式拖到专注台。",
                   "完成", delegate {
                       foreach (var cb in choices.Children.OfType<CheckBox>())
                           if (cb.IsChecked != true)
                               paths.Remove((string)cb.Tag);
                       Render();
                       Save();
                   }, 526);
        var bar = new UniformGrid { Columns = 3, Rows = 1, Margin = new Thickness(0, 0, 0, 13) };
        foreach (string key in new[] { "running", "quick", "browse" })
        {
            var add = Make(B(key).Content.ToString(), delegate {
                Dismiss();
                Render();
                B(key).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            });
            add.Margin = new Thickness(3, 0, 3, 0);
            bar.Children.Add(add);
        }
        choices.Children.Add(bar);
        foreach (var p in paths)
        {
            var cb = new CheckBox { Content = TileContent(p, true),
                                    IsChecked = true,
                                    Tag = p,
                                    Foreground = PaintOf("Ink"),
                                    ToolTip = p,
                                    Margin = new Thickness(5, 6, 0, 6),
                                    VerticalContentAlignment = VerticalAlignment.Center,
                                    Padding = new Thickness(10, 0, 0, 0) };
            choices.Children.Add(cb);
        }
    }
    void LiveAppearance()
    {
        bool simple = DisplayStyle != 0;
        Show("backdrop", active && !simple);
        Show("liveLogo", !simple);
        Show("livePlan", !simple);
        Show("liveTrack", !simple);
        Show("layout", paths.Count > 0);
        B("liveStyle").Content = simple ? "外观" : "极简 / 插画";
        Show("note", !simple || noticeUntil > 0);
        var live = Find<Grid>("live");
        TextElementColors(live, simple ? PaintOf("Ink") : Brushes.White);
        var panel = Find<StackPanel>("liveCenter");
        panel.VerticalAlignment = simple ? VerticalAlignment.Center : VerticalAlignment.Top;
        panel.Margin = simple ? new Thickness(0, 0, 0, 32) : new Thickness(0, 105, 0, 0);
        panel.HorizontalAlignment = simple ? HorizontalAlignment.Center : HorizontalAlignment.Stretch;
        T("clock").FontSize = simple ? 124 : 112;
        T("liveTitle").HorizontalAlignment = simple ? HorizontalAlignment.Center : HorizontalAlignment.Left;
        T("liveTitle").FontSize = simple ? 20 : 25;
        T("liveTitle").FontWeight = simple ? FontWeights.Normal : FontWeights.DemiBold;
        T("liveTitle").Foreground = simple ? PaintOf("Muted") : Brushes.White;
        T("end").HorizontalAlignment = simple ? HorizontalAlignment.Center : HorizontalAlignment.Left;
        T("end").Foreground = simple ? PaintOf("Muted") : Brushes.White;
        T("end").Margin = simple ? new Thickness(0, 4, 0, 0) : new Thickness(0, 19, 0, 0);
        T("note").HorizontalAlignment = simple ? HorizontalAlignment.Center : HorizontalAlignment.Left;
        var dock = Find<WrapPanel>("dock");
        dock.HorizontalAlignment = simple ? HorizontalAlignment.Center : HorizontalAlignment.Left;
        foreach (string key in new[] { "layout", "liveSound", "power", "liveStyle" })
        {
            var b = B(key);
            b.Background = simple ? Brushes.Transparent : ColorOf("#86101D2A");
            b.Foreground = simple ? PaintOf("Muted") : Brushes.White;
        }
    }
    static void TextElementColors(Grid grid, Brush brush)
    {
        System.Windows.Documents.TextElement.SetForeground(grid, brush);
    }
    void ZenButton(Button b, StackPanel row, string p)
    {
        b.Background = PaintOf("Control");
        b.Foreground = PaintOf("Ink");
        b.ToolTip = Name(p);
        b.Padding = new Thickness(13, 12, 13, 12);
        if (row.Children.Count > 1)
        {
            row.Children.RemoveAt(1);
            ((Image)row.Children[0]).Margin = new Thickness(0);
        }
        else
            ((TextBlock)row.Children[0]).Width = 100;
    }
    void HeaderDescription()
    {
        T("headerSetting").Text =
            "右上角   ·   " + new[] { "今日进度", "本周进度", "仅今日时长", "已隐藏" }[data.HeaderMode];
    }
#if TEST
    void TestComfort()
    {
        LayoutMathTestsCore();
        Check(data.LaunchStyle == 0 && data.Restore, "maximize and restore by default");
        int style = data.Simple, old = data.HeaderMode;
        var before = subject.Text;
        string originalMinutes = minutes.Text;
        Nav(0);
        SetStyle(1);
        Find<TextBox>("zenTime").Text = "45";
        Find<TextBox>("zenTask").Text = "阅读 · 第四章";
        Check(Minutes() == 45 && Subject() == "阅读 · 第四章", "minimal mode shares timer and task");
        Snap("zen-dark", 1120, 684);
        data.HeaderMode = 3;
        SetStyle(2);
        Snap("zen-light", 1120, 684);
        Press("zenStart");
        Check(confirm != null, "minimal confirmation");
        Dismiss();
        QuickApps();
        Snap("mini-list", 1120, 684);
        Dismiss();
        Press("zenEdit");
        Check(expandSetup && Find<Grid>("home").Visibility == Visibility.Visible, "expand settings");
        Press("fromHero");
        Check(!expandSetup && Find<Grid>("zen").Visibility == Visibility.Visible, "return to minimal");
        Nav(3);
        data.LaunchStyle = 1;
        Appearance();
        Snap("pref-zen", 1120, 684);
        Save();
        data = new Data();
        Load();
        Check(data.LaunchStyle == 1 && data.HeaderMode == 3 && data.Simple == 2,
              "layout and visibility persisted");
        data.LaunchStyle = 0;
        data.HeaderMode = old;
        SetStyle(style);
        subject.Text = before;
        minutes.Text = originalMinutes;
        Nav(0);
        TestGoals();
        SetStyle(style);
    }
#endif
}
