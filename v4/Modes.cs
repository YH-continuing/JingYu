using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Linq;
using System.Collections.Generic;

partial class Focus
{
    // These IDs are persistent. Subject/category and focus style are independent.
    static readonly string[] modeNames = { "番茄学习", "深度专注", "阅读", "刷题", "网课笔记", "每日打卡" };
    static readonly int[] modeMinutes = { 25, 60, 30, 20, 45, 10 }, modeRounds = { 2, 1, 1, 3, 1, 1 };
    static readonly string[] modeHints = { "轮间可休息 5 分钟",    "本轮自动进入极简界面",
                                           "从零正计时，到点结束", "每轮最后一段留给检查",
                                           "打开两个应用自动分屏", "按计划打卡，记录连续天数" };
    static readonly string[] noteHints = { "下一轮从哪里继续？",           "这段时间解决了什么问题？",
                                           "读到哪一页？记下一句想法。",   "哪些题需要重做？记下题号或错因。",
                                           "记下重点和下次继续的时间点。", "今天完成了什么？" };
    static int SafeMode(int i)
    {
        return i < 0 || i >= modeNames.Length ? 0 : i;
    }
    static string ModeName(int id)
    {
        return modeNames[SafeMode(id)];
    }
    static string ModeHint(int id)
    {
        return modeHints[SafeMode(id)];
    }
    static int ModeMinutes(int id)
    {
        return modeMinutes[SafeMode(id)];
    }
    static int ModeRounds(int id)
    {
        return modeRounds[SafeMode(id)];
    }
    static FrameworkElement ModeGlyph(int id, Brush ink)
    {
        var path = new[] { "M12 5 A8 8 0 1 1 11.999 5 M12 9 V13 L15 14.8 M9 2 H15 M12 2 V5 M18 6 L20 4",
                           "M12 2 A10 10 0 1 1 11.999 2 M12 7 A5 5 0 1 1 11.999 7 M12 12 h.01",
                           "M12 6 Q7 3 2 5 V19 Q7 17 12 20 Q17 17 22 19 V5 Q17 3 12 6 V20",
                           "M4 4 H12 M4 9 H9 M4 14 H7 M4 20 H6 M10 20 L11 16 L19 8 Q20.5 6.5 22 8 Q23.5 9.5 22 " +
                           "11 L14 19 Z M17 10 L20 13",
                           "M4 4 H20 Q22 4 22 6 V15 Q22 17 20 17 H4 Q2 17 2 15 V6 Q2 4 4 4 Z M12 17 V21 M8 21 " +
                           "H16 M10 8 L15 10.5 L10 13 Z",
                           "M5 4 H19 Q21 4 21 6 V19 Q21 21 19 21 H5 Q3 21 3 19 V6 Q3 4 5 4 Z M7 2 V6 M17 2 V6 " +
                           "M3 9 H21 M8 14 L11 17 L16 12" }[SafeMode(id)];
        var vector = new System.Windows.Shapes.Path { Data = Geometry.Parse(path),
                                                      Stroke = ink,
                                                      StrokeThickness = 1.8,
                                                      StrokeLineJoin = PenLineJoin.Round,
                                                      StrokeStartLineCap = PenLineCap.Round,
                                                      StrokeEndLineCap = PenLineCap.Round };
        var canvas = new Canvas { Width = 24, Height = 24 };
        canvas.Children.Add(vector);
        return new Viewbox { Child = canvas, Width = 22, Height = 22 };
    }
    int TaskMode
    {
        get {
            return trial || linked == null ? -1 : SafeMode(linked.Mode);
        }
    }
    int currentMode = -1;
    int modeRound, streakBefore;
    bool deepQuiet;
    int DisplayStyle
    {
        get {
            return active && deepQuiet ? (data.Theme == 2 ? 2 : 1) : data.Simple;
        }
    }
    int RoundFor(StudyItem t, DateTime d)
    {
        return Math.Max(1, Math.Min(t.Rounds, 1 + Studied(t, d) / Math.Max(1, t.Minutes)));
    }
    string RoundMessage(StudyItem t, DateTime d)
    {
        return "第 " + RoundFor(t, d) + " / " + t.Rounds + " 轮";
    }
    // Count consecutive calendar days, ending at the supplied plan date, ignoring missed future days.
    int HabitRun(StudyItem t, DateTime end)
    {
        if (t == null)
            return 0;
        var complete = new HashSet<string>(t.Marked);
        foreach (var g in data.Log.Where(e => e.TaskId == t.Id && !string.IsNullOrEmpty(e.PlanDay))
                     .GroupBy(e => e.PlanDay))
            if (g.Sum(e => e.Minutes) >= t.Minutes * t.Rounds && !t.Reopened.Contains(g.Key))
                complete.Add(g.Key);
        complete.ExceptWith(t.Skip);
        int run = 0;
        while (end >= ParseDay(t.Day) && end.Year > 1 && complete.Contains(KeyDay(end)))
        {
            run++;
            end = end.AddDays(-1);
        }
        return run;
    }
    int ReviewTime(int seconds)
    {
        return Math.Min(180, seconds / 5);
    }
    string ModeExplanation(int n)
    {
        var t = linked;
        if (t == null)
            return "";
        string hint = ModeHint(t.Mode);
        switch (t.Mode)
        {
        case 0:
            hint = RoundMessage(t, linkDate) + (t.Rounds > 1 ? "，轮间可休息 5 分钟" : "，计时结束后可休息");
            break;
        case 1:
            hint = "本轮自动进入极简界面，结束后恢复原外观";
            break;
        case 2:
            hint = "从零正计时，读满 " + n + " 分钟后自动结束";
            break;
        case 3:
            hint = RoundMessage(t, linkDate) + "，最后 " + MemoryDuration(ReviewTime(n * 60)) + " 提示检查";
            break;
        case 4:
            hint =
                paths.Count < 2 ? "当前清单不足两个应用，返回专注台可添加" : "点击打开两个学习应用后自动左右分屏";
            break;
        case 5:
            hint = linkDate.ToString("M 月 d 日") + " 的打卡，达到目标时长后自动完成";
            break;
        }
        return hint;
    }
    void PrepareMode()
    {
        currentMode = TaskMode;
        deepQuiet = currentMode == 1 && data.Simple == 0;
        modeRound = currentMode < 0 ? 1 : RoundFor(linked, linkDate);
        streakBefore = currentMode == 5 ? HabitRun(linked, linkDate.AddDays(-1)) : 0;
    }
    void PaintMode(int left)
    {
        bool reading = currentMode == 2, checking = currentMode == 3 && left <= ReviewTime(total);
        var face = ClockFace(reading ? total - left : left);
        T("clock").Text = face;
        small.Text = (checking ? "检查  " : reading ? "已读  " : "◂   ") + face;
        Find<Border>("progress").Width = 400.0 * (reading ? total - left : left) / total;
        string detail = "共 " + total / 60 + " 分钟";
        string round = linked == null ? "" : "第 " + modeRound + " / " + linked.Rounds + " 轮";
        switch (currentMode)
        {
        case 0:
            detail = "番茄学习   ·   " + round;
            break;
        case 1:
            detail = "深度专注   ·   " + total / 60 + " 分钟";
            break;
        case 2:
            detail = "阅读正计时   ·   目标 " + total / 60 + " 分钟";
            break;
        case 3:
            detail = (checking ? "检查答案" : "限时刷题") + "   ·   " + round;
            break;
        case 4:
            detail = "网课笔记   ·   " + (paths.Count >= 2 ? "自动分屏" : "单窗口");
            break;
        case 5:
            detail = "每日打卡   ·   " +
                     (streakBefore > 0 ? "此前连续 " + streakBefore + " 天" : linkDate.ToString("M 月 d 日"));
            break;
        }
        T("end").Text = detail + "   ·   预计 " + expectedEnd.ToString("HH:mm") + " 结束";
    }
    string ReviewMessage(Entry e, bool more)
    {
        if (linked == null || e.Mode < 0)
            return "";
        if (e.Mode == 5 && !more)
        {
            int run = HabitRun(linked, linkDate);
            return "\n" + linkDate.ToString("M 月 d 日") + " 已打卡    ·    连续 " + run + " 天";
        }
        if (e.Mode == 0 && more)
            return "\n建议休息 5 分钟，再开始下一轮。";
        return "";
    }
    void PlanModeLabel(Grid row, StudyItem task)
    {
        var mode = new StackPanel { Orientation = Orientation.Horizontal };
        var brush = CategoryBrush(task.Category == "未分类" ? ModeName(task.Mode) : task.Category);
        var glyph = ModeGlyph(task.Mode, brush);
        glyph.Width = glyph.Height = 16;
        glyph.Margin = new Thickness(0, 0, 5, 0);
        mode.Children.Add(glyph);
        var caption = Text(ModeName(task.Mode), 13);
        caption.Foreground = brush;
        mode.Children.Add(caption);
        var details =
            (task.Category == "未分类" || task.Category == ModeName(task.Mode) ? "" : "  ·  " + task.Category) +
            (string.IsNullOrEmpty(task.Time) ? "" : "  ·  " + task.Time) + "  ·  " + task.Minutes + " 分" +
            (task.Rounds > 1 ? " × " + task.Rounds : "") + (task.Repeat == "单次" ? "" : "  ·  " + task.Repeat);
        var info = Text(details, 13, true);
        caption.Measure(new Size(130, 25));
        info.MaxWidth = 308 - caption.DesiredSize.Width;
        mode.Children.Add(info);
        mode.ToolTip = ModeName(task.Mode) + details + "\n" + ModeHint(task.Mode);
        PlanPut(row, mode, 46, 40, 332, 25);
    }
}

