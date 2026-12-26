using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using Path = System.IO.Path;

partial class Focus
{
    [StructLayout(LayoutKind.Sequential)]
    struct NativePoint
    {
        public int X, Y;
    }
    [StructLayout(LayoutKind.Sequential)]
    struct Bounds
    {
        public int Left, Top, Right, Bottom;
        public Bounds(int x, int y, int w, int h)
        {
            Left = x;
            Top = y;
            Right = x + w;
            Bottom = y + h;
        }
        public int Width
        {
            get {
                return Right - Left;
            }
        }
        public int Height
        {
            get {
                return Bottom - Top;
            }
        }
    }
    [StructLayout(LayoutKind.Sequential)]
    struct Placement
    {
        public int size, flags, show;
        public NativePoint min, max;
        public Bounds normal;
    }
    [StructLayout(LayoutKind.Sequential)]
    struct Display
    {
        public int size;
        public Bounds monitor, work;
        public uint flags;
    }
    [DllImport("user32.dll")]
    static extern bool GetWindowPlacement(IntPtr h, ref Placement info);
    [DllImport("user32.dll")]
    static extern bool SetWindowPlacement(IntPtr h, ref Placement info);
    [DllImport("user32.dll")]
    static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int width, int height, uint flags);
    [DllImport("user32.dll")]
    static extern bool GetWindowRect(IntPtr h, out Bounds b);
    [DllImport("user32.dll")]
    static extern IntPtr MonitorFromWindow(IntPtr h, uint flag);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    static extern bool GetMonitorInfo(IntPtr monitor, ref Display info);
    [DllImport("user32.dll")]
    static extern bool IsZoomed(IntPtr h);
    [DllImport("user32.dll")]
    static extern bool IsWindow(IntPtr h);
    [DllImport("user32.dll")]
    static extern bool IsWindowEnabled(IntPtr h);
    [DllImport("user32.dll")]
    static extern IntPtr GetWindow(IntPtr h, uint command);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    static extern int GetWindowText(IntPtr h, StringBuilder text, int max);
    [DllImport("dwmapi.dll")]
    static extern int DwmGetWindowAttribute(IntPtr h, int key, out int result, int length);
    class Remembered
    {
        public Placement Before;
        public int Pid;
        public string File;
        public List<IntPtr> ManualGroup;
    }
    readonly Dictionary<IntPtr, Remembered> savedWindows = new Dictionary<IntPtr, Remembered>();
    readonly List<IntPtr> opened = new List<IntPtr>();
    readonly Dictionary<string, long> awaiting = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
    int layoutEpoch, sessionStyle;
    long pollAfter;
    readonly string[] layoutTitles = { "最大化", "左右对半", "上下分屏", "层叠窗口", "平铺窗口", "左右 6∶4" };
    static readonly string[] launchTitles = { "最大化", "自动分屏", "保持原样" };
    bool Eligible(IntPtr h, out string p)
    {
        p = "";
        if (h == IntPtr.Zero || !IsWindow(h) || !IsWindowVisible(h) || !IsWindowEnabled(h))
            return false;
        int id;
        GetWindowThreadProcessId(h, out id);
        if (id == self || id <= 0)
            return false;
        int style = GetWindowLongW(h, -16);
        int ex = GetWindowLongW(h, -20);
        if ((style & 0x40000000) != 0 || (style & 0x40000) == 0 || (ex & 0x80) != 0 ||
            GetWindow(h, 4) != IntPtr.Zero || GetWindowTextLengthW(h) == 0)
            return false;
        var cls = new StringBuilder(128);
        GetClassName(h, cls, 128);
        if (cls.ToString() == "#32770")
            return false;
        int hidden = 0;
        try
        {
            if (DwmGetWindowAttribute(h, 14, out hidden, 4) == 0 && hidden != 0)
                return false;
        }
        catch
        {
        }
        p = WindowPath(h, id);
        return !string.IsNullOrEmpty(p) && !Special(p) && !ci.Equals(p, shell) && paths.Contains(p, ci);
    }
    bool Resizable(IntPtr h)
    {
        string p;
        return Eligible(h, out p);
    }
    bool Capture(IntPtr h)
    {
        string p;
        if (!Eligible(h, out p))
            return false;
        int pid;
        GetWindowThreadProcessId(h, out pid);
        Remembered prior;
        if (savedWindows.TryGetValue(h, out prior) && prior.Pid == pid && ci.Equals(prior.File, p))
            return true;
        var pl = new Placement { size = Marshal.SizeOf(typeof(Placement)) };
        if (!GetWindowPlacement(h, ref pl))
            return false;
        savedWindows[h] = new Remembered { Before = pl, Pid = pid, File = p };
        return true;
    }
    void RestoreWindows()
    {
        layoutEpoch++;
        awaiting.Clear();
        opened.Clear();
        foreach (var pair in savedWindows)
        {
            var h = pair.Key;
            var prior = pair.Value;
            if (!IsWindow(h))
                continue;
            int pid;
            GetWindowThreadProcessId(h, out pid);
            if (pid != prior.Pid || !ci.Equals(prior.File, WindowPath(h, pid)) || !paths.Contains(prior.File, ci))
                continue;
            var pl = prior.Before;
            pl.flags |= 4; // WPF_ASYNCWINDOWPLACEMENT keeps a hung app from blocking session completion.
            SetWindowPlacement(h, ref pl);
        }
        savedWindows.Clear();
    }
    void WorkspaceStart()
    {
        savedWindows.Clear();
        awaiting.Clear();
        opened.Clear();
        layoutEpoch++;
        pollAfter = 0;
        sessionStyle = currentMode == 4 ? 1 : data.LaunchStyle;
    }
    void WorkspaceStop()
    {
        if (data.Restore)
            RestoreWindows();
        else
        {
            layoutEpoch++;
            awaiting.Clear();
            opened.Clear();
            savedWindows.Clear();
        }
    }
    void Later(int ms, Action fn)
    {
        int token = layoutEpoch;
        var delayTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(ms) };
        delayTimer.Tick += delegate
        {
            delayTimer.Stop();
            if (active && layoutEpoch == token)
                fn();
        };
        delayTimer.Start();
    }
    Bounds Available()
    {
        var info = new Display { size = Marshal.SizeOf(typeof(Display)) };
        var monitor = MonitorFromWindow(new WindowInteropHelper(w).Handle, 1);
        if (GetMonitorInfo(monitor, ref info))
            return info.work;
        return new Bounds(0, 0, (int)SystemParameters.WorkArea.Width, (int)SystemParameters.WorkArea.Height);
    }
    // Only visible, resizable top-level windows explicitly opened or picked by the user are moved.
    static Bounds[] ArrangeRects(Bounds space, int mode, int count)
    {
        var rects = new Bounds[count];
        if (count == 0)
            return rects;
        int x = space.Left, y = space.Top, width = space.Width, height = space.Height;
        if (mode == 3)
        {
            int layers = Math.Min(count, 8);
            int step = Math.Max(16, Math.Min(48, Math.Min(width / 3, height / 3) / Math.Max(1, layers - 1)));
            int dx = step * (layers - 1);
            for (int i = 0; i < count; i++)
            {
                int k = i % layers;
                rects[i] = new Bounds(x + step * k, y + step * k, width - dx, height - dx);
            }
        }
        else if (count == 2 && (mode == 1 || mode == 2 || mode == 5))
        {
            int cut = mode == 5 ? width * 3 / 5 : width / 2;
            rects[0] = mode == 2 ? new Bounds(x, y, width, height / 2) : new Bounds(x, y, cut, height);
            rects[1] = mode == 2 ? new Bounds(x, y + height / 2, width, height - height / 2)
                                 : new Bounds(x + cut, y, width - cut, height);
        }
        else if (count == 3 && width >= height)
        {
            rects[0] = new Bounds(x, y, width / 2, height);
            rects[1] = new Bounds(x + width / 2, y, width - width / 2, height / 2);
            rects[2] = new Bounds(x + width / 2, y + height / 2, width - width / 2, height - height / 2);
        }
        else
        {
            int cols = Math.Max(1, (int)Math.Ceiling(Math.Sqrt(count)));
            if (height > width && count == 2)
                cols = 1;
            int rows = (count + cols - 1) / cols;
            for (int i = 0; i < count; i++)
            {
                int row = i / cols, col = i % cols, inRow = Math.Min(cols, count - row * cols);
                int l = width * col / inRow, top = height * row / rows;
                rects[i] =
                    new Bounds(x + l, y + top, width * (col + 1) / inRow - l, height * (row + 1) / rows - top);
            }
        }
        return rects;
    }
    void Bring(IntPtr h)
    {
        if (!active || !IsWindow(h))
            return;
        w.Topmost = false;
        SetForegroundWindow(h);
    }
    // A manually arranged group keeps its layout until explicitly rearranged or restored.
    // Include the original process ID and path in the check because HWNDs are recycled.
    List<IntPtr> ManualGroupFor(IntPtr h)
    {
        Remembered saved;
        if (!savedWindows.TryGetValue(h, out saved) || saved.ManualGroup == null)
            return null;
        int pid;
        GetWindowThreadProcessId(h, out pid);
        if (pid != saved.Pid || !ci.Equals(WindowPath(h, pid), saved.File))
            return null;
        return saved.ManualGroup;
    }
    void ShowWindowGroup(IntPtr selected, List<IntPtr> group)
    {
        // Lower the board first. Raising only the clicked window would leave its siblings behind it.
        w.Topmost = false;
        foreach (var h in group)
        {
            if (h == selected || !Resizable(h) ||
                (group == opened ? ManualGroupFor(h) != null : ManualGroupFor(h) != group) || IsIconic(h))
                continue;
            // SWP_NOSIZE | SWP_NOMOVE | SWP_NOACTIVATE | SWP_NOOWNERZORDER | SWP_ASYNCWINDOWPOS
            SetWindowPos(h, IntPtr.Zero, 0, 0, 0, 0, 0x4213u);
        }
        if (IsIconic(selected))
            ShowWindowAsync(selected, 9);
        SetWindowPos(selected, IntPtr.Zero, 0, 0, 0, 0, 0x4213u);
        Bring(selected);
    }
    void ApplyLayout(int mode, List<IntPtr> hwnds)
    {
        ArrangeWorkspace(mode, hwnds, true);
    }
    void ArrangeWorkspace(int mode, List<IntPtr> hwnds, bool manual)
    {
        if (!active || mode < 0 || mode >= layoutTitles.Length)
            return;
        var targets = hwnds.Distinct().Where(Capture).ToList();
        if (targets.Count == 0)
        {
            Info("未找到可以调整的窗口。请先打开应用，关闭弹窗后再试。");
            return;
        }
        if ((mode == 1 || mode == 2 || mode == 5) && targets.Count != 2)
        {
            Info("这个布局需要两个可调整的窗口。");
            return;
        }
        layoutEpoch++;
        w.Topmost = false;
        foreach (var h in targets)
        {
            if (!opened.Contains(h))
                opened.Add(h);
            savedWindows[h].ManualGroup = manual && mode != 0 && targets.Count > 1 ? targets : null;
        }
        var selected = targets.Last();
        if (mode == 0 || targets.Count == 1)
        {
            foreach (var h in targets)
            {
                if ((GetWindowLongW(h, -16) & 0x10000) != 0)
                    ShowWindowAsync(h, 3);
                else if (IsIconic(h))
                    ShowWindowAsync(h, 9);
            }
            Bring(selected);
            return;
        }
        var rects = ArrangeRects(Available(), mode, targets.Count);
        bool restore = false;
        foreach (var h in targets)
        {
            if (IsIconic(h) || IsZoomed(h))
            {
                ShowWindowAsync(h, 9);
                restore = true;
            }
        }
        Action move = delegate
        {
            if (!active)
                return;
            for (int i = 0; i < targets.Count; i++)
            {
                var h = targets[i];
                string file;
                if (!Eligible(h, out file) || !savedWindows.ContainsKey(h) ||
                    !ci.Equals(file, savedWindows[h].File))
                    continue;
                var r = rects[i];
                SetWindowPos(h, IntPtr.Zero, r.Left, r.Top, r.Width, r.Height, 0x4000u | 0x10u | 0x200u);
            }
            Bring(selected);
        };
        if (restore)
        {
            Bring(selected);
            Later(110, move);
        }
        else
            move();
    }
    void ManageOpened(IntPtr h)
    {
        if (!active)
            return;
        opened.RemoveAll(win => !Resizable(win));
        bool already = opened.Contains(h);
        if (!Resizable(h))
        {
            if (IsIconic(h))
                ShowWindowAsync(h, 9);
            Bring(h);
            return;
        }
        if (!already)
            opened.Add(h);
        var group = ManualGroupFor(h);
        if (group != null)
        {
            ShowWindowGroup(h, group);
            return;
        }
        if (already && sessionStyle == 1 && !IsIconic(h))
        {
            ShowWindowGroup(h, opened);
            return;
        }
        if (sessionStyle == 2)
        {
            if (IsIconic(h))
                ShowWindowAsync(h, 9);
            Bring(h);
            return;
        }
        if (sessionStyle == 1 && opened.Count > 1)
        {
            var subset = opened.Where(x => x == h || (!IsIconic(x) && ManualGroupFor(x) == null))
                             .Reverse()
                             .Take(4)
                             .Reverse()
                             .ToList();
            if (!subset.Contains(h))
            {
                if (subset.Count == 4)
                    subset.RemoveAt(0);
                subset.Add(h);
            }
            ArrangeWorkspace(subset.Count == 2 ? 1 : 4, subset, false);
            Bring(h);
        }
        else
            ArrangeWorkspace(0, new List<IntPtr> { h }, false);
    }
    void PendingWindows()
    {
        if (awaiting.Count == 0 || timer.ElapsedMilliseconds < pollAfter)
            return;
        pollAfter = timer.ElapsedMilliseconds + 300;
        var visible = Windows();
        foreach (var p in awaiting.Keys.ToList())
        {
            if (timer.ElapsedMilliseconds >= awaiting[p])
            {
                awaiting.Remove(p);
                continue;
            }
            var win = visible.FirstOrDefault(k => ci.Equals(k.Value, p) && Resizable(k.Key)).Key;
            if (win == IntPtr.Zero)
                continue;
            awaiting.Remove(p);
            if (Find<Grid>("overlay").Visibility != Visibility.Visible)
                ManageOpened(win);
        }
    }
    void Launch(string p)
    {
        if (!active || !paths.Contains(p, ci))
            return;
        try
        {
            var matches = Windows().Where(k => ci.Equals(k.Value, p)).Select(k => k.Key).ToList();
            var win = matches.FirstOrDefault(h => Resizable(h) && ManualGroupFor(h) != null);
            if (win == IntPtr.Zero)
                win = matches.FirstOrDefault(Resizable);
            if (win == IntPtr.Zero)
                win = matches.FirstOrDefault();
            if (win != IntPtr.Zero)
            {
                awaiting.Remove(p);
                ManageOpened(win);
                return;
            }
            if (awaiting.ContainsKey(p))
                return;
            w.Topmost = false;
            var start =
                new ProcessStartInfo(p) { WorkingDirectory = Path.GetDirectoryName(p), UseShellExecute = true };
            if (sessionStyle == 0)
                start.WindowStyle = ProcessWindowStyle.Maximized;
            var proc = Process.Start(start);
            if (proc != null)
                proc.Dispose();
            awaiting[p] = timer.ElapsedMilliseconds + 25000;
        }
        catch
        {
            Home();
            Info("无法打开 " + Name(p) + "。请检查应用位置和权限。");
        }
    }
    static string WindowLabel(IntPtr h, string file)
    {
        var title = new StringBuilder(220);
        GetWindowText(h, title, title.Capacity);
        return Name(file) + "   ·   " + title;
    }
    void WorkspaceMenu()
    {
        if (!active)
            return;
        Home();
        awaiting.Clear();
        layoutEpoch++;
        var options = Windows()
                          .Where(k => paths.Contains(k.Value, ci) && Resizable(k.Key))
                          .OrderBy(k => opened.Contains(k.Key) ? opened.IndexOf(k.Key) : int.MaxValue)
                          .ToList();
        RenderWorkspaceMenu(
            options.Select(k => new KeyValuePair<IntPtr, string>(k.Key, WindowLabel(k.Key, k.Value))).ToList(),
            ApplyLayout);
    }
    void RenderWorkspaceMenu(List<KeyValuePair<IntPtr, string>> options, Action<int, List<IntPtr>> apply)
    {
        FormDialog("窗口布局",
                   options.Count == 0 ? "先从专注页打开学习应用。固定大小的窗口和对话框不能分屏。"
                                      : "勾选窗口后选择布局。从专注页切换应用时会保留分屏。",
                   "", null, 610);
        var checks = new List<CheckBox>();
        var holder = new StackPanel();
        var scroll = new ScrollViewer { Content = holder, VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                                        MaxHeight = 194 };
        choices.Children.Add(scroll);
        foreach (var kv in options)
        {
            var line = Text(kv.Value, 14);
            line.Width = 466;
            bool pick = opened.Count > 0 ? opened.Contains(kv.Key) && checks.Count < 4 : checks.Count < 2;
            var cb = new CheckBox { Content = line,
                                    IsChecked = pick,
                                    Tag = kv.Key,
                                    ToolTip = line.Text,
                                    Padding = new Thickness(8, 0, 0, 0),
                                    VerticalContentAlignment = VerticalAlignment.Center,
                                    Margin = new Thickness(6, 8, 0, 8) };
            holder.Children.Add(cb);
            checks.Add(cb);
        }
        var group = new UniformGrid { Rows = 2, Columns = 3, Margin = new Thickness(-4, 14, -4, 8) };
        var buttons = new List<Button>();
        bool reverse = false;
        if (options.Count > 0)
            choices.Children.Add(group);
        for (int i = 0; i < layoutTitles.Length; i++)
        {
            int mode = i;
            var btn = Make("", delegate {
                var set = checks.Where(c => c.IsChecked == true).Select(c => (IntPtr)c.Tag).ToList();
                if (reverse)
                    set.Reverse();
                Dismiss();
                apply(mode, set);
            });
            btn.Margin = new Thickness(4);
            btn.Padding = new Thickness(6, 8, 6, 8);
            var stack = new StackPanel();
            var diagram = new Canvas { Width = 44, Height = 25, HorizontalAlignment = HorizontalAlignment.Center };
            var boxes = i == 3 ? new[] { new Bounds(0, 0, 35, 19), new Bounds(9, 5, 35, 19) }
                               : ArrangeRects(new Bounds(0, 0, 44, 24), i,
                                              i == 0   ? 1
                                              : i == 4 ? 4
                                                       : 2);
            foreach (var pos in boxes)
            {
                var cell = new Border { Width = pos.Width - 2,
                                        Height = pos.Height - 2,
                                        BorderThickness = new Thickness(1.3),
                                        CornerRadius = new CornerRadius(2),
                                        BorderBrush = PaintOf("Accent"),
                                        Background = PaintOf("Tint") };
                Canvas.SetLeft(cell, pos.Left);
                Canvas.SetTop(cell, pos.Top);
                diagram.Children.Add(cell);
            }
            stack.Children.Add(diagram);
            var title = Text(layoutTitles[i], 14);
            title.Margin = new Thickness(0, 5, 0, 0);
            stack.Children.Add(title);
            btn.Content = stack;
            group.Children.Add(btn);
            buttons.Add(btn);
        }
        Action redraw = delegate
        {
            int count = checks.Count(c => c.IsChecked == true);
            for (int i = 0; i < buttons.Count; i++)
                buttons[i].IsEnabled = i == 0 ? count > 0 : i == 3 || i == 4 ? count >= 2 : count == 2;
        };
        foreach (var cb in checks)
            cb.Click += delegate
            {
                redraw();
            };
        redraw();
        if (options.Count > 1)
        {
            var flip = new CheckBox { Content = "交换排列顺序", Foreground = PaintOf("Ink"), FontSize = 14,
                                      Margin = new Thickness(5, 4, 0, 4),
                                      VerticalContentAlignment = VerticalAlignment.Center };
            flip.Click += delegate
            {
                reverse = flip.IsChecked == true;
            };
            choices.Children.Add(flip);
        }
        if (savedWindows.Count > 0)
            ExtraButton("还原窗口位置", delegate {
                RestoreWindows();
                Home();
            });
    }
