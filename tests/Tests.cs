// 물리 · 규칙 자동 시험.  PinbNow.Tests.exe            → 모든 시험
//                          PinbNow.Tests.exe soak <분> <시드 수> → 컴퓨터가 치게 해서 끼임 · 이상 점수 · 통계 찾기 (여러 스레드)
//                          PinbNow.Tests.exe map <png>    → 배치 그림
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using PinbNow.Core;

static class Tests
{
    static int _fail, _ok; static readonly object Lk = new object();
    static void Check(string name, bool ok, string info = "") { lock (Lk) { if (ok) _ok++; else _fail++; Console.WriteLine((ok ? "  ok   " : "  FAIL ") + name + (info == "" ? "" : "  [" + info + "]")); } }

    static int Main(string[] a)
    {
        System.Threading.Thread.CurrentThread.CurrentCulture = System.Globalization.CultureInfo.InvariantCulture; Console.OutputEncoding = System.Text.Encoding.UTF8;
        if (a.Length > 0 && a[0] == "soak") return Soak(double.Parse(a[1]), int.Parse(a[2]), a.Length > 3 ? ulong.Parse(a[3]) : 1);
        if (a.Length > 0 && a[0] == "map") { Map(a[1]); return 0; }
        if (a.Length > 0 && a[0] == "shots") { ShotMap(); return 0; }
        var tests = new Action[] { TapeSame, TapeBroken, RelayRule, RelayPlay, TakesFind, DailySame, DeepJson, Tunnel, Settle, Jam, Determinism, FrameRate, FlipperFeel, Plunger, RampRoll, Conserve, TiltRule, SaveRule, LaneRule, LockRule, MissionRules, WizardRule, SecretRules, TurnRule, TimedRule, PracticeRule, ExtraRule };
        Parallel.ForEach(tests, t => { try { t(); } catch (Exception e) { Check(t.Method.Name, false, e.ToString()); } });
        Console.WriteLine(_ok + " ok, " + _fail + " failed"); return _fail == 0 ? 0 : 1;
    }

