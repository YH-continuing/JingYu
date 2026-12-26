using System;
using System.Collections.Generic;

using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

partial class Focus
{
    // Rows are grouped by the local completion time, including overnight sessions.
    int reportView, reportScale = 1, reportPage;
    DateTime reportDate = DateTime.Today;
    string reportQuery = "", reportCategory = "";
    bool reportAll = true;
    int RowsPerReport
    {
        get {
            return data.DetailMode == 1 ? 8 : 6;
        }
    }

    static string EntryGroup(Entry e)
    {
        return string.IsNullOrWhiteSpace(e.Category) ? "未分类" : e.Category.Trim();
    }
    static DateTime ReportStart(DateTime date, int scale)
    {
        if (scale == 2)
            return new DateTime(date.Year, date.Month, 1);
        if (scale == 1)
            return date.Date.AddDays(-((int)date.DayOfWeek + 6) % 7);
        return date.Date;
    }
    static DateTime ReportShift(DateTime date, int scale, int direction)
    {
        return scale == 2 ? date.AddMonths(direction) : date.AddDays(direction * (scale == 1 ? 7 : 1));
    }
    static string PeriodName(DateTime from, int scale)
    {
        if (scale == 2)
            return from.ToString("yyyy 年 M 月");
        if (scale == 1)
            return from.ToString("yyyy.M.d") + "  –  " + from.AddDays(6).ToString("M.d");
        return from.ToString("yyyy.M.d") + "  周" + "日一二三四五六"[(int)from.DayOfWeek];
    }
    static int LongestRun(IEnumerable<Entry> records)
    {
        int n = 0, best = 0;
        DateTime? last = null;
        foreach (var day in records.Where(e => MemorySeconds(e) > 0)
                     .Select(e => e.At.Date)
                     .Distinct()
                     .OrderBy(t => t))
        {
            n = last.HasValue && (day - last.Value).Days == 1 ? n + 1 : 1;
            best = Math.Max(best, n);
            last = day;
        }
        return best;
    }
    static T ReportPut<T>(Canvas host, T el, double x, double y, double w, double h)
        where T : FrameworkElement
    {
        el.Width = w;
        el.Height = h;
        Canvas.SetLeft(el, x);
        Canvas.SetTop(el, y);
        host.Children.Add(el);
        return el;
    }
    Canvas ReportCard(Canvas host, double x, double y, double width, double height)
    {
        var c = new Canvas();
        ReportPut(host,
                  new Border { CornerRadius = new CornerRadius(18), Background = PaintOf("Card"), Child = c }, x,
                  y, width, height);
        return c;
    }
    TextBlock ReportText(Canvas host, string value, double x, double y, double width, double size = 14,
                         string key = "Ink", bool strong = false, TextAlignment align = TextAlignment.Left)
    {
        var t = Text(value, size);
        t.Foreground = PaintOf(key);
        t.TextAlignment = align;
        if (strong)
            t.FontWeight = FontWeights.DemiBold;
        return ReportPut(host, t, x, y, width, size * 1.6);
    }
    Button ReportButton(Canvas host, string label, Action click, double x, double y, double width,
                        double height = 36, bool selected = false, bool flat = false)
    {
        var b = Make(label, click, selected);
        b.Padding = new Thickness(0);
        b.FontSize = 14;
        if (flat && !selected)
        {
            b.Background = Brushes.Transparent;
            b.Foreground = PaintOf("Muted");
        }
        return ReportPut(host, b, x, y, width, height);
    }
    void OpenReport(DateTime day, int scale, int view, string category = "")
    {
        reportView = view;
        reportDate = day.Date;
        reportScale = scale;
        reportPage = 0;
        reportCategory = category;
        reportAll = false;
        reportQuery = "";
        DrawInsights();
    }
    void DrawInsights()
    {
        Grid root = Get<Grid>("stats");
        root.Children.Clear();
        var c = new Canvas { Width = 1060, Height = 572 };
        root.Children.Add(c);
        var scale = reportView == 1 ? 2 : reportScale;
        var from = ReportStart(reportDate, scale);
        var until = ReportShift(from, scale, 1);
        var entries = data.Log.Where(r => r.At >= from && r.At < until).OrderByDescending(r => r.At).ToList();
        for (int i = 0; i < 3; i++)
        {
            int k = i;
            ReportButton(c, new[] { "概览", "月历", "明细" }[i],
                         delegate {
                             if (k == 2)
                             {
                                 reportAll = true;
                                 reportCategory = reportQuery = "";
                                 reportPage = 0;
                             }
                             reportView = k;
                             DrawInsights();
                         },
                         i * 76, 1, 69, 37, reportView == i);
        }
        if (reportView != 2 || !reportAll)
        {
            if (reportView != 1)
            {
                for (int j = 0; j < 3; j++)
                {
                    int step = j;
                    ReportButton(c, new[] { "日", "周", "月" }[j],
                                 delegate {
                                     reportScale = step;
                                     reportPage = 0;
                                     DrawInsights();
                                 },
                                 275 + j * 43, 2, 39, 34, step == reportScale, true);
                }
            }
            ReportButton(c, "‹", delegate {
                reportPage = 0;
                reportDate = ReportShift(from, scale, -1);
                DrawInsights();
            }, 420, 2, 34, 34).IsEnabled = from.Year > 1900;
            ReportText(c, PeriodName(from, scale), 459, 9, 172, 14, "Ink", true, TextAlignment.Center);
            ReportButton(c, "›", delegate {
                reportPage = 0;
                reportDate = ReportShift(from, scale, 1);
                DrawInsights();
            }, 636, 2, 34, 34).IsEnabled = until <= DateTime.Today;
            ReportButton(c, new[] { "今天", "本周", "本月" }[scale],
                         delegate {
                             reportDate = DateTime.Today;
                             reportPage = 0;
                             DrawInsights();
                         },
                         682, 2, 62, 34);
        }
        else
            ReportText(c, "全部历史  ·  最近结束的记录在前", 279, 9, 408, 14, "Muted");
        ReportButton(c, "＋ 补记", () => EditEntry(null), 755, 1, 82, 37, true);
        ReportButton(c, "导出全部 CSV", Export, 845, 1, 123, 37).IsEnabled = data.Log.Count > 0;
        ReportButton(c, "清空记录", RequestClear, 974, 1, 86, 37, false, true).IsEnabled = data.Log.Count > 0;
        if (reportView == 2)
        {
            DrawReportList(c, entries);
            return;
        }
        int sum = entries.Sum(r => MemorySeconds(r));
        bool interrupted = entries.Any(e => e.Kind == "partial");
        var values = new[] { MemoryDuration(sum), entries.Count + (interrupted ? " 条" : " 轮"),
                             LongestRun(entries) + " 天", entries.Sum(e => e.Blocks) + " 次" };
        var details = new[] { "专注时长", interrupted ? "专注记录" : "完成轮数", "最长连续专注", "拦回分心窗口" };
        for (int i = 0; i < 4; i++)
        {
            var box = ReportCard(c, i * 269, 56, 253, 98);
            ReportText(box, details[i], 20, 15, 210, 14, "Muted");
            ReportText(box, values[i], 19, 42, 225, values[i].Length > 12 ? 20 : 24, i == 0 ? "Accent" : "Ink",
                       true)
                .ToolTip = values[i];
        }
        if (reportView == 1)
            DrawReportMonth(c, from, entries);
        else
            DrawReportChart(c, from, scale, entries);
        DrawReportCategories(c, from, scale, entries);
    }
    void DrawReportChart(Canvas c, DateTime from, int scale, List<Entry> rows)
    {
        var graph = ReportCard(c, 0, 170, 651, 241);
        ReportText(graph, scale == 0 ? "每小时专注" : "每日专注", 21, 16, 173, 17, "Ink", true);
        bool hasSeconds = rows.Any(e => MemorySeconds(e) % 60 != 0);
        ReportText(graph, hasSeconds ? "单位为分、秒" : "单位为分钟", 163, 20, 112, 13, "Muted");
        ReportButton(graph, "本期明细  ›", () => OpenReport(from, scale, 2), 534, 12, 96, 32, true);
        int count = scale == 0 ? 24 : scale == 1 ? 7 : DateTime.DaysInMonth(from.Year, from.Month);
        var bins = new int[count];
        foreach (var e in rows)
            bins[scale == 0 ? e.At.Hour : (e.At.Date - from).Days] += MemorySeconds(e);
        int max = Math.Max(1, bins.Max());
        double slot = 607.0 / count;
        for (int k = 0; k < 3; k++)
            ReportPut(graph, new Border { Background = PaintOf("Line"), Opacity = .56 }, 22, 87 + k * 52, 607, 1);
        for (int i = 0; i < count; i++)
        {
            DateTime day = from.AddDays(i);
            var val = bins[i];
            var bar = new Canvas { Width = slot, Height = 167 };
            double width = Math.Min(43, slot * .54), h = val == 0 ? 3 : Math.Max(5, val * 104.0 / max);
            ReportPut(bar,
                      new Border { Background = PaintOf(val > 0 ? "Accent" : "Line"),
                                   CornerRadius = new CornerRadius(5), Opacity = val == max ? 1 : .67 },
                      (slot - width) * .5, 134 - h, width, h);
            string caption = scale == 0   ? i.ToString("00")
                             : scale == 1 ? "周" + "日一二三四五六"[(int)day.DayOfWeek]
                                          : day.Day.ToString();
            if (scale == 1 || i % (scale == 0 ? 3 : 5) == 0)
                ReportText(bar, caption, -6, 143, slot + 12, 13, "Muted", false, TextAlignment.Center);
            if (scale == 1 || i == Array.IndexOf(bins, max))
                ReportText(
                    bar,
                    (val % 60 == 0 ? (val / 60).ToString()
                                   : (val < 60 ? val + "秒" : val / 60 + ":" + (val % 60).ToString("00"))),
                    -10, 107 - h, slot + 20, 13, val == max ? "Accent" : "Muted", true, TextAlignment.Center);
            var b = ReportButton(graph, "", delegate { OpenReport(scale == 0 ? from : day, 0, 2); }, 22 + slot * i,
                                 57, slot, 167, false, true);
            b.Content = bar;
            b.ToolTip = (scale == 0 ? caption + " 时" : day.ToString("M 月 d 日")) + "  ·  " + MemoryDuration(val);
            if (scale != 0 && day > DateTime.Today)
                b.IsEnabled = false;
        }
        var period = ReportCard(c, 0, 427, 651, 145);
        ReportText(period, "时段分布", 21, 15, 125, 17, "Ink", true);
        ReportText(period, "按结束时间归类", 386, 19, 242, 13, "Muted", false, TextAlignment.Right);
        var v = new int[4];
        foreach (var e in rows)
            v[e.At.Hour / 6] += MemorySeconds(e);
        int total = v.Sum();
        var colors = new[] { PaintOf("Muted"), PaintOf("Accent"), ColorOf("#F2B37D"), ColorOf("#9392D8") };
        double offset = 22;
        if (total == 0)
            ReportPut(period, new Border { CornerRadius = new CornerRadius(6), Background = PaintOf("Control") },
                      22, 53, 607, 10);
        for (int j = 0; j < 4; j++)
        {
            double dx = 607.0 * v[j] / Math.Max(1, total);
            if (dx > 0)
                ReportPut(
                    period,
                    new Border { Background = colors[j], CornerRadius = new CornerRadius(Math.Min(4, dx / 2)) },
                    offset, 53, Math.Max(1, dx - 2), 10);
            offset += dx;
            double x = 22 + j * 155;
            ReportPut(period, new Ellipse { Fill = colors[j] }, x, 84, 8, 8);
            ReportText(period, new[] { "凌晨 00–06", "上午 06–12", "下午 12–18", "晚间 18–24" }[j], x + 15, 77,
                       130, 13, "Muted");
            ReportText(period, MemoryCompact(v[j]), x + 15, 100, 129, 15, "Ink", true);
        }
    }
    void DrawReportCategories(Canvas c, DateTime from, int scale, List<Entry> rows)
    {
        var box = ReportCard(c, 667, 170, 393, 402);
        ReportText(box, "分类用时", 21, 16, 138, 17, "Ink", true);
        var groups = rows.GroupBy(EntryGroup)
                         .Select(g => new { Key = g.Key, Value = g.Sum(r => MemorySeconds(r)) })
                         .OrderByDescending(g => g.Value)
                         .ToList();
        ReportText(box, groups.Count + " 个分类", 210, 20, 162, 13, "Muted", false, TextAlignment.Right);
        var sum = rows.Sum(r => MemorySeconds(r));
        ReportPut(box, new Ellipse { Stroke = PaintOf("Control"), StrokeThickness = 18 }, 119, 58, 154, 154);
        double a = -Math.PI / 2;
        foreach (var g in groups.Where(g => g.Value > 0))
        {
            var sweep = Math.PI * 2 * g.Value / sum;
            var color = g.Key == "未分类" ? PaintOf("Accent") : CategoryBrush(g.Key);
            if (groups.Count == 1)
                ReportPut(box, new Ellipse { Stroke = color, StrokeThickness = 18 }, 119, 58, 154, 154);
            else
            {
                var segment = new Polyline { Stroke = color, StrokeThickness = 18 };
                var steps = (int)Math.Ceiling(90 * sweep);
                double gap = Math.Min(.024, sweep * .08);
                for (int i = 0; i <= steps; i++)
                {
                    double theta = a + gap * .5 + (sweep - gap) * i / steps;
                    segment.Points.Add(new Point(196 + 68 * Math.Cos(theta), 135 + 68 * Math.Sin(theta)));
                }
                segment.ToolTip = g.Key + "  ·  " + MemoryDuration(g.Value);
                box.Children.Add(segment);
            }
            a += sweep;
        }
        ReportText(box,
                   sum % 60 == 0 ? (sum / 60).ToString()
                   : sum < 60    ? sum.ToString()
                                 : sum / 60 + ":" + (sum % 60).ToString("00"),
                   126, 104, 140, sum > 60000 ? 22 : 26, "Ink", true, TextAlignment.Center);
        ReportText(box,
                   sum % 60 == 0 ? "分钟"
                   : sum < 60    ? "秒"
                                 : "分  秒",
                   126, 145, 140, 13, "Muted", false, TextAlignment.Center);
        if (groups.Count == 0)
        {
            ReportText(box, "这段时间还没有专注记录", 18, 263, 357, 16, "Ink", true, TextAlignment.Center);
            ReportText(box, "完成专注后，可在这里查看时间分配", 18, 297, 357, 14, "Muted", false,
                       TextAlignment.Center);
            return;
        }
        var groupList = new StackPanel();
        ReportPut(box,
                  new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = groupList },
                  17, 228, 359, 157);
        foreach (var group in groups)
        {
            var cv = new Canvas { Width = 336, Height = 39 };
            ReportPut(cv,
                      new Ellipse { Fill = group.Key == "未分类" ? PaintOf("Accent") : CategoryBrush(group.Key) },
                      5, 15, 10, 10);
            ReportText(cv, group.Key, 26, 9, 127, 14);
            ReportText(cv, MemoryCompact(group.Value), 148, 9, 113, 14, "Ink", true, TextAlignment.Right);
            ReportText(cv, ((double)group.Value / Math.Max(1, sum)).ToString("P0"), 262, 9, 72, 14, "Muted", false,
                       TextAlignment.Right);
            var item = Make("", () => OpenReport(from, scale, 2, group.Key));
            item.Content = cv;
            item.ToolTip = "查看“" + group.Key + "”的明细";
            item.Background = Brushes.Transparent;
            item.Padding = new Thickness(0);
            groupList.Children.Add(item);
        }
    }
    void DrawReportMonth(Canvas c, DateTime from, List<Entry> entries)
    {
        var cal = ReportCard(c, 0, 170, 651, 402);
        ReportText(cal, "专注日历", 21, 16, 148, 17, "Ink", true);
        ReportText(cal, "点击日期查看明细", 150, 20, 168, 13, "Muted");
        ReportText(cal, "少", 460, 17, 30, 13, "Muted");
        ReportText(cal, "多", 607, 17, 30, 13, "Muted");
        for (int j = 0; j < 4; j++)
            ReportPut(cal,
                      new Border { CornerRadius = new CornerRadius(4), Background = PaintOf("Accent"),
                                   Opacity = .16 + .27 * j },
                      489 + j * 28, 21, 20, 13);
        for (int j = 0; j < 7; j++)
            ReportText(cal, "一二三四五六日" [j].ToString(), 20 + j * 87, 54, 83, 13, "Muted", true,
                       TextAlignment.Center);
        var totals = entries.GroupBy(e => e.At.Date).ToDictionary(g => g.Key, g => g.Sum(r => MemorySeconds(r)));
        int start = ((int)from.DayOfWeek + 6) % 7;
        int peak = Math.Max(1, totals.Values.DefaultIfEmpty(0).Max());
        int days = DateTime.DaysInMonth(from.Year, from.Month);
        int weeks = (start + days + 6) / 7;
        double height = 292.0 / weeks;
        for (int i = 0; i < days; i++)
        {
            int k = start + i;
            DateTime day = from.AddDays(i);
            int seconds = totals.ContainsKey(day) ? totals[day] : 0;
            bool now = day == DateTime.Today;
            var b = ReportButton(cal, "", () => OpenReport(day, 0, 2), 22 + (k % 7) * 87, 82 + (k / 7) * height,
                                 79, height - 5);
            double heat = seconds == 0 ? 0 : .17 + .83 * seconds / peak;
            b.Background = seconds == 0 ? PaintOf("Control") : new SolidColorBrush(ReportBlend(heat));
            var content = new Canvas { Width = 77, Height = height - 7 };
            Color fill = ReportBlend(heat);
            double luma = (.2126 * fill.R + .7152 * fill.G + .0722 * fill.B);
            string fg = (LightPalette ? luma < 146 : luma > 130) ? "OnAccent" : "Ink";
            ReportText(content, day.Day.ToString(), 0, seconds == 0 ? (height - 28) * .5 : (height - 46) * .5, 77,
                       14, fg, true, TextAlignment.Center);
            if (seconds > 0)
                ReportText(content,
                           seconds < 60        ? seconds + " 秒"
                           : seconds % 60 == 0 ? (seconds / 60) + " 分"
                                               : seconds / 60 + ":" + (seconds % 60).ToString("00"),
                           0, (height - 8) * .5, 77, 12, fg, false, TextAlignment.Center);
            if (now)
                ReportPut(content, new Ellipse { Fill = PaintOf(fg) }, 61, 7, 6, 6);
            b.ToolTip = day.ToString("M 月 d 日") + "  ·  " + MemoryDuration(seconds) + "  ·  查看明细";
            b.IsEnabled = day <= DateTime.Today;
            b.Content = content;
        }
    }
    Color ReportBlend(double heat)
    {
        var a = ((SolidColorBrush)PaintOf("Control")).Color;
        var b = ((SolidColorBrush)PaintOf("Accent")).Color;
        return Color.FromRgb((byte)(a.R + (b.R - a.R) * heat), (byte)(a.G + (b.G - a.G) * heat),
                             (byte)(a.B + (b.B - a.B) * heat));
    }
    List<Entry> ReportMatches(IEnumerable<Entry> entries)
    {
        string q = reportQuery.Trim();
        return entries
            .Where(e => (string.IsNullOrEmpty(reportCategory) || EntryGroup(e) == reportCategory) &&
                        (q.Length == 0 || ((e.Subject ?? "") + " " + EntryGroup(e) + " " + (e.Note ?? "") + " " +
                                           MemoryKind(e) + (e.Mode < 0 ? "" : " " + ModeName(e.Mode)))
                                                  .IndexOf(q, StringComparison.CurrentCultureIgnoreCase) >= 0))
            .OrderByDescending(e => e.At)
            .ToList();
    }
    void DrawReportList(Canvas c, List<Entry> entries)
    {
        if (data.DetailMode < 0 || data.DetailMode > 2)
            data.DetailMode = 1;
        var panel = ReportCard(c, 0, 56, 1060, 516);
        var filtered = ReportMatches(reportAll ? data.Log : entries);
        int pages = Math.Max(1, (filtered.Count + RowsPerReport - 1) / RowsPerReport);
        reportPage = Math.Max(0, Math.Min(reportPage, pages - 1));
        ReportButton(panel, "全部历史", delegate {
            reportAll = true;
            reportPage = 0;
            DrawInsights();
        }, 19, 15, 87, 37, reportAll);
        ReportButton(panel, "所选日期", delegate {
            reportAll = false;
            reportPage = 0;
            DrawInsights();
        }, 119, 15, 87, 37, !reportAll);
        var picker = ReportButton(panel, "", delegate {
            Dialog("筛选分类", "选择要查看的分类。", "", null);
            foreach (string group in new[] { "" }.Concat(data.Log.Select(EntryGroup).Distinct().OrderBy(k => k)))
            {
                var b = Make(group == "" ? "全部分类" : group, delegate {
                    Dismiss();
                    reportCategory = group;
                    reportPage = 0;
                    DrawInsights();
                }, reportCategory == group);
                b.Margin = new Thickness(0, 0, 0, 6);
                choices.Children.Add(b);
            }
        }, 208, 15, 132, 37);
        picker.Content = Text((reportCategory == "" ? "全部分类" : reportCategory) + "   ▾", 14);
        ((TextBlock)picker.Content).MaxWidth = 114;
        picker.ToolTip = reportCategory == "" ? "选择分类" : reportCategory;
        var input = new TextBox { Background = Brushes.Transparent,
                                  Foreground = PaintOf("Ink"),
                                  MaxLength = 75,
                                  BorderThickness = new Thickness(0),
                                  FontSize = 14,
                                  CaretBrush = PaintOf("Ink"),
                                  VerticalContentAlignment = VerticalAlignment.Center,
                                  Text = reportQuery };
        var wrap = new Grid();
        var hint = Text("搜索任务、分类或备注", 14, true);
        hint.IsHitTestVisible = false;
        hint.Visibility = input.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        input.TextChanged += delegate
        {
            hint.Visibility = input.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        };
        wrap.Children.Add(hint);
        wrap.Children.Add(input);
        ReportPut(panel,
                  new Border { Background = PaintOf("Control"), CornerRadius = new CornerRadius(11),
                               Padding = new Thickness(14, 0, 9, 0), Child = wrap },
                  350, 15, 245, 37);
        Action search = delegate
        {
            reportQuery = input.Text.Trim();
            reportPage = 0;
            DrawInsights();
        };
        input.KeyDown += delegate(object sender, System.Windows.Input.KeyEventArgs args)
        {
            if (args.Key == System.Windows.Input.Key.Enter)
            {
                args.Handled = true;
                search();
            }
        };
        ReportButton(panel, "搜索", search, 604, 15, 67, 37, true);
        ReportButton(panel, "重置", delegate {
            reportPage = 0;
            reportAll = true;
            reportCategory = reportQuery = "";
            DrawInsights();
        }, 677, 15, 61, 37, false, true);
        MemoryToolbar(panel, filtered, input);
        var page = filtered.Skip(reportPage * RowsPerReport).Take(RowsPerReport).ToList();
        if (filtered.Count > 0)
        {
            if (data.DetailMode == 1)
                MemoryCards(panel, page, filtered.Count <= 4);
            else if (data.DetailMode == 2)
                MemoryTimeline(panel, page, filtered);
            else
                MemoryTable(panel, page);
        }
        if (filtered.Count == 0)
            ReportText(panel,
                       data.Log.Count == 0 ? "完成第一轮专注后，记录会保存在这里"
                                           : "没有符合条件的记录，试试切换日期或重置筛选",
                       0, 282, 1060, 16, "Muted", false, TextAlignment.Center);
        ReportText(panel, "按结束日期统计  ·  点击记录可编辑或删除", 24, 469, 590, 13, "Muted");
        ReportButton(panel, "上一页", delegate {
            reportPage--;
            DrawInsights();
        }, 761, 462, 87, 34).IsEnabled = reportPage > 0;
        ReportText(panel, (reportPage + 1) + " / " + pages, 849, 469, 101, 14, "Ink", false, TextAlignment.Center);
        ReportButton(panel, "下一页", delegate {
            reportPage++;
            DrawInsights();
        }, 953, 462, 87, 34).IsEnabled = reportPage + 1 < pages;
    }
