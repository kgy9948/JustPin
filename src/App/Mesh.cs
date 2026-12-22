// 입체 모양 만들기: 물리 배치(벽 · 기둥 · 경사로)에서 바로 만들므로 보이는 것과 부딪히는 것이 같다.
using System;
using System.Collections.Generic;
using PinbNow.Core;

namespace PinbNow
{
    internal struct V3
    {
        public float X, Y, Z; public V3(double x, double y, double z) { X = (float)x; Y = (float)y; Z = (float)z; }
        public static V3 operator +(V3 a, V3 b) => new V3(a.X + b.X, a.Y + b.Y, a.Z + b.Z); public static V3 operator -(V3 a, V3 b) => new V3(a.X - b.X, a.Y - b.Y, a.Z - b.Z); public static V3 operator *(V3 a, double k) => new V3(a.X * k, a.Y * k, a.Z * k);
        public static V3 Cross(V3 a, V3 b) => new V3(a.Y * b.Z - a.Z * b.Y, a.Z * b.X - a.X * b.Z, a.X * b.Y - a.Y * b.X); public float Dot(V3 b) => X * b.X + Y * b.Y + Z * b.Z;
        public V3 Norm { get { double l = Math.Sqrt(X * X + Y * Y + Z * Z); return l > 1e-9 ? this * (1 / l) : new V3(0, 0, 1); } }
    }

    internal sealed class Mesh
    {
        public const int Stride = 12; public readonly List<float> V = new List<float>(); public int Count => V.Count / Stride; public IntPtr Buf; public int N;
        public float R = 1, G = 1, B = 1, A = 1, Gloss = 0.3f, Glow = 0;
        public Mesh Col(uint rgb, double gloss = 0.3, double glow = 0, double a = 1) { R = Lin(rgb >> 16); G = Lin(rgb >> 8); B = Lin(rgb); A = (float)a; Gloss = (float)gloss; Glow = (float)glow; return this; }
        public static float Lin(uint c) { float f = (c & 255) / 255f; return f * f; }
        /// <summary>테이블 좌표(mm, y 아래) → 세계 좌표</summary>
        public static V3 W(double x, double y, double z) => new V3(x - 257, 533.5 - y, z);
        public void Vtx(V3 p, V3 n) { V.Add(p.X); V.Add(p.Y); V.Add(p.Z); V.Add(n.X); V.Add(n.Y); V.Add(n.Z); V.Add(R); V.Add(G); V.Add(B); V.Add(A); V.Add(Gloss); V.Add(Glow); }
        public void Tri(V3 a, V3 b, V3 c) { V3 n = V3.Cross(b - a, c - a).Norm; Vtx(a, n); Vtx(b, n); Vtx(c, n); }
        public void Quad(V3 a, V3 b, V3 c, V3 d) { Tri(a, b, c); Tri(a, c, d); }
        void QuadN(V3 a, V3 na, V3 b, V3 nb, V3 c, V3 nc, V3 d, V3 nd) { Vtx(a, na); Vtx(b, nb); Vtx(c, nc); Vtx(a, na); Vtx(c, nc); Vtx(d, nd); }
        /// <summary>볼록한 윤곽을 세워 올림 (위 모서리는 살짝 깎음). 윤곽은 테이블 좌표</summary>
        public void Prism(IList<V2> o, double z0, double z1, double bevel = 1.0, uint? top = null, IList<V2> nor = null)
        {
            int n = o.Count; V2 c = default(V2); foreach (var p in o) c += p; c *= 1.0 / n; double zb = z1 - bevel; float r = R, g = G, b = B;
            var ins = new V2[n]; for (int i = 0; i < n; i++) { V2 d = nor != null ? nor[i] : (o[i] - c).Norm; ins[i] = o[i] - d * bevel; }
            for (int i = 0; i < n; i++)
            {
                int j = (i + 1) % n; V2 ni, nj; if (nor != null) { ni = nor[i]; nj = nor[j]; } else { V2 e = (o[j] - o[i]).Norm; ni = nj = new V2(e.Y, -e.X); if (ni.Dot(o[i] - c) < 0) ni = nj = ni * -1; }
                V3 a = new V3(ni.X, -ni.Y, 0), q = new V3(nj.X, -nj.Y, 0), ua = (a + new V3(0, 0, 1)).Norm, uq = (q + new V3(0, 0, 1)).Norm;
                QuadN(W(o[i].X, o[i].Y, z0), a, W(o[j].X, o[j].Y, z0), q, W(o[j].X, o[j].Y, zb), q, W(o[i].X, o[i].Y, zb), a); QuadN(W(o[i].X, o[i].Y, zb), ua, W(o[j].X, o[j].Y, zb), uq, W(ins[j].X, ins[j].Y, z1), uq, W(ins[i].X, ins[i].Y, z1), ua);
            }
            if (top.HasValue) { R = Lin(top.Value >> 16); G = Lin(top.Value >> 8); B = Lin(top.Value); }
            V3 up = new V3(0, 0, 1), cc = W(c.X, c.Y, z1); for (int i = 0; i < n; i++) { int j = (i + 1) % n; Vtx(cc, up); Vtx(W(ins[i].X, ins[i].Y, z1), up); Vtx(W(ins[j].X, ins[j].Y, z1), up); }
            R = r; G = g; B = b;
        }
        public void Capsule(V2 a, V2 b, double ra, double rb, double z0, double z1, double bevel = 0.8, uint? top = null)
        {
            var o = new List<V2>(); var nn = new List<V2>(); V2 d = (b - a).Norm; double t = Math.Atan2(d.Y, d.X); const int K = 8;
            for (int i = 0; i <= K; i++) { V2 q = V2.Polar(t + Math.PI / 2 + Math.PI * i / K, 1); nn.Add(q); o.Add(a + q * ra); } for (int i = 0; i <= K; i++) { V2 q = V2.Polar(t - Math.PI / 2 + Math.PI * i / K, 1); nn.Add(q); o.Add(b + q * rb); }
            Prism(o, z0, z1, Math.Min(bevel, Math.Min(ra, rb) * 0.6), top, nn);
        }
        /// <summary>돌림 모양: (반지름, 높이) 줄을 z 축으로 돌림</summary>
        public void Lathe(double x, double y, double[] rz, int seg = 28, Func<int, int, uint?> color = null)
        {
            int n = rz.Length / 2; float r0 = R, g0 = G, b0 = B;
            for (int i = 0; i + 1 < n; i++)
            {
                double r1 = rz[i * 2], z1 = rz[i * 2 + 1], r2 = rz[i * 2 + 2], z2 = rz[i * 2 + 3]; V3 nn = new V3(z2 - z1, 0, r1 - r2).Norm; if (nn.X < 0 && Math.Abs(r1 - r2) < 1e-9) nn = nn * -1;
                for (int k = 0; k < seg; k++)
                {
                    double a = Math.PI * 2 * k / seg, b = Math.PI * 2 * (k + 1) / seg; var col = color?.Invoke(i, k); if (col.HasValue) { R = Lin(col.Value >> 16); G = Lin(col.Value >> 8); B = Lin(col.Value); }
                    Func<double, V3> N = q => new V3(Math.Cos(q) * nn.X, -Math.Sin(q) * nn.X, nn.Z);
                    QuadN(W(x + Math.Cos(a) * r1, y + Math.Sin(a) * r1, z1), N(a), W(x + Math.Cos(b) * r1, y + Math.Sin(b) * r1, z1), N(b), W(x + Math.Cos(b) * r2, y + Math.Sin(b) * r2, z2), N(b), W(x + Math.Cos(a) * r2, y + Math.Sin(a) * r2, z2), N(a));
                }
            }
            R = r0; G = g0; B = b0;
        }
        public void Tube(IList<V3> p, double r, int seg = 6)
        {
            V3[] pu = null, pn = null; for (int i = 0; i < p.Count; i++)
            {
                V3 t = (p[Math.Min(i + 1, p.Count - 1)] - p[Math.Max(i - 1, 0)]).Norm, s = V3.Cross(t, new V3(0, 0, 1)).Norm, u = V3.Cross(s, t).Norm; var c = new V3[seg + 1]; var n = new V3[seg + 1];
                for (int k = 0; k <= seg; k++) { double a = Math.PI * 2 * k / seg; n[k] = s * Math.Cos(a) + u * Math.Sin(a); c[k] = p[i] + n[k] * r; }
                if (pu != null) for (int k = 0; k < seg; k++) QuadN(pu[k], pn[k], pu[k + 1], pn[k + 1], c[k + 1], n[k + 1], c[k], n[k]); pu = c; pn = n;
            }
        }
        public void Sphere(double r, int seg = 32) { Ball(new V3(0, 0, 0), r, seg); }
        public void Ball(V3 c, double r, int seg)
        {
            int m = seg / 2; for (int i = 0; i < m; i++) for (int k = 0; k < seg; k++) { Func<int, int, V3> P = (a, b) => { double t = Math.PI * a / m, f = Math.PI * 2 * b / seg; return new V3(Math.Sin(t) * Math.Cos(f), Math.Sin(t) * Math.Sin(f), Math.Cos(t)); }; V3 p = P(i, k), q = P(i, k + 1), s = P(i + 1, k + 1), u = P(i + 1, k); QuadN(c + p * r, p, c + q * r, q, c + s * r, s, c + u * r, u); }
        }
        public void Upload(Dx d) { N = Count; if (N > 0) Buf = d.Buffer(V.Count * 4, 1, false, V.ToArray()); V.Clear(); V.TrimExcess(); }
    }

