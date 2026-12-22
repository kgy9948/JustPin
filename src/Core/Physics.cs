// 핀볼 물리 (화면과 분리). 단위: mm · 초. x = 오른쪽, y = 플레이어 쪽(아래).
//  - 1ms 고정 간격. 간격 안에서는 연속 충돌 검사(가장 먼저 부딪히는 순간을 찾아 거기까지만 움직임)라서 아무리 빨라도 벽을 뚫지 않는다.
//  - 공은 3차원 회전(wx, wy, wz)을 가진 구. 바닥 마찰로 미끄러지다 구르고, 벽 · 고무 · 플리퍼에서 마찰로 회전을 주고받는다.
//  - 경사로는 높이가 있는 길(선)을 따라 도는 1차원 운동: 힘이 모자라면 입구로 되돌아 나온다. 어디에도 끼지 않는다.
//  - 난수는 시드가 정해진 자체 난수만 사용 → 같은 시드 · 같은 입력이면 항상 같은 결과.
using System;
using System.Collections.Generic;

namespace PinbNow.Core
{
    public struct V2
    {
        public double X, Y;
        public V2(double x, double y) { X = x; Y = y; }
        public static V2 operator +(V2 a, V2 b) => new V2(a.X + b.X, a.Y + b.Y);
        public static V2 operator -(V2 a, V2 b) => new V2(a.X - b.X, a.Y - b.Y);
        public static V2 operator *(V2 a, double k) => new V2(a.X * k, a.Y * k);
        public double Dot(V2 b) => X * b.X + Y * b.Y;
        public double Cross(V2 b) => X * b.Y - Y * b.X;
        public double Len => Math.Sqrt(X * X + Y * Y);
        public double Len2 => X * X + Y * Y;
        public V2 Perp => new V2(-Y, X);
        public V2 Norm { get { double l = Len; return l > 1e-12 ? new V2(X / l, Y / l) : new V2(0, -1); } }
        public static V2 Polar(double a, double r) => new V2(Math.Cos(a) * r, Math.Sin(a) * r);
        public override string ToString() => X.ToString("0.0") + "," + Y.ToString("0.0");
    }

    /// <summary>시드로 정해지는 난수 (xorshift). 어디서나 같은 순서</summary>
    public sealed class Rng
    {
        ulong _s;
        public Rng(ulong seed) { _s = seed * 0x9E3779B97F4A7C15UL + 0x1234567; if (_s == 0) _s = 1; Next(); Next(); }
        public ulong State => _s;
        public ulong Next() { _s ^= _s << 13; _s ^= _s >> 7; _s ^= _s << 17; return _s; }
        public double D() => (Next() >> 11) * (1.0 / 9007199254740992.0);
        public double Range(double a, double b) => a + (b - a) * D();
        public int Int(int n) => (int)(Next() % (ulong)n);
    }

    public sealed class Mat
    {
        public double E, Fall, Mu;
        public Mat(double e, double fall, double mu) { E = e; Fall = fall; Mu = mu; }
        public double Rest(double vn)
        {
            if (vn < 25) return 0;                      // 아주 느리면 튀지 않고 붙어서 구름
            double e = E / (1 + Fall * vn / 1000);
            return vn < 90 ? e * (vn - 25) / 65 : e;
        }
        public static readonly Mat Wall = new Mat(0.42, 0.10, 0.12), Rubber = new Mat(0.80, 0.18, 0.45), Post = new Mat(0.72, 0.18, 0.40),
            Target = new Mat(0.45, 0.15, 0.25), Flip = new Mat(0.74, 0.30, 0.55), Soft = new Mat(0.12, 0.05, 0.3), Gate = new Mat(0.2, 0.1, 0.1);
    }

    public abstract class Collider
    {
        public int Id;                  // 0 = 알림 없는 벽
        public Mat M = Mat.Wall;
        public bool On = true;
        public double Rad;              // 두께(반지름)
        public double Kick, KickMin = 60;   // 부딪히면 이 속도로 튕겨 냄 (범퍼 · 슬링샷)
        public bool OneWay;             // 한쪽에서만 막음: 공이 Pass 방향으로 갈 때는 통과
        public V2 Pass;
        public string Look;             // 그리는 쪽에서 쓰는 이름
        public double X0, Y0, X1, Y1;   // 범위 (두께 포함)
        /// <summary>공 중심 p 가 속도 v 로 움직일 때 dt 안에 닿는 시각 (없으면 +∞). n = 표면에서 공 쪽</summary>
        public abstract double Toi(V2 p, V2 v, double r, double dt, out V2 n);
        /// <summary>표면까지 거리 (음수 = 겹침)</summary>
        public abstract double Dist(V2 p, double r, out V2 n);

