using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

partial class Focus
{
    DateTime planDate = DateTime.Today;
    int planFilter;
    string planCategory;
    string planRevealId;
    const string PlanDays = "一二三四五六日";

    void ResetPlannerFilters()
    {
        planFilter = 0;
        planCategory = null;
    }

    // This page sits inside the same 1120 x 684 scaling surface as the other tabs.
    static T PlanPut<T>(Grid grid, T control, double x, double y, double width, double height)
        where T : FrameworkElement
    {
        control.HorizontalAlignment = HorizontalAlignment.Left;
        control.VerticalAlignment = VerticalAlignment.Top;
        control.Margin = new Thickness(x, y, 0, 0);
        control.Width = width;
        control.Height = height;
        grid.Children.Add(control);
        return control;
    }
    Grid PlanCard(Grid area, double x, double y, double width, double height)
    {
        var child = new Grid();
        PlanPut(area,
                new Border { Background = PaintOf("Card"), BorderBrush = PaintOf("Line"),
                             BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(21),
                             Child = child },
                x, y, width, height);
        return child;
    }
    TextBlock PlanText(Grid area, string caption, double x, double y, double width, double size,
                       string color = "Ink", bool bold = false, TextAlignment alignment = TextAlignment.Left)
    {
        var txt = Text(caption ?? "", size);
        txt.Foreground = PaintOf(color);
        txt.TextAlignment = alignment;
        txt.FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal;
        return PlanPut(area, txt, x, y, width, size * 1.6);
    }
    Button PlanBtn(Grid area, string caption, double x, double y, double width, double height, Action action,
                   bool primary = false)
    {
        var b = Make(caption, action);
        b.Padding = new Thickness(0);
        b.FontSize = 14;
        if (primary)
        {
            b.Background = PaintOf("Accent");
            b.Foreground = PaintOf("OnAccent");
            b.FontWeight = FontWeights.SemiBold;
        }
        return PlanPut(area, b, x, y, width, height);
    }
    Button PlanIcon(Grid area, string glyph, string tooltip, double x, double y, Action action)
    {
        var b = PlanBtn(area, glyph, x, y, 34, 34, action);
        b.FontFamily = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets");
        b.FontSize = 15;
        b.ToolTip = tooltip;
        b.Foreground = PaintOf("Muted");
        b.Background = Brushes.Transparent;
        return b;
    }
    void PlanLine(Grid area, double x, double y, double width)
    {
        PlanPut(area, new Border { Background = PaintOf("Line") }, x, y, width, 1);
    }
    void PlanSelect(DateTime day, bool clear)
    {
        planDate = day.Date;
        if (clear)
            ResetPlannerFilters();
        DrawPlanner();
    }
    void PlanPickSubject()
    {
        var subjects = data.Tasks.Select(t => t.Category)
                           .Where(s => !string.IsNullOrWhiteSpace(s))
                           .Distinct()
                           .OrderBy(s => s)
                           .ToList();
        subjects.Insert(0, null);
        Dialog("筛选科目", "仅筛选所选日期的任务，周汇总仍包含所有科目。", "", null);
        foreach (var name in subjects)
        {
            var button = Make(name ?? "全部科目", delegate {
                planCategory = name;
                Dismiss();
                DrawPlanner();
            }, planCategory == name);
            button.Margin = new Thickness(0, 2, 0, 5);
            choices.Children.Add(button);
        }
    }

