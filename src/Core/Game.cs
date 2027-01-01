// 게임 진행 (화면과 분리): 사람 · 공 · 점수 · 틸트 · 공 살리기 · 모드. 테이블마다 다른 규칙은 Table 이 맡는다.
using System;
using System.Collections.Generic;

namespace PinbNow.Core
{
    public struct Txt
    {
        public string Ko, En; public Txt(string ko, string en) { Ko = ko; En = en; }
        public bool Empty => Ko == null;
        public string Get(bool en) => en ? En : Ko;
    }
    [Flags] public enum Btn { None = 0, Left = 1, Right = 2, Plunge = 4, NudgeL = 8, NudgeR = 16, NudgeU = 32 }
    public enum Mode { Normal, Timed, Practice, Relay }
    public enum Phase { Ready, Play, Bonus, Over }

    /// <summary>화면 · 소리에 알릴 일 (규칙에는 영향 없음)</summary>
    public struct Cue { public string Name; public V2 P; public double Val; }
    public sealed class Msg { public Txt Big, Small; public int Prio, Until, From; public bool Flash; }

    public enum Sh { Circle, Arrow, Bar, Moon, Sun, Star, Diamond, Lantern }
    public sealed class Light
    {
        public string Key; public V2 P; public double Size, Ang; public Sh Shape; public uint Color; public Txt Label;
        /// <summary>0 끔 · 1 켬 · 2 천천히 깜빡 · 3 빨리 깜빡</summary>
        public int St; public double FlashT;            // 잠깐 번쩍(맞았을 때) 남은 ms
    }
    public sealed class Deco { public V2[] Poly; public double Z, H; public uint Color; public string Look; }

    public sealed class Player
    {
        public string Name; public long Score; public int Ball = 1, Extra; public object State; public bool Done;
    }

    public abstract class Table
    {
        public World W; public Game G;
        public Txt Name; public string Key;
        public readonly List<Light> Lights = new List<Light>(); readonly Dictionary<string, Light> _li = new Dictionary<string, Light>();
        public readonly List<Deco> Decos = new List<Deco>();
        public Light L(string k) => _li[k];
        protected Light AddLight(string k, double x, double y, Sh s, double size, uint col, double ang = 0, string ko = null, string en = null)
        { var l = new Light { Key = k, P = new V2(x, y), Shape = s, Size = size, Color = col, Ang = ang * Math.PI / 180, Label = new Txt(ko, en) }; Lights.Add(l); _li[k] = l; return l; }
        public abstract void Build();
        public abstract object NewState();
        public abstract void StartBall(bool newBall);
        public abstract void OnEvent(ref Event e);
        public abstract void OnTick();
        public abstract void UpdateLights();
        /// <summary>공을 잃었을 때 보너스 계산 (항목 이름, 값) 목록과 배수</summary>
        public abstract List<KeyValuePair<Txt, long>> Bonus(out int mult);
        public abstract Txt Goal { get; }
        public abstract void OnTilt();
        public abstract double AutoSpeed { get; }
        public abstract double PlungeSpeed(double pull);
        // 도우미
        protected T Add<T>(T c, int id, Mat m, string look) where T : Collider { c.Id = id; c.M = m; c.Look = look; W.Cols.Add(c); return c; }
        protected void Line(Mat m, string look, double rad, params double[] xy) { for (int i = 0; i + 3 < xy.Length; i += 2) Add(new Seg(new V2(xy[i], xy[i + 1]), new V2(xy[i + 2], xy[i + 3]), rad), 0, m, look); }
        protected void Post(double x, double y, double r) => Add(new Circle(new V2(x, y), r), 0, Mat.Post, "post");
        protected void Sens(int id, double ax, double ay, double bx, double by) => W.Sensors.Add(new Sensor { Id = id, A = new V2(ax, ay), B = new V2(bx, by) });
        protected void Plate(double z, double h, uint col, string look, params double[] xy) { var p = new V2[xy.Length / 2]; for (int i = 0; i < p.Length; i++) p[i] = new V2(xy[i * 2], xy[i * 2 + 1]); Decos.Add(new Deco { Poly = p, Z = z, H = h, Color = col, Look = look }); }
    }