#if TEST
    void TestLayoutMenu()
    {
        var demo = new List<KeyValuePair<IntPtr, string>> {
            new KeyValuePair<IntPtr, string>(new IntPtr(101), "Word    ·    课程笔记.docx"),
            new KeyValuePair<IntPtr, string>(new IntPtr(102), "PDF 阅读器    ·    高等数学练习.pdf"),
            new KeyValuePair<IntPtr, string>(new IntPtr(103), "记事本    ·    今日复习提纲.txt")
        };
        int selectedMode = -1;
        List<IntPtr> selection = null;
        // Render and test the real controls without enumerating or moving actual windows.
        RenderWorkspaceMenu(demo, delegate(int mode, List<IntPtr> ids) {
            selectedMode = mode;
            selection = ids;
        });
        Snap("layouts", 1366, 768);
        var grid = choices.Children.OfType<UniformGrid>().Single();
        var holder = (StackPanel)choices.Children.OfType<ScrollViewer>().First().Content;
        var third = holder.Children.OfType<CheckBox>().ElementAt(2);
        var halves = (Button)grid.Children[1];
        Check(halves.IsEnabled, "layout selection supports a pair");
        third.IsChecked = true;
        third.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Check(!halves.IsEnabled && ((Button)grid.Children[4]).IsEnabled, "three windows require grid or cascade");
        third.IsChecked = false;
        third.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        var reverse = choices.Children.OfType<CheckBox>().Single();
        reverse.IsChecked = true;
        reverse.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        halves.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Check(selectedMode == 1 && selection != null &&
                  selection.SequenceEqual(new[] { demo[1].Key, demo[0].Key }),
              "reverse layout order");
        Dismiss();
    }
    static void LayoutMathTestsCore()
    {
        foreach (int mode in new[] { 1, 2, 4, 5 })
        {
            foreach (int n in mode == 4 ? new[] { 2, 3, 4, 5 } : new[] { 2 })
            {
                var boxes = ArrangeRects(new Bounds(-100, 30, 1537, 849), mode, n);
                if (boxes.Sum(b => b.Width * b.Height) != 1537 * 849)
                    throw new InvalidOperationException("layout geometry");
            }
        }
    }
#endif
}
