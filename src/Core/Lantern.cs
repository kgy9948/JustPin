// 테이블 1: 등불 장터 — 밤에 열리는 장터. 가게(임무) 다섯 곳을 돌고, 불꽃놀이(여러 공)를 터뜨리고, 마지막에 큰잔치를 연다.
// 배치 · 규칙 · 점수표 모두 이 게임을 위해 새로 설계했다.
using System;
using System.Collections.Generic;

namespace PinbNow.Core
{
    public sealed class LanternTable : Table
    {
        // 번호
        public const int BUMP = 11, SLING = 21, DROP = 31, KITE = 41, DRUM = 51, TOP = 61, LOW = 71, ORBL = 81, ORBR = 82, ALLEY = 83, EXIT = 84, WHEEL = 91, WELL = 101, RAMPL = 111, RAMPR = 112;
        public const uint Amber = 0xFFB347, Red = 0xFF4A3D, Green = 0x3DDC97, Blue = 0x4FB4FF, Violet = 0xB58CFF, White = 0xFFF1D0, Pink = 0xFF7FB0;

        public static readonly Txt[] Stall =
        {
            new Txt("호떡 굽기", "Griddle Cakes"), new Txt("연날리기", "Kite Flying"), new Txt("탈놀이", "Mask Dance"), new Txt("떡메치기", "Rice Pounding"), new Txt("등 달기", "Lantern Hanging"),
        };
        static readonly string[] Shots = { "orbl", "rampl", "alley", "rampr", "orbr" };
        static readonly long[] StallAward = { 60000, 75000, 80000, 60000, 100000 };
        static readonly string[] TopKey = { "sun", "moon", "star" };

        sealed class St
        {
            public bool[] Top = new bool[3], Low = new bool[4], Drop = new bool[4], Kite = new bool[3], Played = new bool[5], Done = new bool[5];
            public int Next, Mission = -1, Stage, Need, Got, MissionMs, MissionMax, ShotBits, Mult = 1, Locks, LockLit, MultiCount, Banks, Drums, Ramps, RampGoal = 8, Level = 1, Bumps, RampsBall;
            public bool Open = true, ExtraLit, Wizard, WizardReady; public long MissionPts, WizardPts;
            public bool Multi; public int JackHits; public long JackBase = 30000; public bool Super; public int SpinMs;
        }
        St s => (St)G.P.State;
        Seg[] _drop = new Seg[4]; int _dropReset, _hold; Ball _held; int _skill, _skillMs, _secretMs, _comboMs, _combo, _drumMs, _drumRun, _multiEnd; bool _launched, _moonDone; int _lastShot;
        Action _after;

        public override object NewState() => new St { Next = W.Rnd.Int(5) };
        public override double AutoSpeed => 2850;
        /// <summary>플런저를 당긴 정도 → 발사 속도. 윗길에 떨어지는 구간(2050–2320)을 넓게 펴 조절하기 쉽게 함</summary>
        public override double PlungeSpeed(double p) => p < 0.35 ? 1450 + p / 0.35 * 600 : p < 0.72 ? 2050 + (p - 0.35) / 0.37 * 290 : 2340 + (p - 0.72) / 0.28 * 760;

