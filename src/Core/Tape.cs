// 다시 보기: 씨앗 · 규칙 · 단추가 바뀐 시각만 적어 둔다. 물리가 1ms 고정 간격이라 그대로 돌리면 공 하나까지 똑같이 되살아난다.
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;

namespace PinbNow.Core
{
    public sealed class Tape
    {
        /// <summary>물리 · 규칙이 달라지면 올림: 다른 번호의 테이프는 똑같이 되살릴 수 없어 열지 않음</summary>
        public const int Rules = 1; const int Ver = 1, MaxMs = 4 * 3600 * 1000, MaxLog = 2000000;
        public Mode Mode; public int Players = 1, Balls = 3; public ulong Seed; public DateTime When = DateTime.Now; public int Day;
        public readonly List<int> At = new List<int>(); public readonly List<byte> Btns = new List<byte>(); public int End; public long Score; public ulong Hash;
        /// <summary>1초마다의 점수 (한 사람일 때): 최고 기록과 견주는 데 씀</summary>
        public readonly List<long> Line = new List<long>(); byte _was;

        public Tape() { }
        public Tape(Game g, int day = 0) { Mode = g.Mode; Players = g.Players.Count; Balls = g.BallsPerGame; Seed = g.Seed; Day = day; }
        /// <summary>한 간격을 돌리기 바로 전에 부름</summary>
        public void Note(Game g, Btn b) { if ((byte)b != _was && At.Count < MaxLog) { At.Add(g.Now); Btns.Add((byte)b); _was = (byte)b; } if (g.Now % 1000 == 0 && Players == 1 && g.Phase != Phase.Over) Line.Add(g.P.Score); }
        public void Close(Game g) { End = g.Now; Score = g.Players.Count == 1 ? g.P.Score : 0; Hash = HashOf(g); }
        public Game New() => new Game(new LanternTable(), Mode, Players, Balls, Seed);
        /// <summary>판 상태를 한 수로: 되살린 것이 똑같은지 확인</summary>
        public static ulong HashOf(Game g)
        {
            ulong h = 14695981039346656037UL; Action<ulong> a = v => { h ^= v; h *= 1099511628211UL; }; foreach (var p in g.Players) { a((ulong)p.Score); a((ulong)p.Ball); } a((ulong)g.Cur); a(g.W.Rnd.State); foreach (var b in g.W.Balls) { a((ulong)BitConverter.DoubleToInt64Bits(b.P.X)); a((ulong)BitConverter.DoubleToInt64Bits(b.P.Y)); } return h;
        }

        public void Save(string path)
        {
            using (var f = File.Create(path)) using (var z = new GZipStream(f, CompressionLevel.Optimal)) using (var w = new BinaryWriter(z))
            {
                w.Write("JPRP"); w.Write(Ver); w.Write(Rules); w.Write((int)Mode); w.Write(Players); w.Write(Balls); w.Write(Seed); w.Write(Day); w.Write(When.Ticks); w.Write(End); w.Write(Score); w.Write(Hash); w.Write(Line.Count); foreach (long v in Line) w.Write(v); w.Write(At.Count); int t = 0;
                for (int i = 0; i < At.Count; i++) { int d = At[i] - t; t = At[i]; while (d >= 0x80) { w.Write((byte)(d | 0x80)); d >>= 7; } w.Write((byte)d); w.Write(Btns[i]); }
            }
        }
        /// <summary>망가졌거나 손댄 파일이면 InvalidDataException</summary>
        public static Tape Load(string path, bool head = false)
        {
            Func<InvalidDataException> bad = () => new InvalidDataException("JustPin replay");
            using (var f = File.OpenRead(path)) using (var z = new GZipStream(f, CompressionMode.Decompress)) using (var r = new BinaryReader(z))
            {
                if (r.ReadByte() != 4 || new string(r.ReadChars(4)) != "JPRP" || r.ReadInt32() != Ver) throw bad(); if (r.ReadInt32() != Rules) throw new NotSupportedException("JustPin replay of another version"); var t = new Tape { Mode = (Mode)r.ReadInt32(), Players = r.ReadInt32(), Balls = r.ReadInt32(), Seed = r.ReadUInt64(), Day = r.ReadInt32() }; long tk = r.ReadInt64(); t.End = r.ReadInt32(); t.Score = r.ReadInt64(); t.Hash = r.ReadUInt64(); int n = r.ReadInt32();
                if (t.Mode < 0 || t.Mode > Mode.Relay || t.Mode == Mode.Practice || t.Players < 1 || t.Players > 4 || t.Balls != 3 && t.Balls != 5 || tk < 0 || tk > DateTime.MaxValue.Ticks || t.End < 0 || t.End > MaxMs || t.Day < 0 || t.Day > 99999999 || n < 0 || n > MaxMs / 1000 + 2) throw bad(); t.When = new DateTime(tk); for (int i = 0; i < n; i++) t.Line.Add(r.ReadInt64()); if (head) return t;
                n = r.ReadInt32(); if (n < 0 || n > MaxLog) throw bad(); long at = 0; for (int i = 0; i < n; i++) { int d = 0, s = 0; byte b; do { b = r.ReadByte(); d |= (b & 0x7f) << s; s += 7; } while (b >= 0x80 && s < 28); at += d; byte k = r.ReadByte(); if (at > t.End || k > 63) throw bad(); t.At.Add((int)at); t.Btns.Add(k); } return t;
            }
        }
    }

