using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

partial class Focus
{
    StackPanel Disclosure(bool open, string section, Brush ink)
    {
        var label = (open ? "收起" : section == "时长" ? "调整" : "更多") + section;
        var p = new StackPanel { Orientation = Orientation.Horizontal };
        var t = Text(label, 14);
        t.Foreground = ink;
        p.Children.Add(t);
        p.Children.Add(new System.Windows.Shapes.Path {
            Data = Geometry.Parse(open ? "M1 6 L6 1 11 6" : "M1 1 L6 6 11 1"), Stroke = ink,
            StrokeLineJoin = PenLineJoin.Round, StrokeStartLineCap = PenLineCap.Round,
            StrokeEndLineCap = PenLineCap.Round, VerticalAlignment = VerticalAlignment.Center,
            StrokeThickness = 1.6, Margin = new Thickness(9, 0, 0, 0)
        });
        return p;
    }
    // Keep all draft controls alive while the extra fields are folded away.
    Grid EditorRow(params FrameworkElement[] cells)
    {
        var row = new Grid();
        for (int i = 0; i < cells.Length; i++)
        {
            if (i != 0)
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(14) });
            row.ColumnDefinitions.Add(new ColumnDefinition());
            Grid.SetColumn(cells[i], 2 * i);
            row.Children.Add(cells[i]);
        }
        return row;
    }

    void EditTask(StudyItem existing, DateTime date)
    {
        bool creating = existing == null, home = tab == 0;
        var task =
            existing ??
            new StudyItem { Day = KeyDay(date), Title = home ? subject.Text.Trim() : "",
                            Category = home ? CurrentCategory() : planCategory ?? "未分类",
                            Minutes = home && Minutes() > 0 && Minutes() <= 480 ? Minutes() : ModeMinutes(0),
                            Rounds = home ? 1 : ModeRounds(0) };
        int mode = Math.Max(0, Math.Min(5, task.Mode));
        var title = Box(task.Title);
        var cat = Box(task.Category, 12);
        var day = DateField(ParseDay(task.Day));
        var when = Box(task.Time, 5);
        var repeat = SelectValue(task.Repeat, repeating);
        var min = Box(task.Minutes.ToString(), 3);
        var rounds = Box(task.Rounds.ToString(), 2);
        string[] priority = { "普通", "重要", "紧急" };
        var flag = SelectValue(priority[Math.Max(0, Math.Min(2, task.Priority))], priority);
        string keep = "沿用专注台";
        var versions = new[] { keep }.Concat(data.Plans.Select(p => p.Name)).ToList();
        if (!string.IsNullOrWhiteSpace(task.PlanName) && !versions.Contains(task.PlanName))
            versions.Add(task.PlanName);
        var plan = SelectValue(string.IsNullOrWhiteSpace(task.PlanName) ? keep : task.PlanName, versions);
        var note = Box(task.Note, 200);
        title.Name = "taskTitle";
        cat.Name = "taskCategory";
        day.Name = "taskDay";
        when.Name = "taskTime";
        repeat.Name = "taskRepeat";
        min.Name = "taskMin";
        rounds.Name = "taskRounds";
        flag.Name = "taskPriority";
        plan.Name = "taskPlan";
        note.Name = "taskNote";
        int m = 0, r = 0;
        bool launch = false;
        Action apply = delegate
        {
            string previousDay = task.Day;
            bool one = task.Repeat == "单次" && (string)repeat.Tag == "单次";
            task.Title = title.Text.Trim();
            task.Day = KeyDay(day.SelectedDate.Value);
            task.Category = CleanCategory(cat.Text);
            task.Time = when.Text.Trim();
            task.Repeat = (string)repeat.Tag;
            task.Minutes = m;
            task.Rounds = r;
            task.Mode = mode;
            task.Priority = Array.IndexOf(priority, (string)flag.Tag);
            task.Note = note.Text.Trim();
            task.PlanName = (string)plan.Tag == keep ? "" : (string)plan.Tag;
            if (creating)
                data.Tasks.Add(task);
            if (one && task.Day != previousDay)
            {
                foreach (var row in data.Log.Where(e => e.TaskId == task.Id && e.PlanDay == previousDay))
                    row.PlanDay = task.Day;
                if (task.Marked.Remove(previousDay))
                    task.Marked.Add(task.Day);
                if (task.Reopened.Remove(previousDay))
                    task.Reopened.Add(task.Day);
            }
            if (linked == task)
                Detach();
            planDate = Occurs(task, date) ? date.Date : ParseDay(task.Day);
            for (int i = 0; i < 380 && !Occurs(task, planDate) && planDate.Year < 9999; i++)
                planDate = planDate.AddDays(1);
            ResetPlannerFilters();
            planRevealId = task.Id;
            if (launch)
                StartTask(task, planDate);
            else if (home)
                LoadTask(task, planDate);
            else
                DrawPlanner();
            Save();
        };
        Func<string> heading = delegate
        {
            DateTime d = day.SelectedDate ?? date;
            string key = d.Date == DateTime.Today              ? "今天"
                         : d.Date == DateTime.Today.AddDays(1) ? "明天"
                                                               : "周" + "日一二三四五六"[(int)d.DayOfWeek];
            return d.ToString("M 月 d 日") + "   " + key + "    ·    " + (string)repeat.Tag +
                   (!creating && task.Repeat != "单次" ? "    ·    修改将应用于整个系列" : "");
        };
        FormDialog(creating ? "新建任务" : "编辑任务", heading(), "保存任务", apply, 630);

        title.FontSize = 17;
        var titleGrid = new Grid();
        var placeholder = Text("准备做什么？", 16, true);
        placeholder.Margin = new Thickness(11, 0, 0, 0);
        placeholder.IsHitTestVisible = false;
        titleGrid.Children.Add(placeholder);
        titleGrid.Children.Add(title);
        var titleField = FieldBox(titleGrid);
        titleField.Height = 49;
        titleField.Padding = new Thickness(5, 0, 5, 0);
        titleField.CornerRadius = new CornerRadius(12);
        choices.Children.Add(titleField);
        Action titleChanged = delegate
        {
            placeholder.Visibility = title.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
            T("message").Text = heading();
        };
        title.TextChanged += delegate
        {
            titleChanged();
        };
        titleChanged();

        var label = Text("专注方式", 14, true);
        label.Margin = new Thickness(0, 19, 0, 6);
        choices.Children.Add(label);
        var cards = new UniformGrid { Rows = 2, Columns = 3, Margin = new Thickness(-4, 0, -4, 0) };
        choices.Children.Add(cards);
        var previewArea = new Grid { Height = 44 };
        var preview = Text("", 14, true);
        preview.Name = "taskPreview";
        preview.Margin = new Thickness(0, 0, 142, 0);
        previewArea.Children.Add(preview);
        var timing = Make("", delegate {});
        timing.Name = "taskTiming";
        timing.Background = Brushes.Transparent;
        timing.Foreground = PaintOf("Accent");
        timing.FontSize = 14;
        timing.Padding = new Thickness(8, 5, 0, 5);
        timing.HorizontalAlignment = HorizontalAlignment.Right;
        previewArea.Children.Add(timing);
        choices.Children.Add(previewArea);
        var more = Make("", delegate {});
        more.Name = "taskDetails";
        more.Background = Brushes.Transparent;
        more.Foreground = PaintOf("Muted");
        more.HorizontalAlignment = HorizontalAlignment.Left;
        more.FontSize = 14;
        more.Padding = new Thickness(0, 9, 16, 9);
        var panel = new Grid();
        for (int i = 0; i < 4; i++)
            panel.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        choices.Children.Add(panel);
        var detailsPanel =
            new StackPanel { Visibility = Visibility.Collapsed, Margin = new Thickness(0, 5, 0, 0) };
        detailsPanel.Children.Add(EditorRow(Field("科目", CategoryBox(cat)), Field("日期", day),
                                            Field("时间（选填，如 08:30）", FieldBox(when))));
        detailsPanel.Children.Add(
            EditorRow(Field("重复", repeat), Field("优先级", flag), Field("应用与风景", plan)));
        var timePanel = EditorRow(Field("每轮分钟数", FieldBox(min)), Field("目标轮数", FieldBox(rounds)));
        timePanel.Visibility = Visibility.Collapsed;
        var notePanel = Field("备注（选填）", FieldBox(note));
        notePanel.Visibility = Visibility.Collapsed;
        var detailHead = new Grid { Margin = new Thickness(0, 2, 0, 0) };
        var separator =
            new Border { Background = PaintOf("Line"), Height = 1, VerticalAlignment = VerticalAlignment.Top };
        detailHead.Children.Add(separator);
        detailHead.Children.Add(more);
        var tip = Text("科目、日期、重复、优先级与方案", 13, true);
        tip.HorizontalAlignment = HorizontalAlignment.Right;
        tip.IsHitTestVisible = false;
        detailHead.Children.Add(tip);
        var detailZone = new StackPanel();
        detailZone.Children.Add(detailsPanel);
        Grid.SetRow(detailZone, 2);
        Grid.SetRow(timePanel, 0);
        Grid.SetRow(detailHead, 1);
        panel.Children.Add(detailZone);
        panel.Children.Add(timePanel);
        panel.Children.Add(detailHead);
        Grid.SetRow(notePanel, 3);
        notePanel.Margin = new Thickness(0);
        panel.Children.Add(notePanel);

        var buttons = new Button[6];
        var selectedText = new TextBlock[6];
        var outlines = new Border[6];
        var icons = new Grid[6];
        var names = new TextBlock[6];
        var marks = new FrameworkElement[6];
        Func<int, int, string> length = (a, b) => a + " 分钟" + (b > 1 ? " × " + b + " 轮" : "");
        Action refresh = delegate
        {
            int a, b;
            bool ok = int.TryParse(min.Text, out a) && a >= 1 && a <= 480;
            ok = (int.TryParse(rounds.Text, out b) && b > 0 && b <= 30) && ok && a * b <= 1440;
            for (int i = 0; i < 6; i++)
            {
                bool selected = i == mode;
                var ink = PaintOf(selected ? "Accent" : "Ink");
                outlines[i].BorderBrush = selected ? ink : Brushes.Transparent;
                buttons[i].Background = PaintOf(selected ? "Tint" : "Control");
                names[i].Foreground = ink;
                selectedText[i].Foreground = PaintOf(selected ? "Accent" : "Muted");
                selectedText[i].Text =
                    selected ? (ok ? length(a, b) : "请检查时长") : length(ModeMinutes(i), ModeRounds(i));
                marks[i].Visibility = selected ? Visibility.Visible : Visibility.Collapsed;
                icons[i].Children.Clear();
                icons[i].Children.Add(ModeGlyph(i, PaintOf(selected ? "Accent" : "Muted")));
            }
            preview.Text = mode == 0 && b == 1 ? "专注结束后可休息 5 分钟" : ModeHint(mode);
            if (mode == 3 && ok)
                preview.Text = "每轮最后 " + MemoryDuration(ReviewTime(a * 60)) + " 提示检查";
            preview.ToolTip = ok ? "计划共 " + Duration(a * b) : "请检查时长和轮数";
            timing.Content = Disclosure(timePanel.Visibility == Visibility.Visible, "时长", PaintOf("Accent"));
            more.Content = Disclosure(detailsPanel.Visibility == Visibility.Visible, "设置", PaintOf("Muted"));
            tip.Visibility =
                detailsPanel.Visibility == Visibility.Visible ? Visibility.Collapsed : Visibility.Visible;
        };

        var savedMinutes = new string[6];
        var savedRounds = new string[6];
        string autoRepeat = (string)repeat.Tag;
        for (int i = 0; i < 6; i++)
        {
            int index = i;
            var btn = Make("", delegate {
                if (mode == index)
                    return;
                savedMinutes[mode] = min.Text;
                savedRounds[mode] = rounds.Text;
                mode = index;
                min.Text = savedMinutes[index] ?? ModeMinutes(index).ToString();
                rounds.Text = savedRounds[index] ?? ModeRounds(index).ToString();
                if ((creating || task.Repeat == "单次") && (string)repeat.Tag == autoRepeat)
                {
                    autoRepeat = mode == 5 ? "每天" : "单次";
                    repeat.Tag = repeat.Content = repeat.ToolTip = autoRepeat;
                }
                T("message").Text = heading();
                refresh();
            });
            btn.Name = "taskMode" + i;
            btn.Padding = new Thickness(0);
            btn.Tag = i;
            btn.ToolTip = ModeHint(i);
            System.Windows.Automation.AutomationProperties.SetName(btn, ModeName(i));
            buttons[i] = btn;
            var content = new Grid { Width = 165, Height = 65 };
            var stack = new StackPanel { Margin = new Thickness(46, 0, 9, 0),
                                         VerticalAlignment = VerticalAlignment.Center };
            names[i] = Text(ModeName(i), 15);
            names[i].FontWeight = FontWeights.DemiBold;
            selectedText[i] = Text("", 12, true);
            selectedText[i].Margin = new Thickness(0, 4, 0, 0);
            stack.Children.Add(names[i]);
            stack.Children.Add(selectedText[i]);
            content.Children.Add(stack);
            icons[i] = new Grid { Width = 22, Height = 22, HorizontalAlignment = HorizontalAlignment.Left,
                                  Margin = new Thickness(11, 0, 0, 0) };
            content.Children.Add(icons[i]);
            marks[i] = new System.Windows.Shapes.Path { Data = Geometry.Parse("M1 5 L4 8 L11 1"),
                                                        Stroke = PaintOf("Accent"),
                                                        StrokeThickness = 1.8,
                                                        StrokeLineJoin = PenLineJoin.Round,
                                                        StrokeStartLineCap = PenLineCap.Round,
                                                        StrokeEndLineCap = PenLineCap.Round };
            marks[i].VerticalAlignment = VerticalAlignment.Top;
            marks[i].HorizontalAlignment = HorizontalAlignment.Right;
            marks[i].Margin = new Thickness(0, 8, 8, 0);
            content.Children.Add(marks[i]);
            btn.Content = content;
            outlines[i] = new Border { Child = btn, CornerRadius = new CornerRadius(13), Margin = new Thickness(4),
                                       BorderThickness = new Thickness(1.5) };
            cards.Children.Add(outlines[i]);
        }
        var scrolling = Find<ScrollViewer>("choiceScroll");
        Action<bool, bool> expand = delegate(bool times, bool details)
        {
            cards.Visibility = details ? Visibility.Collapsed : Visibility.Visible;
            label.Text = details ? ModeName(mode) + "    ·    " + selectedText[mode].Text : "专注方式";
            label.Foreground = PaintOf(details ? "Accent" : "Muted");
            timePanel.Visibility = times ? Visibility.Visible : Visibility.Collapsed;
            detailsPanel.Visibility = notePanel.Visibility = details ? Visibility.Visible : Visibility.Collapsed;
            refresh();
            scrolling.ScrollToTop();
        };
        timing.Click += delegate
        {
            expand(timePanel.Visibility != Visibility.Visible, false);
        };
        more.Click += delegate
        {
            expand(false, detailsPanel.Visibility != Visibility.Visible);
        };
        min.TextChanged += delegate
        {
            refresh();
        };
        rounds.TextChanged += delegate
        {
            refresh();
        };
        day.SelectedDateChanged += delegate
        {
            T("message").Text = heading();
        };
        repeat.SetBinding(FrameworkElement.DataContextProperty,
                          new System.Windows.Data.Binding("Tag") { Source = repeat });
        repeat.DataContextChanged += delegate
        {
            if (T("message").Text != heading())
                T("message").Text = heading();
        };
        refresh();
        validateForm = delegate
        {
            if (string.IsNullOrWhiteSpace(title.Text))
            {
                scrolling.ScrollToTop();
                return FormError("请填写任务名称。", title);
            }
            if (!day.SelectedDate.HasValue || day.SelectedDate.Value.Year < 1900 ||
                day.SelectedDate.Value.Year > 9998)
            {
                expand(false, true);
                return FormError("请选择有效日期。", day);
            }
            if (!string.IsNullOrWhiteSpace(when.Text) && !ValidTime(when.Text.Trim()))
            {
                expand(false, true);
                return FormError("时间请按 08:30 的格式填写，也可留空。", when);
            }
            if (!int.TryParse(min.Text, out m) || m < 1 || m > 480)
            {
                expand(true, false);
                return FormError("每轮时长应为 1 到 480 分钟。", min);
            }
            if (!int.TryParse(rounds.Text, out r) || r < 1 || r > 30 || r * m > 1440)
            {
                expand(true, false);
                return FormError("请设置 1 到 30 轮，每天合计不超过 1440 分钟。", rounds);
            }
            return true;
        };
        if (creating)
        {
            validateExtra = true;
            ExtraButton("保存并开始", delegate {
                launch = true;
                apply();
            });
            B("alternate").SetResourceReference(Control.ForegroundProperty, "Accent");
            B("alternate").SetResourceReference(Control.BackgroundProperty, "Tint");
            B("alternate").Padding = new Thickness(16, 11, 16, 11);
            title.KeyDown += delegate(object sender, KeyEventArgs e)
            {
                if (e.Key == Key.Enter && !e.IsRepeat && validateForm != null)
                {
                    e.Handled = true;
                    B("ok").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                }
            };
        }
        else
            ExtraButton(task.Repeat == "单次" ? "删除任务" : "跳过或删除", () => RemoveTask(task, date));
        title.SelectAll();
        title.Focus();
    }
#if TEST
    TControl TestEditor<TControl>(string name)
        where TControl : FrameworkElement
    {
        return FindEditor<TControl>(choices, name);
    }
    TControl FindEditor<TControl>(DependencyObject root, string name)
        where TControl : FrameworkElement
    {
        foreach (var child in LogicalTreeHelper.GetChildren(root).OfType<DependencyObject>())
        {
            var match = child as TControl;
            if (match != null && match.Name == name)
                return match;
            match = FindEditor<TControl>(child, name);
            if (match != null)
                return match;
        }
        return null;
    }
#endif
}
