using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Interop;
using System.Windows.Threading;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Web.Script.Serialization;
using System.Globalization;
using Path = System.IO.Path;

partial class Focus
{
    public class Plan
    {
        public string Name, Subject, Category;
        public List<string> Apps;
        public int Minutes, Theme;
    }
    public class Entry
    {
        public string Subject;
        public DateTime At;
        public int Minutes, Apps, Blocks;
        public string TaskId, PlanDay, Category, Note;
        public bool Manual;
        public int Seconds;
        public string Kind, SessionId;
        public int Mode = -1;
    }
    public class Data
    {
        public int Goal = 120, Theme = 0, Volume = 30;
        public bool Chime = true, Float = true, Restore = true;
        public int DetailMode = 1;
        public int WeeklyGoal = 840, HeaderMode = 0, LaunchStyle = 0, Simple = 0;
        public Dictionary<string, int> WeekGoals = new Dictionary<string, int>();
        public string Subject = "";
        public List<Plan> Plans = new List<Plan>();
        public List<StudyItem> Tasks = new List<StudyItem>();
        public string LinkedId, LinkedDay;
        public string Category = "未分类";
        public List<Entry> Log = new List<Entry>();
    }
    Data data = new Data();
    bool testing, loaded;
    TextBox subject;
    int tab, track;
    readonly Ambient ambient = new Ambient();
    readonly string[] soundNames = { "静音", "细雨", "海浪", "棕噪音" };
    readonly string[] scenes = { "星湖夜泊", "落日海岸", "晴风草坡" };
    readonly string[] sceneCodes = { "01    /    NIGHT LAKE", "02    /    SUNSET COAST", "03    /    MEADOW" };
    readonly string[] keys = { "Canvas", "Card", "Ink", "Muted", "Control", "Accent", "OnAccent", "Tint", "Line" };
    readonly string[][] palettes = { new[] { "#0B1724", "#122334", "#F2F7FC", "#ABC1D4", "#203649", "#88E1C5",
                                             "#102E2B", "#214540", "#2B4153" },
                                     new[] { "#281D2C", "#3B2A3D", "#FFF7F4", "#DCC0C7", "#513A4C", "#FFBC99",
                                             "#472434", "#603F45", "#594054" },
                                     new[] { "#EFF5EF", "#FFFFFF", "#142F30", "#506A68", "#E9F1EC", "#146F5E",
                                             "#FFFFFF", "#D8F0E6", "#D0DED4" } };
    readonly BitmapImage[] scenesArt = new BitmapImage[3];
    Brush PaintOf(string key)
    {
        return (Brush)w.Resources[key];
    }
    T2 Get<T2>(string id)
        where T2 : Panel
    {
        return Find<T2>(id);
    }
    Button Make(string caption, Action fn, bool selected = false)
    {
        var b = new Button { Content = caption, Padding = new Thickness(14, 8, 14, 8) };
        if (selected)
        {
            b.Background = PaintOf("Tint");
            b.Foreground = PaintOf("Accent");
            b.FontWeight = FontWeights.DemiBold;
        }
        b.Click += delegate
        {
            fn();
        };
        return b;
    }
    TextBlock Text(string s, double size, bool muted = false)
    {
        return new TextBlock { Text = s, FontSize = size, Foreground = PaintOf(muted ? "Muted" : "Ink"),
                               TextTrimming = TextTrimming.CharacterEllipsis };
    }
    string DataPath
    {
        get {
            return Path.Combine(Path.GetDirectoryName(config), "studio-v4.json");
        }
    }
    void Load()
    {
        var legacy = Path.Combine(Path.GetDirectoryName(config), "apps.txt");
        var priorApps = Path.Combine(Path.GetDirectoryName(config), "apps-v3.txt");
        var settings = File.Exists(config) ? config : File.Exists(priorApps) ? priorApps : legacy;
        if (File.Exists(settings))
        {
            try
            {
                var lines = File.ReadAllLines(settings);
                Set(int.Parse(lines[0]));
                paths = lines.Skip(1).Where(Valid).Distinct(ci).ToList();
            }
            catch
            {
                T("status").Text = "旧版设置无法读取，请重新选择应用";
            }
        }
        LoadHistory();
    }
    void UseHistory(Data saved)
    {
        saved.Plans.RemoveAll(p => p == null || p.Apps == null || string.IsNullOrEmpty(p.Name) || p.Minutes < 1 ||
                                   p.Minutes > 480);
        saved.Log.RemoveAll(r => !ValidRecord(r));
        saved.DetailMode = Math.Max(0, Math.Min(2, saved.DetailMode));
        saved.Goal = Math.Min(1440, Math.Max(1, saved.Goal));
        saved.WeeklyGoal = Math.Min(10080, Math.Max(1, saved.WeeklyGoal));
        saved.HeaderMode = Math.Max(0, Math.Min(3, saved.HeaderMode));
        saved.Simple = Math.Max(0, Math.Min(2, saved.Simple));
        saved.LaunchStyle = Math.Max(0, Math.Min(2, saved.LaunchStyle));
        if (saved.WeekGoals == null)
            saved.WeekGoals = new Dictionary<string, int>();
        saved.WeekGoals =
            saved.WeekGoals.Where(k => k.Value > 0 && k.Value <= 10080).ToDictionary(k => k.Key, k => k.Value);
        saved.Volume = Math.Min(100, Math.Max(0, saved.Volume));
        foreach (var item in saved.Log)
            item.At = item.At.ToLocalTime();
        data = saved;
        NormalizeTasks();
    }
    [DllImport("dwmapi.dll")]
    static extern int DwmSetWindowAttribute(IntPtr h, int n, ref int value, int size);
    void TitleBar()
    {
        var hwnd = new WindowInteropHelper(w).Handle;
        if (hwnd == IntPtr.Zero)
            return;
        var c = ((SolidColorBrush)PaintOf("Canvas")).Color;
        int color = c.R + c.G * 256 + c.B * 65536, dark = LightPalette ? 0 : 1;
        try
        {
            DwmSetWindowAttribute(hwnd, 20, ref dark, 4);
            DwmSetWindowAttribute(hwnd, 35, ref color, 4);
        }
        catch
        {
        }
    }
    void InitializeStudio(bool test)
    {
        testing = test;
        if (test)
            config = Path.GetFullPath("testdata/apps.txt");
        else
            Load();
        for (int i = 0; i < 3; i++)
        {
            using (var stream = Resource(new[] { "night.jpg", "dawn.jpg", "day.jpg" }[i]))
            {
                var art = new BitmapImage();
                art.BeginInit();
                art.CacheOption = BitmapCacheOption.OnLoad;
                art.StreamSource = stream;
                art.EndInit();
                art.Freeze();
                scenesArt[i] = art;
            }
        }
        subject = Find<TextBox>("subject");
        subject.TextChanged += delegate
        {
            Show("placeholder", string.IsNullOrEmpty(subject.Text));
        };
        subject.Text = data.Subject ?? "";
        minutes.TextChanged += delegate
        {
            if (loaded)
            {
                Timing();
                RefreshLink();
            }
        };
        Click("today", HeaderAction);
        InitComfort();
        InitStudy();
        Click("profiles", Profiles);
        Click("savePlan", SavePlan);
        Click("sound", SoundDialog);
        Click("liveSound", SoundDialog);
        Click("next", () =>
                      {
                          SetTheme((data.Theme + 1) % 3);
                          Save();
                      });
        Click("tryOne", () => ConfirmStart(1, true));
        Click("about",
              () => Dialog("静屿  4.1.0",
                           "创建任务时选择专注方式，点「调整时长」可改分钟和轮数。手动勾选不增加时" +
                               "长。专注记录支持按日期复盘和补记，可另存备份。\n\n静屿仅检查前台窗口，不阻止后台" +
                               "启动或限制浏览器内的网站。建议单屏先试 1 " +
                               "分钟。右键悬浮条可分屏，点击可返回。\n\n电源操作需等待 30 " +
                               "秒并手动确认。记录和设置仅保存在本机 %LOCALAPPDATA%\\JingYu。",
                           "", null));
        var vol = Find<Slider>("volume");
        vol.Value = data.Volume;
        vol.ValueChanged += delegate
        {
            SetVolume((int)vol.Value);
        };
        SetVolume(data.Volume);
        var ch = Find<CheckBox>("chime");
        ch.IsChecked = data.Chime;
        ch.Click += delegate
        {
            data.Chime = ch.IsChecked == true;
            Save();
        };
        var fl = Find<CheckBox>("floatTimer");
        fl.IsChecked = data.Float;
        fl.Click += delegate
        {
            data.Float = fl.IsChecked == true;
            Save();
        };
        ambient.Failed += delegate(string message)
        {
            w.Dispatcher.BeginInvoke(new Action(delegate {
                if (ambient.LastError != null)
                {
                    SetSound(0);
                    Info(message);
                }
            }));
        };
        w.Closed += delegate
        {
            ambient.Dispose();
        };
        w.TaskbarItemInfo = new System.Windows.Shell.TaskbarItemInfo();
        w.SourceInitialized += delegate
        {
            TitleBar();
        };
        w.AllowDrop = true;
        w.PreviewDragOver += delegate(object sender, DragEventArgs e)
        {
            e.Effects = CanDrop(e) ? DragDropEffects.Copy : DragDropEffects.None;
            e.Handled = true;
        };
        w.PreviewDrop += delegate(object sender, DragEventArgs e)
        {
            e.Handled = true;
            if (!CanDrop(e))
                return;
            foreach (var file in ((string[])e.Data.GetData(DataFormats.FileDrop)).Take(40))
            {
                try
                {
                    Add(Shortcut(file));
                }
                catch
                {
                    Info("未能读取快捷方式，请从已打开的应用中选择。");
                }
            }
        };
        loaded = true;
        if (!testing)
        {
            RecoverSessions();
            Save();
        }
        SetTheme(data.Theme);
        var minuteClock = new DispatcherTimer { Interval = TimeSpan.FromSeconds(20) };
        minuteClock.Tick += delegate
        {
            if (!active)
            {
                UpdateEstimate();
                if (lastRefresh != DateTime.Today)
                {
                    if (planDate == lastRefresh)
                        planDate = DateTime.Today;
                    if (reportDate == lastRefresh)
                        reportDate = DateTime.Today;
                    if (linked != null && linkDate == lastRefresh)
                        Detach();
                    RefreshStats();
                }
            }
        };
        w.Loaded += delegate
        {
            minuteClock.Start();
        };
        w.Closed += delegate
        {
            minuteClock.Stop();
        };
    }
    bool CanDrop(DragEventArgs e)
    {
        return !active && tab == 0 && Find<Grid>("overlay").Visibility != Visibility.Visible &&
               e.Data.GetDataPresent(DataFormats.FileDrop);
    }
    static string Shortcut(string p)
    {
        if (!ci.Equals(Path.GetExtension(p), ".lnk"))
            return p;
        dynamic shellObject = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
        try
        {
            dynamic link = shellObject.CreateShortcut(p);
            try
            {
                return (string)link.TargetPath;
            }
            finally
            {
                Marshal.ReleaseComObject(link);
            }
        }
        finally
        {
            Marshal.ReleaseComObject(shellObject);
        }
    }
    void Nav(int n)
    {
        if (active)
            return;
        if (n != tab)
            expandSetup = false;
        tab = n;
        var tabs = Get<StackPanel>("tabs");
        tabs.Children.Clear();
        for (int i = 0; i < 4; i++)
        {
            int index = i;
            Show(new[] { "home", "planner", "stats", "options" }[i], n == i);
            var b = Make(new[] { "专注台", "学习计划", "专注记录", "偏好设置" }[i], () => Nav(index), n == i);
            b.Padding = new Thickness(16, 7, 16, 7);
            b.Margin = new Thickness(0, 0, 6, 0);
            if (i != n)
            {
                b.Background = Brushes.Transparent;
                b.Foreground = PaintOf("Muted");
            }
            tabs.Children.Add(b);
        }
        if (n == 1)
            DrawPlanner();
        if (n == 2)
            DrawInsights();
        if (n == 0)
            RefreshLink();
        FreshZen();
    }
    void SetTheme(int n)
    {
        data.Theme = Math.Max(0, Math.Min(2, n));
        for (int i = 0; i < keys.Length; i++)
            w.Resources[keys[i]] =
                ColorOf(DisplayStyle == 0 ? palettes[data.Theme][i] : quietColors[DisplayStyle - 1][i]);
        var art = scenesArt[data.Theme];
        var brush = new ImageBrush(art) { Stretch = Stretch.UniformToFill };
        Find<Border>("hero").Background = brush;
        Find<Image>("fullArt").Source = art;
        T("sceneName").Text = scenes[data.Theme];
        T("sceneId").Text = sceneCodes[data.Theme];
        var gal = Get<UniformGrid>("gallery");
        gal.Children.Clear();
        for (int i = 0; i < 3; i++)
        {
            int j = i;
            var group = new StackPanel();
            var card = new Border { Background = new ImageBrush(scenesArt[i]) { Stretch = Stretch.UniformToFill },
                                    CornerRadius = new CornerRadius(12), Height = 76 };
            var frame = new Border { BorderThickness = new Thickness(2),
                                     Padding = new Thickness(3),
                                     CornerRadius = new CornerRadius(17),
                                     Width = 143,
                                     BorderBrush = i == data.Theme && data.Simple == 0 ? PaintOf("Accent")
                                                                                       : Brushes.Transparent,
                                     Child = card };
            group.Children.Add(frame);
            var label = Text(scenes[i] + (i == data.Theme && data.Simple == 0 ? "  ✓" : ""), 13);
            label.HorizontalAlignment = HorizontalAlignment.Center;
            label.Margin = new Thickness(0, 10, 0, 0);
            if (i == data.Theme && data.Simple == 0)
                label.Foreground = PaintOf("Accent");
            group.Children.Add(label);
            var btn = Make("", () =>
                               {
                                   data.Simple = 0;
                                   expandSetup = false;
                                   SetTheme(j);
                                   Save();
                               });
            btn.Content = group;
            btn.Background = Brushes.Transparent;
            btn.Padding = new Thickness(0);
            gal.Children.Add(btn);
        }
        Appearance();
        TitleBar();
        Nav(tab);
        Timing();
        SoundButtons();
        RefreshStats();
        Render();
    }
    void UpdateEstimate()
    {
        int m = Minutes();
        minutes.MinWidth = 62;
        T("estimate").Text = m > 0 && m <= 480 ? "预计 " + DateTime.Now.AddMinutes(m).ToString("HH:mm") + " 结束"
                                               : "输入 1 至 480 分钟";
        T("zenEstimate").Text = (m > 0 && m <= 480 ? "分钟     ·     " : "") + T("estimate").Text;
    }
    void Timing()
    {
        UpdateEstimate();
        var hosts = Get<StackPanel>("presets");
        hosts.Children.Clear();
        foreach (var k in new[] { 15, 25, 45, 60, 90 })
        {
            var b = Make(k.ToString(), () => Set(k));
            b.Width = 53;
            b.Margin = new Thickness(0, 0, 8, 0);
            b.Padding = new Thickness(0);
            b.ToolTip = k + " 分钟";
            b.Foreground = Minutes() == k ? ColorOf("#132536") : Brushes.White;
            b.Background = Minutes() == k ? Brushes.White : ColorOf("#92101D2A");
            b.FontSize = 16;
            hosts.Children.Add(b);
        }
    }
    void SoundButtons()
    {
        B("sound").Content = B("liveSound").Content =
            track == 0 ? "环境音 · 关" : soundNames[track] + "  " + data.Volume + "%";
        FillTracks(Get<UniformGrid>("tracks"), false);
    }
    void FillTracks(UniformGrid group, bool popup)
    {
        group.Children.Clear();
        for (int i = 0; i < 4; i++)
        {
            int j = i;
            var btn = Make(soundNames[i],
                           () =>
                           {
                               SetSound(j);
                               if (popup)
                                   FillTracks(group, true);
                           },
                           track == i);
            btn.Padding = new Thickness(0, 8, 0, 8);
            btn.Margin = new Thickness(4, 0, 4, 0);
            group.Children.Add(btn);
        }
    }
    void SetVolume(int v)
    {
        data.Volume = Math.Max(0, Math.Min(100, v));
        T("percent").Text = data.Volume + "%";
        if (track != 0)
        {
            if (!testing)
                ambient.Play(track, data.Volume);
            SoundButtons();
        }
    }
    void SetSound(int n)
    {
        track = n;
        if (!testing)
            ambient.Play(n, data.Volume);
        SoundButtons();
    }
    void SoundDialog()
    {
        Dialog("环境音", "选择后立即播放。关闭面板后仍可收听，专注结束时自动停止。", "", null);
        var picks = new UniformGrid { Columns = 4, Rows = 1, Height = 43 };
        choices.Children.Add(picks);
        FillTracks(picks, true);
        var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(4, 22, 0, 6) };
        var slider = new Slider { Maximum = 100,       Minimum = 0,
                                  Value = data.Volume, IsMoveToPointEnabled = true,
                                  Width = 342,         Margin = new Thickness(0, 0, 14, 0) };
        var t = Text(data.Volume + "%", 14);
        slider.ValueChanged += delegate
        {
            Find<Slider>("volume").Value = slider.Value;
            t.Text = data.Volume + "%";
        };
        row.Children.Add(slider);
        row.Children.Add(t);
        choices.Children.Add(row);
    }

    void SavePlan()
    {
        if (active)
            return;
        int m = Minutes();
        if (m < 1 || m > 480)
        {
            Info("请先输入 1 至 480 分钟。");
            return;
        }
        var input = new TextBox { MaxLength = 28,
                                  Text = string.IsNullOrWhiteSpace(subject.Text)
                                             ? "自习 " + m + " 分钟"
                                             : subject.Text.Substring(0, Math.Min(subject.Text.Length, 28)),
                                  FontSize = 16,
                                  Height = 46,
                                  Padding = new Thickness(10, 0, 10, 0),
                                  VerticalContentAlignment = VerticalAlignment.Center,
                                  Foreground = PaintOf("Ink"),
                                  Background = PaintOf("Control"),
                                  BorderThickness = new Thickness(0),
                                  CaretBrush = PaintOf("Ink") };
        Dialog("保存为方案", "为这套任务、时长、应用和风景取个名字。", "保存", delegate {
            var name = input.Text.Trim();
            if (name == "")
            {
                Info("请输入方案名称。");
                return;
            }
            var plan =
                new Plan { Category = CurrentCategory(), Name = name,        Minutes = m,
                           Apps = paths.ToList(),        Theme = data.Theme, Subject = subject.Text.Trim() };
            Action commit = delegate
            {
                data.Plans.RemoveAll(p => ci.Equals(p.Name, name));
                data.Plans.Insert(0, plan);
                T("status").Text = "已保存，可在“我的方案”中使用";
                Save();
            };
            if (data.Plans.Any(p => ci.Equals(p.Name, name)))
                Dialog("替换同名方案？", "旧方案会被本次设置覆盖。", "替换", commit);
            else
                commit();
        });
        choices.Children.Add(input);
        input.SelectAll();
        input.Focus();
    }
    void Profiles()
    {
        Dialog("我的方案",
               data.Plans.Count == 0 ? "还没有保存的方案。回到专注台，设置好时长和应用后点击“保存为方案”。"
                                     : "点击方案载入。载入后仍可调整，确认开始后才会锁定。",
               "", null);
        foreach (var plan in data.Plans)
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 8) };
            var btn = Make("", () =>
                               {
                                   Dismiss();
                                   UsePlan(plan);
                               });
            btn.Width = 335;
            var lines = new StackPanel { Width = 292 };
            lines.Children.Add(Text(plan.Name, 16));
            var detail = Text(plan.Minutes + " 分钟   ·   " + plan.Apps.Count + " 个应用   ·   " +
                                  scenes[Math.Max(0, Math.Min(2, plan.Theme))],
                              13, true);
            detail.Margin = new Thickness(0, 5, 0, 0);
            lines.Children.Add(detail);
            btn.Content = lines;
            var remove =
                Make("删除", () => Dialog("删除方案？", "“" + plan.Name + "”将从本机移除。", "删除", delegate {
                                 data.Plans.Remove(plan);
                                 Save();
                                 Profiles();
                             }));
            remove.Margin = new Thickness(6, 0, 0, 0);
            remove.Padding = new Thickness(10, 7, 10, 7);
            remove.Background = Brushes.Transparent;
            row.Children.Add(btn);
            row.Children.Add(remove);
            choices.Children.Add(row);
        }
    }
    void UsePlan(Plan plan)
    {
        if (active)
            return;
        linked = null;
        data.Category = CleanCategory(plan.Category);
        subject.Text = plan.Subject ?? "";
        Set(plan.Minutes);
        paths = plan.Apps.Where(Valid).Distinct(ci).ToList();
        SetTheme(plan.Theme);
        T("status").Text = "方案已载入，可继续调整";
        Save();
        if (paths.Count < plan.Apps.Count)
            Info("有应用已移动或失效，未加入本次清单。请检查后再开始。");
    }
    void Render()
    {
        Show("studio", !active);
        Show("live", active);
        FreshZen();
        LiveAppearance();
        var list = Find<StackPanel>("tiles");
        var dock = Find<WrapPanel>("dock");
        list.Children.Clear();
        dock.Children.Clear();
        Find<ScrollViewer>("tileScroll").ScrollToTop();
        Find<ScrollViewer>("dockScroll").ScrollToTop();
        Show("empty", paths.Count == 0);
        T("count").Text = paths.Count + " 个";
        T("liveTitle").Text = Subject();
        RefreshLink();
        T("note").Text = DockHint();
        foreach (var p in paths)
        {
            var row = TileContent(p, false);
            if (active)
            {
                var b = Make("", () => Launch(p));
                b.Style = (Style)w.Resources["glass"];
                b.Content = row;
                b.ToolTip = p;
                b.Padding = new Thickness(17, 15, 17, 15);
                b.Margin = new Thickness(0, 0, 11, 9);
                if (DisplayStyle != 0)
                    ZenButton(b, row, p);
                dock.Children.Add(b);
            }
            else
            {
                var cross = Make("×", delegate {
                    paths.Remove(p);
                    Render();
                });
                cross.Padding = new Thickness(0);
                cross.FontSize = 19;
                cross.Width = 31;
                cross.Height = 31;
                cross.Foreground = PaintOf("Muted");
                cross.Background = Brushes.Transparent;
                cross.ToolTip = "移除 " + Name(p);
                var g = new Grid();
                row.HorizontalAlignment = HorizontalAlignment.Left;
                cross.HorizontalAlignment = HorizontalAlignment.Right;
                g.Children.Add(row);
                g.Children.Add(cross);
                list.Children.Add(new Border { Padding = new Thickness(12, 0, 6, 0),
                                               Background = PaintOf("Control"),
                                               CornerRadius = new CornerRadius(11), Height = 37,
                                               Margin = new Thickness(0, 0, 0, 5), Child = g, ToolTip = p });
            }
        }
    }
    string Subject()
    {
        return string.IsNullOrWhiteSpace(subject.Text) ? "自由专注" : subject.Text.Trim();
    }
    string DockHint()
    {
        if (paths.Count == 0)
            return "本轮未添加应用";
        return data.Float ? "点击应用打开窗口   ·   点击悬浮条返回，右键调整布局"
                          : "点击下方应用开始使用，按 Alt + Tab 切回静屿";
    }
    void OnComplete(Entry result)
    {
        if (w.TaskbarItemInfo != null)
            w.TaskbarItemInfo.ProgressState = System.Windows.Shell.TaskbarItemProgressState.None;
        SetSound(0);
        bool wasTrial = trial;
        trial = false;
        RefreshStats();
        UpdateEstimate();
        RefreshLink();
        T("status").Text = wasTrial ? "试用已结束，原来的时长已保留" : "本轮已完成  ·  " + Duration(total / 60);
        if (result != null && !wasTrial)
            Review(result);
    }
    DateTime lastRefresh;
    int Daily(DateTime d)
    {
        return (int)(data.Log.Where(r => r.At.Date == d.Date).Sum(r => (long)MemorySeconds(r)) / 60);
    }
    void RefreshStats()
    {
        lastRefresh = DateTime.Today;
        RefreshGoals();
        HeaderDescription();
        if (tab == 1)
            DrawPlanner();
        if (tab == 2)
            DrawInsights();
    }
    static string CsvField(string text)
    {
        text = (text ?? "").Replace("\r", " ").Replace("\n", " ").Replace("\t", " ");
        if ("=+-@＝＋－＠".Contains(text.TrimStart().FirstOrDefault()))
            text = "'" + text;
        return "\"" + text.Replace("\"", "\"\"") + "\"";
    }
    string Csv()
    {
        var lines = new List<string> {
            "完成时间,任务,时长（分钟）,允许应用数,科目,拦回次数,备注,计划日,来源,时长（秒）,专注方式"
        };
        lines.AddRange(data.Log.OrderByDescending(r => r.At).Select(
            r => r.At.ToString("yyyy-MM-dd HH:mm:ss") + "," + CsvField(r.Subject) + "," + r.Minutes + "," +
                 r.Apps + "," + CsvField(EntryGroup(r)) + "," + r.Blocks + "," + CsvField(r.Note) + "," +
                 CsvField(r.PlanDay) + "," + (r.Manual ? "手动补记" : (r.Kind == null ? "计时" : MemoryKind(r))) +
                 "," + MemorySeconds(r) + "," + CsvField(r.Mode < 0 ? "" : ModeName(r.Mode))));
        return string.Join(Environment.NewLine, lines);
    }
    void Export()
    {
        var dialog = new Microsoft.Win32.SaveFileDialog { FileName = "静屿专注记录_" +
                                                                     DateTime.Now.ToString("yyyyMMdd") + ".csv",
                                                          Filter = "专注记录 (*.csv)|*.csv", DefaultExt = ".csv",
                                                          AddExtension = true };
        if (dialog.ShowDialog(w) != true)
            return;
        try
        {
            File.WriteAllText(dialog.FileName, Csv(), new UTF8Encoding(true));
            Info("已导出 " + data.Log.Count + " 条记录。");
        }
        catch
        {
            Info("保存失败，请检查文件是否正被其他应用占用。");
        }
    }