        // ───────────────────────── 배치 ─────────────────────────
        const double MX = 474;   // 좌우 대칭: x' = 474 - x
        public override void Build()
        {
            Name = new Txt("등불 장터", "Lantern Market"); Key = "lantern";
            const double PI = Math.PI;
            // 바깥 벽 + 위 둥근 길
            Line(Mat.Wall, "outer", 2, 10, 257, 10, 1062); Line(Mat.Wall, "outer", 2, 504, 257, 504, 1062);
            Add(new Arc(new V2(257, 257), 247, -PI, 0, 2), 0, Mat.Wall, "outer");
            // 발사 길 안쪽 벽 · 한쪽 문
            Line(Mat.Wall, "wall", 3, 464, 300, 464, 1062); 
            var gate = Add(new Seg(new V2(462, 293), new V2(503, 260), 1), 0, Mat.Gate, "gate"); gate.OneWay = true; gate.Pass = new V2(-0.65, -0.76).Norm;
            Add(new Seg(new V2(466, 1000), new V2(503, 1000), 2.5), 0, Mat.Soft, "plunger");
            // 왼쪽 궤도 안쪽 벽 + 안쪽 둥근 벽
            Line(Mat.Wall, "wall", 3, 66, 474, 66, 257); Add(new Arc(new V2(257, 257), 191, -PI, -PI * 0.755, 3), 0, Mat.Wall, "wall");
            V2 a1 = new V2(257, 257) + V2.Polar(-PI * 0.755, 191);
            Line(Mat.Wall, "wall", 3, a1.X, a1.Y, 160, 88);
            // 윗길 세 개 (해 · 달 · 별)
            foreach (double x in new[] { 160.0, 211.3, 262.3, 313 }) Line(Mat.Rubber, "lane", 3.5, x, 88, x, 128);
            // 오른쪽 궤도 안쪽 벽
            Line(Mat.Wall, "wall", 3, 313, 88, 362, 112, 398, 160, 408, 230, 408, 476);
            // 범퍼 마당 테두리
            Line(Mat.Wall, "wall", 3, 160, 128, 134, 168, 126, 240, 134, 300, 268, 352, 268, 436);
            Line(Mat.Wall, "wall", 3, 313, 128, 346, 162, 366, 230, 360, 300, 331, 352, 331, 436);
            Post(331, 440, 5);
            var bp = new[] { new V2(192, 192), new V2(290, 188), new V2(243, 264) };
            for (int i = 0; i < 3; i++) Add(new Circle(bp[i], 24), BUMP + i, Mat.Rubber, "bumper").Kick = 1350;
            // 우물 (가운데 구멍)
            Line(Mat.Wall, "wall", 3, 217, 436, 217, 388, 230, 374, 254, 374, 268, 388); Post(217, 440, 4);
            W.Holes.Add(new Hole { Id = WELL, C = new V2(242.5, 402), R = 13, VMax = 1900 });
            // 떨어지는 표적 4개 (등 불 장 터)
            V2 d0 = new V2(130, 452), d1 = new V2(210, 438), du = (d1 - d0) * 0.25;
            for (int i = 0; i < 4; i++) { V2 p = d0 + du * i + du * 0.04, q = d0 + du * (i + 1) - du * 0.04; _drop[i] = Add(new Seg(p, q, 2.5), DROP + i, Mat.Target, "drop"); }
            Line(Mat.Wall, "wall", 3, 126, 440, 122, 430, 217, 416);
            // 왼쪽 경사로 입구 벽 · 오른쪽 경사로 입구 벽
            Line(Mat.Wall, "wall", 3, 66, 474, 72, 440, 72, 418); Line(Mat.Wall, "wall", 3, 126, 454, 126, 418, 72, 418);
            Line(Mat.Wall, "wall", 3, 340, 446, 346, 418, 402, 418); Line(Mat.Wall, "wall", 3, 331, 440, 341, 446); Line(Mat.Wall, "wall", 3, 408, 476, 402, 440, 402, 418);
            Post(66, 476, 4); Post(408, 478, 4);
            var rl = new Ramp(RAMPL, new[] { P(98, 452, 0), P(93, 385, 16), P(84, 325, 34), P(84, 258, 54), P(112, 206, 64), P(152, 214, 66), P(160, 262, 64), P(128, 316, 60), P(80, 372, 54), P(44, 440, 47), P(33, 530, 40), P(34, 630, 33), P(47, 706, 27), P(68, 760, 20) }, 27) { Look = "bridge" };
            var rr = new Ramp(RAMPR, new[] { P(373, 452, 0), P(381, 385, 16), P(391, 325, 34), P(392, 250, 55), P(362, 178, 68), P(300, 150, 72), P(244, 176, 74), P(252, 226, 72), P(312, 244, 69), P(368, 290, 65), P(420, 370, 58), P(441, 470, 50), P(441, 610, 40), P(428, 700, 31), P(406, 760, 20) }, 29) { Look = "dragon" };
            W.Ramps.Add(rl); W.Ramps.Add(rr);
            // 바람개비 (왼쪽 궤도) · 큰북 · 연 표적
            W.Spinners.Add(new Spinner { Id = WHEEL, A = new V2(12, 436), B = new V2(64, 436) });
            Add(new Circle(new V2(6, 592), 30), DRUM, Mat.Target, "drum");
            for (int i = 0; i < 3; i++) Add(new Seg(new V2(457.5, 536 + i * 32), new V2(457.5, 562 + i * 32), 3), KITE + i, Mat.Target, "kite");
            // 아래쪽: 슬링샷 · 안쪽 길 · 바깥 길
            for (int m = 0; m < 2; m++)
            {
                Func<double, double> X = x => m == 0 ? x : MX - x;
                Line(Mat.Wall, "rail", 2, X(47), 748, X(47), 848, X(134), 897.5); Post(X(47), 746, 3);
                Line(Mat.Rubber, "rubber", 3, X(90.3), 744, X(90.3), 826, X(132), 852); Post(X(90.3), 744, 5); Post(X(90.3), 826, 5); Post(X(132), 852, 5);
                var k = Add(new Seg(new V2(X(94.8), 752), new V2(X(131.5), 842), 3.5), SLING + m, Mat.Rubber, "sling"); k.Kick = 1050; k.KickMin = 110;
            }
            double rest = 28 * PI / 180, up = -25 * PI / 180;
            W.Flips.Add(new Flipper(new V2(144, 915), 78, 10, 5.5, rest, up) { Index = 0 });
            W.Flips.Add(new Flipper(new V2(MX - 144, 915), 78, 10, 5.5, PI - rest, PI - up) { Index = 1 });
            // 감지선
            for (int i = 0; i < 3; i++) Sens(TOP + i, 160 + i * 51, 108, 211 + i * 51, 108);
            Sens(LOW, 12, 790, 47, 790); Sens(LOW + 1, 47, 800, 90, 800); Sens(LOW + 2, MX - 90, 800, MX - 47, 800); Sens(LOW + 3, MX - 47, 790, MX - 12, 790);
            Sens(ORBL, 12, 400, 66, 400); Sens(ORBR, 408, 400, 462, 400); Sens(ALLEY, 268, 420, 331, 420); Sens(EXIT, 440, 40, 440, 160);
            // 불빛
            AddLight("orbl", 39, 520, Sh.Arrow, 17, Amber, 0); AddLight("rampl", 109, 500, Sh.Arrow, 17, Amber, -10); AddLight("drops", 178, 480, Sh.Arrow, 13, Amber, -8); AddLight("well", 243, 474, Sh.Arrow, 17, Green, 0);
            AddLight("alley", 298, 492, Sh.Arrow, 17, Amber, 3); AddLight("rampr", 366, 500, Sh.Arrow, 17, Amber, 10); AddLight("orbr", 434, 520, Sh.Arrow, 17, Amber, 0);
            AddLight("drum", 62, 612, Sh.Arrow, 13, Amber, -80); AddLight("kites", 424, 580, Sh.Arrow, 13, Amber, 80);
            for (int i = 0; i < 3; i++) AddLight(TopKey[i], 185.5 + i * 51, 70, i == 0 ? Sh.Sun : i == 1 ? Sh.Moon : Sh.Star, 13, White);
            string[] lk = { "복", "이", "온", "다" }, le = { "L", "U", "C", "K" }; double[] lx = { 29, 68.5, MX - 68.5, MX - 29 };
            for (int i = 0; i < 4; i++) AddLight("low" + i, lx[i], i == 0 || i == 3 ? 822 : 828, Sh.Circle, 11, Pink, 0, lk[i], le[i]);
            string[] dk = { "등", "불", "장", "터" }, de = { "L", "A", "M", "P" };
            for (int i = 0; i < 4; i++) { V2 c = d0 + du * (i + 0.5); AddLight("drop" + i, c.X + 3.5, c.Y + 13, Sh.Bar, 7, Amber, -10); }
            for (int i = 0; i < 3; i++) AddLight("kite" + i, 440, 549 + i * 32, Sh.Diamond, 8, Blue);
            // 가게 다섯 (가운데 부채꼴) + 큰잔치
            for (int i = 0; i < 5; i++) { double a = (-90 + (i - 2) * 33) * PI / 180; AddLight("stall" + i, 237 + Math.Cos(a) * 92, 700 + Math.Sin(a) * 92, Sh.Lantern, 19, Amber, 0, new[] { "호떡", "연", "탈", "떡메", "등" }[i], new[] { "CAKE", "KITE", "MASK", "RICE", "LAMP" }[i]); }
            AddLight("feast", 237, 690, Sh.Star, 30, Red, 0, "큰잔치", "FEAST");
            AddLight("lock", 243, 520, Sh.Circle, 11, Green, 0, "불꽃", "LOCK"); AddLight("extra", 298, 528, Sh.Circle, 11, Blue, 0, "한 번 더", "EXTRA");
            AddLight("save", 237, 868, Sh.Circle, 14, Red, 0, "공 살리기", "BALL SAVE");
            for (int i = 0; i < 4; i++) AddLight("mult" + i, 192 + i * 30, 780, Sh.Circle, 10, Violet, 0, "×" + (i + 2), "×" + (i + 2));
            AddLight("spin", 39, 480, Sh.Diamond, 9, Blue);
            // 장식 판
            Plate(24, 3, 0x7A2B24, "sling", 92, 748, 92, 826, 131, 852); Plate(24, 3, 0x7A2B24, "sling", MX - 92, 748, MX - 92, 826, MX - 131, 852);
        }
        static double[] P(double x, double y, double z) => new[] { x, y, z };