    public sealed class Game
    {
        public readonly World W; public readonly Table T; public readonly Mode Mode; public readonly int BallsPerGame; public readonly ulong Seed;
        public readonly List<Player> Players = new List<Player>(); public int Cur; public Player P => Players[Cur];
        public Phase Phase = Phase.Ready;
        public int Now;                                  // ms
        public bool Tilted; public double Tilt; int _warnAt = -9999;
        public int SaveMs, SaveMax; bool _saveArmed;      // 공 살리기 남은 시간
        public int TimeLeft = 180000;                    // 제한 시간 모드
        public int Auto; int _autoWait;                  // 자동으로 쏠 공 수
        public double Pull; bool _pulled;                // 플런저 당긴 정도 0..1
        public readonly List<Cue> Cues = new List<Cue>(); public readonly List<Msg> Msgs = new List<Msg>();
        public int DoubleMs;                             // 점수 두 배 남은 시간
        public List<KeyValuePair<Txt, long>> BonusItems; public int BonusMult, BonusAt; public long BonusTotal; bool _bonusFast;
        public int Stuck, Rescued;                       // 자동 구출 횟수 (시험에서 0 에 가까워야 함)
        public V2 PracP = new V2(284, 700), PracV; public int PracCount;
        public int BallsInPlay { get { int n = 0; foreach (var b in W.Balls) n++; return n; } }
        public int BallStart; public Btn Held; public int Launches;
        public readonly Dictionary<string, int> Tally = new Dictionary<string, int>();   // 통계
        public readonly HashSet<string> Secrets = new HashSet<string>();
        public bool CueOn = true;
        public readonly Relay Run;                       // 과녁 잇기
        /// <summary>잃어버린 공: 시각 · 떨어진 자리 x (공 살리기로 돌아온 것은 빼고)</summary>
        public readonly List<KeyValuePair<int, double>> Losses = new List<KeyValuePair<int, double>>();

        public Game(Table t, Mode mode, int players, int balls, ulong seed)
        {
            Seed = seed; W = new World(seed); T = t; Mode = mode; BallsPerGame = balls; t.W = W; t.G = this; if (mode == Mode.Relay) Run = new Relay(seed); t.Build(); W.Build();
            for (int i = 0; i < Math.Max(1, players); i++) Players.Add(new Player { Name = "P" + (i + 1), State = t.NewState() });
            NewBall(true);
        }

        public void Count(string k, int n = 1) { int v; Tally.TryGetValue(k, out v); Tally[k] = v + n; }
        public int Tal(string k) { int v; return Tally.TryGetValue(k, out v) ? v : 0; }
        public void Cue(string n, V2 p = default(V2), double v = 0) { if (CueOn && Cues.Count < 400) Cues.Add(new Cue { Name = n, P = p, Val = v }); }
        public void Say(string ko, string en, int ms = 1600, int prio = 1, string ko2 = null, string en2 = null, bool flash = false)
        {
            Msgs.RemoveAll(m => m.Until <= Now || m.Prio <= prio);
            Msgs.Add(new Msg { Big = new Txt(ko, en), Small = new Txt(ko2, en2), From = Now, Until = Now + ms, Prio = prio, Flash = flash });
        }
        public Msg Top { get { Msg r = null; foreach (var m in Msgs) if (m.Until > Now && (r == null || m.Prio >= r.Prio)) r = m; return r; } }
        public void Add(long pts) { if (Tilted || Phase == Phase.Over || Mode == Mode.Relay) return; P.Score += DoubleMs > 0 ? pts * 2 : pts; }
        public long Shown(long pts) => DoubleMs > 0 ? pts * 2 : pts;

