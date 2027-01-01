// 최고 점수 · 통계 저장 (data\records.json)
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using NowKit;
using PinbNow.Core;

namespace PinbNow
{
    internal static class Store
    {
        public sealed class Rec { public string Name; public long Score; public string Date, Tape = ""; } public sealed class DayRec { public long First, Best; public int Tries; public string Tape = ""; }
        public static readonly string[] Modes = { "normal3", "normal5", "timed", "relay" }; static readonly Dictionary<string, List<Rec>> _top = new Dictionary<string, List<Rec>>(); static readonly Dictionary<string, double> _st = new Dictionary<string, double>(); static bool _loaded; public static bool ReadOnly; static readonly Dictionary<int, DayRec> _days = new Dictionary<int, DayRec>();
        static string FilePath => Path.Combine(Kit.DataDir, "records.json");
        static void Load()
        {
            if (_loaded) return; _loaded = true; foreach (var m in Modes) _top[m] = new List<Rec>(); if (ReadOnly) return;
            try { if (!File.Exists(FilePath)) return; var j = MiniJson.Parse(File.ReadAllText(FilePath, Encoding.UTF8)); foreach (var m in Modes) foreach (var r in MiniJson.Arr(MiniJson.Get(MiniJson.Get(j, "top"), m)) ?? new List<object>()) _top[m].Add(new Rec { Name = MiniJson.Str(r, "name") ?? "", Score = (long)MiniJson.Num(r, 0, "score"), Date = MiniJson.Str(r, "date") ?? "", Tape = Safe(MiniJson.Str(r, "tape")) }); foreach (var kv in MiniJson.Obj(MiniJson.Get(j, "days")) ?? new Dictionary<string, object>()) if (int.TryParse(kv.Key, out int dk) && dk > 20000000 && dk < 99999999) _days[dk] = new DayRec { First = (long)MiniJson.Num(kv.Value, 0, "first"), Best = (long)MiniJson.Num(kv.Value, 0, "best"), Tries = (int)MiniJson.Num(kv.Value, 1, "tries"), Tape = Safe(MiniJson.Str(kv.Value, "tape")) }; foreach (var kv in MiniJson.Obj(MiniJson.Get(j, "stats")) ?? new Dictionary<string, object>()) if (kv.Value is double d) _st[kv.Key] = d; }
            catch (Exception e) { Kit.Log("기록 읽기 실패: " + e.Message); try { File.Copy(FilePath, FilePath + ".bad", true); } catch { } }
        }
        static void Save()
        {
            if (ReadOnly) return; try { var top = new Dictionary<string, object>(); foreach (var m in Modes) top[m] = _top[m].Select(r => (object)MiniJson.O("name", r.Name, "score", (double)r.Score, "date", r.Date, "tape", r.Tape ?? "")).ToList(); var dy = _days.ToDictionary(k => k.Key.ToString(), k => (object)MiniJson.O("first", (double)k.Value.First, "best", (double)k.Value.Best, "tries", (double)k.Value.Tries, "tape", k.Value.Tape ?? "")); var st = _st.ToDictionary(k => k.Key, k => (object)k.Value); string tmp = FilePath + ".tmp"; File.WriteAllText(tmp, MiniJson.Write(MiniJson.O("top", top, "stats", st, "days", dy)), new UTF8Encoding(false)); if (File.Exists(FilePath)) File.Replace(tmp, FilePath, null); else File.Move(tmp, FilePath); } catch (Exception e) { Kit.Log("기록 저장 실패: " + e.Message); }
        }
        public static string ModeKey(Game g) => g.Mode == Mode.Relay ? "relay" : g.Mode == Mode.Timed ? "timed" : g.BallsPerGame == 5 ? "normal5" : "normal3";
        public static List<Rec> Top(string mode) { Load(); return _top[mode]; }
        public static long Best(string mode) { var l = Top(mode); return l.Count > 0 ? l[0].Score : 0; }
        public static double Stat(string k) { Load(); double v; return _st.TryGetValue(k, out v) ? v : 0; }
        /// <summary>점수를 넣고 순위(1부터, 10위 밖이면 0)를 돌려줌</summary>
        public static int Add(string mode, string name, long score, string tape = null) { Load(); if (score <= 0) return 0; var l = _top[mode]; var r = new Rec { Name = name, Score = score, Date = DateTime.Now.ToString("yyyy-MM-dd"), Tape = tape ?? "" }; int i = l.FindIndex(x => x.Score < score); if (i < 0) i = l.Count; l.Insert(i, r); if (l.Count > 10) l.RemoveRange(10, l.Count - 10); Save(); return i < 10 ? i + 1 : 0; }
        public static void Rename(string mode, int rank, string name) { Load(); if (rank >= 1 && rank <= _top[mode].Count) { _top[mode][rank - 1].Name = name; Save(); } }
        public static void Finish(Game g)
        {
            Load(); Action<string, double> add = (k, v) => { double o; _st.TryGetValue(k, out o); _st[k] = o + v; }; Action<string, double> max = (k, v) => { double o; _st.TryGetValue(k, out o); _st[k] = Math.Max(o, v); };
            add("games", 1); add("seconds", g.Now / 1000.0); foreach (var k in new[] { "balls", "ramps", "bumpers", "spins", "drums", "jackpots", "supers", "multiballs", "completed", "feasts", "skill", "extras", "targets" }) add(k, g.Tal(k)); max("combo", g.Tal("combo")); if (g.Run != null) max("relay.streak", g.Run.Best); foreach (var s in g.Secrets) _st["secret." + s] = 1; Save();
        }
        public static void Clear() { Load(); foreach (var m in Modes) _top[m].Clear(); _st.Clear(); _days.Clear(); Save(); if (!ReadOnly) try { foreach (var f in Directory.GetFiles(TapeDir, "*.jpr")) File.Delete(f); } catch (Exception e) { Kit.Log("다시 보기 지우기 실패: " + e.Message); } }