        protected const double Inf = double.PositiveInfinity;
        internal static double CircleToi(V2 p, V2 v, V2 c, double rho, double dt, out V2 n)
        {
            V2 d = p - c; n = default(V2);
            double b = d.Dot(v); if (b >= 0) return Inf;
            double cc = d.Len2 - rho * rho;
            if (cc <= 0) { n = d.Norm; return 0; }
            double a = v.Len2, disc = b * b - a * cc;
            if (disc < 0) return Inf;
            double t = cc / (-b + Math.Sqrt(disc));
            if (t > dt) return Inf;
            n = (d + v * t).Norm; return t;
        }
    }

    public sealed class Seg : Collider
    {
        public V2 A, B; readonly V2 _u, _n; readonly double _len;
        public Seg(V2 a, V2 b, double rad)
        {
            A = a; B = b; Rad = rad; var d = b - a; _len = d.Len; _u = d * (1 / _len); _n = _u.Perp;
            X0 = Math.Min(a.X, b.X) - rad; X1 = Math.Max(a.X, b.X) + rad; Y0 = Math.Min(a.Y, b.Y) - rad; Y1 = Math.Max(a.Y, b.Y) + rad;
        }
        public override double Toi(V2 p, V2 v, double r, double dt, out V2 n)
        {
            n = default(V2);
            if (OneWay && v.Dot(Pass) > 0) return Inf;
            double rho = r + Rad; V2 q = p - A; double d = q.Dot(_n), u = q.Dot(_u);
            if (OneWay && d * _n.Dot(Pass) < 0) return Inf;       // 아직 들어오는 쪽에 있음 → 막지 않음
            double s = d >= 0 ? 1 : -1, vn = v.Dot(_n) * s, best = Inf;
            if (vn < 0)
            {
                double t = (d * s - rho) / -vn; if (t < 0) t = 0;
                if (t <= dt) { double ut = u + v.Dot(_u) * t; if (ut >= 0 && ut <= _len) { n = _n * s; return t; } }
            }
            if (d * s < rho + 8)
            {
                V2 m; double t = CircleToi(p, v, A, rho, dt, out m); if (t < best && (u + v.Dot(_u) * t) <= 0) { best = t; n = m; }
                t = CircleToi(p, v, B, rho, dt, out m); if (t < best && (u + v.Dot(_u) * t) >= _len) { best = t; n = m; }
            }
            return best;
        }
        public override double Dist(V2 p, double r, out V2 n)
        {
            double u = Math.Max(0, Math.Min(_len, (p - A).Dot(_u))); V2 d = p - (A + _u * u); double l = d.Len;
            n = l > 1e-9 ? d * (1 / l) : _n; return l - r - Rad;
        }
    }

    public sealed class Circle : Collider
    {
        public V2 C;
        public Circle(V2 c, double rad) { C = c; Rad = rad; X0 = c.X - rad; X1 = c.X + rad; Y0 = c.Y - rad; Y1 = c.Y + rad; }
        public override double Toi(V2 p, V2 v, double r, double dt, out V2 n) => CircleToi(p, v, C, r + Rad, dt, out n);
        public override double Dist(V2 p, double r, out V2 n) { V2 d = p - C; n = d.Norm; return d.Len - r - Rad; }
    }

    /// <summary>원호 벽. A0 → A1 (라디안, 커지는 방향). 안쪽 · 바깥쪽 모두에서 막음</summary>
    public sealed class Arc : Collider
    {
        public V2 C; public double R, A0, A1;
        public Arc(V2 c, double radius, double a0, double a1, double rad)
        {
            C = c; R = radius; A0 = a0; A1 = a1; Rad = rad;
            X0 = Y0 = 1e9; X1 = Y1 = -1e9;
            for (int i = 0; i <= 64; i++) { V2 q = c + V2.Polar(a0 + (a1 - a0) * i / 64, radius); X0 = Math.Min(X0, q.X); X1 = Math.Max(X1, q.X); Y0 = Math.Min(Y0, q.Y); Y1 = Math.Max(Y1, q.Y); }
            X0 -= rad + 1; Y0 -= rad + 1; X1 += rad + 1; Y1 += rad + 1;
        }
        bool In(V2 d) { double a = Math.Atan2(d.Y, d.X) - A0; a -= Math.Floor(a / (2 * Math.PI)) * 2 * Math.PI; return a <= A1 - A0; }
        public override double Toi(V2 p, V2 v, double r, double dt, out V2 n)
        {
            V2 d = p - C; double l2 = d.Len2; n = default(V2);
            if (l2 >= R * R) { V2 m; double t = CircleToi(p, v, C, R + Rad + r, dt, out m); if (t <= dt && In(p + v * t - C)) { n = m; return t; } return Inf; }
            double rho = R - Rad - r, b = d.Dot(v), a = v.Len2, c = l2 - rho * rho;
            if (a < 1e-12) return Inf;
            double tt;
            if (c >= 0) { if (b <= 0) return Inf; tt = 0; }
            else { tt = (-b + Math.Sqrt(b * b - a * c)) / a; if (tt > dt) return Inf; }
            V2 q = d + v * tt; if (!In(q)) return Inf;
            n = q.Norm * -1; return tt;
        }
        public override double Dist(V2 p, double r, out V2 n)
        {
            V2 d = p - C; double l = d.Len;
            if (In(d)) { if (l < R) { n = d.Norm * -1; return R - Rad - r - l; } n = d.Norm; return l - R - Rad - r; }
            V2 e0 = p - (C + V2.Polar(A0, R)), e1 = p - (C + V2.Polar(A1, R)); V2 e = e0.Len2 < e1.Len2 ? e0 : e1; n = e.Norm; return e.Len - r - Rad;
        }
    }