        /// <summary>과녁 잇기: 무언가를 지남. 켜진 과녁이면 점수와 시간</summary>
        public void RelayHit(int k, V2 p)
        {
            if (Tilted || Phase != Phase.Play) return; int gain = Run.Gain, best = Run.Best; if (!Run.Hit(k)) return; P.Score += Run.LastPts; Cue("pts", p, Run.LastPts); Cue(Run.Streak % 5 == 0 ? "missiondone" : "tickup", p, 0); Count("targets"); if (Run.Streak >= 2) Cue("combo", p, Math.Min(4, Run.Streak));
            string g = (gain / 1000.0).ToString("0.#", System.Globalization.CultureInfo.InvariantCulture); Say(Relay.Names[Run.Target].Ko + "!", Relay.Names[Run.Target].En.ToUpperInvariant() + "!", 1500, 4, "+" + Run.LastPts.ToString("#,0", System.Globalization.CultureInfo.InvariantCulture) + " · +" + g + "초", "+" + Run.LastPts.ToString("#,0", System.Globalization.CultureInfo.InvariantCulture) + " · +" + g + " s", Run.Streak % 5 == 0);
        }

        void NewBall(bool first)
        {
            Tilted = false; Tilt = 0; Phase = Phase.Ready; SaveMs = 0; _saveArmed = Mode != Mode.Practice; DoubleMs = 0; Auto = 0; Pull = 0; BallStart = Now;
            T.StartBall(true);
            if (Mode == Mode.Practice) { PlacePractice(); return; }
            W.AddInLane(); Cue("serve");
        }
        public void PlacePractice()
        {
            W.Balls.Clear(); Auto = 0; Phase = Phase.Play; Tilted = false; Tilt = 0; PracCount++;
            if (PracP.X > W.LaneX0 && PracP.Y > 400) W.AddInLane(); else W.AddBall(PracP, PracV);
            Cue("serve");
        }
        /// <summary>발사대에 공을 놓고 자동으로 쏨 (여러 공 · 공 살리기)</summary>
        public void Serve(int n) { Auto += n; if (_autoWait < 500) _autoWait = 500; }
        public void Save(int ms) { SaveMs = Math.Max(SaveMs, ms); SaveMax = Math.Max(SaveMs, 1); }

        /// <summary>1ms 진행</summary>
        public void Step(Btn b)
        {
            Now++; Btn down = b & ~Held; Held = b; if (Phase == Phase.Over) { StepIdle(); return; }
            bool live = !Tilted && Phase != Phase.Bonus;
            foreach (var f in W.Flips)
            {
                bool on = live && (b & (f.Index == 0 ? Btn.Left : Btn.Right)) != 0;
                if (on != f.On) { f.On = on; Cue(on ? "flipup" : "flipdown", f.P, f.Index); if (on) Count("flips"); }
            }
            if (live)
            {
                if ((down & Btn.NudgeL) != 0) DoNudge(new V2(-170, -30)); if ((down & Btn.NudgeR) != 0) DoNudge(new V2(170, -30)); if ((down & Btn.NudgeU) != 0) DoNudge(new V2(0, -190));
            }
            if (Tilt > 0) Tilt = Math.Max(0, Tilt - 0.00042);
            // 플런저: 누르고 있으면 당겨지고 놓으면 발사
            if ((b & Btn.Plunge) != 0 && live) { Pull = Math.Min(1, Pull + 0.00075); _pulled = true; }
            else if (_pulled) { _pulled = false; if (live && Pull > 0.03) Fire(Pull); Pull = 0; }
            // 자동 발사
            if (Auto > 0 && --_autoWait <= 0)
            {
                var lb = W.LaneBall();
                if (lb == null) { bool busy = false; foreach (var x in W.Balls) if (x.St == BState.Free && x.P.X > W.LaneX0 && x.P.Y > 240) busy = true; if (!busy) { W.AddInLane(); Cue("serve"); } _autoWait = 350; }
                else { W.Launch(T.AutoSpeed * W.Rnd.Range(0.97, 1.03)); Cue("launch", lb.P, 1); Auto--; _autoWait = 700; }
            }
            W.Step();
            for (int i = 0; i < W.Events.Count; i++) { var e = W.Events[i]; Handle(ref e); }
            W.Events.Clear();
            if (Phase == Phase.Play)
            {
                bool hold = true; foreach (var x in W.Balls) if (x.St != BState.Hole && !(x.P.X > W.LaneX0 && x.P.Y > 300)) hold = false;
                if (!hold) { if (SaveMs > 0) SaveMs--; if (DoubleMs > 0) DoubleMs--; if (Mode == Mode.Timed && --TimeLeft <= 0) { TimeLeft = 0; Finish(); return; } if (Mode == Mode.Timed && TimeLeft <= 10000 && TimeLeft % 1000 == 0) Cue("tick"); if (Mode == Mode.Relay) { int sk = Run.Skipped; if (Run.Tick()) { Run.Left = 0; Finish(); return; } if (Run.Left <= 10000 && Run.Left % 1000 == 0) Cue("tick"); if (Run.Skipped != sk) { Cue("stage"); Say(Relay.Names[Run.Target].Ko, Relay.Names[Run.Target].En.ToUpperInvariant(), 1500, 3, "과녁이 바뀌었습니다", "The target moved on"); } } }
            }
            if (Phase != Phase.Bonus) T.OnTick();
            else if (Now - BonusAt > (_bonusFast ? 200 : 0) + 500 + BonusItems.Count * 420 + 1300) EndBall();
            if (Phase == Phase.Bonus && (down & (Btn.Left | Btn.Right | Btn.Plunge)) != 0 && Now - BonusAt > 300) BonusAt -= 100000;
            if (Phase == Phase.Play || Phase == Phase.Ready) Rescue();
        }
        void StepIdle() { foreach (var f in W.Flips) f.On = false; W.Step(); W.Events.Clear(); }