    /// <summary>테이프 돌리기</summary>
    public sealed class TapeRun
    {
        public readonly Tape T; public Game G; int _i; Btn _b; public Btn Now => _b;
        public TapeRun(Tape t) { T = t; Restart(); }
        public void Restart() { G = T.New(); _i = 0; _b = 0; }
        public bool Ended => G.Now >= T.End;
        public void Step() { if (Ended) return; while (_i < T.At.Count && T.At[_i] <= G.Now) _b = (Btn)T.Btns[_i++]; G.Step(_b); if (Ended) G.Quit(); }
        /// <summary>그 시각까지 빠르게 (소리 · 그림 알림 없이). stop 이 참이면 그만둠</summary>
        public void Seek(int ms, Func<bool> stop = null) { if (ms < G.Now) Restart(); G.CueOn = false; int n = 0; while (!Ended && G.Now < ms) { Step(); if ((++n & 4095) == 0 && stop != null && stop()) break; } G.CueOn = true; G.Cues.Clear(); }
        public bool Same => Ended && Tape.HashOf(G) == T.Hash;
    }

    /// <summary>놓친 공 하나: 언제 · 어느 쪽으로 · 그때 점수. From = 다시 칠 때 시작하는 시각</summary>
    public sealed class Loss { public int At, From, Side, Ball, Player; public long Score; }

    /// <summary>놓친 공 다시 치기: 테이프에서 공을 놓친 때를 찾고, 그 몇 초 전으로 몇 번이든 되돌림</summary>
    public static class Takes
    {
        public const int Max = 12;
        /// <summary>테이프를 끝까지 돌려 놓친 공을 모두 찾음 (화면과 다른 갈래에서 부름)</summary>
        public static List<Loss> Find(Tape t, Func<bool> stop = null, Action<float> part = null)
        {
            var r = new TapeRun(t); r.G.CueOn = false; var l = new List<Loss>(); int seen = 0; var ys = new double[10000]; int n = 0;
            while (!r.Ended)
            {
                int now = r.G.Now; double y = 0; foreach (var b in r.G.W.Balls) if (b.St == BState.Free || b.St == BState.Ramp) y = Math.Max(y, b.St == BState.Ramp ? 300 : b.P.X > r.G.W.LaneX0 && b.P.Y > 300 ? 0 : b.P.Y); ys[now % ys.Length] = r.G.W.Balls.Count == 0 ? 0 : y;
                int ball = r.G.P.Ball, who = r.G.Cur; r.Step(); if ((++n & 4095) == 0) { part?.Invoke(now / (float)Math.Max(1, t.End)); if (stop != null && stop()) return new List<Loss>(); }
                for (; seen < r.G.Losses.Count; seen++) { var q = r.G.Losses[seen]; l.Add(new Loss { At = q.Key, Side = q.Value < 150 ? -1 : q.Value > 324 ? 1 : 0, Ball = ball, Player = who, Score = r.G.Players[who].Score, From = Start(ys, q.Key, r.G.BallStart) }); }
            }
            if (l.Count > Max) l.RemoveRange(0, l.Count - Max); return l;
        }
        /// <summary>공이 위쪽에 있다가 마지막으로 내려오기 시작한 때의 조금 앞. 너무 짧거나 길지 않게 2.5 ~ 8초 전</summary>
        static int Start(double[] ys, int at, int ball)
        {
            int t = at - 1200; for (; t > at - 8000 && t > 0; t--) if (ys[t % ys.Length] > 0 && ys[t % ys.Length] < 620) break; return Math.Max(Math.Max(0, ball), Math.Min(at - 2500, Math.Max(at - 8000, t - 500)));
        }
    }
}