    /// <summary>플리퍼: 굵기가 줄어드는 막대가 축을 중심으로 돈다</summary>
    public sealed class Flipper
    {
        public V2 P; public double L, R1, R2, Rest, Up;      // 각도(라디안): Rest = 쉴 때, Up = 올렸을 때
        public double Ang, W; public bool On; public int Index;
        public double Accel = 2600, MaxW = 36, RetAccel = 900, MaxRet = 20;
        readonly double _b, _a;
        public Flipper(V2 p, double l, double r1, double r2, double rest, double up) { P = p; L = l; R1 = r1; R2 = r2; Rest = rest; Up = up; Ang = rest; _b = (r1 - r2) / l; _a = Math.Sqrt(1 - _b * _b); }
        public double Swing => (Ang - Rest) / (Up - Rest);
        public V2 Tip => P + V2.Polar(Ang, L);
        /// <summary>이번 간격의 각속도를 정한다 (간격 동안 일정, 끝 각도를 넘지 않게)</summary>
        public void Plan(double dt)
        {
            double dir = Math.Sign(Up - Rest), w = W * dir;
            if (On) w = Math.Min(MaxW, Math.Max(w, 0) + Accel * dt); else w = Math.Max(-MaxRet, Math.Min(w, 0) - RetAccel * dt);
            double pos = (Ang - Rest) * dir, max = Math.Abs(Up - Rest), nx = pos + w * dt;
            if (nx > max) w = (max - pos) / dt; if (nx < 0) w = -pos / dt;
            W = w * dir;
        }
        public double Dist(V2 p, double ang, out V2 n)
        {
            V2 ax = V2.Polar(ang, 1), pe = ax.Perp, q = p - P; double u = q.Dot(ax), w = q.Dot(pe), s = w < 0 ? -1 : 1; w *= s;
            double k = -_b * w + _a * u;
            if (k < 0) { double l = q.Len; n = q.Norm; return l - R1; }
            if (k > _a * L) { V2 t = q - ax * L; n = t.Norm; return t.Len - R2; }
            n = pe * (_a * s) + ax * _b; return _a * w + _b * u - R1;
        }
        public double Toi(V2 p, V2 v, double r, double dt, out V2 n)
        {
            double t = 0, far = (p - P).Len; n = default(V2);
            if (far - L - R2 - r > (v.Len + 1) * dt + 1) return double.PositiveInfinity;
            double bound = v.Len + Math.Abs(W) * (L + R2 + r) + 1;
            for (int i = 0; i < 40; i++)
            {
                V2 q = p + v * t; double d = Dist(q, Ang + W * t, out n) - r;
                if (d < 1e-3)
                {
                    double vn = (v - SurfV(q, n, r)).Dot(n);
                    return vn < 0 ? t : double.PositiveInfinity;
                }
                t += d / bound; if (t > dt) return double.PositiveInfinity;
            }
            return t;
        }
        public V2 SurfV(V2 ball, V2 n, double r) { V2 c = ball - n * r - P; return c.Perp * W; }
        /// <summary>공이 플리퍼 위 어디쯤인지 (0 = 축, 1 = 끝)</summary>
        public double Along(V2 p) => (p - P).Dot(V2.Polar(Ang, 1)) / L;
    }