        public void Fire(double pull)
        {
            var lb = W.LaneBall(); if (lb == null) { Cue("plunge0"); return; }
            W.Launch(T.PlungeSpeed(pull)); Cue("launch", lb.P, pull); Launches++;
        }
        void DoNudge(V2 d)
        {
            W.Nudge(d); Tilt += 0.36; Cue("nudge", d); Count("nudges");
            if (Tilt >= 1) { Tilted = true; SaveMs = 0; Auto = 0; T.OnTilt(); foreach (var f in W.Flips) f.On = false; Cue("tilt"); Count("tilts"); Say("틸트!", "TILT!", 4000, 9, "너무 세게 흔들었습니다", "You shook the table too hard", true); }
            else if (Tilt > 0.62 && Now - _warnAt > 700) { _warnAt = Now; Cue("warn"); Say("조심!", "CAREFUL!", 1100, 8, "더 흔들면 멈춥니다", "One more and it tilts"); }
        }

        void Handle(ref Event e)
        {
            switch (e.E)
            {
                case Ev.Drain: _drainX = e.P.X; Drained(); return;
                case Ev.Launch: if (Phase == Phase.Ready) Phase = Phase.Play; break;
                case Ev.FlipHit: Cue("fliphit", e.P, e.Speed); return;
                case Ev.Wall: Cue(e.Dir == 1 ? "rubber" : "wall", e.P, e.Speed); return;
                case Ev.Clack: Cue("clack", e.P, e.Speed); return;
                case Ev.Landed: Cue("land", e.P, e.Speed); return;
            }
            if (!Tilted) T.OnEvent(ref e);
            else if (e.E == Ev.HoleIn) foreach (var b in W.Balls) if (b.Uid == e.Ball) W.Eject(b, b.P + new V2(0, 24), new V2(30, 300));
        }
        /// <summary>공이 처음으로 발사 길을 벗어남 → 공 살리기 시계 시작</summary>
        public void LeftLane() { if (_saveArmed) { _saveArmed = false; Save(12000); } }