        // ───────────────────────── 진행 ─────────────────────────
        public override void StartBall(bool newBall)
        {
            var t = s; _held = null; _after = null; _hold = 0; _launched = false; _skillMs = 0; _secretMs = 0; _combo = 0; _comboMs = 0; _drumRun = 0; _multiEnd = 0; _dropReset = 0;
            t.Multi = false; t.Super = false; if (t.Wizard) EndWizard(); t.SpinMs = 0; if (newBall) { t.RampsBall = 0; _moonDone = false; }
            if (G.Mode == Mode.Relay) t.Drop = new bool[4];
            t.Mission = t.Mission >= 0 && t.MissionMs <= 0 ? -1 : t.Mission; _skill = W.Rnd.Int(3); ResetDrops();
            for (int i = 0; i < 4; i++) if (t.Drop[i]) _drop[i].On = false;
        }
        void ResetDrops() { for (int i = 0; i < 4; i++) _drop[i].On = true; }
        public bool DropDown(int i) => !_drop[i].On;
        public override void OnTilt() { if (_held != null) Release(); s.Mission = -1; _after = null; }

        void Award(long pts, V2 p) { if (G.Mode == Mode.Relay) return; G.Add(pts); G.Cue("pts", p, G.Shown(pts)); }

        /// <summary>과녁 잇기에서는 가게 · 불꽃놀이 같은 규칙을 모두 쉬고 과녁만 봄</summary>
        void RelayEvent(ref Event e)
        {
            var t = s; switch (e.E)
            {
                case Ev.Launch: _launched = true; _skillMs = 9000; break;
                case Ev.Cross: if (e.Id == EXIT) { G.LeftLane(); break; } if (e.Id >= TOP && e.Id < TOP + 3) { L(TopKey[e.Id - TOP]).FlashT = 400; G.Cue("lane", e.P, e.Id - TOP); } else if (e.Id >= LOW && e.Id < LOW + 4) { if (e.Dir > 0) { L("low" + (e.Id - LOW)).FlashT = 400; G.Cue("inlane", e.P, e.Id - LOW); } } else if (e.Dir < 0) { int i = e.Id == ORBL ? 0 : e.Id == ORBR ? 4 : e.Id == ALLEY ? 2 : -1; if (i >= 0 && !(i != 2 && _launched && _skillMs > 7000)) RelayShot(i, e.P); } break;
                case Ev.RampOut: RelayShot(e.Id == RAMPL ? 1 : 3, e.P); G.Cue("rampdone", e.P, e.Id == RAMPL ? 1 : 3); break; case Ev.RampIn: G.Cue("ramp", e.P, e.Speed); break; case Ev.RampBack: G.Cue("rampback", e.P); break; case Ev.Spin: G.Cue("spin", e.P, 0); break;
                case Ev.HoleIn: { int uid = e.Ball; Ball b = W.Balls.Find(x => x.Uid == uid); G.Cue("well", b.P); if (_held != null) { W.Eject(b, WellOut, new V2(70, 760)); break; } _held = b; _hold = 500; _after = null; L("well").FlashT = 500; G.RelayHit(5, b.P); break; }
                case Ev.Hit:
                    if (e.Id >= BUMP && e.Id < BUMP + 3) { int id = e.Id; G.Count("bumpers"); G.Cue("bumper", W.Cols.Find(c => c.Id == id) is Circle q ? q.C : e.P, id - BUMP); } else if (e.Id == SLING || e.Id == SLING + 1) { if (e.Speed > 110) G.Cue("sling", e.P, e.Id - SLING); }
                    else if (e.Id >= DROP && e.Id < DROP + 4) { int i = e.Id - DROP; if (!_drop[i].On) break; _drop[i].On = false; t.Drop[i] = true; G.Cue("drop", e.P, i); G.RelayHit(8, e.P); if (DropCount == 4) { _dropReset = 900; G.Cue("bank", e.P); } } else if (e.Id >= KITE && e.Id < KITE + 3) { L("kite" + (e.Id - KITE)).FlashT = 400; G.Cue("kite", e.P, e.Id - KITE); G.RelayHit(7, e.P); } else if (e.Id == DRUM && e.Speed > 90) { G.Cue("drum", e.P, 1); G.RelayHit(6, e.P); } break;
            }
        }
        void RelayShot(int i, V2 p) { L(Shots[i]).FlashT = 600; G.Count("shots"); if (i == 1 || i == 3) G.Count("ramps"); else G.Cue("orbit", p, i); G.RelayHit(i, p); }