    /// <summary>경사로(높이가 있는 길). 점 사이를 부드럽게 이어 잘게 나눔</summary>
    public sealed class Ramp
    {
        public int Id; public string Look; public bool Wire;
        public double[] X, Y, Z, S; public double Length; public V2 MouthA, MouthB, MouthDir, ExitDir; public double ExitZ;
        public double MouthHalf;
        public Ramp(int id, double[][] pts, double half)
        {
            Id = id; MouthHalf = half; int n = pts.Length; var xs = new List<double>(); var ys = new List<double>(); var zs = new List<double>();
            for (int i = 0; i < n - 1; i++)
                for (int k = 0; k < 16; k++)
                {
                    double t = k / 16.0; double[] a = pts[Math.Max(0, i - 1)], b = pts[i], c = pts[i + 1], d = pts[Math.Min(n - 1, i + 2)];
                    xs.Add(Cat(a[0], b[0], c[0], d[0], t)); ys.Add(Cat(a[1], b[1], c[1], d[1], t)); zs.Add(Cat(a[2], b[2], c[2], d[2], t));
                }
            xs.Add(pts[n - 1][0]); ys.Add(pts[n - 1][1]); zs.Add(pts[n - 1][2]);
            X = xs.ToArray(); Y = ys.ToArray(); Z = zs.ToArray(); S = new double[X.Length];
            for (int i = 1; i < X.Length; i++) S[i] = S[i - 1] + Math.Sqrt((X[i] - X[i - 1]) * (X[i] - X[i - 1]) + (Y[i] - Y[i - 1]) * (Y[i] - Y[i - 1]) + (Z[i] - Z[i - 1]) * (Z[i] - Z[i - 1]));
            Length = S[S.Length - 1];
            MouthDir = new V2(X[1] - X[0], Y[1] - Y[0]).Norm; int e = X.Length - 1; ExitDir = new V2(X[e] - X[e - 1], Y[e] - Y[e - 1]).Norm; ExitZ = Z[e];
            V2 m = new V2(X[0], Y[0]); MouthA = m - MouthDir.Perp * half; MouthB = m + MouthDir.Perp * half;
        }
        static double Cat(double a, double b, double c, double d, double t) => 0.5 * (2 * b + (c - a) * t + (2 * a - 5 * b + 4 * c - d) * t * t + (3 * b - a - 3 * c + d) * t * t * t);
        public void At(double s, out double x, out double y, out double z, out double tx, out double ty, out double tz)
        {
            int lo = 0, hi = S.Length - 1; s = Math.Max(0, Math.Min(Length, s));
            while (hi - lo > 1) { int m = (lo + hi) / 2; if (S[m] <= s) lo = m; else hi = m; }
            double L = S[hi] - S[lo], f = L > 0 ? (s - S[lo]) / L : 0;
            x = X[lo] + (X[hi] - X[lo]) * f; y = Y[lo] + (Y[hi] - Y[lo]) * f; z = Z[lo] + (Z[hi] - Z[lo]) * f;
            tx = (X[hi] - X[lo]) / L; ty = (Y[hi] - Y[lo]) / L; tz = (Z[hi] - Z[lo]) / L;
        }
    }

    public enum BState { Free, Ramp, Hole, Lane }
    public sealed class Ball
    {
        public int Uid; public V2 P, V, Prev; public double Z, VZ, Wx, Wy, Wz; public BState St;
        public Ramp Rp; public double S, Sv, Off;      // 경사로: 거리 · 속도 · 입구에서 옆으로 벗어난 만큼
        public int Hole; public int HoldTick;
        public double Q0 = 1, Q1, Q2, Q3;              // 그림용 자세
        public int Still; public V2 StillAt;           // 멈춰 있는 시간(ms)
        internal double T; internal Collider HitC; internal Flipper HitF; internal V2 N; internal bool Dirty;
        public double Speed => St == BState.Ramp ? Math.Abs(Sv) : V.Len;
    }

    public enum Ev { Hit, Cross, Spin, HoleIn, RampIn, RampBack, RampOut, Drain, Launch, Clack, Flip, FlipHit, Wall, Landed }
    public struct Event { public Ev E; public int Id, Ball; public double Speed; public V2 P; public int Dir; }

    /// <summary>지나감 감지선. Dir = +1: a→b 를 왼쪽에서 오른쪽(법선 방향)으로</summary>
    public sealed class Sensor { public int Id; public V2 A, B; public bool On = true; }
    public sealed class Spinner { public int Id; public V2 A, B; public double Ang, W; internal double Acc; }
    public sealed class Hole { public int Id; public V2 C; public double R = 11, VMax = 1500; public bool On = true; }

    public sealed class World
    {
        public const double R = 13.5, Dt = 0.001, VMax = 6500;
        public const double GN = 9747;                 // 바닥 수직 중력
        public double Slope = 1560;                    // 기울기 방향 가속도 (구르면 5/7 만큼만 붙음)
        public readonly List<Collider> Cols = new List<Collider>();
        public readonly List<Flipper> Flips = new List<Flipper>();
        public readonly List<Ramp> Ramps = new List<Ramp>();
        public readonly List<Sensor> Sensors = new List<Sensor>();
        public readonly List<Spinner> Spinners = new List<Spinner>();
        public readonly List<Hole> Holes = new List<Hole>();
        public readonly List<Ball> Balls = new List<Ball>();
        public readonly List<Event> Events = new List<Event>();
        public Rng Rnd; public long Tick; int _uid;
        public double W = 514, H = 1067, DrainY = 1004;
        // 발사대
        public V2 LaneRest = new V2(484.5, 984); public double LaneX0 = 467, LaneY = 984;
        // 테이블 흔들림: 짧게 밀었다가 되돌아옴
        public V2 Shake, ShakeV; int _nudge; V2 _nudgeV;
        public long Escapes;                            // 벽 밖으로 나간 횟수 (0 이어야 정상)
        List<Collider>[] _grid; int _gw, _gh; const double Cell = 32;

