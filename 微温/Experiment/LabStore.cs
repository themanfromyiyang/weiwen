using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Web.Script.Serialization;

namespace WeiWen
{
    internal sealed class LabRun
    {
        public string Id, Anonymous, Status, Date;
        public int Plan;
        public bool Rehearsal;
    }

    // The UI only selects a run by its opaque ID. A participant's label never
    // becomes a file path, and a rehearsal can never reserve a formal slot.
    internal sealed class LabStore : IDisposable
    {
        const string Dll = "winsqlite3.dll";
        const int Row = 100, Done = 101;
        static readonly IntPtr Transient = new IntPtr(-1);
        static readonly string[] Tables = { "participants", "rounds", "answers", "responses", "surveys", "notes" };
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        readonly object gate = new object();
        readonly string root;
        readonly JavaScriptSerializer json = new JavaScriptSerializer { MaxJsonLength = 16 * 1024 * 1024 };
        IntPtr db;
        string selected;

        // Windows 10/11 provides the SQLite runtime. Use its UTF-16 entry
        // points so non-ASCII directory names, questions and notes round-trip.
        [DllImport(Dll, ExactSpelling = true, CharSet = CharSet.Unicode)]
        static extern int sqlite3_open16(string path, out IntPtr connection);
        [DllImport(Dll)] static extern int sqlite3_close_v2(IntPtr connection);
        [DllImport(Dll)] static extern int sqlite3_busy_timeout(IntPtr connection, int ms);
        [DllImport(Dll)] static extern IntPtr sqlite3_errmsg16(IntPtr connection);
        [DllImport(Dll, ExactSpelling = true, CharSet = CharSet.Unicode)]
        static extern int sqlite3_prepare16_v2(IntPtr connection, string sql, int bytes, out IntPtr stmt, IntPtr tail);
        [DllImport(Dll, ExactSpelling = true, CharSet = CharSet.Unicode)]
        static extern int sqlite3_bind_text16(IntPtr stmt, int index, string value, int bytes, IntPtr destructor);
        [DllImport(Dll)] static extern int sqlite3_bind_int(IntPtr stmt, int index, int value);
        [DllImport(Dll)] static extern int sqlite3_bind_double(IntPtr stmt, int index, double value);
        [DllImport(Dll)] static extern int sqlite3_bind_null(IntPtr stmt, int index);
        [DllImport(Dll)] static extern int sqlite3_bind_parameter_count(IntPtr stmt);
        [DllImport(Dll)] static extern int sqlite3_step(IntPtr stmt);
        [DllImport(Dll)] static extern int sqlite3_column_count(IntPtr stmt);
        [DllImport(Dll)] static extern IntPtr sqlite3_column_text16(IntPtr stmt, int col);
        [DllImport(Dll)] static extern int sqlite3_column_bytes16(IntPtr stmt, int col);
        [DllImport(Dll)] static extern int sqlite3_finalize(IntPtr stmt);