        public override void OnEvent(ref Event e)
        {
            if (G.Mode == Mode.Relay) { RelayEvent(ref e); return; }
            var t = s;
            switch (e.E)
            {
                case Ev.Launch: _launched = true; _skillMs = 9000; break;
                case Ev.Cross:
                    if (e.Id == EXIT) { G.LeftLane(); break; }
                    if (e.Id >= TOP && e.Id < TOP + 3) TopLane(e.Id - TOP, e.P);
                    else if (e.Id >= LOW && e.Id < LOW + 4) { if (e.Dir > 0) LowLane(e.Id - LOW, e.P); }
                    else if (e.Dir < 0) { if (e.Id == ORBL) Shot(0, e.P); else if (e.Id == ORBR) Shot(4, e.P); else if (e.Id == ALLEY) Shot(2, e.P); }
                    break;
                case Ev.RampOut: Shot(e.Id == RAMPL ? 1 : 3, e.P); break;
                case Ev.RampIn: G.Cue("ramp", e.P, e.Speed); break;
                case Ev.RampBack: G.Cue("rampback", e.P); break;
                case Ev.Spin: Spin(e.P); break;
                case Ev.HoleIn: Well(e.Ball); break;
                case Ev.Hit:
                    if (e.Id >= BUMP && e.Id < BUMP + 3) Bumper(e.Id - BUMP, e.P);
                    else if (e.Id == SLING || e.Id == SLING + 1) { if (e.Speed > 110) { G.Cue("sling", e.P, e.Id - SLING); G.Add(110); } }
                    else if (e.Id >= DROP && e.Id < DROP + 4) Drop(e.Id - DROP, e.P);
                    else if (e.Id >= KITE && e.Id < KITE + 3) Kite(e.Id - KITE, e.P);
                    else if (e.Id == DRUM && e.Speed > 90) Drum(e.P);
                    break;
            }
        }

        void TopLane(int i, V2 p)
        {
            var t = s; L(TopKey[i]).FlashT = 500;
            if (_skillMs > 0 && _launched)
            {
                _skillMs = 0;
                if (i == _skill) { long v = 25000L * Math.Min(5, 1 + G.Tal("skill")); G.Count("skill"); Award(v, p); G.Cue("skill", p); G.Say("기술 발사!", "SKILL SHOT!", 1800, 4, "+" + N(v), "+" + N(v), true); }
            }
            G.Cue("lane", p, i); Award(500, p);
            if (!t.Top[i]) { t.Top[i] = true; if (t.Top[0] && t.Top[1] && t.Top[2]) { t.Top = new bool[3]; if (t.Mult < 5) { t.Mult++; G.Say("보너스 ×" + t.Mult, "BONUS ×" + t.Mult, 1500, 3); } else { Award(20000, p); G.Say("해 달 별 완성", "SKY COMPLETE", 1500, 3, "+20,000", "+20,000"); } G.Cue("complete", p); } }
        }
        void LowLane(int i, V2 p)
        {
            var t = s; L("low" + i).FlashT = 400; Award(i == 0 || i == 3 ? 5000 : 800, p); G.Cue("inlane", p, i);
            if (t.Low[i]) return; t.Low[i] = true;
            if (t.Low[0] && t.Low[1] && t.Low[2] && t.Low[3]) { t.Low = new bool[4]; G.Save(15000); Award(10000, p); G.Cue("complete", p); G.Say("복이 온다!", "LUCKY!", 1800, 4, "공 살리기 15초", "Ball save for 15 seconds"); }
        }
        void Rotate(bool[] a, int d) { int n = a.Length; var c = (bool[])a.Clone(); for (int i = 0; i < n; i++) a[((i + d) % n + n) % n] = c[i]; }

        void Bumper(int i, V2 p)
        {
            var t = s; t.Bumps++; G.Count("bumpers"); G.Cue("bumper", W.Cols.Find(c => c.Id == BUMP + i) is Circle q ? q.C : p, i); Award(300 + Math.Min(20, t.Bumps / 10) * 50, p);
            if (t.Mission == 0 && t.Stage == 0) { t.Got++; t.MissionPts += 1000; G.Add(1000); G.Cue("tickup", p); if (t.Got >= t.Need) Next2("노릇노릇 익었다!", "GOLDEN BROWN!", "경사로로 손님에게 배달", "Serve it over a ramp", 1, 30000); }
            else if (t.Mission < 0 && !t.Wizard && t.Bumps % 3 == 0) StepNext();
        }
        void StepNext() { var t = s; for (int k = 1; k <= 5; k++) { int j = (t.Next + k) % 5; if (!t.Played[j]) { t.Next = j; return; } } }

        void Drop(int i, V2 p)
        {
            var t = s; if (!_drop[i].On) return; _drop[i].On = false; t.Drop[i] = true; G.Cue("drop", p, i); Award(1000, p);
            for (int k = 0; k < 4; k++) if (!t.Drop[k]) return;
            _dropReset = 900; t.Banks++; Award(10000, p); G.Cue("bank", p);
            if (t.LockLit < 3 - t.Locks && !t.Multi && !t.Wizard) { t.LockLit = t.MultiCount == 0 ? 3 - t.Locks : t.LockLit + 1; G.Say("불꽃 준비!", "LOCK IS LIT!", 1900, 4, "우물에 공을 넣으세요", "Shoot the well"); }
            else { t.JackBase += 5000; G.Say("등 불 장 터", "L A M P", 1500, 3, "잭팟 +5,000", "Jackpot +5,000"); }
        }
        void Kite(int i, V2 p)
        {
            var t = s; G.Cue("kite", p, i); Award(750, p); L("kite" + i).FlashT = 400;
            if (t.Mission == 1 && t.Stage == 0) { if (!t.Kite[i]) { t.Kite[i] = true; t.Got++; t.MissionPts += 3000; G.Add(3000); if (t.Got >= t.Need) { t.Kite = new bool[3]; Next2("연이 떴다!", "KITES ARE UP!", "바람개비를 돌려 높이 띄우세요", "Spin the pinwheel to climb", 30, 40000); } } return; }
            if (!t.Kite[i]) { t.Kite[i] = true; if (t.Kite[0] && t.Kite[1] && t.Kite[2]) { t.Kite = new bool[3]; t.SpinMs = 25000; Award(8000, p); G.Cue("complete", p); G.Say("바람이 분다", "THE WIND RISES", 1700, 3, "25초 동안 바람개비 ×5", "Pinwheel ×5 for 25 seconds"); } }
        }
        void Drum(V2 p)
        {
            var t = s; t.Drums++; G.Count("drums"); G.Cue("drum", p, t.Drums); Award(1500, p);
            if (t.Wizard) { Jackpot(p, true); return; }
            if (t.Mission == 3) { t.Got++; long v = 6000L * t.Got; t.MissionPts += v; G.Add(v); G.Say("쿵!", "THUMP!", 900, 3, t.Got + " / " + t.Need, t.Got + " / " + t.Need); if (t.Got >= t.Need) Complete(); return; }
            // 숨은 요소 1: 달만 켜 둔 채 큰북 → 달토끼
            if (t.Top[1] && !t.Top[0] && !t.Top[2] && !_moonDone) { _moonDone = true; Award(77700, p); G.Secrets.Add("rabbit"); G.Cue("secret", p); G.Say("달토끼!", "MOON RABBIT!", 2600, 6, "달밤의 북소리 +77,700", "A drum under the moon +77,700", true); return; }
            // 숨은 요소 2: 큰북을 8초 간격 안에 네 번 이어서 → 도깨비 (20초 동안 점수 두 배)
            if (_drumMs > 0) _drumRun++; else _drumRun = 1; _drumMs = 8000;
            if (_drumRun >= 4) { _drumRun = 0; G.DoubleMs = 20000; G.Secrets.Add("goblin"); G.Cue("secret", p); G.Say("도깨비가 왔다!", "THE GOBLIN IS HERE!", 2600, 6, "20초 동안 모든 점수 두 배", "Everything counts double for 20 s", true); }
        }
        void Spin(V2 p)
        {
            var t = s; long v = t.SpinMs > 0 ? 1000 : 200; G.Cue("spin", p, t.SpinMs > 0 ? 1 : 0); G.Count("spins"); L("spin").FlashT = 80;
            if (t.Mission == 1 && t.Stage == 1) { t.Got++; v += 800; t.MissionPts += v; if (t.Got >= t.Need) { G.Add(v); Complete(); return; } }
            G.Add(v);
        }

