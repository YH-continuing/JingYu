using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

partial class Focus
{
    // A week is identified by its local Monday, including weeks that span a year boundary.
    static string WeekGoalKey(DateTime date)
    {
        return KeyDay(ReportStart(date, 1));
    }
    int WeekGoal(DateTime date)
    {
        int value;
        return data.WeekGoals.TryGetValue(WeekGoalKey(date), out value) && value > 0
                   ? value
                   : Math.Max(1, data.WeeklyGoal);
    }
    int WeekActual(DateTime date)
    {
        var monday = ReportStart(date, 1);
        var next = monday.AddDays(7);
        return (int)(data.Log.Where(e => e.At >= monday && e.At < next).Sum(e => (long)MemorySeconds(e)) / 60);
    }
    static string ShortGoal(int minutes)
    {
        if (minutes < 60)
            return minutes + "分";
        return minutes / 60 + "时" + (minutes % 60 == 0 ? "" : minutes % 60 + "分");
    }
    void RefreshGoals()
    {
        var now = DateTime.Today;
        bool week = data.HeaderMode == 1;
        bool progress = data.HeaderMode == 0 || week;
        int actual = week ? WeekActual(now) : Daily(now);
        int target = week ? WeekGoal(now) : Math.Max(1, data.Goal);
        Show("today", data.HeaderMode != 3);
        T("headerLabel").Text = week ? "本周专注" : "今日专注";
        T("dayCount").Text = progress ? Duration(actual) + " / " + Duration(target) : Duration(actual);
        T("dayCount").Margin = new Thickness(12, 0, progress ? 14 : 0, 0);
        var fill = Find<Border>("dayFill");
        ((Border)fill.Parent).Visibility = progress ? Visibility.Visible : Visibility.Collapsed;
        fill.Width = Math.Min(96, 96.0 * actual / target);
        B("today").ToolTip = (week ? "查看本周专注记录" : "查看今日专注记录") +
                             (!progress          ? ""
                              : actual >= target ? "  ·  目标已完成"
                                                 : "  ·  还差 " + Duration(target - actual));
        T("goalSummary").Text = "每天 " + Duration(data.Goal) + "    ·    每周 " + Duration(data.WeeklyGoal);
        T("goalSummary").ToolTip = "每日目标 " + Duration(data.Goal) + "，周默认目标 " + Duration(data.WeeklyGoal);
    }
    void HeaderAction()
    {
        if (active || data.HeaderMode == 3)
            return;
        Nav(2);
        OpenReport(DateTime.Today, data.HeaderMode == 1 ? 1 : 0, 0);
    }