        public World(ulong seed) { Rnd = new Rng(seed); }

        public void Build()
        {
            _gw = (int)(W / Cell) + 2; _gh = (int)(H / Cell) + 3; _grid = new List<Collider>[_gw * _gh];
            double m = R + VMax * Dt + 1;
            for (int y = 0; y < _gh; y++) for (int x = 0; x < _gw; x++)
                {
                    var l = new List<Collider>(); double cx0 = (x - 0.5) * Cell - m, cy0 = (y - 0.5) * Cell - m, cx1 = (x + 0.5) * Cell + m, cy1 = (y + 0.5) * Cell + m;
                    foreach (var c in Cols)
                    {
                        if (c.X1 < cx0 || c.X0 > cx1 || c.Y1 < cy0 || c.Y0 > cy1) continue;
                        V2 n; double half = Cell * 0.7072; if (c.Dist(new V2(x * Cell, y * Cell), 0, out n) > half + m) continue;
                        l.Add(c);
                    }
                    _grid[y * _gw + x] = l;
                }
        }
        List<Collider> Near(V2 p)
        {
            int x = (int)(p.X / Cell + 0.5), y = (int)(p.Y / Cell + 0.5);
            x = x < 0 ? 0 : x >= _gw ? _gw - 1 : x; y = y < 0 ? 0 : y >= _gh ? _gh - 1 : y; return _grid[y * _gw + x];
        }

        public Ball AddBall(V2 p, V2 v)
        {
            var b = new Ball { Uid = ++_uid, P = p, Prev = p, V = v, StillAt = p }; Balls.Add(b); return b;
        }
        public Ball AddInLane() { double y = LaneRest.Y; while (Balls.Exists(b => b.St != BState.Hole && Math.Abs(b.P.X - LaneRest.X) < 14 && Math.Abs(b.P.Y - y) < 2 * R + 1)) y -= 2 * R + 2; return AddBall(new V2(LaneRest.X, y), default(V2)); }
        /// <summary>발사대에 놓인 공 (맨 아래)</summary>
        public Ball LaneBall() { Ball r = null; foreach (var b in Balls) if (b.St == BState.Free && b.P.X > LaneX0 && b.P.Y > LaneY - 6 && b.V.Len < 60) r = b; return r; }
        public bool Launch(double speed)
        {
            var b = LaneBall(); if (b == null) return false;
            b.V = new V2(0, -speed); Emit(Ev.Launch, 0, b, speed, 0); return true;
        }
        public void Nudge(V2 dir) { _nudge = 120; _nudgeV = dir; ShakeV = ShakeV + dir * 0.9; }
        void Emit(Ev e, int id, Ball b, double sp, int dir) => Events.Add(new Event { E = e, Id = id, Ball = b == null ? 0 : b.Uid, Speed = sp, P = b == null ? default(V2) : b.P, Dir = dir });

        public void Step()
        {
            Tick++;
            foreach (var f in Flips) f.Plan(Dt);
            // 흔들기: 40ms 밀고 80ms 되돌아옴 (알짜로 조금 남음)
            V2 push = default(V2);
            if (_nudge > 0) { push = _nudge > 80 ? _nudgeV * (1 / 0.040) : _nudgeV * (-0.45 / 0.080); _nudge--; }
            ShakeV = ShakeV + (Shake * -9000 + ShakeV * -70) * Dt; Shake = Shake + ShakeV * Dt;
            foreach (var s in Spinners)
            {
                if (s.W == 0) continue;
                double d = s.W * Dt; s.Ang += d; s.Acc += Math.Abs(d); s.W *= 1 - 1.35 * Dt;
                while (s.Acc >= Math.PI) { s.Acc -= Math.PI; Events.Add(new Event { E = Ev.Spin, Id = s.Id, P = (s.A + s.B) * 0.5, Speed = Math.Abs(s.W) }); }
                if (Math.Abs(s.W) < 2.2) { s.W = 0; s.Ang = Math.Round(s.Ang / Math.PI) * Math.PI; s.Acc = 0; }
            }
            for (int i = 0; i < Balls.Count; i++)
            {
                var b = Balls[i]; b.Prev = b.P;
                if (b.St == BState.Ramp) StepRamp(b);
                else if (b.St == BState.Free)
                {
                    b.V.X += push.X * Dt; b.V.Y += (Slope + push.Y) * Dt; Floor(b);
                    double sp = b.V.Len; if (sp > VMax) b.V = b.V * (VMax / sp);
                    if (b.Z > 0 || b.VZ != 0) { b.VZ -= GN * Dt; b.Z += b.VZ * Dt; if (b.Z <= 0) { b.Z = 0; if (b.VZ < -260) { Emit(Ev.Landed, 0, b, -b.VZ, 0); b.VZ *= -0.28; } else b.VZ = 0; } }
                }
                b.Dirty = true;
            }
            Move();
            foreach (var f in Flips) { f.Ang += f.W * Dt; }
            for (int i = Balls.Count - 1; i >= 0; i--) After(Balls[i], i);
        }

