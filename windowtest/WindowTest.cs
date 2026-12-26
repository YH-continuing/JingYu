using System;
using System.Linq;
using System.IO;
using System.Diagnostics;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Collections.Generic;
using System.Text;
using System.Threading;
using Path = System.IO.Path;

class WindowTest
{
    [DllImport("user32.dll")]
    static extern IntPtr GetThreadDesktop(uint id);
    [DllImport("kernel32.dll")]
    static extern uint GetCurrentThreadId();
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    static extern bool GetUserObjectInformation(IntPtr desk, int query, StringBuilder result, int len, out int cb);
    [DllImport("user32.dll")]
    static extern uint GetWindowThreadProcessId(IntPtr hwnd, out int pid);
    [DllImport("user32.dll")]
    static extern bool IsZoomed(IntPtr hwnd);
    [DllImport("user32.dll")]
    static extern bool IsIconic(IntPtr hwnd);
    [DllImport("user32.dll")]
    static extern bool IsWindowVisible(IntPtr hwnd);
    [DllImport("user32.dll")]
    static extern bool GetWindowRect(IntPtr hwnd, out Bounds rect);
    [DllImport("user32.dll")]
    static extern int GetSystemMetrics(int index);

    [StructLayout(LayoutKind.Sequential)]
    struct Bounds
    {
        public int X, Y, R, B;
        public int Width
        {
            get {
                return R - X;
            }
        }
        public int Height
        {
            get {
                return B - Y;
            }
        }
        public int MidX
        {
            get {
                return (X + R) / 2;
            }
        }
        public int MidY
        {
            get {
                return (Y + B) / 2;
            }
        }
        public override string ToString()
        {
            return String.Format("({0},{1}) {2}x{3}", X, Y, Width, Height);
        }
        public bool Near(Bounds orig)
        {
            return Math.Abs(orig.X - X) <= 3 && Math.Abs(orig.Y - Y) <= 3 && Math.Abs(orig.R - R) <= 3 &&
                   Math.Abs(orig.B - B) <= 3;
        }
    }
    static Bounds Read(IntPtr h)
    {
        Bounds r;
        if (!GetWindowRect(h, out r))
            throw new Exception("Window disappeared");
        return r;
    }
    static object instance;
    static Type cls;
    const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
    static object Call(string name, params object[] args)
    {
        var method = cls.GetMethods(flags).Single(m => m.Name == name && m.GetParameters().Length == args.Length);
        return method.Invoke(instance, args);
    }
    static object Get(string name)
    {
        return cls.GetField(name, flags).GetValue(instance);
    }
    static void Set(string name, object value)
    {
        cls.GetField(name, flags).SetValue(instance, value);
    }
    static bool InDesktop(uint thread, string expected)
    {
        int n;
        var sb = new StringBuilder(128);
        return GetUserObjectInformation(GetThreadDesktop(thread), 2, sb, 256, out n) && sb.ToString() == expected;
    }
    static int errors;
    static void Assert(bool ok, string what)
    {
        if (!ok)
            throw new InvalidOperationException(what);
    }
    static void Report(bool ok, string what)
    {
        Console.WriteLine((ok ? "OK " : "FAIL ") + what);
        if (!ok)
            errors++;
    }
    static void Pump(int ms)
    {
        Stopwatch t = Stopwatch.StartNew();
        do
        {
            Dispatcher.CurrentDispatcher.Invoke(DispatcherPriority.ApplicationIdle, new Action(delegate {}));
            Thread.Sleep(12);
        } while (t.ElapsedMilliseconds < ms);
    }
    static int Mock(int i)
    {
        var app = new Application();
        var w = new Window { Title = "JingYu Test " + i, Width = 293 + i * 23,
                             Height = 211 + i * 12,      Left = 37 + 83 * i,
                             Top = 81 + 40 * i,          WindowStartupLocation = WindowStartupLocation.Manual };
        w.Loaded += delegate
        {
            var h = new WindowInteropHelper(w).Handle;
            string file = "ready" + i + ".txt";
            if (!File.Exists(file))
            {
                File.WriteAllText(file + ".tmp", h.ToInt64().ToString());
                File.Move(file + ".tmp", file);
            }
        };
        var timeout = Stopwatch.StartNew();
        var period = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(100) };
        period.Tick += delegate
        {
            if (File.Exists("done") || timeout.Elapsed.TotalSeconds >= 45)
            {
                period.Stop();
                w.Close();
            }
        };
        period.Start();
        app.Run(w);
        return 0;
    }
    static int Run(string desktop)
    {
        string root = AppDomain.CurrentDomain.BaseDirectory;
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        cls = Assembly.LoadFrom(Path.Combine(root, "FocusUnderTest.exe")).GetType("Focus");
        instance = Activator.CreateInstance(cls, flags, null, new object[] { true }, null);
        Assert((bool)Get("testing"), "Expected testing=true");
        Set("config", Path.GetFullPath("config/apps.txt"));
        var data = Get("data");
        data.GetType().GetField("Chime").SetValue(data, false);
        var main = (Window)Get("w");
        main.Show();
        Pump(120);
        var handles = new List<IntPtr>();
        var paths = new List<string>();
        for (int i = 0; i < 4; i++)
        {
            IntPtr h = new IntPtr(long.Parse(File.ReadAllText("ready" + i + ".txt")));
            int pid;
            uint tid = GetWindowThreadProcessId(h, out pid);
            string p = Path.Combine(root, "StudyWindow" + i + ".exe");
            Assert(IsWindowVisible(h) && InDesktop(tid, desktop), "Refusing non-test desktop window");
            using (var proc = Process.GetProcessById(pid))
                Assert(String.Equals(proc.MainModule.FileName, p, StringComparison.OrdinalIgnoreCase),
                       "Refusing non-test process");
            handles.Add(h);
            paths.Add(p);
            Call("Add", p);
        }
        var before = handles.Select(Read).ToArray();
        Console.WriteLine("Initial " + string.Join(" | ", before));
        var list =
            (Dictionary<IntPtr, string>)cls.GetMethod("Windows", BindingFlags.Static | BindingFlags.NonPublic)
                .Invoke(null, null);
        Assert(handles.All(h => list.ContainsKey(h)), "Mock windows not discoverable");
        Call("Begin", 1);
        ((DispatcherTimer)Get("tick")).Stop();
        Assert((bool)Get("active"), "Session inactive");
        Pump(200);
        int W = GetSystemMetrics(0), H = GetSystemMetrics(1);
        Console.WriteLine("Screen {0}x{1}", W, H);
        Call("Launch", paths[0]);
        Pump(600);
        Report(IsZoomed(handles[0]), "launch maximizes first window " + Read(handles[0]));
        foreach (int mode in new[] { 1, 2, 3, 4, 5 })
        {
            var subset = handles.Take(mode == 3 || mode == 4 ? 4 : 2).ToList();
            if (cls.GetMethod("ApplyLayout", flags) == null)
            {
                Report(false, "ApplyLayout not compiled yet");
                break;
            }
            Call("ApplyLayout", mode, subset);
            Pump(480);
            var windows = subset.Select(Read).ToArray();
            var a = windows[0];
            var b = windows[1];
            bool ok = subset.All(h => !IsIconic(h) && !IsZoomed(h)) &&
                      windows.All(r => r.Width > 150 && r.Height > 100 && r.X >= -40 && r.Y >= -40 &&
                                       r.R <= W + 40 && r.B <= H + 40);
            if (mode == 1 || mode == 5)
            {
                double fraction = (double)a.Width / (a.Width + b.Width);
                ok &= Math.Abs(fraction - (mode == 1 ? .5 : .6)) < .036 && Math.Abs(a.R - b.X) < 60 &&
                      Math.Abs(a.Y - b.Y) < 32 && Math.Abs(a.Height - b.Height) < 32 && a.Height > H * .70 &&
                      a.Width + b.Width > W * .84;
            }
            else if (mode == 2)
            {
                ok &= Math.Abs(a.Height - b.Height) < 40 && Math.Abs(a.B - b.Y) < 60 && Math.Abs(a.X - b.X) < 32 &&
                      Math.Abs(a.Width - b.Width) < 32 && a.Width > W * .84 && a.Height + b.Height > H * .70;
            }
            else if (mode == 3)
            {
                ok &= windows.Select(r => r.X).Distinct().Count() == 4 &&
                      windows.Select(r => r.Y).Distinct().Count() == 4 &&
                      windows.Max(r => r.X) < windows.Min(r => r.R) &&
                      windows.Max(r => r.Y) < windows.Min(r => r.B);
            }
            else if (mode == 4)
            {
                ok &=
                    windows.Select(r => (r.MidX > W / 2 ? 1 : 0) + (r.MidY > H / 2 ? 2 : 0)).Distinct().Count() ==
                        4 &&
                    windows.All(r => r.Width > W * .36 && r.Width < W * .57 && r.Height > H * .30 &&
                                     r.Height < H * .58);
            }
            Report(ok, "mode " + mode + " " + string.Join(" | ", windows));
            // Go through the board and click the first app a second time. Its siblings must stay tiled.
            Call("Home");
            Pump(100);
            Call("Launch", paths[0]);
            Pump(225);
            Report(subset.Select((h, i) => !IsZoomed(h) && Read(h).Near(windows[i])).All(pass => pass),
                   "manual layout preserved across app switch " + mode);
        }
        Call("Finish");
        Pump(550);
        Report(!(bool)Get("active"), "finish unlock");
        for (int i = 0; i < 4; i++)
        {
            var current = Read(handles[i]);
            Report(!IsZoomed(handles[i]) && !IsIconic(handles[i]) && current.Near(before[i]),
                   "restore " + i + " " + current);
        }
        Call("Dismiss");
        // Further sessions exercise the optional automatic tiling and original-size launch modes.
        // Lecture mode overrides the normal "maximize" preference for this session only.
        var lecture = Activator.CreateInstance(cls.GetNestedType("StudyItem"));
        lecture.GetType().GetField("Mode").SetValue(lecture, 4);
        lecture.GetType().GetField("Title").SetValue(lecture, "网课测试");
        lecture.GetType().GetField("Day").SetValue(lecture, DateTime.Today.ToString("yyyy-MM-dd"));
        ((System.Collections.IList)data.GetType().GetField("Tasks").GetValue(data)).Add(lecture);
        Call("LoadTask", lecture, DateTime.Today);
        Call("Begin", 1);
        ((DispatcherTimer)Get("tick")).Stop();
        for (int i = 0; i < 4; i++)
        {
            Call("Launch", paths[i]);
            Pump(480);
            var rects = handles.Take(i + 1).Select(Read).ToArray();
            string geometry = string.Join(" | ", rects);
            if (i == 0)
                Report(IsZoomed(handles[0]), "auto first " + geometry);
            if (i == 1)
                Report(Math.Abs(rects[0].R - rects[1].X) < 45 && Math.Abs(rects[0].Width - rects[1].Width) < 40,
                       "auto pair " + geometry);
            if (i == 2)
                Report(rects.Max(r => r.Height) > H * .80 && rects.Count(r => r.Height < H * .64) == 2,
                       "auto triple " + geometry);
            if (i == 3)
                Report(rects.Select(r => (r.MidX > W / 2 ? 1 : 0) + (r.MidY > H / 2 ? 2 : 0)).Distinct().Count() ==
                           4,
                       "auto tile " + geometry);
        }
        Call("ApplyLayout", 5, handles.Take(2).ToList());
        Pump(260);
        var manual = handles.Take(2).Select(Read).ToArray();
        Call("Home");
        Pump(90);
        Call("Launch", paths[1]);
        Pump(225);
        Report(handles.Take(2).Select((h, i) => Read(h).Near(manual[i])).All(pass => pass),
               "manual layout overrides auto split");
        Call("RestoreWindows");
        Pump(400);
        Report(handles.Select((h, i) => Read(h).Near(before[i])).All(s => s), "explicit restore");
        Call("Finish");
        Pump(180);
        Call("Dismiss");
        Report((int)data.GetType().GetField("LaunchStyle").GetValue(data) == 0,
               "lecture does not overwrite launch preference");
        Call("Detach");
        data.GetType().GetField("LaunchStyle").SetValue(data, 2);
        Call("Begin", 1);
        ((DispatcherTimer)Get("tick")).Stop();
        Call("Launch", paths[0]);
        Pump(280);
        Report(Read(handles[0]).Near(before[0]) && !IsZoomed(handles[0]), "preserve launch geometry");
        Call("Finish");
        Pump(180);
        Call("Dismiss");
        main.Close();
        return errors == 0 ? 0 : 1;
    }
    [STAThread]
    static int Main(string[] args)
    {
        try
        {
            Assert(args.Length == 2 && args[0].StartsWith("JingYuTest") && args[0].Length == 42 &&
                       InDesktop(GetCurrentThreadId(), args[0]),
                   "Not running on isolated test desktop");
            int i = int.Parse(args[1]);
            Console.WriteLine("Isolated process {0} loaded", i);
            if (i < 4)
                return Mock(i);
            return Run(args[0]);
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine(ex);
            return 2;
        }
    }
}
