using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Interop;
using System.Windows.Threading;
using System.Windows.Markup;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Collections.Generic;
using System.Text;
using Path = System.IO.Path;
[assembly:AssemblyTitle("静屿 · 专注空间")]
[assembly:AssemblyVersion("4.1.0.0")]
[assembly:AssemblyProduct("静屿")]
partial class Focus
{
    [DllImport("user32.dll")]
    static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")]
    static extern uint GetWindowThreadProcessId(IntPtr h, out int id);
    [DllImport("user32.dll")]
    static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")]
    static extern int GetWindowTextLengthW(IntPtr h);
    [DllImport("user32.dll")]
    static extern bool ShowWindowAsync(IntPtr h, int n);
    [DllImport("user32.dll")]
    static extern bool IsIconic(IntPtr h);
    [DllImport("user32.dll")]
    static extern bool SetForegroundWindow(IntPtr h);
    delegate bool EnumProc(IntPtr h, IntPtr l);
    [DllImport("user32.dll")]
    static extern bool EnumWindows(EnumProc f, IntPtr l);
    [DllImport("kernel32.dll")]
    static extern IntPtr OpenProcess(int a, bool b, int pid);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    static extern bool QueryFullProcessImageName(IntPtr p, int f, StringBuilder b, ref int n);
    [DllImport("kernel32.dll")]
    static extern bool CloseHandle(IntPtr p);
    static int self = Process.GetCurrentProcess().Id;
    static string Exe(int pid)
    {
        // Query just the program path. Do not read window contents or terminate processes.
        var p = OpenProcess(4096, false, pid);
        if (p == IntPtr.Zero)
            return "";
        try
        {
            int n = 2048;
            var b = new StringBuilder(n);
            return QueryFullProcessImageName(p, 0, b, ref n) ? b.ToString() : "";
        }
        finally
        {
            CloseHandle(p);
        }
    }
    static StringComparer ci = StringComparer.OrdinalIgnoreCase;
    static string sys = Environment.SystemDirectory;
    static string shell =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe");
    static bool Special(string p)
    {
        return ci.Equals(p, Path.Combine(sys, "Taskmgr.exe")) || ci.Equals(p, Path.Combine(sys, "consent.exe"));
    }
    static Dictionary<IntPtr, string> Windows()
    {
        var list = new Dictionary<IntPtr, string>();
        EnumWindows(delegate(IntPtr h, IntPtr unused) {
            if (IsWindowVisible(h) && GetWindowTextLengthW(h) > 0)
            {
                int id;
                GetWindowThreadProcessId(h, out id);
                if (id != self)
                {
                    string p = WindowPath(h, id);
                    if (p != "" && !Special(p) && !ci.Equals(p, shell))
                        list[h] = p;
                }
            }
            return true;
        }, IntPtr.Zero);
        return list;
    }
    static Stream Resource(string name)
    {
        return Assembly.GetExecutingAssembly().GetManifestResourceStream(name);
    }
    Window w = (Window)XamlReader.Load(Resource("ui.xaml")), pill;
    T Find<T>(string name)
    {
        return (T)w.FindName(name);
    }
    Button B(string n)
    {
        return Find<Button>(n);
    }
    TextBlock T(string n)
    {
        return Find<TextBlock>(n);
    }
    void Show(string n, bool on)
    {
        Find<UIElement>(n).Visibility = on ? Visibility.Visible : Visibility.Collapsed;
    }
    void Click(string n, Action action)
    {
        B(n).Click += delegate
        {
            action();
        };
    }
    TextBox minutes;
    List<string> paths = new List<string>();
    string config = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                                 "JingYu", "apps-v4.txt");
    Stopwatch timer = new Stopwatch(), delay = new Stopwatch();
    DispatcherTimer tick = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(125) };
    int total;
    bool active, ending = false;
    Action confirm;
    StackPanel choices;
    static Brush ColorOf(string s)
    {
        return (Brush) new BrushConverter().ConvertFromString(s);
    }
    static string Name(string p)
    {
        var stem = Path.GetFileNameWithoutExtension(p);
        switch (stem.ToLowerInvariant())
        {
        case "winword":
            return "Word";
        case "powerpnt":
            return "PowerPoint";
        case "excel":
            return "Excel";
        case "onenote":
            return "OneNote";
        case "wps":
            return "WPS Office";
        case "chrome":
            return "Google Chrome";
        case "msedge":
            return "Microsoft Edge";
        case "notepad":
            return "记事本";
        case "calc":
        case "calculatorapp":
            return "计算器";
        case "mspaint":
            return "画图";
        case "acrord32":
        case "acrobat":
            return "Adobe Acrobat";
        default:
            return stem;
        }
    }
    IEnumerable<string> Common()
    {
        yield return Path.Combine(sys, "notepad.exe");
        yield return Path.Combine(sys, "calc.exe");
        foreach (var name in new[] { "WINWORD", "EXCEL", "POWERPNT", "ONENOTE", "wps", "Acrobat", "AcroRd32",
                                     "msedge", "chrome", "firefox", "Code" })
        {
            foreach (var hive in new[] { "HKEY_CURRENT_USER", "HKEY_LOCAL_MACHINE" })
            {
                string path = null;
                try
                {
                    path = (string)Microsoft.Win32.Registry.GetValue(
                        hive + @"\SOFTWARE\Microsoft\Windows\CurrentVersion\App Paths\" + name + ".exe", "", null);
                }
                catch
                {
                }
                if (path != null)
                    yield return path.Trim('"');
            }
        }
    }
    [DllImport("user32.dll")]
    static extern bool EnumChildWindows(IntPtr h, EnumProc f, IntPtr arg);
    static string WindowPath(IntPtr hwnd, int id)
    {
        string p = Exe(id);
        if (ci.Equals(p, Path.Combine(sys, "ApplicationFrameHost.exe")))
        {
            string child = "";
            EnumChildWindows(hwnd, delegate(IntPtr h, IntPtr unused) {
                int pid;
                GetWindowThreadProcessId(h, out pid);
                if (pid == id)
                    return true;
                var cls = new StringBuilder(128);
                GetClassName(h, cls, 128);
                if (cls.ToString() != "Windows.UI.Core.CoreWindow")
                    return true;
                child = Exe(pid);
                return child == "";
            }, IntPtr.Zero);
            if (child != "")
                p = child;
        }
        return Normalize(p);
    }
    // Windows 11 redirects these inbox executables to their packaged app paths.
    static string Normalize(string p)
    {
        if (p.IndexOf(@"\WindowsApps\", StringComparison.OrdinalIgnoreCase) >= 0)
        {
            var root =
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "WindowsApps") +
                "\\";
            if (p.StartsWith(root + "Microsoft.WindowsNotepad_", StringComparison.OrdinalIgnoreCase) &&
                p.EndsWith(@"__8wekyb3d8bbwe\Notepad\Notepad.exe", StringComparison.OrdinalIgnoreCase))
                return Path.Combine(sys, "notepad.exe");
            if (p.StartsWith(root + "Microsoft.WindowsCalculator_", StringComparison.OrdinalIgnoreCase) &&
                p.EndsWith(@"__8wekyb3d8bbwe\CalculatorApp.exe", StringComparison.OrdinalIgnoreCase))
                return Path.Combine(sys, "calc.exe");
        }
        return p;
    }
    void Picker(IEnumerable<string> source, string title)
    {
        var apps = source.Where(Valid).Distinct(ci).ToArray();
        Dialog(title,
               apps.Length == 0 ? "未找到可添加的应用，请浏览文件选择。"
                                : "勾选本轮需要的应用。悬停可查看程序路径。",
               "完成", delegate {
                   foreach (var cb in choices.Children.OfType<CheckBox>())
                   {
                       string appPath = (string)cb.Tag;
                       if (cb.IsChecked == true)
                       {
                           if (!paths.Contains(appPath, ci))
                               paths.Add(appPath);
                       }
                       else
                           paths.RemoveAll(p => ci.Equals(p, appPath));
                   }
                   Render();
               });
        foreach (var p in apps)
        {
            var option = new CheckBox { Content = TileContent(p, true),
                                        ToolTip = p,
                                        Tag = p,
                                        IsChecked = paths.Contains(p, ci),
                                        Foreground = PaintOf("Ink"),
                                        FontSize = 15,
                                        Margin = new Thickness(4, 7, 0, 7),
                                        VerticalContentAlignment = VerticalAlignment.Center,
                                        Padding = new Thickness(12, 0, 0, 0) };
            choices.Children.Add(option);
        }
    }
    void Dismiss()
    {
        delay.Reset();
        breakClock.Stop();
        restWatch.Reset();
        if (validateExtra)
        {
            B("alternate").SetResourceReference(Control.ForegroundProperty, "Muted");
            B("alternate").Background = Brushes.Transparent;
            B("alternate").Padding = new Thickness(2, 8, 2, 8);
        }
        validateExtra = false;
        extra = null;
        validateForm = null;
        Show("alternate", false);
        Find<Border>("sheet").Width = 486;
        Find<ScrollViewer>("choiceScroll").MaxHeight = 310;
        B("cancel").Content = "返回";
        confirm = null;
        Show("overlay", false);
        Find<Viewbox>("baseBox").IsEnabled = true;
        B("ok").IsEnabled = true;
    }
    void Dialog(string title, string msg, string yes, Action action)
    {
        Dismiss();
        T("title").Text = title;
        T("message").Text = msg;
        choices.Children.Clear();
        Find<ScrollViewer>("choiceScroll").ScrollToTop();
        B("ok").Content = yes;
        Show("ok", action != null);
        confirm = action;
        Find<Viewbox>("baseBox").IsEnabled = false;
        Show("overlay", true);
        B("cancel").Focus();
    }
    void Info(string msg)
    {
        Dialog("提示", msg, "", null);
    }
    int Minutes()
    {
        int n;
        return int.TryParse(minutes.Text, out n) ? n : 0;
    }
    void Set(int n)
    {
        minutes.Text = Math.Max(1, Math.Min(480, n)).ToString();
    }
    Focus(bool test)
    {
        minutes = Find<TextBox>("minutes");
        minutes.GotKeyboardFocus += delegate
        {
            minutes.SelectAll();
        };
        minutes.PreviewMouseLeftButtonDown += delegate(object sender, System.Windows.Input.MouseButtonEventArgs e)
        {
            if (!minutes.IsKeyboardFocusWithin)
            {
                minutes.Focus();
                e.Handled = true;
            }
        };
        choices = Find<StackPanel>("choices");
        InitializeStudio(test);
        Click("minus", () => Set(Minutes() - 5));
        Click("plus", () => Set(Minutes() + 5));
        Click("cancel", Dismiss);
        Click("ok", delegate {
            var a = confirm;
            if (a != null && Ready() && (validateForm == null || validateForm()))
            {
                Dismiss();
                a();
            }
        });
        Click("browse", delegate {
            var dlg = new Microsoft.Win32.OpenFileDialog { Filter = "应用程序 (*.exe)|*.exe", Multiselect = true,
                                                           DereferenceLinks = true };
            if (dlg.ShowDialog(w) == true)
                foreach (var p in dlg.FileNames)
                    Add(p);
        });
        Click("running", () => Picker(Windows().Values.OrderBy(Name), "已打开的应用"));
        Click("quick", () => Picker(Common(), "常用应用"));
        Click("start", () => ConfirmStart(Minutes(), false));
        Click("power", delegate {
            Dialog("电源选项", "请先保存工作。每次选择都需等待 30 秒并再次确认。", "", null);
            foreach (string s in new[] { "关机", "重启" })
            {
                var btn = new Button { Content = s, Margin = new Thickness(0, 4, 0, 4) };
                choices.Children.Add(btn);
                btn.Click += delegate
                {
                    Power(s);
                };
            }
        });
        w.PreviewKeyDown += delegate(object sender, System.Windows.Input.KeyEventArgs e)
        {
            if (e.Key == System.Windows.Input.Key.Escape)
                Dismiss();
        };
        w.Closing += delegate(object sender, System.ComponentModel.CancelEventArgs e)
        {
            if (active && !ending)
                e.Cancel = true;
            else if (!test)
                Save();
        };
        tick.Tick += delegate
        {
            Update();
        };
        Render();
    }
    bool trial;
    void ConfirmStart(int n, bool trying)
    {
        if (n < 1 || n > 480)
        {
            Info("请输入 1 到 480 之间的整数分钟。");
            return;
        }
        if (paths.Any(p => !Valid(p)))
        {
            Info("列表中有应用路径失效，请移除后重新添加。");
            return;
        }
        Dialog(trying ? "试用 1 分钟"
                      : (linked == null ? "确认专注 " : ModeName(linked.Mode) + "  ·  ") + n + " 分钟",
               (linked == null || trying
                    ? ""
                    : linked.Title + (linked.Category == "未分类" ? "" : "  ·  " + linked.Category) + "  ·  " +
                          linkDate.ToString("M月d日") + "\n" + ModeExplanation(n) + "\n") +
                   (paths.Count == 0 ? "未选择应用，本轮只能使用专注页。"
                                     : "本轮允许 " + paths.Count + " 个应用，请先保存工作。") +
                   "\n开始后无法暂停或提前退出。电源操作需等待 30 秒。" +
                   (trying ? "\n试用会保存记录，不会改变计划进度。" : ""),
               "确认开始", delegate {
                   trial = trying;
                   Begin(n);
               });
    }
    bool Valid(string p)
    {
        return !ci.Equals(p, Path.Combine(sys, "ApplicationFrameHost.exe")) && File.Exists(p) &&
               ci.Equals(Path.GetExtension(p), ".exe") && !ci.Equals(p, Exe(self)) && !ci.Equals(p, shell) &&
               !Special(p);
    }
    void Add(string p)
    {
        p = Normalize(p);
        if (!Valid(p))
        {
            Info("请选择普通桌面应用。专注软件自身、资源管理器和系统恢复工具不可添加。");
            return;
        }
        if (!paths.Contains(p, ci))
            paths.Add(p);
        Render();
    }
    StackPanel TileContent(string p, bool wide)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal };
        try
        {
            using (var icon = System.Drawing.Icon.ExtractAssociatedIcon(p))
            {
                row.Children.Add(
                    new Image { Source = Imaging.CreateBitmapSourceFromHIcon(icon.Handle, Int32Rect.Empty,
                                                                             BitmapSizeOptions.FromEmptyOptions()),
                                Width = 26, Height = 26, Margin = new Thickness(0, 0, 10, 0) });
            }
        }
        catch
        {
        }
        row.Children.Add(new TextBlock { Text = Name(p), TextTrimming = TextTrimming.CharacterEllipsis,
                                         Width = wide ? 300 : (active ? 135 : 235), FontSize = 15 });
        return row;
    }
    double oldWidth, oldHeight, oldX, oldY;
    WindowState oldState;
    TextBlock small;
    DateTime expectedEnd;
    int shown = -1;
    long noticeUntil;
    static string ClockFace(int seconds)
    {
        return TimeSpan.FromSeconds(seconds).ToString(@"hh\:mm\:ss");
    }
    void MakePill()
    {
        small = new TextBlock { FontFamily = new FontFamily("Segoe UI Semibold"),
                                TextAlignment = TextAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
                                Foreground = ColorOf("#A3EAD1"), FontSize = 15 };
        var surface = new Border { Background = ColorOf("#F5123039"),
                                   BorderThickness = new Thickness(1),
                                   BorderBrush = ColorOf("#477771"),
                                   CornerRadius = new CornerRadius(18),
                                   Child = small,
                                   Cursor = System.Windows.Input.Cursors.Hand,
                                   ToolTip = "点击返回静屿，右键调整窗口布局，按住拖动" };
        surface.MouseRightButtonUp += delegate(object sender, System.Windows.Input.MouseButtonEventArgs e)
        {
            e.Handled = true;
            WorkspaceMenu();
        };
        pill = new Window { Title = "静屿倒计时",
                            Icon = w.Icon,
                            Width = 128,
                            Height = 38,
                            Top = SystemParameters.WorkArea.Bottom - 72,
                            Left = SystemParameters.WorkArea.Right - 150,
                            ShowActivated = false,
                            ShowInTaskbar = false,
                            WindowStyle = WindowStyle.None,
                            AllowsTransparency = true,
                            ResizeMode = ResizeMode.NoResize,
                            Topmost = true,
                            Background = Brushes.Transparent,
                            Content = surface };
        pill.Closing += delegate(object s, System.ComponentModel.CancelEventArgs e)
        {
            if (active && !ending)
                e.Cancel = true;
        };
        Point start = new Point(), origin = new Point();
        bool moving = false;
        surface.MouseLeftButtonDown += delegate(object s, System.Windows.Input.MouseButtonEventArgs e)
        {
            origin = new Point(pill.Left, pill.Top);
            start = surface.PointToScreen(e.GetPosition(surface));
            moving = false;
            surface.CaptureMouse();
        };
        surface.MouseMove += delegate(object s, System.Windows.Input.MouseEventArgs e)
        {
            if (!surface.IsMouseCaptured)
                return;
            var delta = surface.PointToScreen(e.GetPosition(surface)) - start;
            if (delta.Length < 5 && !moving)
                return;
            moving = true;
            delta = PresentationSource.FromVisual(pill).CompositionTarget.TransformFromDevice.Transform(delta);
            pill.Left = Math.Max(0, Math.Min(SystemParameters.PrimaryScreenWidth - 128, origin.X + delta.X));
            pill.Top = Math.Max(0, Math.Min(SystemParameters.PrimaryScreenHeight - 38, origin.Y + delta.Y));
        };
        surface.MouseLeftButtonUp += delegate
        {
            if (!surface.IsMouseCaptured)
                return;
            surface.ReleaseMouseCapture();
            if (!moving)
                Home();
        };
    }
    // Keep the full-screen board in the same process and restore the original window at expiry.
    void Begin(int n)
    {
        Save();
        oldState = w.WindowState;
        w.WindowState = WindowState.Normal;
        oldX = w.Left;
        oldY = w.Top;
        oldWidth = w.Width;
        oldHeight = w.Height;
        w.WindowStyle = WindowStyle.None;
        w.ResizeMode = ResizeMode.NoResize;
        w.Left = 0;
        w.Top = 0;
        w.Width = SystemParameters.PrimaryScreenWidth;
        w.Height = SystemParameters.PrimaryScreenHeight;
        blockCount = 0;
        lastBlock = -10000;
        total = n * 60;
        expectedEnd = DateTime.Now.AddSeconds(total);
        shown = -1;
        noticeUntil = 0;
        active = true;
        expandSetup = false;
        PrepareMode();
        WorkspaceStart();
        MakePill();
        if (deepQuiet)
            SetTheme(data.Theme);
        else
            Render();
        roundId = Guid.NewGuid().ToString("N");
        nextCheckpoint = 1;
        timer.Restart();
        Paint(total);
        Home();
        tick.Start();
    }
    void Home()
    {
        if (!active)
            return;
        if (pill.IsVisible)
            pill.Hide();
        if (w.WindowState != WindowState.Normal)
            w.WindowState = WindowState.Normal;
        w.Topmost = true;
        w.Activate();
        SetForegroundWindow(new WindowInteropHelper(w).Handle);
    }
    bool Allowed(string p)
    {
        return p != "" && (paths.Contains(p, ci) || Special(p));
    }
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    static extern int GetClassName(IntPtr h, StringBuilder b, int n);
    [DllImport("user32.dll")]
    static extern int GetWindowLongW(IntPtr h, int index);
    void Guard()
    {
        Inspect(GetForegroundWindow());
    }
    void Inspect(IntPtr h)
    {
        if (!active || h == IntPtr.Zero)
            return;
        int id;
        GetWindowThreadProcessId(h, out id);
        if (id == self)
        {
            if (w.WindowState == WindowState.Minimized)
                Home();
            else if (w.IsActive && pill.IsVisible)
                pill.Hide();
            return;
        }
        InspectPath(h, WindowPath(h, id));
    }
    void InspectPath(IntPtr h, string p)
    {
        // Leave Windows recovery tools and protected system windows accessible.
        if (p == "" || Allowed(p))
        {
            if (w.Topmost)
            {
                w.Topmost = false;
                SetForegroundWindow(h);
            }
            if (data.Float && p != "" && !Special(p) && !pill.IsVisible)
                pill.Show();
            if (pill.WindowState == WindowState.Minimized)
                pill.WindowState = WindowState.Normal;
            return;
        }
        var cls = new StringBuilder(128);
        GetClassName(h, cls, 128);
        if (cls.ToString() == "MultitaskingViewFrame" || cls.ToString() == "XamlExplorerHostIslandWindow" ||
            cls.ToString() == "TaskSwitcherWnd")
            return;
        if (p != "" && !IsIconic(h) && (GetWindowLongW(h, -16) & 0x20000) != 0)
            ShowWindowAsync(h, 7);
        if (timer.ElapsedMilliseconds - lastBlock >= 1600)
        {
            blockCount++;
            lastBlock = timer.ElapsedMilliseconds;
        }
        Home();
        Show("note", true);
        T("note").Text = "此窗口不在本轮允许列表中，已返回专注页";
        noticeUntil = timer.ElapsedMilliseconds + 3000;
    }
    void Paint(int seconds)
    {
        if (shown == seconds)
            return;
        shown = seconds;
        if (w.TaskbarItemInfo != null)
        {
            w.TaskbarItemInfo.ProgressState = System.Windows.Shell.TaskbarItemProgressState.Normal;
            w.TaskbarItemInfo.ProgressValue = 1.0 - (double)seconds / total;
        }
        PaintMode(seconds);
    }
    void Update()
    {
        if (!active)
            return;
        int left = total - (int)(timer.ElapsedMilliseconds / 1000);
        if (left <= 0)
        {
            Finish();
            return;
        }
        if (total - left >= nextCheckpoint)
            Checkpoint();
        Paint(left);
        UpdatePower();
        PendingWindows();
        if (noticeUntil > 0 && timer.ElapsedMilliseconds >= noticeUntil)
        {
            noticeUntil = 0;
            T("note").Text = DockHint();
            Show("note", DisplayStyle == 0);
        }
        Guard();
    }
    void Finish()
    {
        tick.Stop();
        active = false;
        timer.Stop();
        Entry completed = CommitRound();
        WorkspaceStop();
        Dismiss();
        if (pill != null)
        {
            pill.Close();
            pill = null;
        }
        w.Topmost = false;
        w.WindowState = WindowState.Normal;
        w.ResizeMode = ResizeMode.CanResize;
        w.WindowStyle = WindowStyle.SingleBorderWindow;
        w.Left = oldX;
        w.Top = oldY;
        w.Width = oldWidth;
        w.Height = oldHeight;
        w.WindowState = oldState;
        currentMode = -1;
        if (deepQuiet)
        {
            deepQuiet = false;
            SetTheme(data.Theme);
        }
        else
            Render();
        OnComplete(completed);
#if !TEST
        if (!testing && data.Chime)
            System.Media.SystemSounds.Asterisk.Play();
#endif
    }
    string powerAction;
    // A power request is scoped to the current dialog and must be confirmed before expiry.
    bool Ready()
    {
        return !delay.IsRunning ||
               (active && timer.ElapsedMilliseconds < total * 1000L && delay.ElapsedMilliseconds >= 30000);
    }
    void Power(string what)
    {
        if (!active)
            return;
        powerAction = what;
        Dialog("准备" + what, "请先保存文件。等待结束后，仍需手动确认" + what + "。返回后需重新等待。", "请稍候",
               delegate {
                   if (!active || timer.ElapsedMilliseconds >= total * 1000L)
                       return;
#if TEST
                   throw new InvalidOperationException("Power commands are disabled in tests.");
#else
                   try
                   {
                       Checkpoint();
                       var proc = Process.Start(
                           new ProcessStartInfo(Path.Combine(sys, "shutdown.exe"),
                                                what == "关机" ? "/s /t 0" : "/r /t 0") { UseShellExecute = false,
                                                                                          CreateNoWindow = true });
                       if (proc != null)
                       {
                           if (proc.WaitForExit(600) && proc.ExitCode != 0)
                               Info("系统未接受本次电源操作。");
                           proc.Dispose();
                       }
                   }
                   catch
                   {
                       Info("系统未接受本次电源操作。");
                   }
#endif
               });
        delay.Restart();
        UpdatePower();
    }
    void UpdatePower()
    {
        if (!delay.IsRunning)
            return;
        B("ok").IsEnabled = Ready();
        B("ok").Content = Ready() ? "确认" + powerAction
                                  : "请等待 " + Math.Max(0, 30 - delay.ElapsedMilliseconds / 1000) + " 秒";
    }
    [STAThread]
    static void Main()
    {
#if TEST
        Tests();
#else
        bool first;
        using (var m = new System.Threading.Mutex(true, @"Local\JingYuStudyBoard.v1", out first))
        {
            if (!first)
            {
                foreach (var item in Windows())
                    if (ci.Equals(item.Value, Exe(self)))
                    {
                        if (IsIconic(item.Key))
                            ShowWindowAsync(item.Key, 9);
                        SetForegroundWindow(item.Key);
                        return;
                    }
                MessageBox.Show("静屿的另一个版本正在运行，请先退出该版本。", "静屿");
                return;
            }
            var app = new Application { ShutdownMode = ShutdownMode.OnMainWindowClose };
            var f = new Focus(false);
            f.w.Width = Math.Min(f.w.Width, SystemParameters.WorkArea.Width - 16);
            f.w.Height = Math.Min(f.w.Height, SystemParameters.WorkArea.Height - 16);
            app.SessionEnding += delegate
            {
                if (f.active)
                    f.Checkpoint();
                f.ending = true;
            };
            app.Run(f.w);
        }
#endif
    }