    void DrawPlanner()
    {
        var area = Get<Grid>("planner");
        area.Children.Clear();
        var date = planDate.Date;
        // Keep the whole calendar week inside DateTime bounds.
        if (date.Year > 9998)
            date = planDate = new DateTime(9998, 12, 31);
        if (date.Year < 2)
            date = planDate = new DateTime(2, 1, 1);
        int selected = ((int)date.DayOfWeek + 6) % 7;
        var monday = date.AddDays(-selected);
        var days = Enumerable.Range(0, 7).Select(i => monday.AddDays(i)).ToList();
        var week = days.Select(d => TasksOn(d)).ToList();
        var items = week[selected];
        var left = PlanCard(area, 0, 0, 714, 572);
        PlanText(left, date.ToString("yyyy 年 M 月"), 26, 21, 165, 21, "Ink", true);
        PlanIcon(left, "\uE76B", "上一周", 178, 19, () => PlanSelect(date.AddDays(-7), false)).IsEnabled =
            date.AddDays(-7).Year >= 2;
        PlanBtn(left, "今天", 218, 19, 59, 34, () => PlanSelect(DateTime.Today, true));
        PlanIcon(left, "\uE76C", "下一周", 283, 19, () => PlanSelect(date.AddDays(7), false)).IsEnabled =
            date.AddDays(7).Year <= 9998;
        PlanBtn(left, "＋  新建任务", 555, 17, 132, 39, () => EditTask(null, date), true);

        int total = 0, finished = 0, minutes = 0;
        for (int i = 0; i < 7; i++)
        {
            var day = days[i];
            int count = week[i].Count, done = week[i].Count(t => IsDone(t, day));
            total += count;
            finished += done;
            minutes += week[i].Sum(t => t.Minutes * t.Rounds);
            bool current = selected == i, today = day == DateTime.Today;
            var button = PlanBtn(left, "", 25 + i * 96, 73, 86, 82, () => PlanSelect(day, false), current);
            var content = new Grid { Width = 86, Height = 82 };
            button.Content = content;
            button.ToolTip = day.ToString("M 月 d 日") + "    已完成 " + done + " / " + count;
            if (!current)
                button.Background = today ? PaintOf("Tint") : PaintOf("Control");
            string fg = current ? "OnAccent" : today ? "Accent" : "Ink";
            PlanText(content, today ? "今天" : "周" + PlanDays[i], 0, 6, 86, 13, current || today ? fg : "Muted",
                     false, TextAlignment.Center);
            PlanText(content, day.Day.ToString(), 0, 24, 86, 21, fg, true, TextAlignment.Center);
            PlanText(content,
                     count == 0      ? "—"
                     : done == count ? "已完成"
                                     : (count - done) + " 项待做",
                     0, 55, 86, 12,
                     current                      ? fg
                     : done == count && count > 0 ? "Accent"
                                                  : "Muted",
                     false, TextAlignment.Center);
        }
        PlanLine(left, 25, 174, 662);
        PlanText(left, date.ToString("M 月 d 日"), 26, 197, 115, 17, "Ink", true);
        PlanText(left, "完成 " + items.Count(t => IsDone(t, date)) + " / " + items.Count, 139, 200, 118, 13,
                 "Muted");
        for (int i = 0; i < 3; i++)
        {
            int choice = i;
            var b = PlanBtn(left, new[] { "全部", "待做", "已完成" }[i], 284 + i * 75, 191, 71, 35,
                            delegate {
                                planFilter = choice;
                                DrawPlanner();
                            });
            b.Background = planFilter == i ? PaintOf("Tint") : Brushes.Transparent;
            b.Foreground = PaintOf(planFilter == i ? "Accent" : "Muted");
        }
        if (planCategory != null && !data.Tasks.Any(t => t.Category == planCategory))
            planCategory = null;
        var pick = PlanBtn(left, "", 532, 191, 155, 35, PlanPickSubject);
        var pickRow = new Grid { Width = 136, Height = 30 };
        PlanText(pickRow, planCategory ?? "全部科目", 5, 5, 100, 14);
        PlanText(pickRow, "\uE70D", 113, 9, 18, 11, "Muted").FontFamily = new FontFamily("Segoe MDL2 Assets");
        pick.Content = pickRow;
        pick.ToolTip = "筛选科目";

        var filtered = items
                           .Where(t => (planCategory == null || t.Category == planCategory) &&
                                       (planFilter == 0 || IsDone(t, date) == (planFilter == 2)))
                           .OrderBy(t => IsDone(t, date))
                           .ThenBy(t => string.IsNullOrWhiteSpace(t.Time) ? "99:99" : t.Time)
                           .ThenByDescending(t => t.Priority)
                           .ToList();
        var list = new StackPanel();
        var scroll =
            PlanPut(left,
                    new ScrollViewer { Content = list, VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                                       HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled },
                    24, 243, 678, 307);
        foreach (var task in filtered)
        {
            var row = PlanRow(task, date);
            if (planRevealId != null && task.Id == planRevealId)
            {
                row.Background = PaintOf("Control");
                scroll.ScrollToVerticalOffset(list.Children.Count * 76);
            }
            list.Children.Add(row);
        }
        planRevealId = null;
        if (filtered.Count == 0)
        {
            bool empty = items.Count == 0;
            PlanText(left, "\uE9D5", 0, 293, 712, 36, "Accent", false, TextAlignment.Center).FontFamily =
                new FontFamily("Segoe MDL2 Assets");
            PlanText(left, empty ? "这一天还没有安排" : "没有符合条件的任务", 0, 359, 712, 18, "Ink", true,
                     TextAlignment.Center);
            PlanText(left,
                     empty ? "为一件具体的事留出时间，可以安排一次，也可以定期重复。"
                           : "试试查看其他科目或完成状态。",
                     0, 396, 712, 14, "Muted", false, TextAlignment.Center);
            var action = PlanBtn(left, empty ? "安排学习任务" : "清除筛选", 285, 442, 142, 40, delegate {
                if (empty)
                    EditTask(null, date);
                else
                    PlanSelect(date, true);
            });
            action.Background = PaintOf("Tint");
            action.Foreground = PaintOf("Accent");
        }
        PlanSummary(area, monday, total, finished, minutes);
        PlanBacklog(area);
    }

