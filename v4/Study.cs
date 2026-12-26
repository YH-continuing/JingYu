using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Linq;
using System.Globalization;
using System.IO;
using System.Text;

partial class Focus
{
    public class StudyItem
    {
        public string Id = Guid.NewGuid().ToString("N"), Title = "", Category = "未分类", Day = "", Time = "",
                      Repeat = "单次", Note = "", PlanName = "";
        public int Minutes = 25, Rounds = 1, Priority, Mode;
        public List<string> Marked = new List<string>(), Reopened = new List<string>(), Skip = new List<string>();
    }
    Action extra;
    bool validateExtra;
    Func<bool> validateForm;
    StudyItem linked;
    DateTime linkDate;
    long lastBlock;
    int blockCount;
    bool linking;
    static readonly string[] repeating = { "单次", "每天", "工作日", "每周" };
    static string KeyDay(DateTime d)
    {
        return d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
    }
    static DateTime ParseDay(string s)
    {
        DateTime n;
        return DateTime.TryParseExact(s, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out n)
                   ? n
                   : DateTime.MinValue;
    }
    static string CleanCategory(string s)
    {
        return string.IsNullOrWhiteSpace(s) ? "未分类" : s.Trim();
    }
    string CurrentCategory()
    {
        return CleanCategory(linked == null ? data.Category : linked.Category);
    }
    static string Duration(int m)
    {
        return m < 60 ? m + " 分钟" : m % 60 == 0 ? m / 60 + " 小时" : m / 60 + " 小时 " + m % 60 + " 分";
    }
    Brush CategoryBrush(string category)
    {
        string[] night = { "#83DDC0", "#F5B486", "#8FB9FF", "#BAA6FF", "#F89AB2",
                           "#55C9DE", "#E2D175", "#C7DF94", "#D8A9DF", "#F39174" };
        string[] day = { "#148576", "#BE642B", "#306BCB", "#895AC1", "#B83F74",
                         "#137C97", "#967305", "#578433", "#A159AD", "#B9463B" };
        var name = CleanCategory(category);
        if (name == "未分类")
            return PaintOf("Muted");
        int hash = 0;
        foreach (char c in name)
            hash = (hash * 37 + (int)c) % 100003;
        return ColorOf((LightPalette ? day : night)[hash % night.Length]);
    }
    void NormalizeTasks()
    {
        if (data.Tasks == null)
            data.Tasks = new List<StudyItem>();
        data.Tasks.RemoveAll(t => t == null || string.IsNullOrWhiteSpace(t.Id) ||
                                  string.IsNullOrWhiteSpace(t.Title) || ParseDay(t.Day) == DateTime.MinValue);
        foreach (var t in data.Tasks)
        {
            t.Category = CleanCategory(t.Category);
            t.Mode = SafeMode(t.Mode);
            t.Minutes = Math.Max(1, Math.Min(480, t.Minutes));
            t.Rounds = Math.Max(1, Math.Min(30, t.Rounds));
            if (!repeating.Contains(t.Repeat))
                t.Repeat = "单次";
            if (t.Marked == null)
                t.Marked = new List<string>();
            if (t.Reopened == null)
                t.Reopened = new List<string>();
            if (t.Skip == null)
                t.Skip = new List<string>();
        }
        data.Category = CleanCategory(data.Category);
        foreach (var entry in data.Log)
            entry.Category = CleanCategory(entry.Category);
    }
    bool Occurs(StudyItem t, DateTime d)
    {
        var first = ParseDay(t.Day);
        if (d.Date < first || t.Skip.Contains(KeyDay(d)))
            return false;
        switch (t.Repeat)
        {
        case "每天":
            return true;
        case "每周":
            return first.DayOfWeek == d.DayOfWeek;
        case "工作日":
            return d.DayOfWeek != DayOfWeek.Sunday && d.DayOfWeek != DayOfWeek.Saturday;
        default:
            return first == d.Date;
        }
    }
    List<StudyItem> TasksOn(DateTime d)
    {
        return data.Tasks.Where(t => Occurs(t, d)).ToList();
    }
    int Studied(StudyItem t, DateTime d)
    {
        var key = KeyDay(d);
        return data.Log.Where(e => e.TaskId == t.Id && e.PlanDay == key).Sum(e => e.Minutes);
    }
    bool IsDone(StudyItem t, DateTime d)
    {
        string k = KeyDay(d);
        return t.Marked.Contains(k) || (!t.Reopened.Contains(k) && Studied(t, d) >= t.Minutes * t.Rounds);
    }
    void ToggleDone(StudyItem t, DateTime d)
    {
        bool done = IsDone(t, d);
        var k = KeyDay(d);
        t.Marked.Remove(k);
        t.Reopened.Remove(k);
        if (done)
        {
            if (Studied(t, d) >= t.Minutes * t.Rounds)
                t.Reopened.Add(k);
        }
        else
            t.Marked.Add(k);
        Save();
        RefreshLink();
    }
    void InitStudy()
    {
        var last = data.Tasks.FirstOrDefault(t => t.Id == data.LinkedId);
        var lastDate = ParseDay(data.LinkedDay);
        if (last != null && lastDate == DateTime.Today && last.Title == subject.Text && Occurs(last, lastDate))
        {
            linked = last;
            linkDate = lastDate;
        }
        Click("alternate", delegate {
            if (validateExtra && validateForm != null && !validateForm())
                return;
            var fn = extra;
            if (fn != null)
            {
                Dismiss();
                fn();
            }
        });
        Click("tag", delegate {
            if (linked == null)
                PickCategory();
            else
            {
                Nav(1);
                PlanSelect(linkDate, true);
            }
        });
        Click("linkTask", PickTask);
        Click("makeTask", delegate {
            if (linked != null)
            {
                Detach();
                return;
            }
            EditTask(null, DateTime.Today);
        });
        subject.TextChanged += delegate
        {
            if (!linking && linked != null && subject.Text.Trim() != linked.Title)
            {
                Detach();
            }
        };
    }
    void Detach()
    {
        linked = null;
        data.Category = "未分类";
        T("status").Text = "已取消关联，本轮将单独计时";
        RefreshLink();
    }
    void RefreshLink()
    {
        if (!loaded)
            return;
        if (linked != null && !data.Tasks.Contains(linked))
            linked = null;
        string tag = CurrentCategory();
        B("tag").Content = linked == null ? tag + "  ▾" : tag + "  ·  " + linkDate.ToString("M/d");
        B("tag").ToolTip = linked == null ? "选择本轮科目" : "查看关联的计划";
        B("makeTask").Content = linked == null ? "＋ 加入计划" : "取消关联";
        T("livePlan").Text = trial ? "试用会保存记录，不影响计划进度"
                                   : (linked == null ? (tag == "未分类" ? "" : tag)
                                                     : (tag == "未分类" ? "" : tag + "   ·   ") + "计划进度  " +
                                                           Studied(linked, linkDate) + " / " +
                                                           (linked.Minutes * linked.Rounds) + " 分钟");
        if (linked != null && !active)
            T("status").Text = ModeName(linked.Mode) + "   ·   已专注 " + Studied(linked, linkDate) + " / " +
                               linked.Minutes * linked.Rounds + " 分钟";
    }
    void PickTask()
    {
        Dialog("从计划中选择", "点击载入任务及关联方案。可以在开始前调整应用清单。", "管理计划", delegate {
            Nav(1);
            PlanSelect(DateTime.Today, true);
        });
        for (int i = 0; i <= 6; i++)
        {
            var d = DateTime.Today.AddDays(i);
            foreach (var task in TasksOn(d)
                         .Where(t => !IsDone(t, d))
                         .OrderBy(t => string.IsNullOrEmpty(t.Time) ? "99" : t.Time))
            {
                var b = Make("", delegate {
                    Dismiss();
                    LoadTask(task, d);
                });
                b.Content = Text((i == 0 ? "今天" : d.ToString("M/d")) + "   ·   " + ModeName(task.Mode) + "    " +
                                     task.Title,
                                 15);
                b.Margin = new Thickness(0, 0, 0, 7);
                b.ToolTip = task.Title;
                choices.Children.Add(b);
            }
        }
        if (choices.Children.Count == 0)
            choices.Children.Add(Text("未来七天没有待办，可前往学习计划新建。", 15, true));
    }
    bool LoadTask(StudyItem t, DateTime d)
    {
        bool valid = true;
        var plan = data.Plans.FirstOrDefault(p => ci.Equals(t.PlanName, p.Name));
        if (!string.IsNullOrEmpty(t.PlanName))
        {
            if (plan == null)
                valid = false;
            else
            {
                paths = plan.Apps.Where(Valid).Distinct(ci).ToList();
                valid = paths.Count == plan.Apps.Count;
                SetTheme(plan.Theme);
            }
        }
        linked = t;
        linkDate = d.Date;
        linking = true;
        subject.Text = t.Title;
        linking = false;
        int rest = t.Minutes * t.Rounds - Studied(t, d);
        Set(rest > 0 ? Math.Min(t.Minutes, rest) : t.Minutes);
        Nav(0);
        Render();
        RefreshLink();
        if (!valid)
            Info("关联的方案或程序已失效。请重新检查允许使用的应用，再点击开始。");
        return valid;
    }
    void StartTask(StudyItem t, DateTime d)
    {
        if (!active && LoadTask(t, d))
            ConfirmStart(Minutes(), false);
    }
    void ExtraButton(string label, Action fn)
    {
        extra = fn;
        B("alternate").Content = label;
        Show("alternate", true);
    }
    void FormDialog(string title, string info, string ok, Action commit, double width = 576)
    {
        Dialog(title, info, ok, commit);
        Find<Border>("sheet").Width = width;
        Find<ScrollViewer>("choiceScroll").MaxHeight = 465;
    }
    TextBox Box(string value, int length = 36)
    {
        return new TextBox { Text = value ?? "",
                             MaxLength = length,
                             FontSize = 15,
                             Foreground = PaintOf("Ink"),
                             CaretBrush = PaintOf("Ink"),
                             BorderThickness = new Thickness(0),
                             Padding = new Thickness(8, 0, 8, 0),
                             Background = Brushes.Transparent,
                             VerticalContentAlignment = VerticalAlignment.Center };
    }
    Border FieldBox(FrameworkElement content)
    {
        return new Border { Child = content, Height = 40, Background = PaintOf("Control"),
                            CornerRadius = new CornerRadius(9), Padding = new Thickness(2, 0, 2, 0) };
    }
    StackPanel Field(string label, FrameworkElement node)
    {
        var panel = new StackPanel { Margin = new Thickness(0, 0, 0, 12) };
        var caption = Text(label, 13, true);
        caption.Margin = new Thickness(0, 0, 0, 6);
        panel.Children.Add(caption);
        panel.Children.Add(node);
        return panel;
    }
    void Fields(params FrameworkElement[] elements)
    {
        var row = new Grid();
        for (int i = 0; i < elements.Length; i++)
        {
            if (i != 0)
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(14) });
            row.ColumnDefinitions.Add(new ColumnDefinition());
            Grid.SetColumn(elements[i], i * 2);
            row.Children.Add(elements[i]);
        }
        choices.Children.Add(row);
    }
    IEnumerable<string> Categories()
    {
        return data.Tasks.Select(t => t.Category)
            .Concat(data.Log.Select(EntryGroup))
            .Concat(new[] { "高数", "英语", "专业课", "阅读", "未分类" })
            .Distinct(ci);
    }
    void PickCategory()
    {
        var input = Box(CurrentCategory(), 12);
        Dialog("本轮科目", "直接输入科目名，或从下拉列表选择。", "完成", delegate {
            data.Category = CleanCategory(input.Text);
            RefreshLink();
            Save();
        });
        choices.Children.Add(CategoryBox(input));
        input.SelectAll();
        input.Focus();
    }
    bool FormError(string message, Control field)
    {
        T("message").Text = message;
        field.Focus();
        return false;
    }
    static bool ValidTime(string value)
    {
        DateTime parsed;
        return DateTime.TryParseExact(value, "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None,
                                      out parsed);
    }
    void RemoveTask(StudyItem t, DateTime day)
    {
        bool many = t.Repeat != "单次";
        Dialog(many ? "管理重复任务" : "删除任务？",
               "“" + t.Title + "”" +
                   (many ? "可仅跳过 " + day.ToString("M月d日") + "，也可以删除整个系列。" : "将从计划中移除。") +
                   "已产生的专注记录会保留。",
               many ? "删除整个系列" : "删除任务", delegate {
                   data.Tasks.Remove(t);
                   if (linked == t)
                       Detach();
                   DrawPlanner();
                   Save();
               });
        if (many)
            ExtraButton("仅跳过这一天", delegate {
                t.Skip.Add(KeyDay(day));
                if (linked == t && linkDate == day)
                    Detach();
                DrawPlanner();
                Save();
            });
    }

    Entry LogSession(DateTime at)
    {
        var e = SessionEntry(at, total, true);
        if (e.TaskId != null)
            linked.Reopened.Remove(e.PlanDay);
        data.Log.Insert(0, e);
        return e;
    }
    readonly System.Windows.Threading.DispatcherTimer breakClock =
        new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
    readonly System.Diagnostics.Stopwatch restWatch = new System.Diagnostics.Stopwatch();
    int breakSeconds;
    void StartRest(int minutesToRest)
    {
        Dismiss();
        Dialog("课间休息", "本轮记录已保存。休息时可以自由使用电脑，到点后由你决定何时继续。", "", null);
        B("cancel").Content = "结束休息";
        var count = Text("", 50);
        count.FontFamily = new FontFamily("Segoe UI Light");
        count.HorizontalAlignment = HorizontalAlignment.Center;
        choices.Children.Add(count);
        breakSeconds = minutesToRest * 60;
        restWatch.Restart();
        breakClock.Tick -= RestTick;
        breakClock.Tick += RestTick;
        breakClock.Start();
        RestTick(null, null);
    }
    void RestTick(object sender, EventArgs args)
    {
        if (!restWatch.IsRunning || active || choices.Children.Count == 0)
            return;
        int left = breakSeconds - (int)restWatch.Elapsed.TotalSeconds;
        if (left > 0)
        {
            ((TextBlock)choices.Children[0]).Text = TimeSpan.FromSeconds(left).ToString(@"mm\:ss");
            return;
        }
        Dismiss();
        if (!testing && data.Chime)
            System.Media.SystemSounds.Asterisk.Play();
        if (linked != null && linked.Mode == 0 && !IsDone(linked, linkDate))
            Dialog("休息结束",
                   linked.Title + "   ·   " + RoundMessage(linked, linkDate) + "，确认后才会开始计时。",
                   "准备下一轮", delegate {
                       Nav(0);
                       ConfirmStart(Minutes(), false);
                   });
        else
            Dialog("休息结束", "可以回到专注台准备下一轮。新的计时需要你再次确认。", "回到专注台",
                   delegate { Nav(0); });
    }
    void Review(Entry e)
    {
        bool more = linked != null && !IsDone(linked, linkDate);
        string progress = linked == null
                              ? ""
                              : "\n" + (more ? "计划进度" : "已完成计划") + "    " + Studied(linked, linkDate) +
                                    " / " + linked.Minutes * linked.Rounds + " 分钟";
        progress += ReviewMessage(e, more);
        var note = Box(e.Note, 240);
        FormDialog("本轮完成   ·   " + Duration(e.Minutes),
                   e.Subject + (e.Category == "未分类" ? "" : "   ·   " + e.Category) + "\n拦回窗口 " + e.Blocks +
                       " 次    ·    今天已专注 " + Duration(Daily(DateTime.Today)) + progress,
                   "保存复盘", delegate {
                       e.Note = note.Text.Trim();
                       Save();
                       RefreshStats();
                   });
        Fields(Field(e.Mode >= 0 ? noteHints[SafeMode(e.Mode)] : "一句话复盘  ·  学到了什么，下次从哪里继续？",
                     FieldBox(note)));
        var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 3, 0, 5) };
        row.Children.Add(Text("保存并休息", 14, true));
        foreach (var k in new[] { 5, 10, 15 })
        {
            var btn = Make(k + " 分钟", delegate {
                e.Note = note.Text.Trim();
                Save();
                if (more)
                    LoadTask(linked, linkDate);
                StartRest(k);
            });
            if (k == 5 && more && e.Mode == 0)
            {
                btn.Background = PaintOf("Tint");
                btn.Foreground = PaintOf("Accent");
            }
            btn.Margin = new Thickness(12, 0, 0, 0);
            btn.FontSize = 14;
            row.Children.Add(btn);
        }
        choices.Children.Add(row);
        B("cancel").Content = "稍后再写";
        if (more)
            ExtraButton("准备下一轮", delegate {
                e.Note = note.Text.Trim();
                Save();
                LoadTask(linked, linkDate);
            });
        else
            ExtraButton("查看记录", delegate {
                e.Note = note.Text.Trim();
                Save();
                Nav(2);
                OpenReport(e.At, 0, 0);
            });
    }
    void RequestClear()
    {
        Dialog("清空全部专注记录？",
               "所有日期的记录及备注都会删除。任务和手动勾选会保留，依靠专注时长自动完成的进度将重新计算。建议先" +
                   "另存一份记录备份。",
               "清空全部", delegate {
                   data.Log.Clear();
                   reportQuery = reportCategory = "";
                   reportPage = 0;
                   RefreshStats();
                   RefreshLink();
                   Save();
               });
        ExtraButton("先备份记录", BackupRecords);
    }
    void EditEntry(Entry target)
    {
        bool create = target == null;
        var e = target ?? new Entry { At = DateTime.Now, Minutes = 25, Manual = true,
                                      SessionId = Guid.NewGuid().ToString("N"), Category = "未分类" };
        var name = Box(e.Subject);
        var cat = Box(EntryGroup(e), 12);
        var note = Box(e.Note, 240);
        var day = DateField(e.At.Date);
        day.DisplayDateEnd = DateTime.Today;
        var time = Box(e.At.ToString("HH:mm"), 5);
        var length = Box(e.Minutes.ToString(), 3);
        bool canEditTime = create || e.Manual;
        DateTime editedEnd = e.At;
        int mins = e.Minutes;
        FormDialog(create ? "补记专注" : "编辑专注记录",
                   canEditTime ? "填写实际结束时间和学习时长。补记会计入统计，不会自动勾选计划。"
                               : "计时记录的时长与结束时间保留原值。修改这里的名称和分类不影响学习计划。",
                   "保存记录", delegate {
                       e.Subject = string.IsNullOrWhiteSpace(name.Text) ? "自由专注" : name.Text.Trim();
                       e.Category = CleanCategory(cat.Text);
                       e.Note = note.Text.Trim();
                       e.At = editedEnd;
                       e.Minutes = mins;
                       if (create)
                           data.Log.Add(e);
                       data.Log = data.Log.OrderByDescending(x => x.At).ToList();
                       Save();
                       RefreshStats();
                       RefreshLink();
                       if (create)
                           OpenReport(e.At, 0, 2);
                   }, 620);
        validateForm = delegate
        {
            if (!canEditTime)
                return true;
            if (!day.SelectedDate.HasValue || day.SelectedDate.Value.Year < 1900)
                return FormError("请选择有效日期。", day);
            if (!ValidTime(time.Text.Trim()))
                return FormError("结束时间请按 18:30 的格式填写。", time);
            editedEnd = day.SelectedDate.Value.Date +
                        DateTime.ParseExact(time.Text.Trim(), "HH:mm", CultureInfo.InvariantCulture).TimeOfDay;
            if (editedEnd > DateTime.Now)
                return FormError("补记的结束时间不能晚于现在。", time);
            if (!int.TryParse(length.Text, out mins) || mins < 1 || mins > 480)
                return FormError("时长应在 1 至 480 分钟之间。", length);
            if (data.Log.Any(x => x != e && x.At.AddSeconds(-MemorySeconds(x)) < editedEnd &&
                                  x.At > editedEnd.AddMinutes(-mins)))
                return FormError("这段时间与已有记录重叠，请检查结束时间和时长。", time);
            return true;
        };
        Fields(Field("任务名称", FieldBox(name)), Field("科目", CategoryBox(cat)));
        if (canEditTime)
            Fields(Field("结束日期", day), Field("结束时间", FieldBox(time)), Field("分钟数", FieldBox(length)));
        else
            Fields(Field(e.Kind == "partial" ? "最后保存时间" : "完成时间",
                         Text(e.At.ToString("yyyy.M.d   HH:mm"), 15)),
                   Field("本轮时长", Text(MemoryDuration(MemorySeconds(e)), 15)),
                   Field("拦回窗口", Text(e.Blocks + " 次", 15)));
        note.AcceptsReturn = true;
        note.TextWrapping = TextWrapping.Wrap;
        note.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
        var noteBorder = FieldBox(note);
        noteBorder.Height = 83;
        Fields(Field("复盘备注", noteBorder));
        if (!create)
            ExtraButton("删除这条记录",
                        () => Dialog("删除这条专注记录？", "删除后会重新计算统计和关联的任务进度，操作无法撤销。",
                                     "删除", delegate {
                                         data.Log.Remove(e);
                                         Save();
                                         RefreshStats();
                                         RefreshLink();
                                     }));
        name.Focus();
    }