    // Nothing is persisted until the dialog has passed validation.
    TextBox[] GoalRow(string title, string hint, int amount, bool weekly)
    {
        var row = new Grid { Height = 68 };
        PlanText(row, title, 1, 8, 213, 16, "Ink", true);
        PlanText(row, hint, 1, 35, 215, 13, "Muted");
        var hours = Box((amount / 60).ToString(), weekly ? 3 : 2);
        var minutesInput = Box((amount % 60).ToString("00"), 2);
        foreach (var input in new[] { hours, minutesInput })
        {
            input.TextAlignment = TextAlignment.Center;
            input.FontFamily = new FontFamily("Segoe UI Semibold");
            input.FontSize = 19;
            input.GotKeyboardFocus += delegate
            {
                input.SelectAll();
            };
            input.PreviewMouseLeftButtonDown +=
                delegate(object sender, System.Windows.Input.MouseButtonEventArgs e)
            {
                if (input.IsKeyboardFocusWithin)
                    return;
                input.Focus();
                e.Handled = true;
            };
        }
        PlanPut(row, FieldBox(hours), 226, 11, 75, 44);
        PlanText(row, "小时", 311, 22, 38, 14, "Muted");
        PlanPut(row, FieldBox(minutesInput), 364, 11, 75, 44);
        PlanText(row, "分钟", 449, 22, 40, 14, "Muted");
        choices.Children.Add(row);
        return new[] { hours, minutesInput };
    }
    bool GoalNumber(TextBox[] boxes, bool weekly, out int value)
    {
        int h, m;
        value = 0;
        int limit = weekly ? 168 : 24;
        string subjectName = weekly ? "每周目标" : "每日目标";
        if (!int.TryParse(boxes[0].Text.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out h) ||
            h > limit)
            return FormError(subjectName + "的小时数请填写 0 到 " + limit + " 之间的整数。", boxes[0]);
        if (!int.TryParse(boxes[1].Text.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out m) || m > 59)
            return FormError(subjectName + "的分钟数请填写 0 到 59 之间的整数。", boxes[1]);
        value = h * 60 + m;
        if (value == 0 || value > limit * 60)
            return FormError(subjectName + "应为 1 分钟到 " + limit + " 小时。", boxes[1]);
        return true;
    }
    void SaveGoals()
    {
        RefreshStats();
        Save();
    }
    void GoalSettings()
    {
        int daily = data.Goal, weekly = data.WeeklyGoal, mode = data.HeaderMode;
        FormDialog("专注目标", "每日和每周目标分别设置。可在学习计划中为某一周单独调整目标。",
                   "保存设置", delegate {
                       data.Goal = daily;
                       data.WeeklyGoal = weekly;
                       data.HeaderMode = mode;
                       SaveGoals();
                   }, 552);
        var day = GoalRow("每日目标", "每天使用相同的目标", daily, false);
        var week = GoalRow("默认周目标", "周一至周日合计", weekly, true);
        validateForm = () => GoalNumber(day, false, out daily) && GoalNumber(week, true, out weekly);
        var layout = new Grid { Height = 155 };
        choices.Children.Add(layout);
        PlanLine(layout, 0, 13, 490);
        PlanText(layout, "右上角显示", 0, 32, 180, 16, "Ink", true);
        var buttons = new Button[4];
        var captions = new[] { "今日进度", "本周进度", "今日时长", "隐藏" };
        var tips =
            new[] { "显示今天的专注时长和每日目标。", "显示这周的实际专注时长和对应周目标。",
                    "只显示今天的专注时长，不显示目标和进度条。", "隐藏右上角进度，仍会正常记录专注时间。" };
        var explanation = PlanText(layout, "", 1, 121, 488, 13, "Muted");
        Action update = delegate
        {
            for (int j = 0; j < buttons.Length; j++)
            {
                buttons[j].Background = PaintOf(mode == j ? "Tint" : "Control");
                buttons[j].Foreground = PaintOf(mode == j ? "Accent" : "Ink");
                buttons[j].FontWeight = mode == j ? FontWeights.Bold : FontWeights.Normal;
            }
            explanation.Text = tips[mode];
        };
        for (int i = 0; i < 4; i++)
        {
            int index = i;
            buttons[i] = PlanBtn(layout, captions[i], i * 125, 67, 115, 40, delegate {
                mode = index;
                update();
            });
        }
        update();
    }
    void EditWeekGoal(DateTime day)
    {
        var monday = ReportStart(day, 1);
        var key = KeyDay(monday);
        bool custom = data.WeekGoals.ContainsKey(key);
        int target = WeekGoal(monday);
        string span = monday.ToString("yyyy.MM.dd") + "  –  " + monday.AddDays(6).ToString("yyyy.MM.dd");
        FormDialog("调整单周目标", span + "    ·    仅影响这一周", "保存目标", delegate {
            data.WeekGoals[key] = target;
            SaveGoals();
        }, 552);
        var fields = GoalRow("所选周目标", "默认每周 " + Duration(data.WeeklyGoal), target, true);
        validateForm = () => GoalNumber(fields, true, out target);
        if (custom)
            ExtraButton("恢复默认目标", delegate {
                data.WeekGoals.Remove(key);
                SaveGoals();
            });
    }
#if TEST
    static TextBox[] TestGoalBoxes(Grid row)
    {
        return row.Children.OfType<Border>().Select(b => b.Child).OfType<TextBox>().ToArray();
    }
    void TestGoals()
    {
        var previousGoals = data.WeekGoals;
        int previousDaily = data.Goal, previousWeekly = data.WeeklyGoal, previousMode = data.HeaderMode;
        int previousTab = tab;
        int oldScale = reportScale, oldView = reportView, oldPage = reportPage;
        bool oldAll = reportAll;
        string oldCategory = reportCategory, oldQuery = reportQuery;
        DateTime previousDate = planDate, oldReportDate = reportDate;
        data.WeekGoals = new Dictionary<string, int>();
        try
        {
            Nav(3);
            GoalSettings();
            var inputs = TestGoalBoxes((Grid)choices.Children[0]);
            inputs[0].Text = "2";
            inputs[1].Text = "15";
            var week = TestGoalBoxes((Grid)choices.Children[1]);
            week[0].Text = "14";
            week[1].Text = "25";
            var settings = (Grid)choices.Children[2];
            settings.Children.OfType<Button>().ElementAt(1).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Snap("goals", 1120, 684);
            week[1].Text = "60";
            Press("ok");
            Check(confirm != null && data.Goal == previousDaily, "invalid minutes cannot save");
            week[1].Text = "25";
            Press("ok");
            Check(data.Goal == 135 && data.WeeklyGoal == 865 && data.HeaderMode == 1, "daily & weekly hours");
            HeaderAction();
            Check(tab == 2 && reportScale == 1 && reportDate == DateTime.Today, "open this week's report");
            Nav(1);
            planDate = new DateTime(2027, 1, 1);
            DrawPlanner();
            EditWeekGoal(planDate);
            var single = TestGoalBoxes((Grid)choices.Children[0]);
            single[0].Text = "8";
            single[1].Text = "35";
            Press("ok");
            Check(WeekGoalKey(planDate) == "2026-12-28" && WeekGoal(new DateTime(2026, 12, 31)) == 515 &&
                      WeekGoal(new DateTime(2027, 1, 3)) == 515 && WeekGoal(new DateTime(2027, 1, 4)) == 865,
                  "Monday-based override across year boundary");
            var roundtrip = new System.Web.Script.Serialization.JavaScriptSerializer();
            Check(roundtrip.Deserialize<Dictionary<string, int>>(
                      roundtrip.Serialize(data.WeekGoals))["2026-12-28"] == 515,
                  "weekly overrides survive JSON round trip");
            Snap("week-custom", 1120, 684);
            EditWeekGoal(planDate);
            Snap("edit-week", 1120, 684);
            Press("alternate");
            Check(WeekGoal(planDate) == 865 && data.WeekGoals.Count == 0, "remove weekly override");
            data.HeaderMode = 2;
            RefreshGoals();
            Check(((Border)Find<Border>("dayFill").Parent).Visibility == Visibility.Collapsed &&
                      B("today").Visibility == Visibility.Visible,
                  "duration only");
            GoalSettings();
            ((Grid)choices.Children[2])
                .Children.OfType<Button>()
                .Last()
                .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Press("ok");
            Check(B("today").Visibility == Visibility.Collapsed, "hidden header");
            Snap("goals-hidden", 1120, 684);
        }
        finally
        {
            Dismiss();
            data.WeekGoals = previousGoals;
            data.Goal = previousDaily;
            data.WeeklyGoal = previousWeekly;
            data.HeaderMode = previousMode;
            planDate = previousDate;
            reportScale = oldScale;
            reportView = oldView;
            reportPage = oldPage;
            reportAll = oldAll;
            reportCategory = oldCategory;
            reportQuery = oldQuery;
            reportDate = oldReportDate;
            Nav(previousTab);
            SaveGoals();
        }
    }
#endif
}
