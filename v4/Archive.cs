using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;

// The user can keep an independent, portable copy. It never imports executable paths or settings.
partial class Focus
{
    public class RecordArchive
    {
        public string Format;
        public List<Entry> Log;
    }
    const string ArchiveVersion = "JingYu.Records.1";
    string SerializeRecords()
    {
        return Json().Serialize(new RecordArchive { Format = ArchiveVersion, Log = data.Log });
    }
    static string PeriodKey(Entry e)
    {
        return (e.At.ToUniversalTime().Ticks / TimeSpan.TicksPerMillisecond).ToString() + "-" + MemorySeconds(e);
    }
    List<Entry> NewRecords(string content)
    {
        var incoming = Json().Deserialize<RecordArchive>(content);
        if (incoming == null || incoming.Format != ArchiveVersion || incoming.Log == null ||
            incoming.Log.Any(e => !ValidRecord(e) || e.At.Year < 1900 || e.At.Year > 9998 || e.Blocks < 0 ||
                                  e.Blocks > 100000 ||
                                  (e.Kind != null && e.Kind != "trial" && e.Kind != "partial")))
            throw new InvalidDataException();
        var ids = new HashSet<string>(data.Log.Select(e => e.SessionId).Where(x => !string.IsNullOrEmpty(x)));
        var times = new HashSet<string>(data.Log.Select(PeriodKey));
        var extra = new List<Entry>();
        foreach (var e in incoming.Log)
        {
            e.At = e.At.ToLocalTime();
            if (!string.IsNullOrEmpty(e.SessionId) && !ids.Add(e.SessionId))
                continue;
            if (!times.Add(PeriodKey(e)))
                continue;
            e.Subject = MemoryTask(e);
            e.Category = EntryGroup(e);
            if (e.Manual || e.Kind != null)
            {
                e.TaskId = null;
                e.PlanDay = null;
            }
            extra.Add(e);
        }
        return extra;
    }
    void BackupRecords()
    {
        var dialog = new Microsoft.Win32.SaveFileDialog {
            FileName = "静屿记录_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".jyr",
            Filter = "静屿记录备份 (*.jyr)|*.jyr", DefaultExt = ".jyr", AddExtension = true
        };
        if (dialog.ShowDialog(w) != true)
            return;
        try
        {
            if (!ci.Equals(Path.GetExtension(dialog.FileName), ".jyr"))
                throw new InvalidDataException();
            AtomicWrite(dialog.FileName, SerializeRecords());
            Info("已备份 " + data.Log.Count + " 条记录。下次在「偏好设置」中选择「记录备份」即可恢复。");
        }
        catch
        {
            Info("无法写入备份文件。请选择可写的位置，文件名以 .jyr 结尾。");
        }
    }
    void RestoreRecords()
    {
        var picker = new Microsoft.Win32.OpenFileDialog { Filter = "静屿记录备份 (*.jyr)|*.jyr" };
        if (picker.ShowDialog(w) != true)
            return;
        try
        {
            if (new FileInfo(picker.FileName).Length > 64000000)
                throw new InvalidDataException();
            var add = NewRecords(File.ReadAllText(picker.FileName));
            if (add.Count == 0)
            {
                Info("没有需要补回的记录。现有内容保持不变。");
                return;
            }
            var amount = MemoryDuration(add.Sum(e => (long)MemorySeconds(e)));
            Dialog("恢复 " + add.Count + " 条记录？",
                   "本次将补回 " + amount + " 的专注记录。重复记录已跳过，现有复盘、计划和设置都会保留。",
                   "确认恢复", delegate {
                       data.Log = data.Log.Concat(add).OrderByDescending(e => e.At).ToList();
                       Save();
                       RefreshStats();
                       RefreshLink();
                       if (!protectHistory && profileProblem == "")
                           Info("已恢复 " + add.Count + " 条记录。可在「专注记录 → 明细」中查看。");
                   });
        }
        catch
        {
            Info("无法读取该文件。请使用从静屿导出的 .jyr 记录备份，CSV 文件仅供查阅。");
        }
    }
    void ArchiveMenu()
    {
        FormDialog(
            "记录备份",
            "本机共 " + data.Log.Count +
                (" 条记录。静屿会自动保存一份本地副本。换电脑或清理记录前，也可以另存一份 .jyr " +
                 "文件。\n\n备份包含专注记录和复盘文字，不含计划、软件清单和偏好。恢复时只会补回缺少的记录。"),
            "", null, 518);
        var row = new UniformGrid { Rows = 1, Columns = 2 };
        var save = Make("另存备份", BackupRecords, true);
        save.IsEnabled = data.Log.Count > 0;
        var load = Make("从备份恢复", RestoreRecords);
        load.IsEnabled = !protectHistory;
        foreach (var b in new[] { save, load })
        {
            b.Margin = new Thickness(4, 0, 4, 0);
            b.Height = 46;
            row.Children.Add(b);
        }
        choices.Children.Add(row);
    }
#if TEST
    void ArchiveTests()
    {
        ArchiveMenu();
        Snap("backups", 1120, 684);
        Dismiss();
        var content = SerializeRecords();
        Check(NewRecords(content).Count == 0, "skip duplicates in portable archive");
        var deleted = data.Log.First(x => x.Kind == "partial");
        data.Log.Remove(deleted);
        var current = data.Log.First();
        current.Note = "保留较新的复盘";
        var add = NewRecords(content);
        Check(add.Count == 1 && add[0].SessionId == deleted.SessionId && current.Note == "保留较新的复盘",
              "portable backup restores only the missing round");
        data.Log.AddRange(add);
        bool rejected = false;
        try
        {
            NewRecords("{}");
        }
        catch (InvalidDataException)
        {
            rejected = true;
        }
        Check(rejected && data.Log.Count == 7, "invalid archive leaves existing records alone");
    }
#endif
}