#if TEST
partial class Focus
{
    void ClickEditor(string name)
    {
        TestEditor<Button>(name).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    }
    void ModeTests()
    {
        var old = data;
        var oldPaths = paths;
        var oldTask = linked;
        var oldDate = linkDate;
        var oldSubject = subject.Text;
        var oldMinutes = Minutes();
        var oldTotal = total;
        var day = DateTime.Today;
        linked = null;
        data = new Data();
        SetTheme(0);
        Nav(1);
        EditTask(null, day);
        Snap("quick-empty", 1120, 684);
        Check(T("title").Text == "新建任务" && TestEditor<TextBox>("taskTitle") != null &&
                  TestEditor<Button>("taskMode5") != null,
              "quick create has title and six choices");
        Press("alternate");
        Check(validateExtra && confirm != null && data.Tasks.Count == 0, "save and start validates name");
        var title = TestEditor<TextBox>("taskTitle");
        title.Text = "复习电路 · 一阶动态电路";
        ClickEditor("taskMode3");
        Snap("quick-drill", 1120, 684);
        ClickEditor("taskTiming");
        TestEditor<TextBox>("taskMin").Text = "35";
        TestEditor<TextBox>("taskRounds").Text = "2";
        Snap("quick-duration", 1120, 684);
        ClickEditor("taskMode5");
        Check((string)TestEditor<Button>("taskRepeat").Tag == "每天", "habit defaults to daily");
        ClickEditor("taskMode3");
        Check(TestEditor<TextBox>("taskMin").Text == "35" && TestEditor<TextBox>("taskRounds").Text == "2" &&
                  (string)TestEditor<Button>("taskRepeat").Tag == "单次",
              "per-mode draft survives switches");
        ClickEditor("taskDetails");
        TestEditor<TextBox>("taskCategory").Text = "电路";
        TestEditor<TextBox>("taskTime").Text = "14:30";
        TestEditor<TextBox>("taskNote").Text = "先复习三要素法";
        Snap("quick-details", 1120, 684);
        Press("alternate");
        Check(data.Tasks.Count == 1 && linked == data.Tasks[0] && linked.Mode == 3 && Minutes() == 35 &&
                  confirm != null && !active && T("title").Text.Contains("刷题"),
              "save and start opens confirmation, no silent lock");
        Snap("quick-confirm", 1120, 684);
        Dismiss();
        Nav(1);
        var t = linked;
        EditTask(t, day);
        Press("ok");
        Check(t.Category == "电路" && t.Note == "先复习三要素法" && t.Minutes == 35 && t.Rounds == 2 &&
                  t.Time == "14:30" && t.Mode == 3,
              "editing folded custom fields preserves their values");
        data.Tasks.Clear();
        var titles = new[] { "背诵英语段落",     "整理实验报告",       "读完第三章，摘录观点",
                             "完成电路分析练习", "跟看课程，整理笔记", "每天记十个单词" };
        for (int i = 0; i < 6; i++)
        {
            Nav(1);
            EditTask(null, day);
            ClickEditor("taskMode" + i);
            TestEditor<TextBox>("taskTitle").Text = titles[i];
            if (i == 2)
                Snap("quick-reading", 1120, 684);
            Press("ok");
            var item = data.Tasks.Last();
            Check(item.Mode == i && item.Minutes == ModeMinutes(i) && item.Rounds == ModeRounds(i) &&
                      item.Repeat == (i == 5 ? "每天" : "单次"),
                  "preset " + i);
            if (i == 5)
            {
                item.Day = KeyDay(day.AddDays(-6));
                foreach (int k in new[] { 1, 2, 3, 4 })
                    item.Marked.Add(KeyDay(day.AddDays(-k)));
            }
            StartTask(item, day);
            Check(T("title").Text.Contains(ModeName(i)) && confirm != null, "confirm type " + i);
            Dismiss();
            total = Minutes() * 60;
            shown = -1;
            active = true;
            PrepareMode();
            WorkspaceStart();
            MakePill();
            expectedEnd = DateTime.Now.AddSeconds(total);
            SetTheme(0);
            Paint(total);
            if (i == 0)
                Check(T("end").Text.Contains("1 / 2"), "pomodoro round label");
            if (i == 1)
                Check(data.Simple == 0 && DisplayStyle == 1 &&
                          Find<Grid>("backdrop").Visibility == Visibility.Collapsed,
                      "deep quiet is temporary");
            if (i == 2)
                Check(T("clock").Text == "00:00:00", "reading starts at zero");
            if (i == 3)
                Check(!T("end").Text.Contains("检查"), "drill starts in exercise phase");
            if (i == 4)
                Check(sessionStyle == 1 && data.LaunchStyle == 0, "lecture split scoped to current session");
            if (i == 5)
                Check(streakBefore == 4, "habit streak through yesterday");
            Paint(i == 3 ? 152 : total - 83);
            if (i == 2)
                Check(T("clock").Text == "00:01:23" && small.Text.Contains("00:01:23"),
                      "reading clock and pill count up");
            if (i == 3)
                Check(T("end").Text.Contains("检查") && small.Text.Contains("检查"),
                      "drill review signal on both timers");
            Snap("mode-" + i, 1120, 684);
            active = false;
            WorkspaceStop();
            pill.Close();
            pill = null;
            currentMode = -1;
            deepQuiet = false;
            SetTheme(0);
            var result = LogSession(DateTime.Now);
            RefreshStats();
            RefreshLink();
            Check(result.Mode == i && IsDone(item, day) == (item.Rounds == 1), "mode stored and credited " + i);
            Review(result);
            if (i == 5)
            {
                Snap("habit-streak", 1120, 684);
                Check(T("message").Text.Contains("连续 5 天"), "completed habit streak");
            }
            Dismiss();
        }
        Check(Csv().Contains("网课笔记") && Csv().Contains("每日打卡"), "export mode names");
        Save();
        data = new Data();
        Load();
        Check(data.Tasks.Select(t2 => t2.Mode).SequenceEqual(Enumerable.Range(0, 6)) &&
                  data.Log.Any(e => e.Mode == 5),
              "mode round trip");
        linked = null;
        Nav(1);
        SetStyle(2);
        EditTask(null, day);
        TestEditor<TextBox>("taskTitle").Text = "读完第二章，整理三条笔记";
        ClickEditor("taskMode2");
        Snap("quick-light", 1120, 684);
        Dismiss();
        EditTask(null, day);
        ClickEditor("taskMode5");
        ClickEditor("taskDetails");
        Snap("quick-light-options", 1120, 684);
        Dismiss();
        var priorJson = Json()
                            .Serialize(new StudyItem { Title = "老任务", Minutes = 40, Rounds = 3 })
                            .Replace(",\"Mode\":0", "");
        var prior = Json().Deserialize<StudyItem>(priorJson);
        Check(prior.Mode == 0 && prior.Minutes == 40 && prior.Rounds == 3,
              "legacy tasks preserve duration and rounds");
        data = old;
        paths = oldPaths;
        linked = oldTask;
        linkDate = oldDate;
        total = oldTotal;
        linking = true;
        subject.Text = oldSubject;
        linking = false;
        Set(oldMinutes);
        Nav(0);
        SetTheme(data.Theme);
        Save();
    }
}
#endif