    Grid PlanRow(StudyItem task, DateTime date)
    {
        bool done = IsDone(task, date);
        int studied = Studied(task, date), target = Math.Max(1, task.Minutes * task.Rounds);
        var row = new Grid { Width = 662, Height = 76, HorizontalAlignment = HorizontalAlignment.Left };
        PlanLine(row, 1, 75, 660);
        var toggle = PlanBtn(row, "", 0, 18, 35, 39,
                             () =>
                             {
                                 ToggleDone(task, date);
                                 DrawPlanner();
                             });
        toggle.ToolTip = done ? "标为待做" : "标为已完成";
        toggle.Background = Brushes.Transparent;
        var mark = Text(done ? "\uE73E" : "", 13);
        mark.FontFamily = new FontFamily("Segoe MDL2 Assets");
        mark.TextAlignment = TextAlignment.Center;
        mark.Foreground = PaintOf("OnAccent");
        toggle.Content = new Border { Width = 21,
                                      Height = 21,
                                      CornerRadius = new CornerRadius(7),
                                      BorderBrush = PaintOf(done ? "Accent" : "Muted"),
                                      BorderThickness = new Thickness(1.5),
                                      Background = done ? PaintOf("Accent") : Brushes.Transparent,
                                      Child = mark };
        var title =
            PlanText(row, task.Title, 46, 11, task.Priority > 0 ? 258 : 309, 16, done ? "Muted" : "Ink", true);
        title.ToolTip = task.Title + (string.IsNullOrWhiteSpace(task.Note) ? "" : "\n" + task.Note);
        if (done)
            title.TextDecorations = TextDecorations.Strikethrough;
        if (task.Priority > 0)
        {
            var flag = PlanText(row, task.Priority == 2 ? "紧急" : "重要", 311, 14, 47, 13, "Muted", true);
            flag.Foreground = ColorOf(LightPalette ? (task.Priority == 2 ? "#B22E39" : "#965009")
                                                   : (task.Priority == 2 ? "#FF999D" : "#FAC480"));
        }
        PlanModeLabel(row, task);
        var value = PlanText(row, studied + " / " + target + " 分钟", 386, 18, 119, 13, "Muted");
        value.ToolTip = "已专注 / 计划时长";
        PlanPut(row, new Border { Background = PaintOf("Line"), CornerRadius = new CornerRadius(3) }, 386, 47, 106,
                5);
        PlanPut(row, new Border { Background = PaintOf("Accent"), CornerRadius = new CornerRadius(3) }, 386, 47,
                106 * Math.Min(1.0, Math.Max(0, studied) / (double)target), 5);
        PlanIcon(row, "\uE70F", "编辑任务", 509, 20, () => EditTask(task, date));
        var start = PlanBtn(row, done ? "再专注" : "开始专注", 554, 19, 98, 37, () => StartTask(task, date));
        start.Background = PaintOf(done ? "Control" : "Tint");
        start.Foreground = PaintOf(done ? "Muted" : "Accent");
        return row;
    }
    void PlanSummary(Grid area, DateTime monday, int count, int finished, int planned)
    {
        var card = PlanCard(area, 732, 0, 328, 250);
        int actual = WeekActual(monday), goal = WeekGoal(monday);
        bool current = ReportStart(DateTime.Today, 1) == monday;
        bool custom = data.WeekGoals.ContainsKey(WeekGoalKey(monday));
        PlanText(card, current ? "本周概览" : "该周概览", 22, 18, 100, 18, "Ink", true);
        PlanText(card, monday.ToString("MM/dd") + " – " + monday.AddDays(6).ToString("MM/dd"), 118, 23, 112, 13,
                 "Muted");
        var edit = PlanBtn(card, "改目标", 237, 15, 68, 33, () => EditWeekGoal(monday));
        edit.FontSize = 13;
        edit.Background = PaintOf("Tint");
        edit.Foreground = PaintOf("Accent");
        edit.ToolTip = "仅调整所选周的专注时长目标";
        double rate = Math.Min(1, actual / (double)goal);
        PlanPut(card, new Ellipse { Stroke = PaintOf("Line"), StrokeThickness = 8 }, 22, 71, 112, 112);
        if (rate > 0)
        {
            var end = new Point(56 + 52 * Math.Sin(2 * Math.PI * rate), 56 - 52 * Math.Cos(2 * Math.PI * rate));
            var arc = new PathFigure { StartPoint = new Point(56, 4), IsClosed = false };
            arc.Segments.Add(new ArcSegment(end, new Size(52, 52), 0, rate > .5, SweepDirection.Clockwise, true));
            Shape ring = rate == 1 ? (Shape) new Ellipse()
                                   : new System.Windows.Shapes.Path { Data = new PathGeometry(new[] { arc }),
                                                                      Stretch = Stretch.None };
            ring.Stroke = PaintOf("Accent");
            ring.StrokeThickness = 8;
            ring.StrokeStartLineCap = PenLineCap.Round;
            ring.StrokeEndLineCap = PenLineCap.Round;
            PlanPut(card, ring, 22, 71, 112, 112);
        }
        string percent =
            actual > 0 && rate < .01 ? "<1%" : Math.Floor(100.0 * Math.Min(actual, goal) / goal) + "%";
        PlanText(card, percent, 21, 102, 114, 22, "Ink", true, TextAlignment.Center);
        PlanText(card, rate == 1 ? "已达标" : "周进度", 21, 136, 114, 12, "Muted", false, TextAlignment.Center);
        PlanText(card, "实际专注", 155, 65, 149, 13, "Muted");
        PlanText(card, Duration(actual), 155, 86, 150, 17, "Accent", true).ToolTip = "包括这一周所有已结束的专注";
        PlanText(card, custom ? "周目标  ·  单独设置" : "周目标  ·  默认", 155, 132, 150, 13, "Muted");
        PlanText(card, Duration(goal), 155, 153, 150, 17, "Ink", true);
        PlanLine(card, 22, 198, 282);
        var tasks = PlanText(card, "任务 " + finished + " / " + count, 22, 213, 112, 14, "Muted");
        tasks.ToolTip = "已完成 " + finished + " 项，共 " + count + " 项";
        var time =
            PlanText(card, "计划 " + Duration(planned), 134, 213, 170, 14, "Muted", false, TextAlignment.Right);
        time.ToolTip = "全部任务的计划总时长为 " + Duration(planned);
    }