#if TEST
    static void Check(bool ok, string s)
    {
        if (!ok)
            throw new Exception(s);
        Console.WriteLine("OK " + s);
    }
    void Snap(string file, int width, int height)
    {
        var root = Find<Grid>("root");
        var size = new Size(width, height);
        for (int pass = 0; pass < 3; pass++)
        {
            Dispatcher.CurrentDispatcher.Invoke(DispatcherPriority.ApplicationIdle, new Action(delegate {}));
            root.InvalidateMeasure();
            root.Measure(size);
            root.Arrange(new Rect(size));
            root.UpdateLayout();
        }
        var bitmap = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(root);
        var enc = new PngBitmapEncoder();
        enc.Frames.Add(BitmapFrame.Create(bitmap));
        using (var fileout = File.Create(file + ".png")) enc.Save(fileout);
    }
    static void Tests()
    {
        var app = new Application();
        var f = new Focus(true);
        Check(f.Minutes() == 60, "60 min default");
        f.Snap("empty", 1120, 684);
        var example = Path.Combine(sys, "notepad.exe");
        f.Add(example);
        f.Add(example);
        Check(f.paths.Count == 1, "valid and deduplicated");
        Check(f.Allowed(example.ToUpperInvariant()) && !f.Allowed(@"C:\Temp\notepad.exe") && !f.Allowed(shell) &&
                  !f.Allowed(""),
              "path matching");
        Check(f.Allowed(Path.Combine(sys, "Taskmgr.exe")), "recovery");
        Check(!f.Valid(Exe(self)), "self exclusion");
        f.B("quick").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        f.Snap("apps", 970, 658);
        foreach (var cb in f.choices.Children.OfType<CheckBox>())
            if (new[] { "Word", "Excel", "计算器" }.Contains(Name((string)cb.Tag)))
                cb.IsChecked = true;
        f.B("ok").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Check(f.paths.Count >= 2, "multiple selection");
        f.StudioTests();
        f.TestComfort();
        f.JournalTests();
        f.ModeTests();
        f.B("start").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Check(f.confirm != null, "explicit confirmation");
        f.Snap("confirm", 970, 658);
        f.Dismiss();
        f.active = true;
        f.total = 3600;
        f.expectedEnd = DateTime.Now.AddHours(1);
        f.MakePill();
        f.Render();
        f.Paint(3599);
        Check(f.T("clock").Text == "00:59:59" && f.Find<Grid>("studio").Visibility == Visibility.Collapsed,
              "countdown and controls");
        f.Snap("live", 1366, 768);
        f.TestLayoutMenu();
        f.SetStyle(1);
        f.Snap("zen-active-dark", 1366, 768);
        f.SetStyle(2);
        f.Snap("zen-active-light", 1366, 768);
        f.SetStyle(0);
        f.SetTheme(1);
        f.Snap("live1", 1366, 768);
        f.SetTheme(2);
        f.Snap("live2", 1366, 768);
        f.SetTheme(0);
        f.Power("关机");
        Check(!f.Ready() && !f.B("ok").IsEnabled, "delay locked");
        f.Snap("power", 970, 658);
        f.Dismiss();
        Check(!f.delay.IsRunning && f.confirm == null, "cancelled");
        f.Power("重启");
        Check(!f.Ready() && !f.B("ok").IsEnabled, "restart locked");
        f.Dismiss();
        Check(ClockFace(28800) == "08:00:00", "8h max");
        Console.WriteLine(Windows().Count + " readable windows");
        if (Environment.GetEnvironmentVariable("REAL_DELAY") == "yes")
        {
            f.timer.Restart();
            f.Power("关机");
            System.Threading.Thread.Sleep(29300);
            f.UpdatePower();
            Check(!f.Ready(), "still locked at " + f.delay.ElapsedMilliseconds);
            System.Threading.Thread.Sleep(750);
            f.UpdatePower();
            Check(f.Ready() && f.B("ok").IsEnabled, "unlocked at " + f.delay.ElapsedMilliseconds);
            f.Dismiss();
            f.Power("重启");
            Check(!f.Ready(), "new request requires new wait");
            f.total = 30;
            f.oldWidth = 990;
            f.oldHeight = 700;
            f.Update();
            Check(!f.active && !f.delay.IsRunning && f.confirm == null &&
                      f.Find<Grid>("studio").Visibility == Visibility.Visible,
                  "expiry resets all state");
        }
    }
#endif
}
