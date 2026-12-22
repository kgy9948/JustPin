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
        public sealed class Rec { public string Name; public long Score; public string Date; }
        public static readonly string[] Modes = { "normal3", "normal5", "timed" }; static readonly Dictionary<string, List<Rec>> _top = new Dictionary<string, List<Rec>>(); static readonly Dictionary<string, double> _st = new Dictionary<string, double>(); static bool _loaded; public static bool ReadOnly;
        static string FilePath => Path.Combine(Kit.DataDir, "records.json");
        static void Load()
        {
            if (_loaded) return; _loaded = true; foreach (var m in Modes) _top[m] = new List<Rec>(); if (ReadOnly) return;
            try { if (!File.Exists(FilePath)) return; var j = MiniJson.Parse(File.ReadAllText(FilePath, Encoding.UTF8)); foreach (var m in Modes) foreach (var r in MiniJson.Arr(MiniJson.Get(MiniJson.Get(j, "top"), m)) ?? new List<object>()) _top[m].Add(new Rec { Name = MiniJson.Str(r, "name") ?? "", Score = (long)MiniJson.Num(r, 0, "score"), Date = MiniJson.Str(r, "date") ?? "" }); foreach (var kv in MiniJson.Obj(MiniJson.Get(j, "stats")) ?? new Dictionary<string, object>()) if (kv.Value is double d) _st[kv.Key] = d; }
            catch (Exception e) { Kit.Log("기록 읽기 실패: " + e.Message); try { File.Copy(FilePath, FilePath + ".bad", true); } catch { } }
        }
        static void Save()
        {
            if (ReadOnly) return; try { var top = new Dictionary<string, object>(); foreach (var m in Modes) top[m] = _top[m].Select(r => (object)MiniJson.O("name", r.Name, "score", (double)r.Score, "date", r.Date)).ToList(); var st = _st.ToDictionary(k => k.Key, k => (object)k.Value); string tmp = FilePath + ".tmp"; File.WriteAllText(tmp, MiniJson.Write(MiniJson.O("top", top, "stats", st)), new UTF8Encoding(false)); if (File.Exists(FilePath)) File.Replace(tmp, FilePath, null); else File.Move(tmp, FilePath); } catch (Exception e) { Kit.Log("기록 저장 실패: " + e.Message); }
        }
        public static string ModeKey(Game g) => g.Mode == Mode.Timed ? "timed" : g.BallsPerGame == 5 ? "normal5" : "normal3";
        public static List<Rec> Top(string mode) { Load(); return _top[mode]; }
        public static long Best(string mode) { var l = Top(mode); return l.Count > 0 ? l[0].Score : 0; }
        public static double Stat(string k) { Load(); double v; return _st.TryGetValue(k, out v) ? v : 0; }
        /// <summary>점수를 넣고 순위(1부터, 10위 밖이면 0)를 돌려줌</summary>
        public static int Add(string mode, string name, long score) { Load(); if (score <= 0) return 0; var l = _top[mode]; var r = new Rec { Name = name, Score = score, Date = DateTime.Now.ToString("yyyy-MM-dd") }; int i = l.FindIndex(x => x.Score < score); if (i < 0) i = l.Count; l.Insert(i, r); if (l.Count > 10) l.RemoveRange(10, l.Count - 10); Save(); return i < 10 ? i + 1 : 0; }
        public static void Rename(string mode, int rank, string name) { Load(); if (rank >= 1 && rank <= _top[mode].Count) { _top[mode][rank - 1].Name = name; Save(); } }
        public static void Finish(Game g)
        {
            Load(); Action<string, double> add = (k, v) => { double o; _st.TryGetValue(k, out o); _st[k] = o + v; }; Action<string, double> max = (k, v) => { double o; _st.TryGetValue(k, out o); _st[k] = Math.Max(o, v); };
            add("games", 1); add("seconds", g.Now / 1000.0); foreach (var k in new[] { "balls", "ramps", "bumpers", "spins", "drums", "jackpots", "supers", "multiballs", "completed", "feasts", "skill", "extras" }) add(k, g.Tal(k)); max("combo", g.Tal("combo")); foreach (var s in g.Secrets) _st["secret." + s] = 1; Save();
        }
        public static void Clear() { Load(); foreach (var m in Modes) _top[m].Clear(); _st.Clear(); Save(); }
    }
}
