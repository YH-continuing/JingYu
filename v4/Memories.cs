using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

partial class Focus
{
    // Previous records store whole minutes. Partial sessions retain exact elapsed seconds.
    static int MemorySeconds(Entry e)
    {
        return e.Kind == "partial" && e.Seconds > 0 ? e.Seconds : Math.Max(0, e.Minutes) * 60;
    }
    static string MemoryDuration(long seconds)
    {
        if (seconds == 0 || seconds % 60 == 0)
            return Duration((int)(seconds / 60));
        if (seconds < 60)
            return seconds + " 秒";
        if (seconds < 3600)
            return (seconds / 60) + " 分 " + (seconds % 60) + " 秒";
        return (seconds / 3600) + " 时 " + ((seconds / 60) % 60) + " 分 " + (seconds % 60) + " 秒";
    }
    static string MemoryCompact(int seconds)
    {
        return seconds < 60 && seconds > 0 ? seconds + " 秒"
               : seconds % 60 == 0         ? Duration(seconds / 60)
                                           : seconds / 60 + " 分 " + seconds % 60 + " 秒";
    }
    static string MemoryKind(Entry e)
    {
        if (e.Kind == "partial")
            return "中断";
        if (e.Kind == "trial")
            return "试用";
        if (e.Manual)
            return "补记";
        return "完成";
    }
    static string MemoryTask(Entry e)
    {
        return string.IsNullOrWhiteSpace(e.Subject) ? "自由专注" : e.Subject.Trim();
    }
    static string MemoryStamp(DateTime at)
    {
        return (at.Date == DateTime.Today ? "今天"
                : at.Date == DateTime.Today.AddDays(-1)
                    ? "昨天"
                    : at.ToString(at.Year == DateTime.Today.Year ? "M 月 d 日" : "yyyy.M.d")) +
               "   " + at.ToString("HH:mm");
    }
    static string MemoryCount(List<Entry> entries)
    {
        return entries.Count + (entries.Any(e => e.Kind == "partial") ? " 条" : " 轮");
    }
    Brush MemoryColor(Entry entry)
    {
        string name = EntryGroup(entry);
        return name == "未分类" ? PaintOf("Accent") : CategoryBrush(name);
    }
    Brush MemoryInk(Entry e)
    {
        if (e.Kind == "partial")
            return ColorOf(LightPalette ? "#AB491C" : "#F6B089");
        if (e.Kind == "trial")
            return ColorOf(LightPalette ? "#3E62AB" : "#96C6FF");
        if (e.Manual)
            return ColorOf(LightPalette ? "#7044A4" : "#C9B0FB");
        return PaintOf("Accent");
    }
    void MemoryToolbar(Canvas panel, List<Entry> rows, TextBox input)
    {
        for (int i = 0; i < 3; i++)
        {
            int id = new[] { 1, 2, 0 }[i];
            var b = ReportButton(panel, new[] { "圆环", "时间线", "列表" }[i],
                                 delegate {
                                     int offset = reportPage * RowsPerReport;
                                     data.DetailMode = id;
                                     reportPage = offset / RowsPerReport;
                                     if (input.Text.Trim() != reportQuery)
                                     {
                                         reportQuery = input.Text.Trim();
                                         reportPage = 0;
                                     }
                                     Save();
                                     DrawInsights();
                                 },
                                 779 + i * 89, 15, 84, 37, id == data.DetailMode, true);
            b.Tag = "memory-mode-" + id;
        }
        ReportPut(panel, new Border { Background = PaintOf("Line") }, 757, 22, 1, 23);
        bool hasPartial = rows.Any(e => e.Kind == "partial");
        var labels = new[] { "累计专注", hasPartial ? "专注记录" : "完成轮数", "坚持天数", "最长单次" };
        var values =
            new[] { MemoryDuration(rows.Sum(e => (long)MemorySeconds(e))), MemoryCount(rows),
                    rows.Where(e => MemorySeconds(e) > 0).Select(e => e.At.Date).Distinct().Count() + " 天",
                    MemoryDuration(rows.Select(MemorySeconds).DefaultIfEmpty(0).Max()) };
        var icons = new[] { "\uE823", "\uE735", "\uE787", "\uE7C1" };
        var colors =
            new[] { PaintOf("Accent"), ColorOf(LightPalette ? "#456DB3" : "#9EC6FF"),
                    ColorOf(LightPalette ? "#A16324" : "#F8BD84"), ColorOf(LightPalette ? "#8457A6" : "#D5B6F5") };
        var offsets = new[] { 31, 324, 549, 775 };
        for (int i = 0; i < 4; i++)
        {
            int x = offsets[i];
            ReportPut(panel, new Ellipse { Fill = colors[i], Opacity = .12 }, x, 81, 42, 42);
            var glyph = ReportText(panel, icons[i], x, 92, 42, 20, "Ink", false, TextAlignment.Center);
            glyph.FontFamily = new FontFamily("Segoe MDL2 Assets");
            glyph.Foreground = colors[i];
            ReportText(panel, labels[i], x + 56, 72, 170, 13, "Muted");
            var text = ReportText(panel, values[i], x + 55, 93,
                                  i == 0   ? 211
                                  : i == 3 ? 199
                                           : 147,
                                  values[i].Length > 12 ? 19 : 22, i == 0 ? "Accent" : "Ink", true);
            text.ToolTip = values[i];
            if (i == 1)
                text.ToolTip = "完成 " + rows.Count(e => e.Kind != "partial") + " 轮（含试用 " +
                               rows.Count(e => e.Kind == "trial") + " 轮、补记 " + rows.Count(e => e.Manual) +
                               " 轮）\n中断 " + rows.Count(e => e.Kind == "partial") + " 次";
            if (i > 0)
                ReportPut(panel, new Border { Background = PaintOf("Line") }, x - 25, 80, 1, 45);
        }
    }
    Canvas MemoryCell(Canvas panel, Entry row, double x, double y, double width, double height, bool filled = true)
    {
        var card = new Canvas { Width = width, Height = height };
        var button = ReportButton(panel, "", () => EditEntry(row), x, y, width, height, false, true);
        button.Content = card;
        button.Tag = row;
        if (filled)
            button.Background = PaintOf("Control");
        var summary = MemoryTask(row) + "   ·   " + EntryGroup(row) + "\n" + row.At.ToString("yyyy.MM.dd  HH:mm") +
                      "  " + MemoryKind(row) + "   ·   " + MemoryDuration(MemorySeconds(row));
        button.ToolTip = summary + (row.Mode < 0 ? "" : "  ·  " + ModeName(row.Mode)) +
                         (String.IsNullOrWhiteSpace(row.Note) ? "" : "\n" + row.Note) + "\n点击编辑记录";
        System.Windows.Automation.AutomationProperties.SetName(button, summary);
        return card;
    }
    void MemoryBadge(Canvas card, Entry e, double x, double y)
    {
        var ink = MemoryInk(e);
        ReportPut(card, new Border { CornerRadius = new CornerRadius(6), Background = ink, Opacity = .125 }, x, y,
                  44, 22);
        ReportText(card, MemoryKind(e), x, y + 1, 44, 12, "Ink", true, TextAlignment.Center).Foreground = ink;
    }
    void MemoryRing(Canvas card, Entry e, double x, double y, double diameter)
    {
        Brush color = MemoryColor(e);
        bool large = diameter >= 100;
        var circle = new Ellipse { Stroke = color, StrokeThickness = large ? 6.5 : 4.5 };
        if (e.Kind == "partial")
            circle.StrokeDashArray = new DoubleCollection { 2.2, 1.1 };
        ReportPut(card, new Ellipse { Fill = color, Opacity = .075 }, x + 2, y + 2, diameter - 4, diameter - 4);
        ReportPut(card, circle, x, y, diameter, diameter);
        int seconds = MemorySeconds(e);
        bool shortEntry = seconds > 0 && seconds < 60;
        bool precise = seconds >= 60 && seconds % 60 != 0;
        string value = shortEntry ? seconds.ToString()
                       : precise  ? (seconds / 60) + ":" + (seconds % 60).ToString("00")
                                  : (seconds / 60).ToString();
        string unit = shortEntry ? "秒" : precise ? "分  秒" : "分钟";
        double numSize = large ? (precise ? 29 : 35) : (precise ? 16 : 23);
        var label = ReportText(card, value, x, y + diameter * .5 - numSize * .85, diameter, numSize, "Ink", true,
                               TextAlignment.Center);
        label.FontFamily = new FontFamily("Segoe UI Semibold");
        ReportText(card, unit, x, y + diameter * .5 + (large ? 16 : 8), diameter, large ? 14 : 11, "Muted", false,
                   TextAlignment.Center);
        if (e.Kind != "partial" && !e.Manual && e.Kind != "trial")
        {
            double d = large ? 25 : 19, px = x + diameter * .855 - d * .5, py = y + diameter * .855 - d * .5;
            ReportPut(card, new Ellipse { Fill = color, Stroke = PaintOf("Control"), StrokeThickness = 2 }, px, py,
                      d, d);
            var check = new Polyline { Stroke = PaintOf("OnAccent"), StrokeThickness = large ? 2 : 1.6,
                                       StrokeLineJoin = PenLineJoin.Round, StrokeStartLineCap = PenLineCap.Round,
                                       StrokeEndLineCap = PenLineCap.Round };
            check.Points.Add(new Point(px + d * .30, py + d * .51));
            check.Points.Add(new Point(px + d * .45, py + d * .66));
            check.Points.Add(new Point(px + d * .72, py + d * .37));
            card.Children.Add(check);
        }
    }
    void MemoryCards(Canvas panel, List<Entry> page, bool spacious)
    {
        for (int i = 0; i < page.Count; i++)
        {
            var e = page[i];
            bool marked = MemoryKind(e) != "完成";
            int x = 20 + 258 * (i % 4) + (spacious ? (4 - page.Count) * 129 : 0);
            var card = MemoryCell(panel, e, x, 146 + i / 4 * 155, 246, spacious ? 298 : 143);
            if (spacious)
            {
                ReportText(card, MemoryStamp(e.At), 10, 19, 226, 14, "Muted", false, TextAlignment.Center);
                MemoryRing(card, e, 62, 59, 122);
                ReportText(card, MemoryTask(e), 15, 199, 216, 18, "Ink", true, TextAlignment.Center);
                var caption = ReportText(card, EntryGroup(e), 20, 239, marked ? 148 : 206, 14, "Ink", false,
                                         TextAlignment.Center);
                caption.Foreground = MemoryColor(e);
                if (marked)
                    MemoryBadge(card, e, 154, 240);
            }
            else
            {
                MemoryRing(card, e, 14, 35, 73);
                ReportText(card, MemoryStamp(e.At), 103, 20, 139, 12, "Muted");
                ReportText(card, MemoryTask(e), 103, 52, 134, 16, "Ink", true);
                ReportText(card, EntryGroup(e), 103, 92, marked ? 83 : 133, 13).Foreground = MemoryColor(e);
                if (marked)
                    MemoryBadge(card, e, 189, 92);
            }
        }
    }
    void MemoryTimeline(Canvas panel, List<Entry> page, List<Entry> filtered)
    {
        // A date may span pages. Show the full daily sum under each repeated date label.
        var sums = filtered.GroupBy(r => r.At.Date).ToDictionary(g => g.Key, g => g.Sum(r => MemorySeconds(r)));
        int i = 0;
        foreach (var day in page.GroupBy(e => e.At.Date))
        {
            string stamp =
                day.Key == DateTime.Today ? "今天"
                : day.Key == DateTime.Today.AddDays(-1)
                    ? "昨天"
                    : day.Key.ToString(day.Key.Year == DateTime.Today.Year ? "M 月 d 日" : "yyyy.MM.dd");
            double y = 146 + i * 51;
            ReportText(panel, stamp, 29, y, 121, 15, "Ink", true);
            ReportText(panel, MemoryCompact(sums[day.Key]), 29, y + 23, 123, 12, "Muted").ToolTip =
                "当日筛选结果合计";
            foreach (var e in day)
            {
                double top = 146 + i++ * 51;
                if (i < page.Count)
                    ReportPut(panel, new Border { Background = PaintOf("Line") }, 168, top + 19, 2, 52);
                ReportPut(panel,
                          new Ellipse { Fill = MemoryColor(e), Stroke = PaintOf("Card"), StrokeThickness = 3 },
                          161, top + 15, 16, 16);
                var card = MemoryCell(panel, e, 190, top, 850, 45);
                ReportText(card, e.At.ToString("HH:mm"), 16, 11, 67, 14, "Muted");
                double taskTop = string.IsNullOrWhiteSpace(e.Note) ? 10 : 1;
                ReportText(card, MemoryTask(e), 91, taskTop, 270, 15, "Ink", true);
                if (taskTop == 1)
                    ReportText(card, e.Note.Replace("\n", " ").Replace("\r", " "), 91, 23, 270, 12, "Muted");
                ReportText(card, EntryGroup(e), 387, 11, 141, 14).Foreground = MemoryColor(e);
                MemoryBadge(card, e, 537, 11);
                ReportText(card, MemoryDuration(MemorySeconds(e)), 584, 9, 198, 16, "Ink", true,
                           TextAlignment.Right);
                ReportText(card, "›", 810, 4, 23, 20, "Muted");
            }
        }
    }
    void MemoryTable(Canvas panel, List<Entry> page)
    {
        var offsets = new[] { 15, 191, 445, 592, 737, 823, 963, 1020 };
        var labels = new[] { "结束时间", "任务与备注", "分类", "专注时长", "拦回", "记录类型", "操作" };
        for (int i = 0; i < 7; i++)
            ReportText(panel, labels[i], offsets[i] + 19, 143, offsets[i + 1] - offsets[i], 13, "Muted");
        int irow = 0;
        foreach (var e in page)
        {
            var cell = MemoryCell(panel, e, 19, 170 + 47 * irow, 1022, 45, irow++ % 2 == 0);
            ReportText(cell, e.At.ToString("yyyy.MM.dd   HH:mm"), 15, 11, 171, 14, "Muted");
            ReportText(cell, MemoryTask(e), 191, string.IsNullOrWhiteSpace(e.Note) ? 11 : 1, 236, 14, "Ink", true);
            if (!string.IsNullOrWhiteSpace(e.Note))
                ReportText(cell, e.Note.Replace("\n", " ").Replace("\r", " "), 191, 23, 236, 12, "Muted");
            ReportPut(cell, new Ellipse { Fill = MemoryColor(e) }, 445, 18, 9, 9);
            ReportText(cell, EntryGroup(e), 461, 11, 119, 14);
            ReportText(cell, MemoryCompact(MemorySeconds(e)), 592, 11, 138, 14, "Ink", true);
            ReportText(cell, e.Blocks + " 次", 737, 11, 80, 14, "Muted");
            MemoryBadge(cell, e, 828, 11);
            ReportText(cell, "编辑", 963, 11, 54, 14, "Accent", true);
        }
    }
#if TEST
    Canvas TestMemoryPanel()
    {
        var root = (Canvas)Get<Grid>("stats").Children[0];
        return (Canvas)root.Children.OfType<Border>().First().Child;
    }
    void TestMemoryViews()
    {
        var original = data.Log;
        int prior = data.DetailMode;
        try
        {
            data.DetailMode = 1;
            reportPage = 0;
            DrawInsights();
            Snap("insightDetails", 1120, 684);
            foreach (int mode in new[] { 1, 2, 0 })
            {
                TestMemoryPanel()
                    .Children.OfType<Button>()
                    .First(b => (b.Tag as string) == "memory-mode-" + mode)
                    .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Check(data.DetailMode == mode, "switch history mode " + mode);
                Snap(new[] { "history-list", "history-rings", "history-timeline" }[mode], 1120, 684);
                if (data.Log.Count > RowsPerReport)
                {
                    TestMemoryPanel()
                        .Children.OfType<Button>()
                        .First(b => (b.Content as string) == "下一页")
                        .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    Check(reportPage == 1, "history pagination " + mode);
                    TestMemoryPanel()
                        .Children.OfType<Button>()
                        .First(b => (b.Content as string) == "上一页")
                        .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    Check(reportPage == 0, "history return page " + mode);
                }
                if (data.Log.Any())
                {
                    var edit = TestMemoryPanel().Children.OfType<Button>().First(b => b.Tag is Entry);
                    edit.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    Check(confirm != null, "open record " + mode);
                    Dismiss();
                }
            }
            data.DetailMode = 1;
            data.Log =
                Enumerable.Range(0, 4)
                    .Select(i => new Entry { Subject = "自由专注",
                                             At = DateTime.Today.AddHours(10).AddMinutes(-i * 3), Minutes = 1 })
                    .ToList();
            RefreshGoals();
            DrawInsights();
            Snap("history-four", 1120, 684);
            data.Log[0].Kind = "trial";
            data.Log[1].Kind = "partial";
            data.Log[1].Seconds = 38;
            data.Log[1].Minutes = 0;
            data.Log[2].Manual = true;
            RefreshGoals();
            DrawInsights();
            Snap("history-kinds", 1120, 684);
            Check(MemoryCount(data.Log) == "4 条", "partial records are not completed rounds");
            var filter = TestMemoryPanel().Children.OfType<Border>().Select(x => x.Child).OfType<Grid>().Single();
            filter.Children.OfType<TextBox>().Single().Text = "试用";
            TestMemoryPanel()
                .Children.OfType<Button>()
                .First(b => (b.Content as string) == "搜索")
                .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Check(ReportMatches(data.Log).Count == 1 &&
                      TestMemoryPanel().Children.OfType<Button>().Count(b => b.Tag is Entry) == 1,
                  "search trial");
            TestMemoryPanel()
                .Children.OfType<Button>()
                .First(b => (b.Content as string) == "重置")
                .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Check(reportQuery == "" && reportCategory == "" && reportAll, "reset filters");
            data.Log = data.Log.Where(e => e.Kind == "partial").ToList();
            Check(MemoryDuration(data.Log.Sum(r => MemorySeconds(r))) == "38 秒", "sub-minute interruption");
            RefreshGoals();
            OpenReport(DateTime.Today, 0, 0);
            Snap("history-short", 1120, 684);
            OpenReport(DateTime.Today, 2, 1);
            Snap("history-short-month", 1120, 684);
            data.Log[0].Minutes = 0;
            data.Log[0].Seconds = 0;
            OpenReport(DateTime.Today, 0, 0);
            Snap("history-zero", 1120, 684);
            OpenReport(DateTime.Today, 0, 2);
            reportAll = true;
        }
        finally
        {
            data.Log = original;
            RefreshGoals();
            data.DetailMode = prior;
            reportQuery = reportCategory = "";
            reportPage = 0;
            DrawInsights();
            Save();
        }
    }
#endif
}
