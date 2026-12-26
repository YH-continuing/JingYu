using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Threading;

internal class RecoveryTest
{
    [DllImport("user32.dll")] static extern IntPtr GetThreadDesktop(uint id);
    [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
    [DllImport("user32.dll", CharSet=CharSet.Unicode)] static extern bool GetUserObjectInformation(
        IntPtr h, int i, StringBuilder text, int size, out int bytes);
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out int id);

    const BindingFlags Flags=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
    static Type focus;
    static object subject;
    static object Call(string method, params object[] args) {
        return focus.GetMethod(method, Flags).Invoke(subject, args);
    }
    static object Get(string field) {
        return focus.GetField(field, Flags).GetValue(subject);
    }
    static void Check(bool value, string label) {
        if(!value) throw new InvalidOperationException(label);
    }
    static void CheckIsolated() {
        var desktop=new StringBuilder(256);
        int bytes;
        Check(GetUserObjectInformation(GetThreadDesktop(GetCurrentThreadId()),2,desktop,512,out bytes)
              && desktop.ToString().StartsWith("JingYuRecoveryTest"), "Unexpected desktop");
        string parent=AppDomain.CurrentDomain.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar);
        string cwd=Environment.CurrentDirectory;
        Check(String.Equals(parent,Directory.GetParent(cwd).FullName,StringComparison.OrdinalIgnoreCase)
              && Path.GetFileName(cwd).StartsWith("case-"), "Unexpected working folder");
    }
    static void CheckForeground() {
        IntPtr h=GetForegroundWindow();
        if(h==IntPtr.Zero)return;
        int id;
        GetWindowThreadProcessId(h,out id);
        Check(id==Process.GetCurrentProcess().Id,"Unexpected foreground window, aborting test");
    }
    [STAThread] static int Main(string[] args) {
        try {
            CheckIsolated();
            Check(args.Length==1,"Expected one stage parameter");
            var app=new Application{ ShutdownMode=ShutdownMode.OnExplicitShutdown };
            var payload=Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,@"..\v4\静屿.exe"));
            focus=Assembly.LoadFrom(payload).GetType("Focus",true);
            Check(focus.GetMethod("RecoverSessions", Flags)!=null, "Payload not yet built with RecoverSessions");
            subject=Activator.CreateInstance(focus, Flags, null, new object[]{true},null);
            string config=Path.GetFullPath("apps-v4.txt");
            focus.GetField("config",Flags).SetValue(subject,config);
            Check((string)Get("config")==config && (string)focus.GetProperty("DataPath",Flags).GetValue(subject,null)
              ==Path.GetFullPath("studio-v4.json"),"Unexpected data location");
            Console.WriteLine("Isolated stage "+args[0]+", PID "+Process.GetCurrentProcess().Id);
            if(args[0]=="start") {
                var window=(Window)Get("w");
                window.Show();
                CheckForeground();
                Call("Begin",1);
                ((DispatcherTimer)Get("tick")).Stop();
                var timer=(Stopwatch)Get("timer");
                Check(timer.IsRunning,"Timer not running");
                while(timer.ElapsedMilliseconds<8150) {
                    Thread.Sleep(125);
                    CheckForeground();
                    Call("Update");
                }
                var files=Directory.GetFiles(".","pending-*.json");
                Check(files.Length==1,"Expected one checkpoint; observed "+files.Length);
                Console.WriteLine("Aborting own test process at "+timer.ElapsedMilliseconds+" ms; checkpoint "+files[0]);
                Console.Out.Flush();
                Environment.Exit(77);
            }
            Check(args[0]=="recover"||args[0]=="repeat"||args[0]=="replay","Unknown stage");
            Call("Load");
            Call("RecoverSessions");
            Call("Save");
            return 0;
        }catch(Exception ex){Console.WriteLine(ex);return 1;}
    }
}
