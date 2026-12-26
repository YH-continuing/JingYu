using System;
using System.Linq;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Runtime.InteropServices;
using System.Reflection;
using System.Windows.Threading;

class Integration
{
    [DllImport("user32.dll")]
    static extern bool IsIconic(IntPtr hwnd);
    [DllImport("user32.dll")]
    static extern IntPtr GetThreadDesktop(uint id);
    [DllImport("kernel32.dll")]
    static extern uint GetCurrentThreadId();
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    static extern bool GetUserObjectInformation(IntPtr h, int i, System.Text.StringBuilder text, int size,
                                                out int bytes);
    static object appInstance;
    static Type focus;
    const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
    static object Call(string name, params object[] args)
    {
        return focus.GetMethod(name, flags).Invoke(appInstance, args);
    }
    static object Field(string name)
    {
        return focus.GetField(name, flags).GetValue(appInstance);
    }
    static void Set(string name, object val)
    {
        focus.GetField(name, flags).SetValue(appInstance, val);
    }
    static void Check(bool valid, string msg)
    {
        if (!valid)
            throw new InvalidOperationException(msg);
        Console.WriteLine("OK " + msg);
    }
    [STAThread]
    static int Main()
    {
        try
        {
            var name = new System.Text.StringBuilder(128);
            int n;
            Check(GetUserObjectInformation(GetThreadDesktop(GetCurrentThreadId()), 2, name, 256, out n) &&
                      name.ToString().StartsWith("JingYuTest"),
                  "isolated test desktop");
            return Run();
        }
        catch (Exception ex)
        {
            Console.WriteLine(ex);
            return 1;
        }
    }
    static T FindForm<T>(DependencyObject root, string name)
        where T : FrameworkElement
    {
        foreach (var node in LogicalTreeHelper.GetChildren(root).OfType<DependencyObject>())
        {
            var match = node as T;
            if (match != null && match.Name == name)
                return match;
            var inner = FindForm<T>(node, name);
            if (inner != null)
                return inner;
        }
        return null;
    }
    static void Click(Button b)
    {
        b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    }
    static int Run()
    {
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        focus = Assembly.LoadFrom("静屿.exe").GetType("Focus");
        appInstance = Activator.CreateInstance(focus, flags, null, new object[] { true }, null);
        var w = (Window)Field("w");
        Set("config", Path.GetFullPath("integration-settings.txt"));
        w.Show();
        double original = w.Width;
        string example = Path.Combine(Environment.SystemDirectory, "notepad.exe");
        Call("Add", example);
        Call("Nav", 1);
        Call("EditTask", null, DateTime.Today);
        w.UpdateLayout();
        Check(((Border)w.FindName("sheet")).ActualWidth >= 629 && ((Button)w.FindName("ok")).ActualWidth > 68,
              "visible editor header and save button");
        var choices = (StackPanel)Field("choices");
        var hidden = FindForm<TextBox>(choices, "taskNote");
        Check(!hidden.IsVisible && FindForm<Button>(choices, "taskMode5").IsVisible,
              "quick editor with optional settings hidden");
        Click(FindForm<Button>(choices, "taskDetails"));
        w.UpdateLayout();
        Check(hidden.IsVisible && !FindForm<Button>(choices, "taskMode5").IsVisible,
              "details view replaces preset grid");
        Click(FindForm<Button>(choices, "taskDetails"));
        var title = FindForm<TextBox>(choices, "taskTitle");
        title.Text = "阅读测试";
        Click(FindForm<Button>(choices, "taskMode2"));
        Click(FindForm<Button>(choices, "taskTiming"));
        FindForm<TextBox>(choices, "taskMin").Text = "1";
        Click((Button)w.FindName("alternate"));
        w.UpdateLayout();
        Check(!(bool)Field("active") && ((TextBlock)w.FindName("title")).Text.Contains("阅读"),
              "quick start waits for confirmation");
        Click((Button)w.FindName("ok"));
        w.UpdateLayout();
        Check((int)Field("currentMode") == 2 && ((TextBlock)w.FindName("clock")).Text == "00:00:00",
              "live reading timer starts at zero");
        ((DispatcherTimer)Field("tick")).Stop();
        Console.WriteLine("Visible {0}, style {1}, top {2}, size {3} x {4}, screen {5} x {6}", w.IsVisible,
                          w.WindowStyle, w.Topmost, w.Width, w.Height, SystemParameters.PrimaryScreenWidth,
                          SystemParameters.PrimaryScreenHeight);
        Check(w.IsVisible && w.WindowStyle == WindowStyle.None && w.Topmost &&
                  Math.Abs(w.Width - SystemParameters.PrimaryScreenWidth) < 1,
              "fullscreen");
        Check(File.ReadAllLines("integration-settings.txt").Contains(example), "save settings");
        w.Close();
        Check(w.IsVisible && (bool)Field("active"), "normal close rejected during session");
        var temp = new Window { Title = "Integration test", Width = 260, Height = 140 };
        temp.Show();
        var h = new WindowInteropHelper(temp).Handle;
        Call("InspectPath", h, example);
        Check(!w.Topmost && ((Window)Field("pill")).IsVisible, "allow selected window, display timer");
        Call("InspectPath", h, Path.Combine(Environment.SystemDirectory, "other-app.exe"));
        Dispatcher.CurrentDispatcher.Invoke(DispatcherPriority.ApplicationIdle, new Action(delegate {}));
        Check(w.Topmost && !((Window)Field("pill")).IsVisible, "restore focus board");
        Check(IsIconic(h), "minimize denied test window");
        Call("Power", "关机");
        Check(!((Button)w.FindName("ok")).IsEnabled, "no power action before delay");
        var sw = (System.Diagnostics.Stopwatch)Field("timer");
        Console.WriteLine("Waiting for one real minute on isolated test desktop");
        System.Threading.Thread.Sleep(30050);
        Call("Paint", 30);
        Check(((TextBlock)w.FindName("clock")).Text == "00:00:30", "reading elapsed display");
        Call("UpdatePower");
        Check(((Button)w.FindName("ok")).IsEnabled, "confirmation enabled after 30 seconds");
        Call("Dismiss");
        Call("Power", "重启");
        Check(!((Button)w.FindName("ok")).IsEnabled, "new delay after cancel");
        while (sw.ElapsedMilliseconds < 60000)
            System.Threading.Thread.Sleep(80);
        Call("Update");
        Console.WriteLine("Session duration (ms): " + sw.ElapsedMilliseconds);
        Check(!(bool)Field("active") && !w.Topmost && w.WindowStyle == WindowStyle.SingleBorderWindow &&
                  Math.Abs(w.Width - original) < 1 && Field("powerAction") != null &&
                  !((System.Diagnostics.Stopwatch)Field("delay")).IsRunning &&
                  ((TextBlock)w.FindName("title")).Text.Contains("完成"),
              "automatic restore and clear pending confirmation");
        w.UpdateLayout();
        Check(((Button)w.FindName("ok")).ActualWidth > 68, "visible review save button");
        Call("Dismiss");
        Call("Nav", 2);
        w.UpdateLayout();
        Check(((Grid)w.FindName("stats")).IsVisible, "records navigation");
        w.Close();
        temp.Close();
        Check(!w.IsVisible, "normal close works after session");
        string history = File.ReadAllText("studio-v4.json");
        Check(history.Contains("\"Minutes\":1") && history.Contains("\"Mode\":2") &&
                  history.Contains("阅读测试") && history == File.ReadAllText("studio-v4.backup.json"),
              "completed reading session and backup written");
        return 0;
    }
}