        /// <summary>다섯 갈래 길 중 하나를 통과 (0 왼쪽 궤도 · 1 왼쪽 경사로 · 2 골목 · 3 오른쪽 경사로 · 4 오른쪽 궤도)</summary>
        void Shot(int i, V2 p)
        {
            var t = s; L(Shots[i]).FlashT = 600; bool plunge = _launched && _skillMs > 7000 && (i == 0 || i == 4);
            if (plunge) return;
            if (_secretMs > 0 && i == 2) { _secretMs = 0; Award(150000, p); G.Secrets.Add("backdoor"); G.Cue("secret", p); G.Say("비밀 뒷문!", "SECRET BACK DOOR!", 2600, 6, "+150,000", "+150,000", true); }
            G.Count("shots"); bool ramp = i == 1 || i == 3;
            long v = ramp ? 2500 : i == 2 ? 1500 : 2000;
            // 콤보: 4초 안에 다른 길
            if (_comboMs > 0 && _lastShot != i) { _combo++; long c = 2500L * _combo * Math.Min(_combo, 6); Award(c, p); G.Cue("combo", p, _combo); G.Say("콤보 ×" + (_combo + 1), "COMBO ×" + (_combo + 1), 1200, 2, "+" + N(c), "+" + N(c)); int best = G.Tal("combo"); if (_combo + 1 > best) G.Tally["combo"] = _combo + 1; }
            else _combo = 0;
            _comboMs = 4500; _lastShot = i; Award(v, p); if (!ramp) G.Cue("orbit", p, i);
            if (ramp)
            {
                G.Cue("rampdone", p, i); t.Ramps++; t.RampsBall++; G.Count("ramps");
                if (t.Ramps >= t.RampGoal && !t.ExtraLit) { t.RampGoal += 16; t.ExtraLit = true; G.Cue("complete", p); G.Say("골목에 보너스 공!", "EXTRA BALL IS LIT!", 2200, 5, "골목을 지나면 한 번 더", "Shoot the alley"); }
            }
            if (i == 2 && t.ExtraLit) { t.ExtraLit = false; if (G.Mode == Mode.Normal) { G.P.Extra++; G.Count("extras"); G.Say("보너스 공!", "EXTRA BALL!", 2400, 7, "한 번 더 칠 수 있습니다", "You will shoot again", true); } else { Award(100000, p); G.Say("+100,000", "+100,000", 1800, 5); } G.Cue("extra", p); }
            if (t.Wizard) { Jackpot(p, true); return; }
            if (t.Multi && ramp && !t.Super) { Jackpot(p, false); }
            switch (t.Mission)
            {
                case 0: if (t.Stage == 1 && ramp) Complete(); return;
                case 1: if (t.Stage == 1 && i == 4) { t.Got = Math.Min(t.Need - 1, t.Got + 8); G.Say("맞바람!", "TAIL WIND!", 1000, 3, "+8", "+8"); } return;
                case 2: if (ramp && (i == 1) == (t.Got % 2 == 0)) { t.Got++; long m = 8000L * t.Got; t.MissionPts += m; Award(m, p); G.Cue("tickup", p); if (t.Got >= t.Need) Complete(); else G.Say("얼쑤!", "OLE!", 1000, 3, t.Got % 2 == 0 ? "다음은 왼쪽 경사로" : "다음은 오른쪽 경사로", t.Got % 2 == 0 ? "Left ramp next" : "Right ramp next"); } return;
                case 4: if ((t.ShotBits & (1 << i)) == 0) { t.ShotBits |= 1 << i; t.Got++; t.MissionPts += 8000; Award(8000, p); G.Cue("tickup", p); if (t.Got >= t.Need) Complete(); else G.Say("등 하나 더", "ANOTHER LANTERN", 1000, 3, t.Got + " / 5", t.Got + " / 5"); } return;
            }
            if (t.Mission < 0 && !t.Open && (ramp || i == 2)) { t.Open = true; G.Cue("open", p); G.Say("장터가 열렸다", "THE MARKET IS OPEN", 1500, 3, "우물에서 가게를 시작", "Start a stall at the well"); }
        }

        void Jackpot(V2 p, bool wiz)
        {
            var t = s;
            if (wiz) { int d = 0; foreach (bool b in t.Done) if (b) d++; long v = 30000L + 10000L * d; t.WizardPts += G.Shown(v); Award(v, p); G.Cue("jackpot", p); G.Say("잔치 잭팟!", "FEAST JACKPOT!", 1200, 5, "+" + N(v), "+" + N(v), true); return; }
            t.JackHits++; G.Count("jackpots"); Award(t.JackBase, p); G.Cue("jackpot", p); G.Say("잭팟!", "JACKPOT!", 1500, 5, "+" + N(t.JackBase), "+" + N(t.JackBase), true);
            if (t.JackHits % 4 == 0) { t.Super = true; G.Say("슈퍼 잭팟 준비!", "SUPER JACKPOT IS LIT!", 1900, 6, "우물에 넣으세요", "Shoot the well"); }
        }