    // ── 1.3: 다시 보기 · 과녁 잇기 · 놓친 공 다시 치기 ──
    static Tape Record(Mode m, ulong seed, int players, int ms, double skill, out Game g)
    {
        g = new Game(new LanternTable(), m, players, 3, seed); var t = new Tape(g); var st = new Stepper(g, t); var b = new Bot(g, seed + 9, skill); long us = 0; Btn was = 0; for (int i = 0; i < ms && g.Phase != Phase.Over; i++) { var k = b.Next(); if (k != was) { st.Input(us, k); was = k; } us += 1000; st.Advance(us); if ((i & 511) == 0) g.Cues.Clear(); } g.Quit(); t.Close(g); return t;
    }
    static void TapeSame()
    {
        int same = 0, n = 0, seek = 0; long bytes = 0, secs = 0; string dir = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "jp_tape_" + Process.GetCurrentProcess().Id); System.IO.Directory.CreateDirectory(dir);
        Parallel.For(0, 12, i =>
        {
            Game g; var t = Record(new[] { Mode.Normal, Mode.Timed, Mode.Relay }[i % 3], (ulong)i * 77 + 5, i == 3 ? 3 : 1, 240000, 0.6 + i % 4 * 0.1, out g); string f = System.IO.Path.Combine(dir, i + ".jpr"); t.Save(f); var q = Tape.Load(f); var r = new TapeRun(q); while (!r.Ended) { r.Step(); r.G.Cues.Clear(); }
            var h = Tape.Load(f, true); bool ok = r.Same && r.G.P.Score == g.P.Score && q.Line.Count == t.Line.Count && h.Score == t.Score; r.Seek(t.End / 2); ulong a = Tape.HashOf(r.G); r.Seek(t.End * 3 / 4); r.Seek(t.End / 2); lock (Lk) { n++; if (ok) same++; if (Tape.HashOf(r.G) == a) seek++; bytes += new System.IO.FileInfo(f).Length; secs += t.End / 1000; } System.IO.File.Delete(f);
        }); System.IO.Directory.Delete(dir);
        Check("다시 보기가 공 하나까지 똑같음", same == n, same + "/" + n + ", " + bytes / 1024.0 / (secs / 60.0) + " KB/분"); Check("다시 보기에서 앞뒤로 가기", seek == n);
    }
    static void TapeBroken()
    {
        Game g; var t = Record(Mode.Normal, 4, 1, 60000, 0.7, out g); string dir = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "jp_bad_" + Process.GetCurrentProcess().Id); System.IO.Directory.CreateDirectory(dir); string f = System.IO.Path.Combine(dir, "a.jpr"); t.Save(f); byte[] raw; using (var z = new System.IO.Compression.GZipStream(System.IO.File.OpenRead(f), System.IO.Compression.CompressionMode.Decompress)) using (var m = new System.IO.MemoryStream()) { z.CopyTo(m); raw = m.ToArray(); }
        int bad = 0, fine = 0, wrong = 0; Parallel.For(0, 1200, new ParallelOptions { MaxDegreeOfParallelism = 4 }, i =>
        {
            var r = new System.Random(i); var b = (byte[])raw.Clone(); for (int k = 1 + r.Next(3); k > 0; k--) b[i % 2 == 0 ? r.Next(Math.Min(90, b.Length)) : r.Next(b.Length)] = (byte)r.Next(256); if (i % 8 == 0) Array.Resize(ref b, r.Next(b.Length)); string p = System.IO.Path.Combine(dir, i + ".jpr"); using (var z = new System.IO.Compression.GZipStream(System.IO.File.Create(p), System.IO.Compression.CompressionLevel.Fastest)) z.Write(b, 0, b.Length);
            try { var q = Tape.Load(p); System.Threading.Interlocked.Increment(ref fine); var y = new TapeRun(q); y.Seek(15000); } catch (Exception e) when (e is System.IO.IOException || e is System.IO.InvalidDataException || e is NotSupportedException || e is ArgumentException) { System.Threading.Interlocked.Increment(ref bad); } catch (Exception e) { System.Threading.Interlocked.Increment(ref wrong); Console.WriteLine(i + " " + e.GetType().Name + " " + e.StackTrace.Split('\n')[0]); } System.IO.File.Delete(p);
        }); System.IO.File.Delete(f); System.IO.Directory.Delete(dir); Check("망가진 다시 보기 파일은 거절하거나 탈 없이 돌아감", wrong == 0 && bad > 100 && fine > 100, "거절 " + bad + " · 열림 " + fine);
    }
    static void RelayRule()
    {
        var r = new Relay(7); var q = new Relay(7); bool same = true, diff = true; for (int i = 0; i < 300; i++) { same &= r.Target == q.Target && r.Next == q.Next; diff &= r.Target != r.Next; int was = r.Next; Check2(r.Hit(r.Target) && r.Target == was); q.Hit(q.Target); } Check("과녁 차례는 씨앗이 정함 · 같은 과녁이 이어지지 않음", same && diff && _chk);
        r = new Relay(3); int left = r.Left, other = (r.Target + 1) % 9; Check("다른 과녁은 세지 않음", !r.Hit(other) && r.Hits == 0); r.Hit(r.Target); Check("맞히면 8초 늘어남", r.Left == left + 8000 && r.Hits == 1 && r.LastPts == 10000); int t = r.Target; for (int i = 0; i < Relay.StaleMs; i++) r.Tick(); Check("25초 지나면 다음 과녁 · 잇기 끊김", r.Target != t && r.Streak == 0 && r.Skipped == 1); for (int i = 0; i < 80; i++) r.Hit(r.Target); Check("늘어나는 시간은 3초까지 줄고 시계는 90초까지", r.Gain == 3000 && r.Left == Relay.MaxMs);
        // 테이블의 아홉 과녁이 모두 실제로 맞혀짐
        var g = New(11, Mode.Relay); var hit = new HashSet<int>(); var b = new Bot(g, 3, 0.95); for (int i = 0; i < 1500000 && hit.Count < 9; i++) { g.Run.Left = 60000; int h = g.Run.Hits, k = g.Run.Target; g.Step(b.Next()); g.Cues.Clear(); if (g.Run.Hits > h) hit.Add(k); } Check("아홉 과녁을 모두 맞힐 수 있음", hit.Count == 9, string.Join(",", hit) + " · " + g.Now / 1000 + "초");
    }
    static bool _chk = true; static void Check2(bool b) { if (!b) _chk = false; }
    static void RelayPlay()
    {
        var rs = new List<string>(); var sc = new List<long>(); bool ok = true; Parallel.For(0, 12, i => { var g = New((ulong)i * 13 + 2, Mode.Relay); var b = new Bot(g, (ulong)i, 0.35 + 0.05 * i); while (g.Phase != Phase.Over && g.Now < 1200000) { g.Step(b.Next()); if ((g.Now & 1023) == 0) g.Cues.Clear(); } lock (Lk) { ok &= g.Phase == Phase.Over && g.W.Escapes == 0; sc.Add(g.P.Score); rs.Add((g.Now / 1000) + "s/" + g.Run.Hits + "개/" + g.P.Score); } });
        Check("과녁 잇기가 끝까지 감", ok, string.Join(" ", rs)); var m = New(5, Mode.Relay); m.Add(5000); Check("과녁이 아닌 것은 점수가 없음", m.P.Score == 0);
    }
    static void TakesFind()
    {
        int found = 0, same = 0, saved = 0, real = 0; double ms = 0; Parallel.For(0, 8, new ParallelOptions { MaxDegreeOfParallelism = 3 }, i =>
        {
            Game g; var t = Record(i % 4 == 3 ? Mode.Relay : i % 4 == 2 ? Mode.Timed : Mode.Normal, (ulong)i * 31 + 1, 1, 400000, 0.5, out g); var sw = Stopwatch.StartNew(); var l = Takes.Find(t); double e = sw.Elapsed.TotalMilliseconds; lock (Lk) { ms += e; real += Math.Min(Takes.Max, g.Losses.Count); found += l.Count; }
            foreach (var q in l)
            {
                if (q.At - q.From > 8001 || q.At - q.From < 1000) { Check("되돌리는 길이", false, q.From + "→" + q.At); continue; }
                var r = new TapeRun(t); r.Seek(q.From); int n = r.G.Losses.Count; while (r.G.Now <= q.At && !r.Ended) { r.Step(); r.G.Cues.Clear(); } lock (Lk) if (r.G.Losses.Count == n + 1 && r.G.Losses[n].Key == q.At) same++;
                // 그 순간부터 다른 손으로 치면 살릴 수 있는 때가 있음
                bool ok = false; for (int k = 0; k < 6 && !ok; k++) { r = new TapeRun(t); r.Seek(q.From); var b = new Bot(r.G, (ulong)k + 50, 0.95); int c = r.G.Losses.Count; for (int s = 0; s < q.At - q.From + 3000 && r.G.Losses.Count == c && r.G.Phase != Phase.Over; s++) { r.G.Step(b.Next()); r.G.Cues.Clear(); } ok = r.G.Losses.Count == c; } if (ok) lock (Lk) saved++;
            }
        }); Check("놓친 공을 모두 찾고 같은 순간으로 되돌아감", found == real && same == found && found > 10, found + "개, " + (ms / 8).ToString("0") + " ms"); Check("되돌린 순간부터 다르게 치면 살릴 수 있음", saved > found / 4, saved + " / " + found);
    }
    static void DailySame() { var s = new HashSet<ulong>(); var d = new DateTime(2027, 1, 1); bool ok = true; for (int i = 0; i < 800; i++) { int day = Daily.Day(d.AddDays(i)); ok &= Daily.Date(day) == d.AddDays(i) && s.Add(Daily.Seed(day)); } Check("오늘의 판은 날마다 다름", ok); }
    static void DeepJson() { bool t = false; try { NowKit.MiniJson.Parse(new string('[', 100000)); } catch (FormatException) { t = true; } Check("너무 깊은 JSON 을 거절", t); }

    static Game New(ulong seed = 1, Mode m = Mode.Normal, int players = 1) => new Game(new LanternTable(), m, players, 3, seed);
    static void Run(Game g, int ms, Btn b = 0) { for (int i = 0; i < ms; i++) { g.Step(b); if ((i & 1023) == 0) g.Cues.Clear(); } }

    // ── 물리 ──
    /// <summary>아무 데서나 최고 속도로 쏴도 밖으로 나가거나 벽을 넘지 않음</summary>
    static void Tunnel()
    {
        long esc = 0; int cross = 0, n = 0; double maxPen = 0;
        Parallel.For(0, 12, part =>
        {
            var r = new Rng((ulong)part + 77); var g = New((ulong)part + 5, Mode.Practice); g.CueOn = false; double pen = 0; int cr = 0;
            for (int k = 0; k < 260; k++)
            {
                V2 p; int tries = 0; do p = new V2(r.Range(20, 495), r.Range(20, 980)); while (!Free(g.W, p) && ++tries < 500);
                g.W.Balls.Clear(); var b = g.W.AddBall(p, V2.Polar(r.Range(0, 6.283), 6500));
                for (int i = 0; i < 700; i++)
                {
                    V2 q = b.P; bool free = b.St == BState.Free; if (i % 90 == 0 && free) b.V = b.V.Norm * 6500;
                    g.W.Step(); g.W.Events.Clear(); if (!g.W.Balls.Contains(b)) break;
                    if (b.St != BState.Free || !free) continue;
                    foreach (var c in g.W.Cols) { if (!c.On || c.OneWay) continue; V2 nn; double d = c.Dist(b.P, World.R, out nn); if (d < pen) pen = d; if (c is Seg s && (b.P - q).Len < 40 && Hit(q, b.P, s.A, s.B)) cr++; }
                }
            }
            lock (Lk) { esc += g.W.Escapes; cross += cr; n += 260; maxPen = Math.Min(maxPen, pen); }
        });
        Check("빠른 공(6.5 m/s)이 벽을 뚫지 않음", esc == 0 && cross == 0, n + " shots, escapes " + esc + ", crossings " + cross + ", max overlap " + (-maxPen).ToString("0.000") + " mm");
    }
    static bool Hit(V2 p, V2 q, V2 a, V2 b) { V2 d = b - a, m = q - p; return (d.Cross(p - a) > 0) != (d.Cross(q - a) > 0) && (m.Cross(a - p) > 0) != (m.Cross(b - p) > 0); }
    static bool Free(World w, V2 p) { foreach (var c in w.Cols) { V2 n; if (c.On && c.Dist(p, World.R, out n) < 0.5) return false; } foreach (var f in w.Flips) { V2 n; if (f.Dist(p, f.Ang, out n) < World.R + 1) return false; } return Inside(p); }
    /// <summary>공이 실제로 갈 수 있는 곳만: 빈 격자를 발사 길 · 플리퍼 위에서부터 채워 구함</summary>
    static readonly HashSet<int> _reach = MakeReach();
    static HashSet<int> MakeReach()
    {
        var g = new Game(new LanternTable(), Mode.Practice, 1, 3, 1); var w = g.W; var s = new HashSet<int>(); var q = new Queue<V2>(); q.Enqueue(new V2(237, 700)); q.Enqueue(new V2(484, 700));
        while (q.Count > 0)
        {
            V2 p = q.Dequeue(); int k = (int)(p.X / 4) + (int)(p.Y / 4) * 1000; if (p.Y > 1000 || p.Y < 14 || p.X < 14 || p.X > 500 || !s.Add(k)) continue;
            foreach (var d in new[] { new V2(4, 0), new V2(-4, 0), new V2(0, 4), new V2(0, -4) })
            { V2 t = p + d; bool ok = true; foreach (var c in w.Cols) { V2 n; if (!c.OneWay && c.Look != "drop" && c.Dist(t, World.R, out n) < 0) { ok = false; break; } } if (ok) q.Enqueue(t); }
        }
        return s;
    }
    static bool Inside(V2 p) => _reach.Contains((int)(p.X / 4) + (int)(p.Y / 4) * 1000);

    /// <summary>어디에 가만히 놓아도 결국 아래로 내려옴 (끼는 곳 없음)</summary>
    /// <summary>두 공을 거의 나란히 맞붙여 놓아 좁은 곳에 함께 끼는지 (멀티볼에서만 생기는 끼임)</summary>
    static void Jam()
    {
        var cells = _reach.ToList(); var bad = new List<string>(); int n = 0;
        Parallel.For(0, 12, part =>
        {
            var g = New(3, Mode.Practice); g.CueOn = false;
            for (int i = part; i < cells.Count; i += 12)
            {
                if ((i / 12) % 4 != 1) continue; V2 p = new V2(cells[i] % 1000 * 4 + 2, cells[i] / 1000 * 4 + 2); if (p.Y > 850 || p.X > g.W.LaneX0 - 5) continue; V2 q = p + new V2(27.02, ((i * 7) % 5 - 2) * 0.9); if (!Free(g.W, p) || !Free(g.W, q)) continue;
                g.W.Balls.Clear(); var a = g.W.AddBall(p, default(V2)); var b = g.W.AddBall(q, default(V2)); bool jam = false;
                for (int t = 0; t < 9000 && !jam; t++) { g.W.Step(); g.Loosen(); g.W.Events.Clear(); jam = a.St == BState.Free && b.St == BState.Free && a.Still > 3000 && b.Still > 3000 && a.P.Y < 850 && b.P.Y < 850 && g.W.Balls.Contains(a) && g.W.Balls.Contains(b); if (a.P.Y > 860 && b.P.Y > 860) break; }
                lock (bad) { n++; if (jam) bad.Add(a.P.X.ToString("0") + "," + a.P.Y.ToString("0") + "+" + b.P.X.ToString("0") + "," + b.P.Y.ToString("0")); }
            }
        });
        Check("두 공이 함께 끼는 곳 없음 (" + n + "쌍) " + string.Join(" | ", bad.Take(8)), bad.Count == 0 && n > 100);
    }
    static void Settle()
    {
        var cells = _reach.ToList(); var bad = new List<V2>(); int n = 0;
        Parallel.For(0, 12, part =>
        {
            var g = New(3, Mode.Practice); g.CueOn = false;
            for (int i = part; i < cells.Count; i += 12)
            {
                if ((i / 12) % 3 != 0) continue;
                V2 p = new V2(cells[i] % 1000 * 4 + 2, cells[i] / 1000 * 4 + 2); if (!Free(g.W, p)) continue;
                g.W.Balls.Clear(); var b = g.W.AddBall(p, default(V2)); int t = 0;
                for (; t < 12000; t++) { g.W.Step(); g.Loosen(); g.W.Events.Clear(); if (!g.W.Balls.Contains(b) || b.St != BState.Free || b.P.Y > 860 || b.Still > 3000) break; }
                bool lane = b.P.X > g.W.LaneX0 && b.P.Y > 900; lock (bad) { n++; if (!lane && g.W.Balls.Contains(b) && b.St == BState.Free && b.Still > 3000) bad.Add(b.P); }
            }
        });
        Check("어디에 놓아도 끼지 않고 내려옴", bad.Count == 0, n + " spots, stuck " + bad.Count + (bad.Count > 0 ? " at " + string.Join(" / ", bad.Take(8)) : ""));
    }

    static ulong Play(ulong seed, int ms, out long score, Func<int, bool> chunk = null)
    {
        var g = New(seed); var bot = new Bot(g, seed + 9); for (int i = 0; i < ms; i++) { g.Step(bot.Next()); if ((i & 255) == 0) g.Cues.Clear(); } score = g.P.Score; return g.W.Hash() ^ (ulong)g.P.Score;
    }
    static void Determinism()
    {
        long s1 = 0, s2 = 0, s3 = 0; ulong a = 0, b = 0, c = 0; Parallel.Invoke(() => a = Play(42, 120000, out s1), () => b = Play(42, 120000, out s2), () => c = Play(43, 120000, out s3));
        Check("같은 시드 · 같은 입력 = 같은 결과", a == b && s1 == s2 && a != c, "2 min, score " + s1);
    }
    /// <summary>화면 주사율이 달라도 같은 결과: 같은 입력 시각표를 30 · 60 · 144 · 240 Hz 로 끊어 진행</summary>
    static void FrameRate()
    {
        var rec = new List<KeyValuePair<long, Btn>>(); { var g = New(7); var bot = new Bot(g, 8); Btn p = 0; for (int i = 0; i < 40000; i++) { Btn b = bot.Next(); if (b != p) { rec.Add(new KeyValuePair<long, Btn>(i * 1000L, b)); p = b; } g.Step(b); g.Cues.Clear(); } }
        var hs = new List<ulong>();
        foreach (double hz in new[] { 30.0, 60, 144, 240, 53.7 })
        {
            var g = New(7); var st = new Stepper(g); int k = 0; for (double t = 0; ; t += 1e6 / hz) { long now = (long)Math.Min(t, 40000000); while (k < rec.Count && rec[k].Key <= now) { st.Input(rec[k].Key, rec[k].Value); k++; } st.Advance(now); g.Cues.Clear(); if (now >= 40000000) break; } hs.Add(g.W.Hash() ^ (ulong)g.P.Score);
        }
        Check("주사율이 달라도 같은 물리 (30/60/144/240/53.7 Hz)", hs.All(h => h == hs[0]), rec.Count + " inputs");
    }

    static void FlipperFeel()
    {
        // 잡기: 올린 플리퍼에 굴러온 공이 멈춰 있음
        var g = New(1, Mode.Practice); g.W.Balls.Clear(); var b = g.W.AddBall(new V2(68, 800), default(V2)); for (int i = 0; i < 4000; i++) g.Step(Btn.Left); g.Cues.Clear();
        Check("잡기: 올린 플리퍼에 공이 멈춤", g.W.Balls.Contains(b) && b.V.Len < 30 && b.P.X > 130 && b.P.X < 240, b.P + " v " + b.V.Len.ToString("0"));
        // 치는 위치에 따라 방향이 고르게 달라짐
        var ang = new List<double>(); double vmin = 1e9, vmax = 0;
        for (int k = 0; k < 13; k++)
        {
            double u = 0.36 + k * 0.053; g = New(1, Mode.Practice); g.W.Balls.Clear(); var f = g.W.Flips[0]; V2 ax = V2.Polar(f.Ang, 1); V2 p = f.P + ax * (f.L * u) + ax.Perp * -(World.R + 7.6); b = g.W.AddBall(p, ax * 150);
            for (int i = 0; i < 60; i++) g.Step(i < 5 ? 0 : Btn.Left); ang.Add(Math.Atan2(b.V.X, -b.V.Y) * 57.3); vmin = Math.Min(vmin, b.V.Len); vmax = Math.Max(vmax, b.V.Len);
        }
        bool mono = true; for (int i = 1; i < ang.Count; i++) if (ang[i] < ang[i - 1] - 1.5) mono = false;
        Check("플리퍼: 치는 위치 → 방향이 한 방향으로 변함", mono, string.Join(" ", ang.Select(x => x.ToString("0"))) + "°, " + vmin.ToString("0") + "–" + vmax.ToString("0") + " mm/s");
        // 흘려 치기(드롭 캐치): 공이 닿는 순간 내리면 튀는 속도가 크게 줄어듦
        double a = Drop(false), c = Drop(true); Check("받아 내리기: 닿을 때 내리면 덜 튐", c < a * 0.6, a.ToString("0") + " → " + c.ToString("0") + " mm/s");
        // 끝으로 치기: 끝쪽이 안쪽보다 멀리(옆으로) 감
        Check("끝으로 치기: 안쪽보다 훨씬 옆으로 감", ang.Max() - ang.Min() > 22, (ang.Max() - ang.Min()).ToString("0") + "° 폭");
    }
    static double Drop(bool release)
    {
        var g = New(1, Mode.Practice); g.W.Balls.Clear(); for (int i = 0; i < 100; i++) g.Step(Btn.Left); g.W.Balls.Clear(); var f = g.W.Flips[0]; V2 at = f.P + V2.Polar(f.Ang, f.L * 0.6); var b = g.W.AddBall(at + new V2(-20, -150), new V2(40, 900)); bool hit = false; double best = 0;
        for (int i = 0; i < 400; i++) { V2 n; double d = f.Dist(b.P, f.Ang, out n) - World.R; g.Step(release && d < 14 ? 0 : Btn.Left); if (d < 1) hit = true; if (hit) best = Math.Max(best, -b.V.Y); }
        return best;
    }
    static void Plunger()
    {
        var top = new List<string>(); int lanes = 0, loop = 0, back = 0;
        for (int k = 0; k <= 20; k++) { var g = New(1); g.Fire(k / 20.0); int r = 0; for (int i = 0; i < 6000 && r == 0; i++) { g.W.Step(); foreach (var e in g.W.Events) { if (e.E == Ev.Cross && e.Id >= LanternTable.TOP && e.Id < LanternTable.TOP + 3) r = 1; if (e.E == Ev.Cross && e.Id == LanternTable.ORBL) r = 2; } g.W.Events.Clear(); var b = g.W.LaneBall(); if (b != null && i > 300) r = 3; } if (r == 1) lanes++; if (r == 2) loop++; if (r == 3) back++; top.Add("-TLB"[r].ToString()); }
        Check("플런저 세기로 윗길 / 한 바퀴를 가름", lanes >= 2 && loop >= 2, string.Join("", top) + " (T 윗길 · L 한 바퀴 · B 되돌아옴)");
    }
    static void RampRoll()
    {
        var g = New(1, Mode.Practice); int outs = 0, backs = 0; double need = 0;
        foreach (var rp in g.W.Ramps) for (int v = 400; v <= 3400; v += 100)
            {
                g.W.Balls.Clear(); var b = g.W.AddBall(new V2(rp.X[0], rp.Y[0]) - rp.MouthDir * 20, rp.MouthDir * v); int r = 0; for (int i = 0; i < 9000 && r == 0; i++) { g.W.Step(); foreach (var e in g.W.Events) if (e.E == Ev.RampOut) r = 1; else if (e.E == Ev.RampBack) r = 2; g.W.Events.Clear(); if (b.St != BState.Ramp && i > 1500) break; }
                if (r == 1) { outs++; if (need == 0) need = v; } if (r == 2) backs++;
            }
        Check("경사로: 약하면 되돌아오고 세면 넘어감", outs > 20 && backs > 4, "back " + backs + ", over " + outs + ", need ≥ " + need + " mm/s");
    }
    static void Conserve()
    {
        // 공끼리 부딪혀 속도가 늘지 않음
        var g = New(1, Mode.Practice); g.W.Balls.Clear(); g.W.Slope = 0; var a = g.W.AddBall(new V2(200, 650), new V2(1000, 0)); var b = g.W.AddBall(new V2(300, 655), default(V2)); double e0 = a.V.Len2; for (int i = 0; i < 130; i++) { g.W.Step(); g.W.Events.Clear(); }
        Check("공끼리 충돌: 에너지가 늘지 않음", a.V.Len2 + b.V.Len2 <= e0 && b.V.X > 400, "b " + b.V);
    }

    // ── 규칙 (물리 없이 사건을 직접 넣음) ──
    static void Fire(Game g, Ev e, int id, int dir = -1, double sp = 800) { var x = new Event { E = e, Id = id, Dir = dir, Speed = sp, P = new V2(237, 500), Ball = g.W.Balls.Count > 0 ? g.W.Balls[0].Uid : 0 }; g.T.OnEvent(ref x); }
    static Game Playing(ulong seed = 1, Mode m = Mode.Normal, int players = 1) { var g = New(seed, m, players); g.Fire(1); Run(g, 1); Park(g); Run(g, 9100); g.Msgs.Clear(); return g; }
    static void Park(Game g) { var b = g.W.Balls[0]; b.P = new V2(237, 600); b.V = default(V2); b.St = BState.Hole; b.Hole = 999; }     // 공을 붙잡아 두고 규칙만 시험
    static void Well(Game g) { Fire(g, Ev.HoleIn, LanternTable.WELL); for (int i = 0; i < 6000 && T(g).Holding; i++) g.Step(0); g.Cues.Clear(); Park(g); }
    static LanternTable T(Game g) => (LanternTable)g.T;

    static void TiltRule()
    {
        var g = Playing(); for (int i = 0; i < 3; i++) { g.Step(Btn.NudgeL); Run(g, 40); } Check("흔들기 3번 연속 = 틸트", g.Tilted, g.Tilt.ToString("0.00")); long s0 = g.P.Score; Fire(g, Ev.Hit, LanternTable.BUMP); g.Add(1000); Check("틸트면 점수 없음", g.P.Score == s0); g.Step(Btn.Left); Check("틸트면 플리퍼 정지", !g.W.Flips[0].On);
        g = Playing(); for (int i = 0; i < 6; i++) { g.Step(Btn.NudgeL); Run(g, 1200); } Check("천천히 흔들면 틸트 아님", !g.Tilted);
    }
    static void SaveRule()
    {
        var g = New(); g.Fire(1); Run(g, 1); var b = g.W.Balls[0]; b.P = new V2(200, 700); b.V = default(V2); g.LeftLane(); b.P = new V2(237, 1010); int ball = g.P.Ball; Run(g, 50); Check("공 살리기: 잃어도 같은 공", g.P.Ball == ball && g.Phase == Phase.Play && g.Auto == 1);
        Run(g, 1500); Check("공 살리기: 자동으로 다시 쏨", g.W.Balls.Count == 1 && g.Auto == 0);
        g = Playing(); g.SaveMs = 0; g.W.Balls.Clear(); b = g.W.AddBall(new V2(237, 1010), default(V2)); Run(g, 2); Check("살리기 끝난 뒤 잃으면 보너스 계산", g.Phase == Phase.Bonus); Run(g, 6000); Check("보너스 뒤 다음 공", g.P.Ball == 2 && g.Phase == Phase.Ready);
    }
    static void LaneRule()
    {
        var g = Playing(); for (int i = 0; i < 3; i++) Fire(g, Ev.Cross, LanternTable.TOP + i); Check("해 달 별 → 보너스 배수", T(g).BonusX == 2); for (int i = 0; i < 4; i++) Fire(g, Ev.Cross, LanternTable.LOW + i, 1); Check("복이온다 → 공 살리기", g.SaveMs > 14000);
        for (int k = 0; k < 9; k++) for (int i = 0; i < 3; i++) Fire(g, Ev.Cross, LanternTable.TOP + i); Check("배수 최대 5", T(g).BonusX == 5);
    }
    static void Bank(Game g) { for (int i = 0; i < 4; i++) Fire(g, Ev.Hit, LanternTable.DROP + i); Run(g, 1000); }
    static void LockRule()
    {
        var g = Playing(); long s0 = g.P.Score; Bank(g); Check("표적 4개 → 불꽃 준비", T(g).LockLit == 3 && T(g).DropCount == 0, "+" + (g.P.Score - s0)); Well(g); Check("폭죽 1", T(g).Locks == 1 && !T(g).Multi); Well(g); Fire(g, Ev.HoleIn, LanternTable.WELL); Run(g, 3000); Check("폭죽 3 → 공 셋 불꽃놀이", T(g).Multi && g.W.Balls.Count + g.Auto == 3, "balls " + g.W.Balls.Count + " auto " + g.Auto);
        s0 = g.P.Score; Fire(g, Ev.RampOut, LanternTable.RAMPL); Check("경사로 = 잭팟", g.P.Score - s0 >= 30000); for (int i = 0; i < 3; i++) Fire(g, Ev.RampOut, i % 2 == 0 ? LanternTable.RAMPR : LanternTable.RAMPL); Check("잭팟 4번 → 슈퍼 준비", T(g).SuperLit); s0 = g.P.Score; Fire(g, Ev.HoleIn, LanternTable.WELL); Check("슈퍼 잭팟 = 5배", g.P.Score - s0 >= 150000 && !T(g).SuperLit);
    }
    static void Start(Game g, int m) { for (int k = 0; k < 60 && T(g).NextStall != m; k++) Fire(g, Ev.Hit, LanternTable.BUMP); if (!T(g).StallOpen) Fire(g, Ev.RampOut, LanternTable.RAMPL); Well(g); }
    static void Finish(Game g, int m)
    {
        switch (m)
        {
            case 0: for (int i = 0; i < 12; i++) Fire(g, Ev.Hit, LanternTable.BUMP + i % 3); Fire(g, Ev.RampOut, LanternTable.RAMPL); break;
            case 1: for (int i = 0; i < 3; i++) Fire(g, Ev.Hit, LanternTable.KITE + i); for (int i = 0; i < 30; i++) Fire(g, Ev.Spin, LanternTable.WHEEL); break;
            case 2: for (int i = 0; i < 4; i++) Fire(g, Ev.RampOut, i % 2 == 0 ? LanternTable.RAMPL : LanternTable.RAMPR); break;
            case 3: for (int i = 0; i < 5; i++) Fire(g, Ev.Hit, LanternTable.DRUM); break;
            case 4: Fire(g, Ev.Cross, LanternTable.ORBL); Fire(g, Ev.RampOut, LanternTable.RAMPL); Fire(g, Ev.Cross, LanternTable.ALLEY); Fire(g, Ev.RampOut, LanternTable.RAMPR); Fire(g, Ev.Cross, LanternTable.ORBR); break;
        }
    }
    static void MissionRules()
    {
        for (int m = 0; m < 5; m++) { var g = Playing((ulong)m + 1); Start(g, m); bool on = T(g).MissionIndex == m; Finish(g, m); Check("가게 임무 " + LanternTable.Stall[m].Ko, on && T(g).IsDone(m) && T(g).MissionIndex < 0); }
        var h = Playing(); Start(h, 2); h.W.Balls[0].St = BState.Free; h.W.Slope = 0; h.W.Balls[0].V = default(V2); for (int i = 0; i < 62000; i++) { h.W.Balls[0].P = new V2(237, 650); h.W.Balls[0].V = default(V2); h.W.Balls[0].Still = 0; h.Step(0); if ((i & 511) == 0) h.Cues.Clear(); } Check("시간이 다 되면 가게가 닫힘", T(h).MissionIndex < 0 && T(h).IsPlayed(2) && !T(h).IsDone(2));
        Check("닫힌 뒤에는 길을 지나야 다시 열림", !T(h).StallOpen); Fire(h, Ev.Cross, LanternTable.ALLEY); Check("골목 → 장터 다시 열림", T(h).StallOpen);
        var w = Playing(); Start(w, 2); Fire(w, Ev.RampOut, LanternTable.RAMPR); Check("탈놀이: 순서가 틀리면 세지 않음", T(w).MissionGot == 0);
    }
    static void WizardRule()
    {
        var g = Playing(); for (int m = 0; m < 5; m++) { Start(g, m); Finish(g, m); } Check("가게 다섯 → 큰잔치 준비", T(g).WizardReady); Fire(g, Ev.HoleIn, LanternTable.WELL); Run(g, 3200); Check("큰잔치 시작: 공 넷", T(g).Wizard && g.W.Balls.Count + g.Auto == 4, g.W.Balls.Count + "+" + g.Auto); long s0 = g.P.Score; Fire(g, Ev.Cross, LanternTable.ORBR); Check("큰잔치: 모든 길이 잭팟", g.P.Score - s0 >= 80000);
        g.W.Balls.RemoveRange(1, g.W.Balls.Count - 1); g.Auto = 0; g.SaveMs = 0; Park(g); Run(g, 1700); Check("공 하나 남으면 끝나고 다시 처음부터", !T(g).Wizard && T(g).StallOpen && !T(g).IsPlayed(0));
    }
    static void SecretRules()
    {
        var g = Playing(); Fire(g, Ev.Cross, LanternTable.TOP + 1); Fire(g, Ev.Hit, LanternTable.DRUM); Check("숨은 요소: 달토끼", g.Secrets.Contains("rabbit")); g = Playing(); for (int i = 0; i < 4; i++) Fire(g, Ev.Hit, LanternTable.DRUM); Check("숨은 요소: 도깨비 두 배", g.DoubleMs > 0 && g.Secrets.Contains("goblin")); long s0 = g.P.Score; g.Add(100); Check("두 배 점수", g.P.Score - s0 == 200);
        g = New(); g.Fire(1); for (int i = 0; i < 9000 && !(g.W.Balls[0].P.X < 66 && g.W.Balls[0].P.Y > 471); i++) g.Step(0); Fire(g, Ev.Cross, LanternTable.ALLEY); Check("숨은 요소: 비밀 뒷문", g.Secrets.Contains("backdoor"));
        g = New(5); int lane = T(g).SkillLane; g.Fire(0.5); g.Step(0); Fire(g, Ev.Cross, LanternTable.TOP + lane); Check("기술 발사", g.Tal("skill") == 1);
    }
    static void Lose(Game g) { g.SaveMs = 0; g.Auto = 0; g.W.Balls.Clear(); g.Phase = Phase.Play; g.W.AddBall(new V2(237, 1010), default(V2)); Run(g, 5000); }
    static void TurnRule()
    {
        var g = New(1, Mode.Normal, 3); var order = ""; for (int i = 0; i < 9; i++) { order += g.Cur; g.Add(100 * (g.Cur + 1)); Lose(g); } Check("셋이 번갈아 하기: 순서 · 점수 따로", order == "012012012" && g.Phase == Phase.Over && g.Players[2].Score >= 900 && g.Players[0].Score < g.Players[2].Score, order);
    }
    static void TimedRule()
    {
        var g = New(1, Mode.Timed); Run(g, 3000); Check("제한 시간: 발사 전에는 시간이 안 감", g.TimeLeft == 180000); var bot = new Bot(g, 4); int t = 0; for (; t < 600000 && g.Phase != Phase.Over; t++) { g.Step(bot.Next()); if ((t & 255) == 0) g.Cues.Clear(); } Check("제한 시간: 공을 잃어도 계속, 시간이 되면 끝", g.Phase == Phase.Over && g.TimeLeft == 0, "played " + t / 1000 + " s, score " + g.P.Score);
    }
    static void PracticeRule()
    {
        var g = New(1, Mode.Practice); g.PracP = new V2(200, 700); g.PracV = new V2(50, 100); g.PlacePractice(); Run(g, 4000); Check("연습: 공을 잃으면 정한 곳에서 다시", g.PracCount >= 2 && g.Phase == Phase.Play && g.W.Balls.Count == 1, "count " + g.PracCount);
        g.PlacePractice(); ulong h1 = Trace(g); g.PlacePractice(); ulong h2 = Trace(g); Check("연습: 같은 위치 = 같은 움직임", h1 == h2);
    }
    static ulong Trace(Game g) { ulong h = 0; for (int i = 0; i < 500; i++) { g.Step(0); h = h * 31 + (ulong)BitConverter.DoubleToInt64Bits(g.W.Balls[0].P.X); } return h; }
    static void ExtraRule() { var g = Playing(); for (int i = 0; i < 8; i++) Fire(g, Ev.RampOut, LanternTable.RAMPL); Check("경사로 8번 → 보너스 공 불", T(g).ExtraLit); Fire(g, Ev.Cross, LanternTable.ALLEY); Check("골목 → 보너스 공", g.P.Extra == 1); int b = g.P.Ball; Lose(g); Check("보너스 공은 공 번호를 늘리지 않음", g.P.Ball == b && g.P.Extra == 0); }

    // ── 오래 돌리기 ──
    static int Soak(double minutes, int seeds, ulong first)
    {
        var sw = Stopwatch.StartNew(); long ms = 0; int stuck = 0, rescued = 0, games = 0; long esc = 0; var scores = new List<long>(); var tally = new Dictionary<string, long>(); var at = new List<string>(); double ballMs = 0; int balls = 0; var sec = new Dictionary<string, int>(); double top = 0;
        Parallel.For(0, seeds, k =>
        {
            ulong seed = first + (ulong)k; Game g = null; Bot bot = null; long n = (long)(minutes * 60000), used = 0; int gi = 0;
            while (used < n)
            {
                g = new Game(new LanternTable(), Mode.Normal, 1, 3, seed * 1000 + (ulong)gi++); bot = new Bot(g, seed + (ulong)gi); g.CueOn = false; long last = 0; double jump = 0;
                while (g.Phase != Phase.Over && used < n) { g.Step(bot.Next()); used++; if (g.P.Score - last > jump) jump = g.P.Score - last; if (g.P.Score < last) lock (Lk) Console.WriteLine("score went down! seed " + seed); last = g.P.Score; }
                lock (Lk) { if (g.Phase == Phase.Over) { games++; scores.Add(g.P.Score); ballMs += g.Now; balls += 3 + g.Tal("extras"); } stuck += g.Stuck; rescued += g.Rescued; esc += g.W.Escapes; top = Math.Max(top, jump); foreach (var p in g.StuckAt) at.Add(p + "@" + seed); foreach (var kv in g.Tally) { long v; tally.TryGetValue(kv.Key, out v); tally[kv.Key] = v + kv.Value; } foreach (var x in g.Secrets) { int v; sec.TryGetValue(x, out v); sec[x] = v + 1; } ms += g.Now; }
            }
        });
        scores.Sort(); double h = ms / 3600000.0;
        Console.WriteLine($"{h:0.0} h of play in {sw.Elapsed.TotalSeconds:0} s ({h * 3600 / sw.Elapsed.TotalSeconds:0}× real time), games {games}, escapes {esc}, stuck {stuck}, rescued {rescued}");
        if (at.Count > 0) Console.WriteLine("stuck at: " + string.Join(" | ", at.Take(20)));
        if (scores.Count > 0) Console.WriteLine($"score min {scores[0]:#,0} median {scores[scores.Count / 2]:#,0} p90 {scores[(int)(scores.Count * .9)]:#,0} max {scores[scores.Count - 1]:#,0}; biggest single tick {top:#,0}; avg ball {ballMs / Math.Max(1, balls) / 1000:0.0} s");
        Console.WriteLine("per game: " + string.Join(", ", tally.OrderBy(x => x.Key).Select(x => x.Key + " " + (x.Value / (double)Math.Max(1, games)).ToString("0.00")))); Console.WriteLine("secrets: " + string.Join(", ", sec.Select(x => x.Key + " " + x.Value)));
        return esc == 0 && stuck == 0 ? 0 : 1;
    }

    /// <summary>플리퍼로 어디를 맞힐 수 있는지: 굴러 내려오는 공을 여러 순간에 쳐서 첫 도착지를 셈</summary>
    static void ShotMap()
    {
        for (int side = 0; side < 2; side++)
        {
            var line = new List<string>();
            for (double u = 0.30; u <= 1.02; u += 0.02)
            {
                var g = New(1, Mode.Practice); g.W.Balls.Clear(); var f = g.W.Flips[side]; V2 ax = V2.Polar(f.Ang, 1); double sg = side == 0 ? -1 : 1; var b = g.W.AddBall(f.P + ax * (f.L * 0.2) + ax.Perp * (sg * (World.R + 9.2)), ax * 60); Btn k = side == 0 ? Btn.Left : Btn.Right; bool go = false; string r = "?";
                for (int i = 0; i < 3500 && r == "?"; i++) { if (f.Along(b.P) >= u) go = true; foreach (var fl in g.W.Flips) fl.On = go && fl == f && i < 9999; g.W.Step(); foreach (var e in g.W.Events) { if (e.E == Ev.RampIn) r = (e.Id == LanternTable.RAMPL ? "RL" : "RR") + (e.Speed > 1500 ? "" : "-"); else if (e.E == Ev.HoleIn) r = "WL"; else if (e.E == Ev.Cross && e.Dir < 0 && e.Id == LanternTable.ORBL) r = "OL"; else if (e.E == Ev.Cross && e.Dir < 0 && e.Id == LanternTable.ORBR) r = "OR"; else if (e.E == Ev.Cross && e.Dir < 0 && e.Id == LanternTable.ALLEY) r = "AL"; else if (e.E == Ev.Hit && e.Id >= LanternTable.DROP && e.Id < LanternTable.DROP + 4) r = "D" + (e.Id - LanternTable.DROP); else if (e.E == Ev.Hit && e.Id >= LanternTable.KITE && e.Id < LanternTable.KITE + 3) r = "K" + (e.Id - LanternTable.KITE); else if (e.E == Ev.Hit && e.Id == LanternTable.DRUM) r = "DR"; else if (e.E == Ev.Hit && (e.Id == 21 || e.Id == 22)) r = "sl"; else if (e.E == Ev.Drain) r = "x"; else if (go && e.E == Ev.Wall && e.Speed > 300 && r == "?") r = "w" + (int)e.P.X + "," + (int)e.P.Y; } g.W.Events.Clear(); }
                line.Add(u.ToString("0.00") + ":" + r);
            }
            Console.WriteLine((side == 0 ? "LEFT  " : "RIGHT ") + string.Join(" ", line));
        }
    }

    static void Map(string file)
    {
        var g = New(1, Mode.Practice); const float k = 1.5f; using (var bmp = new System.Drawing.Bitmap((int)(514 * k), (int)(1067 * k))) using (var c = System.Drawing.Graphics.FromImage(bmp))
        {
            c.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias; c.Clear(System.Drawing.Color.White); c.ScaleTransform(k, k);
            foreach (int cell in _reach) c.FillRectangle(System.Drawing.Brushes.Honeydew, cell % 1000 * 4, cell / 1000 * 4, 4, 4);
            foreach (var x in g.W.Cols) { using (var p = new System.Drawing.Pen(x.Id != 0 ? System.Drawing.Color.Crimson : System.Drawing.Color.Black, (float)Math.Max(1, x.Rad * 2)) { StartCap = System.Drawing.Drawing2D.LineCap.Round, EndCap = System.Drawing.Drawing2D.LineCap.Round }) { if (x is Seg s) c.DrawLine(p, (float)s.A.X, (float)s.A.Y, (float)s.B.X, (float)s.B.Y); else if (x is Circle o) c.FillEllipse(System.Drawing.Brushes.Tomato, (float)(o.C.X - o.Rad), (float)(o.C.Y - o.Rad), (float)o.Rad * 2, (float)o.Rad * 2); else if (x is Arc a) c.DrawArc(p, (float)(a.C.X - a.R), (float)(a.C.Y - a.R), (float)a.R * 2, (float)a.R * 2, (float)(a.A0 * 57.29578), (float)((a.A1 - a.A0) * 57.29578)); } }
            foreach (var r in g.W.Ramps) for (int i = 1; i < r.X.Length; i++) c.DrawLine(System.Drawing.Pens.RoyalBlue, (float)r.X[i - 1], (float)r.Y[i - 1], (float)r.X[i], (float)r.Y[i]);
            foreach (var h in g.W.Holes) c.DrawEllipse(System.Drawing.Pens.Purple, (float)(h.C.X - h.R), (float)(h.C.Y - h.R), (float)h.R * 2, (float)h.R * 2); foreach (var s in g.W.Sensors) c.DrawLine(System.Drawing.Pens.Orange, (float)s.A.X, (float)s.A.Y, (float)s.B.X, (float)s.B.Y);
            foreach (var f in g.W.Flips) using (var p = new System.Drawing.Pen(System.Drawing.Color.SeaGreen, 14)) c.DrawLine(p, (float)f.P.X, (float)f.P.Y, (float)f.Tip.X, (float)f.Tip.Y); foreach (var l in g.T.Lights) c.DrawEllipse(System.Drawing.Pens.Goldenrod, (float)(l.P.X - l.Size), (float)(l.P.Y - l.Size), (float)l.Size * 2, (float)l.Size * 2);
            bmp.Save(file, System.Drawing.Imaging.ImageFormat.Png);
        }
    }
}