#if TEST
    void Press(string name)
    {
        B(name).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    }
    void StudioTests()
    {
        Set(480);
        Snap("max", 1120, 684);
        Set(60);
        subject.Text = "完成两道习题，整理错题";
        Press("savePlan");
        Press("ok");
        Check(data.Plans.Count == 1, "save plan");
        Set(25);
        paths.Clear();
        UsePlan(data.Plans.First());
        Check(Minutes() == 60 && paths.Count >= 2, "restore plan");
        Press("tryOne");
        Check(Minutes() == 60 && T("title").Text.Contains("试用"), "trial does not overwrite plan");
        Dismiss();
        Press("profiles");
        Snap("profiles", 1120, 684);
        Dismiss();
        Check(CsvField("=2+3").StartsWith("\"'"), "CSV user input");
        SetTheme(0);
        Snap("setup", 1120, 684);
        for (int i = 1; i < 3; i++)
        {
            SetTheme(i);
            Snap("theme" + i, 1120, 684);
        }
        SetTheme(0);
        Nav(3);
        Snap("options", 1120, 684);
        Nav(2);
        Snap("newlog", 1120, 684);
        var names = new[] { "课后练习", "阅读与摘抄", "英语听力", "复习笔记", "整理学习资料", "自习", "晚间阅读" };
        for (int k = 0; k < 7; k++)
            data.Log.Add(new Entry { Subject = names[k], At = DateTime.Today.AddDays(-k).AddHours(9),
                                     Minutes = new[] { 60, 25, 80, 30, 45, 110, 75 }[k], Apps = 3 });
        RefreshStats();
        Check(Daily(DateTime.Today) == 60 && Csv().Contains("课后练习"), "stats and export");
        Snap("testlog", 1120, 684);
        Save();
        data = new Data();
        Load();
        Check(data.Plans.Count == 1 && data.Log.Count == 7 && data.Theme == 0,
              "preferences and history persisted");
        data.Log.Clear();
        StudyTests();
        RefreshStats();
        Nav(0);
        Press("sound");
        Snap("audio", 1120, 684);
        Dismiss();
    }
#endif
}