        // ── 우물 ──
        void Well(int uid)
        {
            var t = s; Ball b = W.Balls.Find(x => x.Uid == uid); G.Cue("well", b.P);
            if (_held != null) { W.Eject(b, WellOut, new V2(70, 760)); return; }      // 이미 하나 들어 있으면 바로 내보냄
            _held = b; _hold = 700; _after = null; Award(1000, b.P);
            if (t.Super) { t.Super = false; long v = t.JackBase * 5; Award(v, b.P); G.Count("supers"); t.JackBase += 10000; _hold = 2200; G.Cue("super", b.P); G.Say("슈퍼 잭팟!!", "SUPER JACKPOT!!", 2200, 8, "+" + N(v), "+" + N(v), true); return; }
            if (t.Wizard) { Jackpot(b.P, true); return; }
            if (!t.Multi && t.LockLit > 0)
            {
                t.LockLit--; t.Locks++; Award(5000L * t.Locks, b.P); G.Cue("lock", b.P, t.Locks);
                if (t.Locks >= 3) { _hold = 2600; _after = StartMulti; G.Say("불꽃놀이!", "FIREWORKS!", 2600, 8, "공 셋 · 경사로가 잭팟", "Three balls · ramps are jackpots", true); }
                else
                {
                    G.Say("폭죽 " + t.Locks + "개", "ROCKET " + t.Locks, 1700, 5, "셋이 모이면 불꽃놀이", "Three start the fireworks"); _hold = 900;
                }
                return;
            }
            if (t.WizardReady && !t.Multi) { _hold = 3000; _after = StartWizard; G.Say("큰잔치!", "THE GRAND FEAST!", 3000, 9, "모든 길이 잭팟", "Every shot is a jackpot", true); G.Cue("wizard", b.P); return; }
            if (t.Mission < 0 && t.Open) { _hold = 2300; int m = t.Next; _after = () => { }; StartMission(m); return; }
            // 우물 소원
            _hold = 1100;
            switch (W.Rnd.Int(4))
            {
                case 0: Award(8000, b.P); G.Say("우물 소원", "WISHING WELL", 1300, 3, "+8,000", "+8,000"); break;
                case 1: G.Save(10000); G.Say("우물 소원", "WISHING WELL", 1300, 3, "공 살리기 10초", "Ball save for 10 s"); break;
                case 2: t.JackBase += 5000; G.Say("우물 소원", "WISHING WELL", 1300, 3, "잭팟 +5,000", "Jackpot +5,000"); break;
                default: t.SpinMs = 20000; G.Say("우물 소원", "WISHING WELL", 1300, 3, "바람개비 ×5", "Pinwheel ×5"); break;
            }
        }
        static readonly V2 WellOut = new V2(242.5, 424);
        void Release()
        {
            var b = _held; _held = null; if (b == null || !W.Balls.Contains(b)) return;
            W.Eject(b, WellOut, new V2(W.Rnd.Range(55, 85), W.Rnd.Range(740, 780))); G.Cue("eject", b.P);
        }

        void StartMission(int m)
        {
            var t = s; t.Mission = m; t.Played[m] = true; t.Open = false; t.Stage = 0; t.Got = 0; t.ShotBits = 0; t.MissionPts = 0; t.Kite = new bool[3]; G.Count("missions");
            t.Need = new[] { 12, 3, 4, 5, 5 }[m]; t.MissionMs = t.MissionMax = new[] { 50000, 45000, 60000, 50000, 75000 }[m];
            string[] ko = { "범퍼 등불로 반죽을 굽자", "오른쪽 연 표적 셋을 맞히자", "왼쪽 · 오른쪽 경사로를 번갈아", "왼쪽 큰북을 다섯 번", "불 켜진 길 다섯 곳을 모두" }, en = { "Bake on the lantern bumpers", "Hit the three kite targets", "Alternate left and right ramps", "Hit the big drum five times", "Shoot all five lit lanes" };
            G.Say(Stall[m].Ko, Stall[m].En, 2600, 6, ko[m], en[m]); G.Cue("mission", _held.P, m); StepNext();
        }
        void Next2(string ko, string en, string ko2, string en2, int need, int ms) { var t = s; t.Stage = 1; t.Got = 0; t.Need = need; t.MissionMs = t.MissionMax = Math.Max(t.MissionMs, ms); G.Say(ko, en, 2000, 5, ko2, en2); G.Cue("stage"); }
        void Complete()
        {
            var t = s; int m = t.Mission; if (m < 0) return; long v = StallAward[m] * t.Level; t.Done[m] = true; t.Mission = -1; Award(v, new V2(237, 600)); G.Count("completed"); if (G.Mode == Mode.Timed) G.TimeLeft += 15000;
            G.Cue("missiondone", new V2(237, 600), m); G.Say(Stall[m].Ko + " 성공!", Stall[m].En.ToUpperInvariant() + " DONE!", 2600, 7, "+" + N(v) + (G.Mode == Mode.Timed ? " · +15초" : ""), "+" + N(v) + (G.Mode == Mode.Timed ? " · +15 s" : ""), true); AfterMission();
        }
        void AfterMission()
        {
            var t = s; bool all = true; foreach (bool b in t.Played) if (!b) all = false; t.Kite = new bool[3];
            if (all) { t.WizardReady = true; t.Open = false; } else if (t.Played[t.Next]) StepNext();
        }
        void StartMulti()
        {
            var t = s; t.Multi = true; t.MultiCount++; t.Locks = 0; t.LockLit = 0; t.JackHits = 0; t.Super = false; _multiEnd = 0; G.Count("multiballs"); G.Serve(2); G.Save(15000); G.Cue("multi");
        }
        void StartWizard() { var t = s; t.Wizard = true; t.WizardReady = false; t.WizardPts = 0; t.Mission = -1; G.Count("feasts"); G.Serve(3); G.Save(40000); G.Cue("multi"); }
        void EndWizard()
        {
            var t = s; t.Wizard = false; t.Played = new bool[5]; t.Done = new bool[5]; t.Level++; t.Open = true; t.Next = W.Rnd.Int(5);
            G.Say("큰잔치 끝", "THE FEAST ENDS", 3000, 7, "잔치 점수 " + N(t.WizardPts), "Feast total " + N(t.WizardPts)); G.Cue("multiend");
        }