        void Floor(Ball b)
        {
            if (b.Z > 0.5) return;
            double ux = b.V.X - R * b.Wy, uy = b.V.Y + R * b.Wx, u = Math.Sqrt(ux * ux + uy * uy);
            if (u > 1e-9)
            {
                double j = Math.Min(u * 2 / 7, 0.16 * GN * Dt), px = -ux / u * j, py = -uy / u * j; b.V.X += px; b.V.Y += py;
                const double I = 0.4 * R; b.Wx += py / I; b.Wy += -px / I;
            }
            double k = 1 - 0.045 * Dt; b.V.X *= k; b.V.Y *= k; b.Wx *= k; b.Wy *= k; b.Wz *= 1 - 0.8 * Dt;
        }

        void Find(Ball b, double dt)
        {
            b.T = double.PositiveInfinity; b.HitC = null; b.HitF = null; b.Dirty = false; V2 n;
            var l = Near(b.P);
            for (int i = 0; i < l.Count; i++)
            {
                var c = l[i]; if (!c.On) continue;
                double t = c.Toi(b.P, b.V, R, dt, out n); if (t < b.T) { b.T = t; b.N = n; b.HitC = c; }
            }
            if (b.P.Y > 780) for (int i = 0; i < Flips.Count; i++) { double t = Flips[i].Toi(b.P, b.V, R, dt, out n); if (t < b.T) { b.T = t; b.N = n; b.HitF = Flips[i]; b.HitC = null; } }
        }

        void Move()
        {
            double left = Dt; int guard = 0, n = Balls.Count; double done = 0;
            while (left > 1e-9)
            {
                double best = double.PositiveInfinity; Ball bb = null, b2 = null;
                for (int i = 0; i < n; i++)
                {
                    var b = Balls[i]; if (b.St != BState.Free) continue;
                    if (b.Dirty) Find(b, left);
                    if (b.T < best) { best = b.T; bb = b; b2 = null; }
                }
                for (int i = 0; i < n; i++) for (int j = i + 1; j < n; j++)
                    {
                        var a = Balls[i]; var c = Balls[j]; if (a.St != BState.Free || c.St != BState.Free || Math.Abs(a.Z - c.Z) > 2 * R) continue;
                        V2 d = a.P - c.P; if (d.Len2 > (2 * R + 16) * (2 * R + 16)) continue;
                        V2 m; double t = Collider.CircleToi(a.P, a.V - c.V, c.P, 2 * R, left, out m); if (t < best) { best = t; bb = a; b2 = c; }
                    }
                if (best > left) { for (int i = 0; i < n; i++) if (Balls[i].St == BState.Free) Balls[i].P += Balls[i].V * left; break; }
                double adv = Math.Max(0, best - 1e-7);
                for (int i = 0; i < n; i++) { var b = Balls[i]; if (b.St != BState.Free) continue; b.P += b.V * adv; b.T -= adv; }
                foreach (var f in Flips) f.Ang += f.W * adv;
                left -= adv; done += adv;
                if (b2 != null)
                {
                    V2 m = (bb.P - b2.P).Norm; double vn = (bb.V - b2.V).Dot(m), e = vn < -60 ? 0.92 : 0.2, j = -(1 + e) * vn * 0.5;
                    bb.V += m * j; b2.V -= m * j; bb.Dirty = b2.Dirty = true; if (-vn > 60) Emit(Ev.Clack, 0, bb, -vn, 0);
                }
                else Resolve(bb);
                if (++guard > 24)
                {
                    // 좁은 틈에서 아주 여러 번 부딪힘: 이 간격의 남은 이동은 하지 않음 (뚫지 않게)
                    break;
                }
            }
            foreach (var f in Flips) f.Ang -= f.W * done;      // Step 끝에서 한 번에 움직임
            // 겹침 풀기 (플리퍼가 밀어붙인 때 등): 벽을 넘지 않는 만큼만
            for (int i = 0; i < n; i++)
            {
                var b = Balls[i]; if (b.St != BState.Free) continue; V2 m;
                if (b.P.Y > 780) foreach (var f in Flips) { double d = f.Dist(b.P, f.Ang + f.W * Dt, out m) - R; if (d < -1e-3) Shove(b, m, -d); }
                var l = Near(b.P);
                for (int k = 0; k < l.Count; k++) { var c = l[k]; if (!c.On || c.OneWay) continue; double d = c.Dist(b.P, R, out m); if (d < -1e-3) Shove(b, m, Math.Min(-d, 0.5)); }
                for (int k = i + 1; k < n; k++)
                {
                    var c = Balls[k]; if (c.St != BState.Free) continue; V2 q = b.P - c.P; double d = q.Len - 2 * R;
                    if (d < -1e-3 && Math.Abs(b.Z - c.Z) < R) { m = q.Norm; Shove(b, m, -d / 2); Shove(c, m * -1, -d / 2); }
                }
            }
        }
        void Shove(Ball b, V2 dir, double d)
        {
            var l = Near(b.P); V2 n; double t = 1;
            for (int i = 0; i < l.Count; i++) if (l[i].On) { double x = l[i].Toi(b.P, dir * d, R, 1, out n); if (x < t) t = x; }
            b.P += dir * (d * t);
        }