#if TEST
    IEnumerable<TextBox> Inputs(DependencyObject parent)
    {
        foreach (var child in LogicalTreeHelper.GetChildren(parent).OfType<DependencyObject>())
        {
            if (child is TextBox)
                yield return (TextBox)child;
            else
                foreach (var input in Inputs(child))
                    yield return input;
        }
    }
    void StudyTests()
    {
        var now = DateTime.Today;
        var old = data;
        var before = config;
        var oldPaths = paths;
        string folder = Path.GetFullPath("testdata/migration-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        config = Path.Combine(folder, "apps-v3.txt");
        var oldJson = Path.Combine(folder, "studio-v2.json");
        var legacy = "{\"Goal\":150,\"Subject\":\"旧版\",\"Theme\":1,\"Plans\":[{\"Name\":\"原有方案\"," +
                     "\"Subject\":\"复习\",\"Minutes\":25,\"Theme\":1,\"Apps\":[]}],\"Log\":[{\"Subject\":" +
                     "\"学习\",\"At\":\"\\/Date(1703773200000)\\/\",\"Minutes\":60,\"Apps\":1}]}";
        File.WriteAllText(oldJson, legacy);
        File.WriteAllText(Path.Combine(folder, "apps.txt"), "45");
        Load();
        Check(data.Log.Count == 1 && data.Tasks.Count == 0 && data.Plans.Count == 1 && data.Goal == 150 &&
                  Minutes() == 45,
              "import v2 profile");
        Save();
        Check(File.Exists(DataPath) && File.ReadAllText(oldJson) == legacy, "leave old settings intact");
        config = before;
        paths = oldPaths;
        Set(60);
        data = new Data();
        RefreshStats();
        Nav(1);
        Snap("blankPlan", 1120, 684);
        EditTask(null, now);
        Press("ok");
        Check(data.Tasks.Count == 0 && confirm != null, "task name validation");
        var fields = Inputs(choices).ToArray();
        fields[0].Text = "完成积分练习";
        fields[1].Text = "高等数学";
        fields[2].Text = "14:30";
        fields[3].Text = "25";
        fields[4].Text = "2";
        fields[5].Text = "重点练习分部积分法";
        Snap("taskform", 1120, 684);
        Press("ok");
        Check(data.Tasks.Count == 1 && data.Tasks[0].Rounds == 2, "create via editor");
        var math = data.Tasks[0];
        math.Priority = 1;
        var english = new StudyItem {
            Title = "听力精听与跟读", Mode = 4,     Category = "英语", Day = KeyDay(now.AddDays(-22)),
            Repeat = "每天",          Minutes = 30, Time = "08:30"
        };
        data.Tasks.Add(english);
        data.Tasks.Add(new StudyItem { Title = "整理实验报告", Mode = 1, Category = "专业课", Day = KeyDay(now),
                                       Minutes = 45, Time = "18:30", Priority = 2 });
        data.Tasks.Add(new StudyItem { Title = "读完第三章，摘录观点", Mode = 2, Category = "阅读",
                                       Day = KeyDay(now.AddDays(-7)), Repeat = "每周", Minutes = 30,
                                       Time = "21:15" });
        data.Tasks.Add(new StudyItem { Title = "复习错题", Mode = 3, Category = "高等数学",
                                       Day = KeyDay(now.AddDays(-1)), Minutes = 25 });
        var weekly = data.Tasks[3];
        Check(Occurs(weekly, now) && !Occurs(weekly, now.AddDays(1)), "weekly recurrence");
        var weekdays = new StudyItem { Title = "上课", Day = "2026-01-01", Repeat = "工作日" };
        Check(!Occurs(weekdays, new DateTime(2026, 12, 26)) && Occurs(weekdays, new DateTime(2026, 12, 28)),
              "weekdays");
        ToggleDone(english, now);
        Check(IsDone(english, now) && !IsDone(english, now.AddDays(1)) && Daily(now) == 0,
              "manual check only on selected day");
        ToggleDone(english, now);
        RemoveTask(english, now.AddDays(1));
        Press("alternate");
        Check(!Occurs(english, now.AddDays(1)) && Occurs(english, now.AddDays(2)), "skip one occurrence");
        for (int i = 1; i <= 26; i++)
        {
            var date = now.AddDays(-i);
            if (i % 5 == 0)
                continue;
            data.Log.Add(new Entry { Subject = english.Title, At = date.AddHours(9), Category = english.Category,
                                     Minutes = 30, TaskId = english.Id, PlanDay = KeyDay(date), Blocks = i % 3 });
            if (i % 3 != 0)
                data.Log.Add(new Entry { Subject = "计算题专项训练", At = date.AddHours(15), Category = "高等数学",
                                         Minutes = 25 + (i % 4) * 10, Blocks = 1 });
            if (i % 2 != 0)
                data.Log.Add(
                    new Entry { Subject = "课后阅读", At = date.AddHours(21), Category = "阅读", Minutes = 40 });
            if (i % 3 != 1)
                data.Log.Add(
                    new Entry { Subject = "电路分析", At = date.AddHours(17), Category = "专业课", Minutes = 55 });
        }
        StartTask(math, now);
        Check(confirm != null && linked == math && Minutes() == 25, "task uses confirmation");
        Dismiss();
        total = 1500;
        blockCount = 2;
        var first = LogSession(now.AddHours(10));
        first.Note = "梳理了换元法的三类题型";
        Check(Studied(math, now) == 25 && !IsDone(math, now), "one round credited");
        RefreshStats();
        RefreshLink();
        Review(first);
        Snap("review", 1120, 684);
        Press("alternate");
        Check(linked == math && Minutes() == 25 && confirm == null, "next round prepared without locking");
        StartRest(5);
        Check(!active && restWatch.IsRunning, "optional break is unlocked");
        breakSeconds = 0;
        RestTick(null, null);
        Check(!restWatch.IsRunning && !active, "break never auto-locks");
        Dismiss();
        var another = LogSession(now.AddHours(11));
        Check(IsDone(math, now), "automatic completion");
        ToggleDone(math, now);
        Check(!IsDone(math, now), "reopen automatic task");
        EditEntry(another);
        Press("alternate");
        Press("ok");
        Check(Studied(math, now) == 25, "delete and recalculate");
        LoadTask(english, now);
        total = 1800;
        blockCount = 0;
        LogSession(now.AddHours(9));
        Check(IsDone(english, now), "daily habit");
        EditEntry(null);
        Snap("supplement", 1120, 684);
        var inputs = Inputs(choices).ToArray();
        inputs[0].Text = "自习室阅读";
        inputs[1].Text = "阅读";
        inputs[2].Text = "09:00";
        Press("ok");
        Check(confirm != null, "prevent overlap");
        if (DateTime.Now.Hour < 8)
            choices.Children.OfType<Grid>()
                .SelectMany(x => x.Children.OfType<StackPanel>())
                .SelectMany(x => x.Children.OfType<DatePicker>())
                .ToList()
                .ForEach(p => p.SelectedDate = DateTime.Today.AddDays(-1));
        inputs[2].Text = "07:30";
        Press("ok");
        Check(data.Log.Any(x => x.Manual), "manual entry");
        var manual = data.Log.First(x => x.Manual);
        EditEntry(manual);
        Inputs(choices).Last().Text = "已读完导论";
        Press("ok");
        Check(manual.Note == "已读完导论", "edit reflection");
        Check(Csv().Contains("已读完导论") && Csv().Contains("英语"), "expanded csv");
        linked = null;
        Nav(1);
        TestPlanner();
        Nav(2);
        TestInsights();
        Save();
        data = new Data();
        Load();
        Check(data.Tasks.Count == 5 && data.Log.Count > 10 && Studied(data.Tasks.First(), now) == 25,
              "load new data and linked progress");
        SetTheme(2);
        Nav(1);
        Snap("plan-day", 1120, 684);
        Nav(2);
        Snap("report-day", 1120, 684);
        RequestClear();
        Press("ok");
        Check(data.Log.Count == 0 && data.Tasks.Count == 5, "clear preserves plans");
        data = old;
        SetTheme(0);
        tab = 0;
        Nav(0);
        RefreshLink();
        Save();
    }
#endif
}