        public override void OnTick()
        {
            var t = s; Btn b = G.Held; if (_skillMs > 0) _skillMs--;
            if (_comboMs > 0 && --_comboMs == 0) _combo = 0; if (_drumMs > 0) _drumMs--; if (_secretMs > 0) _secretMs--; if (t.SpinMs > 0) t.SpinMs--;
            foreach (var l in Lights) if (l.FlashT > 0) l.FlashT--;
            // 플리퍼로 불 옮기기
            bool dl = (b & Btn.Left) != 0 && !_pl, dr = (b & Btn.Right) != 0 && !_pr; _pl = (b & Btn.Left) != 0; _pr = (b & Btn.Right) != 0;
            if (dl) { Rotate(t.Top, -1); Rotate(t.Low, -1); if (!_launched) _skill = (_skill + 2) % 3; } if (dr) { Rotate(t.Top, 1); Rotate(t.Low, 1); if (!_launched) _skill = (_skill + 1) % 3; }
            // 끝까지 쏜 공이 왼쪽 궤도로 내려오면 잠깐 숨은 뒷문이 열림 (숨은 요소 3)
            if (_launched && _skillMs > 0) foreach (var x in W.Balls) if (x.P.X < 66 && x.P.Y > 440 && x.P.Y < 470 && x.V.Y > 0 && x.St == BState.Free) { _skillMs = 0; _secretMs = 5000; }
            if (_dropReset > 0 && --_dropReset == 0)
            {
                bool clear = true; foreach (var x in W.Balls) if (x.St == BState.Free && x.P.X > 110 && x.P.X < 230 && x.P.Y > 405 && x.P.Y < 475) clear = false;
                if (clear) { ResetDrops(); t.Drop = new bool[4]; G.Cue("dropreset", new V2(170, 445)); } else _dropReset = 120;
            }
            if (_held != null && --_hold <= 0) { var a = _after; _after = null; Release(); a?.Invoke(); }
            if (t.Mission >= 0 && _held == null && InPlay)
            {
                t.MissionMs--; if (t.MissionMs <= 10000 && t.MissionMs % 1000 == 0) G.Cue("tick");
                if (t.MissionMs <= 0) { int m = t.Mission; t.Mission = -1; G.Say("가게 문을 닫습니다", "THE STALL CLOSES", 2000, 4, Stall[m].Ko + " +" + N(t.MissionPts), Stall[m].En + " +" + N(t.MissionPts)); G.Cue("missionfail"); AfterMission(); }
            }
            if (t.Multi || t.Wizard)
            {
                if (W.Balls.Count + G.Auto <= 1 && _held == null) { if (++_multiEnd > 1500) { _multiEnd = 0; if (t.Wizard) EndWizard(); else { t.Multi = false; t.Super = false; G.Say("불꽃놀이 끝", "FIREWORKS OVER", 1800, 4); G.Cue("multiend"); } } }
                else _multiEnd = 0;
            }
        }
        bool _pl, _pr;
        bool InPlay { get { foreach (var b in W.Balls) if (b.St == BState.Ramp || (b.St == BState.Free && !(b.P.X > W.LaneX0 && b.P.Y > 300))) return true; return false; } }

        public override List<KeyValuePair<Txt, long>> Bonus(out int mult)
        {
            var t = s; mult = t.Mult; int d = 0; foreach (bool x in t.Done) if (x) d++;
            var r = new List<KeyValuePair<Txt, long>> { K("등불", "Lanterns", 50L * t.Bumps), K("경사로", "Ramps", 1500L * t.RampsBall), K("가게", "Stalls", 10000L * d) };
            return r;
        }
        static KeyValuePair<Txt, long> K(string ko, string en, long v) => new KeyValuePair<Txt, long>(new Txt(ko, en), v);
        public static string N(long v) => v.ToString("#,0", System.Globalization.CultureInfo.InvariantCulture);

        // ───────────────────────── 안내 · 불빛 ─────────────────────────
        public int MissionIndex => s.Mission; public int MissionLeft => s.MissionMs; public int MissionMax => s.MissionMax; public int MissionGot => s.Got; public int MissionNeed => s.Need;
        public bool IsPlayed(int i) => s.Played[i]; public bool IsDone(int i) => s.Done[i]; public int NextStall => s.Next; public bool StallOpen => s.Open; public bool Multi => s.Multi; public bool Wizard => s.Wizard; public bool WizardReady => s.WizardReady;
        public int Locks => s.Locks; public int LockLit => s.LockLit; public int BonusX => s.Mult; public long JackValue => s.JackBase; public bool SuperLit => s.Super; public int SkillLane => !_launched ? _skill : _skillMs > 0 ? _skill : -1; public bool Holding => _held != null; public int Ramps => s.Ramps; public int RampGoal => s.RampGoal; public bool ExtraLit => s.ExtraLit; public int SpinBoost => s.SpinMs; public int ComboLeft => _comboMs; public int Combo => _combo;
        public int DropCount { get { int n = 0; foreach (bool b in s.Drop) if (b) n++; return n; } }