        public LabStore(string folder)
        {
            root = Directory.CreateDirectory(folder).FullName;
            try
            {
                Check(sqlite3_open16(Path.Combine(root, "experiment.db"), out db));
                Check(sqlite3_busy_timeout(db, 3000));
                Query("PRAGMA foreign_keys=ON");
                Query("PRAGMA journal_mode=WAL");
                Query("PRAGMA synchronous=FULL");
                Atomic(() =>
                {
                    Query(@"CREATE TABLE IF NOT EXISTS runs (
                        session_id TEXT PRIMARY KEY NOT NULL, anonymous TEXT NOT NULL COLLATE NOCASE,
                        plan INTEGER NOT NULL CHECK(plan BETWEEN 1 AND 12),
                        rehearsal INTEGER NOT NULL CHECK(rehearsal IN (0,1)),
                        status TEXT NOT NULL CHECK(status IN ('active','finished','aborted')),
                        created TEXT NOT NULL, ended TEXT, checkpoint TEXT)");
                    Query(@"CREATE UNIQUE INDEX IF NOT EXISTS formal_id ON runs(anonymous)
                            WHERE rehearsal=0 AND status<>'aborted'");
                    Query(@"CREATE UNIQUE INDEX IF NOT EXISTS formal_plan ON runs(plan)
                            WHERE rehearsal=0 AND status<>'aborted'");
                    Query(@"CREATE TABLE IF NOT EXISTS events (
                        event_id INTEGER PRIMARY KEY, session_id TEXT NOT NULL REFERENCES runs(session_id),
                        round INTEGER NOT NULL, elapsed_s REAL, video_s REAL, event TEXT NOT NULL,
                        detail TEXT, recorded_utc TEXT NOT NULL)");
                    Query("CREATE INDEX IF NOT EXISTS event_session ON events(session_id,event_id)");
                    Query(@"CREATE TABLE IF NOT EXISTS coding (
                        revision INTEGER PRIMARY KEY, session_id TEXT NOT NULL REFERENCES runs(session_id),
                        round INTEGER NOT NULL CHECK(round BETWEEN 1 AND 4), relevant TEXT, correctness TEXT,
                        repair TEXT, explicit_gap TEXT, annotation TEXT, coded_utc TEXT NOT NULL)");
                    // Each logical row has flexible columns, expanded into a
                    // flat CSV when exported. Only constant table names enter SQL.
                    foreach (string table in Tables)
                        Query("CREATE TABLE IF NOT EXISTS " + table + @" (
                            session_id TEXT NOT NULL REFERENCES runs(session_id),
                            row_key TEXT NOT NULL, fields TEXT NOT NULL,
                            PRIMARY KEY(session_id,row_key))");
                });
            }
            catch { Dispose(); throw; }
        }

        void Check(int result)
        {
            if (result == 0) return;
            string msg = db == IntPtr.Zero ? "无法打开文件" : Marshal.PtrToStringUni(sqlite3_errmsg16(db));
            throw new IOException("实验数据库操作失败（" + result + "） " + msg);
        }

        List<string[]> Query(string sql, params object[] parameters)
        {
            if (db == IntPtr.Zero) throw new ObjectDisposedException(nameof(LabStore));
            Check(sqlite3_prepare16_v2(db, sql, -1, out IntPtr stmt, IntPtr.Zero));
            try
            {
                if (sqlite3_bind_parameter_count(stmt) != parameters.Length)
                    throw new ArgumentException("数据库参数数量错误。");
                for (int i = 0; i < parameters.Length; ++i)
                {
                    object p = parameters[i];
                    if (p == null) Check(sqlite3_bind_null(stmt, i + 1));
                    else if (p is int n) Check(sqlite3_bind_int(stmt, i + 1, n));
                    else if (p is double d) Check(sqlite3_bind_double(stmt, i + 1, d));
                    else
                    {
                        string s = (string)p;
                        Check(sqlite3_bind_text16(stmt, i + 1, s, checked(s.Length * 2), Transient));
                    }
                }
                var rows = new List<string[]>();
                int rc;
                while ((rc = sqlite3_step(stmt)) == Row)
                {
                    var row = new string[sqlite3_column_count(stmt)];
                    for (int i = 0; i < row.Length; i++)
                    {
                        IntPtr p = sqlite3_column_text16(stmt, i);
                        if (p != IntPtr.Zero) row[i] = Marshal.PtrToStringUni(p, sqlite3_column_bytes16(stmt, i) / 2);
                    }
                    rows.Add(row);
                }
                if (rc != Done) Check(rc);
                return rows;
            }
            finally { sqlite3_finalize(stmt); }
        }

        void Atomic(Action operation, bool readOnly = false)
        {
            Query(readOnly ? "BEGIN" : "BEGIN IMMEDIATE");
            try { operation(); Query("COMMIT"); }
            catch
            {
                try { Query("ROLLBACK"); } catch (IOException) { }
                throw;
            }
        }

        void Write(Action operation)
        {
            lock (gate)
            {
                if (selected == null) throw new InvalidOperationException("请先创建或恢复实验。");
                Atomic(() =>
                {
                    if (Query("SELECT 1 FROM runs WHERE session_id=? AND status='active'", selected).Count == 0)
                        throw new InvalidOperationException("实验已经结束，不能继续写入。");
                    operation();
                });
            }
        }

        public int[] UsedPlans()
        {
            lock (gate)
                return Query("SELECT plan FROM runs WHERE rehearsal=0 AND status<>'aborted' ORDER BY plan")
                    .Select(row => int.Parse(row[0], Inv)).ToArray();
        }

        public string Create(string anonymous, int plan, bool rehearsal)
        {
            if (plan < 1 || plan > 12) throw new ArgumentOutOfRangeException(nameof(plan), "请选择 P01 至 P12。");
            anonymous = (anonymous ?? "").Trim().Normalize(NormalizationForm.FormKC);
            if (anonymous.Length == 0 || anonymous.Length > 64 || anonymous.Any(char.IsControl))
                throw new ArgumentException("请填写 1 至 64 个字符的匿名编号。");
            lock (gate)
            {
                string id = Guid.NewGuid().ToString("N");
                Atomic(() =>
                {
                    if (!rehearsal)
                    {
                        if (Query("SELECT 1 FROM runs WHERE rehearsal=0 AND status<>'aborted' AND anonymous=?", anonymous).Count != 0)
                            throw new InvalidOperationException("该匿名编号已使用，请检查未完成的实验或更换编号。");
                        if (Query("SELECT 1 FROM runs WHERE rehearsal=0 AND status<>'aborted' AND plan=?", plan).Count != 0)
                            throw new InvalidOperationException("这条正式序列已分配，请选择其他序列。");
                    }
                    Query(@"INSERT INTO runs(session_id,anonymous,plan,rehearsal,status,created)
                            VALUES (?,?,?,?,'active',?)", id, anonymous, plan, rehearsal ? 1 : 0, DateTimeOffset.Now.ToString("O", Inv));
                });
                return selected = id;
            }
        }

        public void Put(string table, string rowKey, Dictionary<string, string> values)
        {
            if (!Tables.Contains(table)) throw new ArgumentException("未知的数据表。");
            if (string.IsNullOrWhiteSpace(rowKey)) throw new ArgumentException("记录编号不能为空。");
            if (values == null) throw new ArgumentNullException(nameof(values));
            Write(() =>
            {
                var existing = Query("SELECT fields FROM " + table + " WHERE session_id=? AND row_key=?", selected, rowKey);
                var fields = existing.Count == 0 ? new Dictionary<string,string>()
                    : json.Deserialize<Dictionary<string,string>>(existing[0][0]);
                foreach (var pair in values)
                {
                    if (string.IsNullOrWhiteSpace(pair.Key) || pair.Key == "row_key" || pair.Key == "session_id")
                        throw new ArgumentException("数据列名为空或已由系统保留。");
                    fields[pair.Key] = pair.Value;
                }
                if (existing.Count == 0)
                    Query("INSERT INTO " + table + "(session_id,row_key,fields) VALUES (?,?,?)", selected, rowKey, json.Serialize(fields));
                else
                    Query("UPDATE " + table + " SET fields=? WHERE session_id=? AND row_key=?", json.Serialize(fields), selected, rowKey);
            });
        }

        public void Log(int round, double elapsed, double video, string name, string detail)
        {
            Write(() => Query(@"INSERT INTO events(session_id,round,elapsed_s,video_s,event,detail,recorded_utc)
                VALUES (?,?,?,?,?,?,?)", selected, round, elapsed, video, name, detail, DateTime.UtcNow.ToString("O", Inv)));
        }

        public void Checkpoint(string state)
        {
            if (string.IsNullOrWhiteSpace(state)) throw new ArgumentException("保存的实验进度不能为空。");
            Write(() => Query("UPDATE runs SET checkpoint=? WHERE session_id=?", state, selected));
        }

        public string Restore(string id)
        {
            lock (gate)
            {
                var rows = Query("SELECT checkpoint FROM runs WHERE session_id=? AND status='active'", id);
                if (rows.Count == 0) throw new InvalidOperationException("找不到此场实验，或实验已经结束。");
                selected = id;
                return rows[0][0];
            }
        }

        public void Finish(string status)
        {
            if (status != "finished" && status != "aborted") throw new ArgumentException("未知的结束状态。");
            lock (gate)
            {
                Write(() => Query("UPDATE runs SET status=?,ended=? WHERE session_id=?",
                    status, DateTimeOffset.Now.ToString("O", Inv), selected));
                selected = null;
            }
        }

        public LabRun[] List()
        {
            lock (gate)
                return Query("SELECT session_id,anonymous,status,created,plan,rehearsal FROM runs ORDER BY rowid DESC")
                    .Select(row => new LabRun { Id = row[0], Anonymous = row[1], Status = row[2], Date = row[3],
                        Plan = int.Parse(row[4], Inv), Rehearsal = row[5] == "1" }).ToArray();
        }

        // Review queries never select a new active run or expose the checkpoint.
        public Dictionary<string,string>[] RowsFor(string id, string table)
        {
            if (!Tables.Contains(table)) throw new ArgumentException("未知的数据表。");
            lock (gate)
                return Query("SELECT row_key,fields FROM " + table + " WHERE session_id=? ORDER BY rowid", id)
                    .Select(row => {
                        var fields = json.Deserialize<Dictionary<string,string>>(row[1]);
                        fields.Add("row_key", row[0]);
                        return fields;
                    }).ToArray();
        }

        public string[][] EventsFor(string id)
        {
            lock (gate) return Query(@"SELECT round,elapsed_s,video_s,event,detail,recorded_utc FROM events
                                      WHERE session_id=? ORDER BY event_id", id).ToArray();
        }

        public string[][] CodesFor(string id)
        {
            lock (gate) return Query(@"SELECT round,relevant,correctness,repair,explicit_gap,annotation,coded_utc
                                      FROM coding WHERE session_id=? ORDER BY revision", id).ToArray();
        }

        // Append a new revision alongside immutable observations, even after
        // completion. CSV retains prior ratings for an audit of later edits.
        public void CodeRound(string id, int round, string relevant, string correct,
                              string repair, string gap, string annotation)
        {
            lock (gate) Atomic(() =>
            {
                if (round < 1 || round > 4 ||
                    Query("SELECT 1 FROM rounds WHERE session_id=? AND row_key=?", id, round.ToString(Inv)).Count == 0)
                    throw new InvalidOperationException("没有本轮记录，无法编码。");
                Query(@"INSERT INTO coding(session_id,round,relevant,correctness,repair,explicit_gap,annotation,coded_utc)
                    VALUES (?,?,?,?,?,?,?,?)", id, round, relevant, correct, repair, gap, annotation, DateTime.UtcNow.ToString("O", Inv));
            });
        }

        // History targets the opaque run ID, never a participant label or plan.
        // Check the visible status again in the same transaction as the deletion.
        public string RecordingFolder(string id)
        {
            if(!Guid.TryParseExact(id,"N",out var key)||id!=key.ToString("N"))
                throw new ArgumentException("场次编号无效。");
            var parent=Path.GetFullPath(Path.Combine(root,"recordings"));
            var dir=Path.Combine(parent,id);
            foreach(var p in new[]{parent,dir})
                if(Directory.Exists(p)&&(File.GetAttributes(p)&FileAttributes.ReparsePoint)!=0)
                    throw new IOException("录音目录不能使用链接。");
            return dir;
        }
        public string DeleteRun(string id,string expectedStatus)
        {
            if(!Guid.TryParseExact(id,"N",out var key)||id!=key.ToString("N"))
                throw new ArgumentException("场次编号无效。");
            lock(gate)
            {
                var recordings=Path.GetFullPath(Path.Combine(root,"recordings"));
                var folder=Path.GetFullPath(Path.Combine(recordings,id));
                if(Path.GetDirectoryName(folder)!=recordings)throw new IOException("录音路径异常。");
                var audio=new List<string>();
                Atomic(()=>{
                    if(Query("SELECT 1 FROM runs WHERE session_id=? AND status=?",id,expectedStatus).Count!=1)
                        throw new InvalidOperationException("场次已变更，请重新打开实验记录。");
                    // Do not follow links or remove unrelated files.
                    if(Directory.Exists(recordings)&&(File.GetAttributes(recordings)&FileAttributes.ReparsePoint)!=0 ||
                       Directory.Exists(folder)&&(File.GetAttributes(folder)&FileAttributes.ReparsePoint)!=0)
                        throw new IOException("录音目录为链接，未删除场次。");
                    if(Directory.Exists(folder))
                        foreach(string path in Directory.GetFiles(folder))
                            if(System.Text.RegularExpressions.Regex.IsMatch(Path.GetFileName(path),
                                @"^(?:[1-4]_[A-F][XYZ][1-4]|interview)(_[0-9]+)?\.wav$") &&
                                (File.GetAttributes(path)&FileAttributes.ReparsePoint)==0)
                                audio.Add(path);
                    foreach(string table in Tables)
                        Query("DELETE FROM "+table+" WHERE session_id=?",id);
                    Query("DELETE FROM events WHERE session_id=?",id);
                    Query("DELETE FROM coding WHERE session_id=?",id);
                    Query("DELETE FROM runs WHERE session_id=?",id);
                });
                if(selected==id)selected=null;
                // A database rollback must never destroy recordings.
                bool incomplete=false;
                foreach(string path in audio)
                    try{File.Delete(path);}
                    catch(Exception e) when(e is IOException||e is UnauthorizedAccessException){incomplete=true;}
                try{
                    if(Directory.Exists(folder)&&!Directory.EnumerateFileSystemEntries(folder).Any())
                        Directory.Delete(folder,false);
                }catch(Exception e) when(e is IOException||e is UnauthorizedAccessException){incomplete=true;}
                return incomplete?"场次已删除，部分录音文件未能清理，请检查 "+folder:null;
            }
        }

        public void Abort(string id)
        {
            lock (gate)
            {
                Atomic(() =>
                {
                    if (Query("SELECT 1 FROM runs WHERE session_id=? AND status='active'", id).Count == 0)
                        throw new InvalidOperationException("本场实验已结束或不存在。");
                    Query("UPDATE runs SET status='aborted',ended=? WHERE session_id=?", DateTimeOffset.Now.ToString("O", Inv), id);
                });
                if (selected == id) selected = null;
            }
        }

        static string Escape(string value)
        {
            string s = value ?? "";
            string test = s.TrimStart();
            // Keep actual signed scores numeric. Quoting alone does not stop
            // Excel evaluating user-supplied text beginning with a formula.
            if (test.Length != 0 && "=+-@".IndexOf(test[0]) >= 0 &&
                !double.TryParse(test, NumberStyles.Float, Inv, out _))
                s = "'" + s;
            return "\"" + s.Replace("\"", "\"\"") + "\"";
        }

        static void Csv(string folder, string name, string[] columns, IEnumerable<string[]> rows)
        {
            using (var file = new FileStream(Path.Combine(folder, name + ".csv"), FileMode.CreateNew, FileAccess.Write))
            using (var writer = new StreamWriter(file, new UTF8Encoding(true)))
            {
                writer.WriteLine(string.Join(",", columns.Select(Escape)));
                foreach (var row in rows) writer.WriteLine(string.Join(",", row.Select(Escape)));
            }
        }

        // Back up using SQLite's own consistent snapshot, including committed WAL changes.
        public string Backup(){
            lock(gate){
                var folder=Directory.CreateDirectory(Path.Combine(root,"backups")).FullName;
                string target=Path.Combine(folder,"lab-"+DateTime.Now.ToString("yyyyMMdd-HHmmss",Inv)+"-"+Guid.NewGuid().ToString("N").Substring(0,6)+".db");
                Query("VACUUM INTO ?",target);return target;
            }
        }

        public string ExportCohort(){
            lock(gate){
                var runs=List().Where(r=>!r.Rehearsal&&r.Status=="finished").OrderBy(r=>r.Plan).ToArray();
                if(runs.Length==0)throw new InvalidOperationException("还没有已完成的正式场次。");
                string dest=Path.Combine(root,"exports","formal_"+DateTime.Now.ToString("yyyyMMdd_HHmmss",Inv)+"_"+Guid.NewGuid().ToString("N").Substring(0,6));
                string stage=dest+".partial";Directory.CreateDirectory(stage);
                Atomic(()=>{
                    Csv(stage,"runs","session_id,anonymous,plan,rehearsal,status,created,ended".Split(','),Query("SELECT session_id,anonymous,plan,rehearsal,status,created,ended FROM runs WHERE rehearsal=0 AND status='finished' ORDER BY plan"));
                    string[] Meta(LabRun r)=>new[]{r.Id,r.Anonymous,r.Plan.ToString(Inv)};
                    var prefix=new[]{"session_id","anonymous","plan"};
                    foreach(string table in Tables){
                        var rows=runs.SelectMany(r=>RowsFor(r.Id,table).Select(d=>new{Run=r,D=d})).ToArray();
                        var keys=rows.SelectMany(x=>x.D.Keys).Distinct().Except(prefix).OrderBy(x=>x, StringComparer.Ordinal).ToArray();
                        Csv(stage,table,prefix.Concat(keys).ToArray(),rows.Select(x=>Meta(x.Run).Concat(keys.Select(k=>x.D.TryGetValue(k,out var v)?v:"")).ToArray()));
                    }
                    Csv(stage,"coding",prefix.Concat("round,relevant,correctness,repair,explicit_gap,annotation,coded_utc".Split(',')).ToArray(),runs.SelectMany(r=>CodesFor(r.Id).Select(x=>Meta(r).Concat(x).ToArray())));
                    Csv(stage,"events",prefix.Concat("round,elapsed_s,video_s,event,detail,recorded_utc".Split(',')).ToArray(),runs.SelectMany(r=>EventsFor(r.Id).Select(x=>Meta(r).Concat(x).ToArray())));
                },true);
                Directory.Move(stage,dest);return dest;
            }
        }

        public string Export(string id)
        {
            if (!Guid.TryParseExact(id, "N", out Guid key)) throw new ArgumentException("实验编号无效。");
            id = key.ToString("N");
            lock (gate)
            {
                string parent = Path.Combine(root, "exports");
                string dest = Path.Combine(parent, id + "_" + DateTime.Now.ToString("yyyyMMdd_HHmmss", Inv)
                    + "_" + Guid.NewGuid().ToString("N").Substring(0, 8));
                string stage = dest + ".partial";
                Atomic(() =>
                {
                    var run = Query("SELECT session_id,anonymous,plan,rehearsal,status,created,ended FROM runs WHERE session_id=?", id);
                    if (run.Count == 0) throw new InvalidOperationException("找不到对应的实验。");
                    Directory.CreateDirectory(stage);
                    Csv(stage, "runs", "session_id,anonymous,plan,rehearsal,status,created,ended".Split(','), run);
                    Csv(stage, "events", "event_id,session_id,round,elapsed_s,video_s,event,detail,recorded_utc".Split(','),
                        Query(@"SELECT event_id,session_id,round,elapsed_s,video_s,event,detail,recorded_utc FROM events
                                WHERE session_id=? ORDER BY event_id", id));
                    Csv(stage, "coding", "revision,session_id,round,relevant,correctness,repair,explicit_gap,annotation,coded_utc".Split(','),
                        Query(@"SELECT revision,session_id,round,relevant,correctness,repair,explicit_gap,annotation,coded_utc
                                FROM coding WHERE session_id=? ORDER BY revision", id));
                    foreach (string table in Tables)
                    {
                        var rows = Query("SELECT row_key,fields FROM " + table + " WHERE session_id=? ORDER BY rowid", id)
                            .Select(row => new { Key = row[0], Fields = json.Deserialize<Dictionary<string,string>>(row[1]) }).ToArray();
                        var names = rows.SelectMany(row => row.Fields.Keys).Distinct().OrderBy(n => n, StringComparer.Ordinal).ToArray();
                        Csv(stage, table, new[] { "session_id", "row_key" }.Concat(names).ToArray(),
                            rows.Select(row => new[] { id, row.Key }.Concat(names.Select(n =>
                                row.Fields.TryGetValue(n, out string value) ? value : "")).ToArray()));
                    }
                }, true);
                Directory.Move(stage, dest);
                return dest;
            }
        }

        public void Dispose()
        {
            lock (gate)
                if (db != IntPtr.Zero) { sqlite3_close_v2(db); db = IntPtr.Zero; }
        }
    }
}