        double _drainX;
        void Drained()
        {
            Cue("drain");
            if (Mode == Mode.Practice) { if (W.Balls.Count == 0) PlacePractice(); return; }
            if (!Tilted && SaveMs > 0) { Serve(1); Cue("saved"); Count("saves"); Say("공 살리기!", "BALL SAVED!", 1700, 6, "다시 쏘아 드립니다", "Here it comes again"); return; }
            if (W.Balls.Count + Auto > 0) return;
            if (!Tilted && Losses.Count < 4000) Losses.Add(new KeyValuePair<int, double>(Now, _drainX)); Run?.Lost();
            if (Mode == Mode.Timed || Mode == Mode.Relay) { Tilted = false; Tilt = 0; Phase = Phase.Ready; _saveArmed = false; T.StartBall(false); W.AddInLane(); Cue("serve"); return; }
            Phase = Phase.Bonus; BonusAt = Now; _bonusFast = Tilted; int m; BonusItems = Tilted ? new List<KeyValuePair<Txt, long>>() : T.Bonus(out m); if (Tilted) m = 1; else T.Bonus(out m);
            BonusMult = m; BonusTotal = 0; foreach (var k in BonusItems) BonusTotal += k.Value; BonusTotal *= m; if (!Tilted) { DoubleMs = 0; P.Score += BonusTotal; }
            Cue("bonus"); Count("balls");
        }
        void EndBall()
        {
            var p = P;
            if (p.Extra > 0) { p.Extra--; NewBall(false); Say("한 번 더!", "SHOOT AGAIN!", 2500, 5, p.Name + " · 보너스 공", p.Name + " · extra ball"); return; }
            if (p.Ball >= BallsPerGame) p.Done = true; else p.Ball++;
            int n = Players.Count, i; for (i = 1; i <= n; i++) if (!Players[(Cur + i) % n].Done) break;
            if (i > n) { Finish(); return; }
            Cur = (Cur + i) % n; NewBall(false);
            if (n > 1) Say(P.Name + " 차례", P.Name + ", YOU'RE UP", 2500, 5, "공 " + P.Ball, "Ball " + P.Ball);
        }
        void Finish() { Phase = Phase.Over; W.Balls.Clear(); Auto = 0; foreach (var p in Players) p.Done = true; foreach (var f in W.Flips) f.On = false; Cue("over"); }
        public void Quit() { if (Phase != Phase.Over) Finish(); }

        /// <summary>실제 테이블의 잔떨림: 1초쯤 멈춘 공을 아주 살짝 흔들어, 모서리에 얹히거나 공끼리 맞물린 것을 풀어 줌 (플리퍼로 잡은 공 · 발사대는 그대로)</summary>
        public void Loosen()
        {
            foreach (var b in W.Balls)
            {
                if (b.St != BState.Free || b.Still < 900 || b.Still % 150 != 0 || b.P.X > W.LaneX0 && b.P.Y > W.LaneY - 120 || b.P.Y > 800 && (W.Flips[0].On || W.Flips[1].On)) continue;
                double a = b.Still < 2000 ? 45 : 110; b.V = b.V + new V2(W.Rnd.Range(-a, a), W.Rnd.Range(-a, a * 0.3));
            }
        }
        /// <summary>공이 어딘가에 멈춰 있으면 살짝 밀고, 그래도 안 되면 발사대로 되돌림</summary>
        void Rescue()
        {
            Loosen();
            foreach (var b in W.Balls)
            {
                if (b.St != BState.Free || b.Still < 3500) continue;
                if (b.P.X > W.LaneX0 && b.P.Y > W.LaneY - 120) { if (Phase == Phase.Play && Auto == 0 && b.Still > 3500 && W.Balls.Count > 1) { Auto = 1; _autoWait = 1; b.Still = 0; } continue; }
                if (b.P.Y > 840 && (W.Flips[0].On || W.Flips[1].On)) { b.Still = 0; continue; }
                Stuck++; b.Still = 3000; StuckAt.Add(b.P);
                if (Stuck % 6 == 5) { Rescued++; b.P = W.LaneRest; b.V = default(V2); b.Still = 0; Auto++; _autoWait = 400; }
                else b.V = b.V + new V2(W.Rnd.Range(-260, 260), W.Rnd.Range(-420, -160));
            }
        }
        public readonly List<V2> StuckAt = new List<V2>();
    }
}
