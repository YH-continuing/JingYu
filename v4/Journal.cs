using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Web.Script.Serialization;

partial class Focus
{
    // All paths are scoped to the profile. Tests replace config before any access.
    string JournalDirectory
    {
        get {
            return Path.GetDirectoryName(config);
        }
    }
    string BackupPath
    {
        get {
            return Path.Combine(JournalDirectory, "studio-v4.backup.json");
        }
    }
    string Pending(string id)
    {
        return Path.Combine(JournalDirectory, "pending-" + id + ".json");
    }
    string roundId;
    int nextCheckpoint;
    bool protectHistory;
    string journalProblem = "", profileProblem = "";
    readonly HashSet<string> acknowledged = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

    static JavaScriptSerializer Json()
    {
        return new JavaScriptSerializer { MaxJsonLength = 64000000 };
    }
    static bool ValidRecord(Entry r)
    {
        if (r == null || r.At == DateTime.MinValue)
            return false;
        return r.Kind == "partial" ? r.Seconds > 0 && r.Seconds <= 28800 && r.Minutes == r.Seconds / 60
                                   : r.Minutes >= 1 && r.Minutes <= 480;
    }
    static void AtomicWrite(string file, string content)
    {
        var tmp = file + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            var bytes = new UTF8Encoding(false).GetBytes(content);
            using (var stream = new FileStream(tmp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                stream.Write(bytes, 0, bytes.Length);
                stream.Flush(true);
            }
            if (File.Exists(file))
                File.Replace(tmp, file, null);
            else
                File.Move(tmp, file);
        }
        finally
        {
            if (File.Exists(tmp))
                File.Delete(tmp);
        }
    }
    void StorageStatus()
    {
        var message = protectHistory ? "原记录无法读取，已保留文件。请先导出新记录并检查本机数据目录。"
                      : !string.IsNullOrEmpty(profileProblem) ? profileProblem
                                                              : journalProblem;
        T("storageProblem").Text = message;
        Show("storageWarning", !string.IsNullOrEmpty(message));
    }
    void LoadHistory()
    {
        protectHistory = false;
        bool current = File.Exists(DataPath) || File.Exists(BackupPath);
        var recent = new[] { DataPath, BackupPath };
        var old = new[] { "studio-v3.json", "studio-v2.json" }.Select(x => Path.Combine(JournalDirectory, x));
        bool failed = false;
        foreach (var file in current ? recent.AsEnumerable() : old)
        {
            if (!File.Exists(file))
                continue;
            try
            {
                var content = File.ReadAllText(file);
                var saved = Json().Deserialize<Data>(content);
                if (saved == null || saved.Plans == null || saved.Log == null || !content.Contains("\"Log\"") ||
                    saved.Log.Any(e => !ValidRecord(e)))
                    throw new InvalidDataException();
                UseHistory(saved);
                if (file == BackupPath)
                    T("status").Text = "已从本地备份恢复专注记录";
                return;
            }
            catch
            {
                failed = true;
                if (current)
                {
                    // Never overwrite an unreadable original unless it has first been preserved.
                    try
                    {
                        File.Copy(file, file + ".bad-" + DateTime.Now.Ticks);
                    }
                    catch
                    {
                        protectHistory = true;
                    }
                }
            }
        }
        if (failed)
            protectHistory = true;
    }
    void Save()
    {
        if (!loaded)
            return;
        profileProblem = "";
        try
        {
            Directory.CreateDirectory(JournalDirectory);
            data.LinkedId = linked == null ? null : linked.Id;
            data.LinkedDay = linked == null ? null : KeyDay(linkDate);
            data.Subject = subject.Text.Trim();
            if (!protectHistory)
            {
                string text = Json().Serialize(data);
                AtomicWrite(DataPath, text);
                try
                {
                    AtomicWrite(BackupPath, text);
                    foreach (var file in acknowledged.ToList())
                    {
                        File.Delete(file);
                        acknowledged.Remove(file);
                    }
                }
                catch
                {
                    profileProblem = "记录已保存，本地备份或临时文件更新失败。请检查磁盘空间。";
                }
            }
            try
            {
                var first = (Minutes() < 1 || Minutes() > 480 ? 60 : Minutes()).ToString();
                AtomicWrite(config, string.Join(Environment.NewLine, new[] { first }.Concat(paths)));
            }
            catch
            {
                profileProblem = "未能保存允许的应用清单，请检查本机存储空间。";
            }
        }
        catch
        {
            profileProblem = "未能写入本地记录，请导出 CSV 并检查存储空间和目录权限。";
        }
        StorageStatus();
    }
    Entry SessionEntry(DateTime at, int seconds, bool finished)
    {
        var e = new Entry { Subject = Subject(),
                            Mode = TaskMode,
                            At = at,
                            Apps = paths.Count,
                            Blocks = blockCount,
                            Category = CurrentCategory(),
                            Minutes = seconds / 60,
                            Seconds = seconds,
                            SessionId = roundId ?? Guid.NewGuid().ToString("N"),
                            Kind = finished ? (trial ? "trial" : null) : "partial" };
        if (finished && !trial && linked != null)
        {
            e.TaskId = linked.Id;
            e.PlanDay = KeyDay(linkDate);
        }
        return e;
    }
    void WritePending(Entry e)
    {
        try
        {
            Directory.CreateDirectory(JournalDirectory);
            AtomicWrite(Pending(e.SessionId), Json().Serialize(e));
            journalProblem = "";
        }
        catch
        {
            journalProblem = "进度暂时无法保存，请检查本机存储空间。";
        }
        StorageStatus();
    }
    void Checkpoint()
    {
        if (!active || roundId == null)
            return;
        int seconds = (int)Math.Min(total, timer.ElapsedMilliseconds / 1000);
        nextCheckpoint = seconds + 5;
        if (seconds > 0)
            WritePending(SessionEntry(DateTime.Now, seconds, seconds >= total));
    }
    Entry CommitRound()
    {
        if (total < 60)
            return null;
        var result = LogSession(DateTime.Now);
        // First seal the last checkpoint. Replaying after a crash deduplicates by SessionId.
        WritePending(result);
        acknowledged.Add(Pending(result.SessionId));
        Save();
        roundId = null;
        return result;
    }
    void RecoverSessions()
    {
        if (!Directory.Exists(JournalDirectory))
            return;
        var ids = new HashSet<string>(data.Log.Select(r => r.SessionId).Where(v => !string.IsNullOrEmpty(v)));
        int recovered = 0;
        try
        {
            foreach (var file in Directory.GetFiles(JournalDirectory, "pending-*.json"))
            {
                try
                {
                    var e = Json().Deserialize<Entry>(File.ReadAllText(file));
                    Guid parsed;
                    if (!ValidRecord(e) || !Guid.TryParseExact(e.SessionId, "N", out parsed) ||
                        !ci.Equals(file, Pending(e.SessionId)))
                        throw new InvalidDataException();
                    if (ids.Add(e.SessionId))
                    {
                        e.At = e.At.ToLocalTime();
                        if (e.Kind == "partial" || e.Kind == "trial")
                        {
                            e.TaskId = null;
                            e.PlanDay = null;
                        }
                        else if (e.TaskId != null)
                        {
                            var task = data.Tasks.FirstOrDefault(t => t.Id == e.TaskId);
                            if (task != null)
                                task.Reopened.Remove(e.PlanDay);
                        }
                        data.Log.Add(e);
                        recovered++;
                    }
                    acknowledged.Add(file);
                }
                catch
                {
                    journalProblem = "有一份中断进度无法读取，已保留原文件。";
                }
            }
        }
        catch
        {
            journalProblem = "无法读取中断进度，请检查数据目录权限。";
        }
        if (recovered > 0)
        {
            data.Log = data.Log.OrderByDescending(r => r.At).ToList();
            T("status").Text = "已恢复 " + recovered + " 条记录，可在“专注记录”中查看";
        }
    }
}