        // ── 오늘의 판 · 다시 보기 파일 ──
        public static DayRec Day(int day) { Load(); DayRec r; return _days.TryGetValue(day, out r) ? r : null; }
        /// <summary>그날의 점수를 넣음. 가장 좋은 것이면 true</summary>
        public static bool AddDay(int day, long score, string tape) { Load(); DayRec r; if (!_days.TryGetValue(day, out r)) _days[day] = r = new DayRec { First = score, Best = -1 }; r.Tries++; bool best = score > r.Best; if (best) { r.Best = score; r.Tape = tape ?? ""; } Save(); return best && score > 0; }
        static string TapeDir => Path.Combine(Kit.DataDir, "replays"); public static string TapePath(string f) => Path.Combine(TapeDir, f);
        /// <summary>기록 파일에 적힌 이름이 폴더 밖을 가리키지 못하게</summary>
        static string Safe(string f) => f != null && f.EndsWith(".jpr") && f.Length < 60 && f.All(c => c < 128 && (char.IsLetterOrDigit(c) || c == '-' || c == '.')) && !f.Contains("..") ? f : "";
        public static string SaveTape(Tape t) { if (ReadOnly) return null; try { Directory.CreateDirectory(TapeDir); string f = t.When.ToString("yyyyMMdd-HHmmss-fff", System.Globalization.CultureInfo.InvariantCulture) + ".jpr"; t.Save(TapePath(f)); Prune(); return f; } catch (Exception e) { Kit.Log("다시 보기 저장 실패: " + e.Message); return null; } }
        /// <summary>기록에 걸린 것은 남기고 나머지는 최근 30개만</summary>
        static void Prune() { Load(); var keep = new HashSet<string>(Modes.SelectMany(m => _top[m]).Select(r => r.Tape).Concat(_days.Values.Select(d => d.Tape))); foreach (var f in Directory.GetFiles(TapeDir, "*.jpr").Where(p => !keep.Contains(Path.GetFileName(p))).OrderByDescending(p => p).Skip(30)) File.Delete(f); }
        public static List<KeyValuePair<string, Tape>> Tapes() { var l = new List<KeyValuePair<string, Tape>>(); try { if (Directory.Exists(TapeDir)) foreach (var f in Directory.GetFiles(TapeDir, "*.jpr").OrderByDescending(p => p).Take(60)) try { l.Add(new KeyValuePair<string, Tape>(Path.GetFileName(f), Tape.Load(f, true))); } catch (Exception) { } } catch (Exception e) { Kit.Log("다시 보기 목록 실패: " + e.Message); } return l; }
    }
}