    void PlanBacklog(Grid area)
    {
        var card = PlanCard(area, 732, 268, 328, 304);
        var outstanding = new List<KeyValuePair<DateTime, StudyItem>>();
        foreach (var task in data.Tasks)
        {
            DateTime day;
            if (task.Repeat == "单次" &&
                DateTime.TryParseExact(task.Day, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None,
                                       out day) &&
                day < DateTime.Today && !IsDone(task, day))
                outstanding.Add(new KeyValuePair<DateTime, StudyItem>(day, task));
        }
        int previous = outstanding.Count;
        foreach (var task in TasksOn(DateTime.Today))
            if (!IsDone(task, DateTime.Today))
                outstanding.Add(new KeyValuePair<DateTime, StudyItem>(DateTime.Today, task));
        PlanText(card, "待办提醒", 22, 18, 134, 18, "Ink", true);
        PlanText(card, previous > 0 ? "逾期 " + previous + " 项" : "今天 " + outstanding.Count + " 项", 163, 22,
                 140, 14, "Accent", false, TextAlignment.Right);
        if (outstanding.Count == 0)
        {
            PlanText(card, "\uE930", 0, 92, 326, 32, "Accent", false, TextAlignment.Center).FontFamily =
                new FontFamily("Segoe MDL2 Assets");
            PlanText(card, "没有待处理的任务", 0, 151, 326, 16, "Ink", true, TextAlignment.Center);
            PlanText(card, "今天的待办和逾期的单次任务会显示在这里。", 0, 181, 326, 13, "Muted", false,
                     TextAlignment.Center);
            return;
        }
        var list = new StackPanel();
        PlanPut(card,
                new ScrollViewer { Content = list, VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                                   HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled },
                20, 60, 296, 209);
        foreach (var pair in outstanding.OrderBy(t => t.Key)
                     .ThenByDescending(t => t.Value.Priority)
                     .ThenBy(t => t.Value.Time))
        {
            var day = pair.Key;
            var task = pair.Value;
            var button = Make("", delegate {
                planRevealId = task.Id;
                PlanSelect(day, true);
            });
            button.Padding = new Thickness(0);
            button.HorizontalAlignment = HorizontalAlignment.Left;
            button.ToolTip = "查看 " + day.ToString("M 月 d 日") + " 的任务";
            button.Background = Brushes.Transparent;
            var info = new Grid { Width = 282, Height = 69 };
            PlanPut(info,
                    new Border { Background = CategoryBrush(task.Category), CornerRadius = new CornerRadius(2) },
                    2, 13, 4, 36);
            PlanText(info, task.Title, 19, 9, 223, 15, "Ink", true);
            string when = day < DateTime.Today
                              ? day.ToString("M 月 d 日") + " 逾期"
                              : "今天" + (string.IsNullOrWhiteSpace(task.Time) ? "" : " " + task.Time);
            PlanText(info, when + "   ·   " + task.Category, 19, 34, 230, 13, "Muted");
            PlanText(info, "\uE76C", 263, 22, 19, 13, "Muted").FontFamily = new FontFamily("Segoe MDL2 Assets");
            PlanLine(info, 18, 65, 262);
            button.Content = info;
            list.Children.Add(button);
        }
    }

#if TEST
    void TestPlanner()
    {
        var original = planDate;
        ResetPlannerFilters();
        DrawPlanner();
        Snap("planner", 1120, 684);
        Check(Get<Grid>("planner").Children.Count == 3, "planner panels");
        var calendar = ((Border)Get<Grid>("planner").Children[0]).Child as Grid;
        var previous = calendar.Children.OfType<Button>().First(b => (string)b.ToolTip == "上一周");
        previous.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Check(planDate == original.Date.AddDays(-7), "previous week");
        PlanSelect(original, true);
        calendar = ((Border)Get<Grid>("planner").Children[0]).Child as Grid;
        calendar.Children.OfType<Button>()
            .First(b => object.Equals(b.Content, "待做"))
            .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Check(planFilter == 1, "filter pending tasks");
        planCategory = data.Tasks.Select(t => t.Category).FirstOrDefault();
        DrawPlanner();
        Snap("planner-filter", 1120, 684);
        calendar = ((Border)Get<Grid>("planner").Children[0]).Child as Grid;
        var shownTasks = (StackPanel)calendar.Children.OfType<ScrollViewer>().Single().Content;
        Check(shownTasks.Children.Count ==
                  TasksOn(planDate).Count(t => !IsDone(t, planDate) &&
                                               (planCategory == null || planCategory == t.Category)),
              "category and status filter count");
        PlanSelect(original, true);
        Check(planDate == original.Date && planFilter == 0 && planCategory == null, "reset planner filters");
    }
#endif
}