#if TEST
partial class Focus
{
    void JournalTests()
    {
        var old = data;
        var original = config;
        var oldPaths = paths;
        var prior = linked;
        var when = linkDate;
        int oldTotal = total, oldMinutes = Minutes();
        config = Path.GetFullPath("testdata/records-" + Guid.NewGuid().ToString("N") + "/apps-v4.txt");
        Directory.CreateDirectory(JournalDirectory);
        var source = Path.Combine(JournalDirectory, "studio-v3.json");
        var legacy = new Data();
        for (int i = 0; i < 4; i++)
            legacy.Log.Add(new Entry { Subject = "自由专注", At = DateTime.Today.AddMinutes(-i), Minutes = 1 });
        var v3 = Json().Serialize(legacy).Replace("\"DetailMode\":1,", "");
        File.WriteAllText(source, v3);
        data = new Data();
        Load();
        Check(data.Log.Count == 4 && data.Log.Sum(item => MemorySeconds(item)) == 240 && data.DetailMode == 1,
              "v3 four one-minute rounds");
        Save();
        Check(File.ReadAllText(source) == v3 && File.ReadAllText(DataPath) == File.ReadAllText(BackupPath),
              "migrate without changing v3, two snapshots");
        linked = new StudyItem { Title = Subject(), Day = KeyDay(DateTime.Today), Minutes = 1 };
        linkDate = DateTime.Today;
        data.Tasks.Add(linked);
        total = 60;
        trial = true;
        roundId = Guid.NewGuid().ToString("N");
        var r = CommitRound();
        trial = false;
        Check(r.Kind == "trial" && r.TaskId == null && !IsDone(linked, linkDate) && data.Log.Count == 5 &&
                  Csv().Contains("试用"),
              "trial stored without completing task");
        roundId = Guid.NewGuid().ToString("N");
        var e = CommitRound();
        Check(e.TaskId == linked.Id && IsDone(linked, linkDate) && data.Log.Count == 6,
              "finished round recorded before review");
        WritePending(e);
        roundId = Guid.NewGuid().ToString("N");
        var p = SessionEntry(DateTime.Now, 37, false);
        WritePending(p);
        data = new Data();
        Load();
        RecoverSessions();
        RecoverSessions();
        Save();
        Check(data.Log.Count == 7 &&
                  data.Log.Count(item => item.Kind == "partial" && item.Seconds == 37 && item.TaskId == null) ==
                      1 &&
                  Csv().Contains("中断,37"),
              "recover a short partial once and deduplicate finished checkpoint");
        Check(Directory.GetFiles(JournalDirectory, "pending-*.json").Length == 0,
              "checkpoints clear after snapshot");
        ArchiveTests();
        File.WriteAllText(DataPath, "{not-json");
        data = new Data();
        Load();
        RecoverSessions();
        Save();
        Check(data.Log.Count == 7 && data.Log.Sum(item => MemorySeconds(item)) == 397 &&
                  File.ReadAllText(DataPath) == File.ReadAllText(BackupPath) &&
                  Directory.GetFiles(JournalDirectory, "*.bad-*").Length == 1,
              "repair primary from backup and keep damaged original");
        File.WriteAllText(DataPath, "{}");
        File.WriteAllText(BackupPath, "x");
        data = new Data();
        Load();
        Save();
        Check(protectHistory && File.ReadAllText(DataPath) == "{}" && File.ReadAllText(BackupPath) == "x",
              "do not overwrite two unusable snapshots");
        protectHistory = false;
        roundId = null;
        config = original;
        data = old;
        paths = oldPaths;
        linked = prior;
        linkDate = when;
        total = oldTotal;
        Set(oldMinutes);
        T("status").Text = "确认开始后，无法暂停或提前结束";
        Save();
        RefreshStats();
    }
}
#endif