        public override Txt Goal
        {
            get
            {
                var t = s;
                if (G.Mode == Mode.Relay && G.Phase != Phase.Ready) return new Txt("지금 과녁 · " + Relay.Names[G.Run.Target].Ko, "Target · " + Relay.Names[G.Run.Target].En);
                if (G.Phase == Phase.Ready && G.Mode == Mode.Relay) return new Txt("공을 쏘면 시계가 갑니다. 첫 과녁은 " + Relay.Names[G.Run.Target].Ko, "The clock starts when you launch. First target: " + Relay.Names[G.Run.Target].En);
                if (G.Phase == Phase.Ready) return new Txt("발사 키를 눌렀다 놓아 공을 쏘세요. 불 켜진 윗길에 넣으면 기술 발사!", "Hold and release the plunger. Land in the lit top lane for a skill shot!");
                if (t.Wizard) return new Txt("모든 길 · 큰북 · 우물이 잭팟!", "Every lane, the drum and the well are jackpots!");
                if (t.Super) return new Txt("가운데 우물에 넣어 슈퍼 잭팟!", "Shoot the center well for the super jackpot!");
                if (t.Multi) return new Txt("양쪽 경사로로 잭팟! " + (4 - t.JackHits % 4) + "번 더 맞히면 슈퍼 잭팟", "Shoot the ramps for jackpots! " + (4 - t.JackHits % 4) + " more for the super");
                switch (t.Mission)
                {
                    case 0: return t.Stage == 0 ? new Txt("골목으로 올라가 범퍼 등불을 맞히세요", "Go up the alley and hit the lantern bumpers") : new Txt("아무 경사로나 올라가 배달하세요", "Shoot either ramp to serve");
                    case 1: return t.Stage == 0 ? new Txt("오른쪽 벽의 연 표적을 모두 맞히세요", "Hit every kite target on the right wall") : new Txt("왼쪽 끝 길의 바람개비를 돌리세요", "Spin the pinwheel in the far left lane");
                    case 2: return t.Got % 2 == 0 ? new Txt("왼쪽 경사로로!", "Shoot the left ramp!") : new Txt("오른쪽 경사로로!", "Shoot the right ramp!");
                    case 3: return new Txt("왼쪽 벽의 큰북을 치세요", "Hit the big drum on the left wall");
                    case 4: return new Txt("화살표가 켜진 길을 모두 지나가세요", "Shoot every lane with a lit arrow");
                }
                if (t.LockLit > 0) return new Txt("가운데 우물에 공을 넣어 폭죽을 모으세요 (" + t.Locks + "/3)", "Shoot the center well to load rockets (" + t.Locks + "/3)");
                if (t.WizardReady) return new Txt("우물에 넣으면 큰잔치가 열립니다!", "Shoot the well to start the Grand Feast!");
                if (t.ExtraLit) return new Txt("가운데 오른쪽 골목을 지나면 보너스 공!", "Shoot the alley for an extra ball!");
                if (t.Open) return new Txt("가운데 우물에 넣어 '" + Stall[t.Next].Ko + "' 시작", "Shoot the center well to start " + Stall[t.Next].En);
                return new Txt("경사로나 골목을 지나면 장터가 다시 열립니다", "Shoot a ramp or the alley to reopen the market");
            }
        }

        void Set(string k, int st, uint col = 0) { var l = L(k); l.St = st; if (col != 0) l.Color = col; }
        public override void UpdateLights()
        {
            var t = s; foreach (var l in Lights) l.St = 0;
            bool over = G.Phase == Phase.Over || G.Tilted; if (over) return;
            if (G.Mode == Mode.Relay) { for (int i = 0; i < 4; i++) Set("drop" + i, t.Drop[i] ? 1 : 0); if (G.SaveMs > 0) Set("save", G.SaveMs < 3000 ? 3 : 1); Set(Relay.Keys[G.Run.Next], 1, White); Set(Relay.Keys[G.Run.Target], 3, G.Run.Left < 10000 ? Red : Green); return; }
            for (int i = 0; i < 3; i++) { Set(TopKey[i], t.Top[i] ? 1 : 0, White); if (SkillLane == i) Set(TopKey[i], 3, Green); Set("kite" + i, t.Kite[i] ? 1 : t.Mission == 1 && t.Stage == 0 ? 3 : 0); }
            for (int i = 0; i < 4; i++) { Set("low" + i, t.Low[i] ? 1 : 0); Set("drop" + i, t.Drop[i] ? 1 : 0); Set("mult" + i, t.Mult >= i + 2 ? 1 : 0); }
            for (int i = 0; i < 5; i++) Set("stall" + i, t.Mission == i ? 3 : t.Played[i] ? 1 : t.Next == i && t.Mission < 0 && t.Open ? 2 : 0, t.Done[i] ? Green : Amber);
            Set("feast", t.Wizard ? 3 : t.WizardReady ? 2 : 0); if (G.SaveMs > 0) Set("save", G.SaveMs < 3000 ? 3 : 1); if (G.P.Extra > 0) Set("extra", 1); if (t.ExtraLit) { Set("extra", 3); Set("alley", 2, Blue); }
            if (t.SpinMs > 0) { Set("spin", 3); }
            if (t.LockLit > 0) { Set("lock", 2); Set("well", 3, Green); } else if (t.Locks > 0) Set("lock", 1);
            if (t.Mission < 0 && !t.Multi && !t.Wizard) { if (t.Open && t.LockLit == 0) Set("well", 2, Amber); if (t.WizardReady && t.LockLit == 0) Set("well", 3, Red); if (!t.Open && !t.WizardReady) { Set("rampl", 2, Amber); Set("rampr", 2, Amber); if (!t.ExtraLit) Set("alley", 2, Amber); } }
            if (t.LockLit == 0 && !t.Multi && !t.Wizard && DropCount < 4 && _dropReset == 0) Set("drops", 2, Amber);
            switch (t.Mission)
            {
                case 0: if (t.Stage == 0) Set("alley", 3, Amber); else { Set("rampl", 3, Amber); Set("rampr", 3, Amber); } break;
                case 1: if (t.Stage == 0) Set("kites", 3, Blue); else { Set("orbl", 3, Blue); Set("orbr", 2, Blue); } break;
                case 2: Set(t.Got % 2 == 0 ? "rampl" : "rampr", 3, Pink); break;
                case 3: Set("drum", 3, Red); break;
                case 4: for (int i = 0; i < 5; i++) if ((t.ShotBits & (1 << i)) == 0) Set(Shots[i], 3, Amber); break;
            }
            if (t.Multi) { if (t.Super) Set("well", 3, Red); else { Set("rampl", 3, Red); Set("rampr", 3, Red); } }
            if (t.Wizard) { foreach (var k in Shots) Set(k, 3, Red); Set("drum", 3, Red); Set("well", 3, Red); }
            if (_comboMs > 0 && t.Mission < 0 && !t.Multi && !t.Wizard) { if (_lastShot == 1 && L("rampr").St == 0) Set("rampr", 2, White); if (_lastShot == 3 && L("rampl").St == 0) Set("rampl", 2, White); }
        }
    }
}