    /// <summary>4×4 행렬 (행 벡터 방식)</summary>
    internal static class Mx
    {
        public static float[] Id() => new float[] { 1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1 };
        public static float[] Mul(float[] a, float[] b) { var r = new float[16]; for (int i = 0; i < 4; i++) for (int j = 0; j < 4; j++) { float s = 0; for (int k = 0; k < 4; k++) s += a[i * 4 + k] * b[k * 4 + j]; r[i * 4 + j] = s; } return r; }
        public static float[] Move(V3 p) { var m = Id(); m[12] = p.X; m[13] = p.Y; m[14] = p.Z; return m; }
        public static float[] RotZ(double a) { var m = Id(); m[0] = m[5] = (float)Math.Cos(a); m[1] = (float)Math.Sin(a); m[4] = -m[1]; return m; }
        public static float[] RotX(double a) { var m = Id(); m[5] = m[10] = (float)Math.Cos(a); m[6] = (float)Math.Sin(a); m[9] = -m[6]; return m; }
        public static float[] Scale(double x, double y, double z) { var m = Id(); m[0] = (float)x; m[5] = (float)y; m[10] = (float)z; return m; }
        public static float[] Look(V3 e, V3 at, V3 up) { V3 z = (e - at).Norm, x = V3.Cross(up, z).Norm, y = V3.Cross(z, x); return new float[] { x.X, y.X, z.X, 0, x.Y, y.Y, z.Y, 0, x.Z, y.Z, z.Z, 0, -x.Dot(e), -y.Dot(e), -z.Dot(e), 1 }; }
        public static float[] Ortho(double w, double h, double n, double f) => new float[] { (float)(2 / w), 0, 0, 0, 0, (float)(2 / h), 0, 0, 0, 0, (float)(1 / (n - f)), 0, 0, 0, (float)(n / (n - f)), 1 };
    }
}