        void Resolve(Ball b)
        {
            var c = b.HitC; var f = b.HitF; V2 n = b.N, sv = f != null ? f.SurfV(b.P, n, R) : default(V2); var m = f != null ? Mat.Flip : c.M;
            V2 rel = b.V - sv; double vn = rel.Dot(n); if (vn >= 0) { b.Dirty = true; return; }
            double e = m.Rest(-vn), jn = -(1 + e) * vn; b.V += n * (jn + 1e-6);   // 1e-6: 반올림 오차로 같은 곳에 끝없이 다시 닿는 것을 막음
            // 마찰: 가로 접선(t) + 세로(z) 미끄러짐
            V2 t = n.Perp; double st = rel.Dot(t) + (b.Wz * n.Y * R) * t.X + (-b.Wz * n.X * R) * t.Y, sz = R * (b.Wy * n.X - b.Wx * n.Y);
            double sl = Math.Sqrt(st * st + sz * sz);
            if (sl > 1e-9)
            {
                double j = Math.Min(sl * 2 / 7, m.Mu * jn), jt = -st / sl * j, jz = -sz / sl * j; V2 pt = t * jt; b.V += pt;
                double rx = -n.X * R, ry = -n.Y * R; const double I = 0.4 * R * R; b.Wx += ry * jz / I; b.Wy += -rx * jz / I; b.Wz += (rx * pt.Y - ry * pt.X) / I;
            }
            if (c != null && c.Kick > 0 && -vn > c.KickMin)
            {
                double o = b.V.Dot(n), a = Rnd.Range(-0.07, 0.07); if (o < c.Kick) b.V += n * (c.Kick - o);
                double cs = Math.Cos(a), sn = Math.Sin(a); b.V = new V2(b.V.X * cs - b.V.Y * sn, b.V.X * sn + b.V.Y * cs);
            }
            b.Dirty = true;
            if (f != null) { if (-vn > 60) Emit(Ev.FlipHit, f.Index, b, -vn, 0); }
            else if (c.Id != 0) { if (-vn > 20) Emit(Ev.Hit, c.Id, b, -vn, 0); }
            else if (-vn > 120) Emit(Ev.Wall, 0, b, -vn, c.M == Mat.Rubber || c.M == Mat.Post ? 1 : 0);
        }

        static bool Crossed(V2 p, V2 q, V2 a, V2 b, out int dir)
        {
            V2 d = b - a; double s0 = d.Cross(p - a), s1 = d.Cross(q - a); dir = 0;
            if ((s0 > 0) == (s1 > 0)) return false;
            V2 m = q - p; double u0 = m.Cross(a - p), u1 = m.Cross(b - p); if ((u0 > 0) == (u1 > 0)) return false;
            dir = s1 > 0 ? 1 : -1; return true;
        }

        void After(Ball b, int idx)
        {
            Turn(b);
            if (b.St == BState.Hole) { b.HoldTick++; return; }
            if (b.St == BState.Ramp) { b.Still = 0; return; }
            if (b.P.Y > DrainY && b.P.X < LaneX0) { Emit(Ev.Drain, 0, b, b.V.Len, 0); Balls.RemoveAt(idx); return; }
            if (!(b.P.X > 0 && b.P.X < W && b.P.Y > 0 && b.P.Y < H))
            {
                Escapes++; b.P = LaneRest; b.V = default(V2); b.Prev = b.P; b.Wx = b.Wy = b.Wz = 0; return;
            }
            int dir;
            foreach (var s in Sensors) if (s.On && Crossed(b.Prev, b.P, s.A, s.B, out dir)) Emit(Ev.Cross, s.Id, b, b.V.Len, dir);
            foreach (var s in Spinners) if (Crossed(b.Prev, b.P, s.A, s.B, out dir)) { double v = Math.Abs(b.V.Dot((s.B - s.A).Norm.Perp)); s.W = dir * Math.Max(Math.Abs(s.W) * 0.3, v / 40.0); b.V *= 0.97; }
            foreach (var rp in Ramps)
                if (Crossed(b.Prev, b.P, rp.MouthA, rp.MouthB, out dir) && b.V.Dot(rp.MouthDir) > 0)
                {
                    b.St = BState.Ramp; b.Rp = rp; b.S = 0.5; b.Sv = b.V.Dot(rp.MouthDir) * 0.92 + b.V.Len * 0.08; b.Off = (b.P - new V2(rp.X[0], rp.Y[0])).Dot(rp.MouthDir.Perp); Emit(Ev.RampIn, rp.Id, b, b.Sv, 0); return;
                }
            foreach (var h in Holes)
            {
                if (!h.On) continue; V2 d = h.C - b.P; double l = d.Len;
                if (l < h.R && b.V.Len < h.VMax) { b.St = BState.Hole; b.Hole = h.Id; b.HoldTick = 0; Emit(Ev.HoleIn, h.Id, b, b.V.Len, 0); b.P = h.C; b.V = default(V2); return; }
                if (l < h.R + 9 && l > 1e-6) b.V += d * (1 / l) * (5200 * Dt);
            }
            if ((b.P - b.StillAt).Len2 < 9) b.Still++; else { b.Still = 0; b.StillAt = b.P; }
        }