#if TEST
    void TestInsights()
    {
        OpenReport(DateTime.Today, 1, 0);
        Snap("insights", 1120, 684);
        var c = (Canvas)Get<Grid>("stats").Children[0];
        c.Children.OfType<Button>()
            .First(b => (b.Content as string) == "月历")
            .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Check(reportView == 1, "open calendar");
        Snap("calendar", 1120, 684);
        c = (Canvas)Get<Grid>("stats").Children[0];
        var calendar = ((Border)c.Children.OfType<Border>().First(b => b.Width == 651)).Child as Canvas;
        calendar.Children.OfType<Button>()
            .Last(b => b.IsEnabled)
            .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Check(reportView == 2 && !reportAll && reportDate == DateTime.Today && reportScale == 0, "day drilldown");
        reportAll = true;
        DrawInsights();
        TestMemoryViews();
        if (data.Log.Any())
        {
            reportCategory = EntryGroup(data.Log[0]);
            reportQuery = data.Log[0].Subject ?? "";
            Check(ReportMatches(data.Log).Contains(data.Log[0]), "category and query");
        }
        Check(ReportStart(new DateTime(2026, 12, 27), 1).Day == 21 &&
                  ReportShift(new DateTime(2024, 2, 1), 2, 1).Month == 3,
              "weekly and monthly boundaries");
        OpenReport(DateTime.Today, 1, 0);
    }
#endif
}