        /// <summary>구멍에 든 공을 내보냄</summary>
        public void Eject(Ball b, V2 at, V2 v) { b.St = BState.Free; b.P = at; b.Prev = at; b.V = v; b.Wx = b.Wy = b.Wz = 0; b.Still = 0; b.StillAt = at; }

        void StepRamp(Ball b)
        {
            var rp = b.Rp; double x, y, z, tx, ty, tz; rp.At(b.S, out x, out y, out z, out tx, out ty, out tz);
            double a = 5.0 / 7 * (ty * Slope - tz * GN); b.Sv += a * Dt; b.Sv *= 1 - 0.10 * Dt;
            foreach (var o in Balls)
                if (o != b && o.St == BState.Ramp && o.Rp == rp)
                {
                    double d = o.S - b.S; if (Math.Abs(d) < 2 * R && (o.Sv - b.Sv) * d < 0) { double t = b.Sv; b.Sv = o.Sv * 0.95; o.Sv = t * 0.95; Emit(Ev.Clack, 0, b, Math.Abs(b.Sv - o.Sv), 0); }
                }
            if (Math.Abs(b.Sv) < 1 && Math.Abs(a) < 20) b.Sv += rp.Length - b.S < b.S ? 5 : -5;      // 꼭대기에서 멈추지 않게
            b.S += b.Sv * Dt; b.Off *= 1 - 9 * Dt;
            if (b.S <= 0)
            {
                b.St = BState.Free; V2 m = new V2(rp.X[0], rp.Y[0]); b.P = m + rp.MouthDir.Perp * b.Off - rp.MouthDir * 0.5; b.V = rp.MouthDir * Math.Min(b.Sv, -20); b.Z = 0; b.VZ = 0; Settle(b); Emit(Ev.RampBack, rp.Id, b, -b.Sv, 0); b.Prev = b.P; return;
            }
            if (b.S >= rp.Length) { int e = rp.X.Length - 1; b.St = BState.Free; b.P = new V2(rp.X[e], rp.Y[e]); b.V = rp.ExitDir * Math.Min(b.Sv, 700); b.Z = rp.ExitZ; b.VZ = 0; Emit(Ev.RampOut, rp.Id, b, b.Sv, 0); b.Prev = b.P; return; }
            rp.At(b.S, out x, out y, out z, out tx, out ty, out tz); b.P = new V2(x - ty * b.Off, y + tx * b.Off); b.Z = z; b.V = new V2(tx * b.Sv, ty * b.Sv);
            b.Wx = -b.V.Y / R; b.Wy = b.V.X / R; b.Wz = 0;
        }
        void Settle(Ball b) { b.Wx = -b.V.Y / R; b.Wy = b.V.X / R; b.Wz = 0; }

        static void Turn(Ball b)
        {
            double h = Dt / 2, w0 = b.Q0, x = b.Q1, y = b.Q2, z = b.Q3;
            b.Q0 += h * (-b.Wx * x - b.Wy * y - b.Wz * z); b.Q1 += h * (b.Wx * w0 + b.Wy * z - b.Wz * y); b.Q2 += h * (b.Wy * w0 + b.Wz * x - b.Wx * z); b.Q3 += h * (b.Wz * w0 + b.Wx * y - b.Wy * x);
            double l = 1 / Math.Sqrt(b.Q0 * b.Q0 + b.Q1 * b.Q1 + b.Q2 * b.Q2 + b.Q3 * b.Q3); b.Q0 *= l; b.Q1 *= l; b.Q2 *= l; b.Q3 *= l;
        }

        /// <summary>상태 지문 (같은 입력 → 같은 결과 시험용)</summary>
        public ulong Hash()
        {
            ulong h = 14695981039346656037UL; Action<double> f = d => { h ^= (ulong)BitConverter.DoubleToInt64Bits(d); h *= 1099511628211UL; };
            f(Tick); f(Rnd.State); foreach (var b in Balls) { f(b.P.X); f(b.P.Y); f(b.V.X); f(b.V.Y); f(b.Wx); f(b.Wz); f((int)b.St); f(b.S); }
            foreach (var x in Flips) f(x.Ang); return h;
        }
    }
}
