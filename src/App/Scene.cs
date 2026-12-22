// 테이블 그리기: 그림자 → 입체(HDR, 4배 다듬기) → 번짐 → 합치기. 규칙 · 물리는 읽기만 한다.
using System;
using System.Collections.Generic;
using System.IO;
using PinbNow.Core;

namespace PinbNow
{
    internal sealed class Scene : IDisposable
    {
        readonly Dx _d; Table _t; bool _en;
        IntPtr _vsMesh, _psMesh, _psField, _vsBall, _psBall, _vsShadow, _vsDecal, _psDecal, _psSpark, _vsFull, _psDown, _psUp, _psFinal, _layMesh, _layDecal, _cbFrame, _cbObj, _bNone, _bAlpha, _bAdd, _dOn, _dRead, _dOff, _rs, _rsShadow, _sLin, _sCmp, _sAniso, _vbDecal;
        IntPtr _fieldTex, _fieldSrv, _shTex, _shDsv, _shSrv, _ms, _msRtv, _dep, _depDsv, _hdr, _hdrSrv; readonly IntPtr[] _bt = new IntPtr[6], _bs = new IntPtr[6], _br = new IntPtr[6]; readonly int[] _bw = new int[6], _bh = new int[6]; int _w, _h;
        Mesh _static, _glass, _field, _ball, _flip, _bump, _drum, _spin, _lamp, _rod, _coil, _gate; Mesh[] _drop, _kite; V2[] _dropAt;
        readonly float[] _frame = new float[208], _obj = new float[24], _dec = new float[11 * 6 * 900]; int _dn;
        const int DecStride = 11;
        // 연출 상태
        public double Time; readonly double[] _bumpHit = new double[3], _slingHit = new double[2], _lamps = new double[26]; double _drumHit, _flash, _shotGlow, _shake; readonly float[] _dropZ = new float[4], _kiteHit = new float[3]; uint _flashCol = 0xFFC060;
        struct Spark { public V3 P, V; public float Life, Max, Size; public uint C; public bool Ring; } readonly List<Spark> _sp = new List<Spark>(); readonly Random _r = new Random(5);
        struct Pop { public V3 P; public double T; public long V; public bool Big; } readonly List<Pop> _pop = new List<Pop>();
        /// <summary>번쩍임 줄이기 · 흔들림 줄이기</summary>
        public bool CalmFlash, CalmShake;
        float[] _vp; V3 _eye; public float SX, SY, OX, OY; public float Bright = 1;

        public Scene(Dx d)
        {
            _d = d; byte[] src; using (var s = typeof(Scene).Assembly.GetManifestResourceStream("shaders.hlsl")) { src = new byte[s.Length]; s.Read(src, 0, src.Length); }
            var jobs = new[] { "VsMesh:vs", "PsMesh:ps", "PsField:ps", "VsBall:vs", "PsBall:ps", "VsShadow:vs", "VsDecal:vs", "PsDecal:ps", "PsSpark:ps", "VsFull:vs", "PsDown:ps", "PsUp:ps", "PsFinal:ps", "VsUi:vs", "PsUi:ps" };
            byte[][] o = Ready(src, jobs.Length); if (o == null) { o = new byte[jobs.Length][]; System.Threading.Tasks.Parallel.For(0, jobs.Length, i => { var p = jobs[i].Split(':'); o[i] = d.Compile(src, p[0], p[1] + "_4_0"); }); } Code = o; Src = src;
            _vsMesh = d.VS(o[0]); _psMesh = d.PS(o[1]); _psField = d.PS(o[2]); _vsBall = d.VS(o[3]); _psBall = d.PS(o[4]); _vsShadow = d.VS(o[5]); _vsDecal = d.VS(o[6]); _psDecal = d.PS(o[7]); _psSpark = d.PS(o[8]); _vsFull = d.VS(o[9]); _psDown = d.PS(o[10]); _psUp = d.PS(o[11]); _psFinal = d.PS(o[12]); UiVs = o[13]; UiPs = o[14];
            _layMesh = d.Layout(o[0], "POSITION", 3, "NORMAL", 3, "COLOR", 4, "TEXCOORD", 2); _layDecal = d.Layout(o[6], "POSITION", 3, "TEXCOORD", 2, "COLOR", 4, "TEXCOORD1", 2);
            _cbFrame = d.Buffer(832, 4, true); _cbObj = d.Buffer(96, 4, true); _bNone = d.Blend(0); _bAlpha = d.Blend(1); _bAdd = d.Blend(2); _dOn = d.Depth(true, true); _dRead = d.Depth(true, false); _dOff = d.Depth(false, false); _rs = d.Raster(0, 0); _rsShadow = d.Raster(500, 1.5f); _sLin = d.Sampler(0x15, 3); _sCmp = d.Sampler(0x94, 3); _sAniso = d.Sampler(0x55, 3); _vbDecal = d.Buffer(_dec.Length * 4, 1, true);
            _shTex = d.Texture(2048, 2048, 39, 0x40 | 8, 1, 1, null, 0); _shDsv = d.Dsv(_shTex, 40, false); _shSrv = d.Srv(_shTex, 41);
        }
        public readonly byte[] UiVs, UiPs; public readonly byte[][] Code; public readonly byte[] Src;
        // 미리 번역해 넣어 둔 셰이더(shaders.bin). 소스와 맞지 않으면 쓰지 않고 그 자리에서 번역
        static uint Hash(byte[] b) { uint h = 2166136261; foreach (byte x in b) if (x != 13) h = (h ^ x) * 16777619; return h; }
        static byte[][] Ready(byte[] src, int n) { using (var s = typeof(Scene).Assembly.GetManifestResourceStream("shaders.bin")) { if (s == null) return null; using (var r = new System.IO.BinaryReader(s)) { if (s.Length < 8 || r.ReadUInt32() != Hash(src) || r.ReadInt32() != n) return null; var o = new byte[n][]; for (int i = 0; i < n; i++) o[i] = r.ReadBytes(r.ReadInt32()); return o; } } }
        public void SaveCode(string f) { using (var w = new System.IO.BinaryWriter(System.IO.File.Create(f))) { w.Write(Hash(Src)); w.Write(Code.Length); foreach (var c in Code) { w.Write(c.Length); w.Write(c); } } }
        public Table Table => _t;

        static System.Threading.Tasks.Task<Tuple<byte[], int, int>> _art; static bool _artEn;
        /// <summary>바닥 그림을 뒤에서 미리 그려 둠 (시작 시간 줄이기)</summary>
        public static void Paint(Table t, bool en, double s) { _artEn = en; _art = System.Threading.Tasks.Task.Run(() => { int w, h; var p = Art.Field(t, en, s, out w, out h); return Tuple.Create(p, w, h); }); }
        public void Load(Table t, bool en, double texScale)
        {
            _t = t; _en = en; Dx.Rel(ref _fieldSrv); Dx.Rel(ref _fieldTex); if (_art == null || _artEn != en) Paint(t, en, texScale); var k = _art.Result; _art = null; var px = k.Item1; int w = k.Item2, h = k.Item3; _fieldTex = _d.Texture(w, h, 28, 0x20 | 8, 0, 1, px, w * 4); _fieldSrv = _d.Srv(_fieldTex); _d.Mips(_fieldSrv);
            if (_static == null) Build(t);
        }

        // ───────────────────────── 모양 ─────────────────────────
        void Build(Table t)
        {
            var w = t.W; var m = _static = new Mesh(); _field = new Mesh(); _field.Col(0xFFFFFF, 0.4);
            V3 up = new V3(0, 0, 1); Action<double, double, double, double> fv = (x, y, u, v) => { var p = Mesh.W(x, y, 0); _field.V.AddRange(new[] { p.X, p.Y, p.Z, 0, 0, 1f, 1, 1, 1, 1, (float)u, (float)v }); }; fv(0, 0, 0, 0); fv(514, 0, 1, 0); fv(514, 1067, 1, 1); fv(0, 0, 0, 0); fv(514, 1067, 1, 1); fv(0, 1067, 0, 1);
            foreach (var c in w.Cols)
            {
                if (c.Look == "drop" || c.Look == "kite" || c.Look == "drum" || c.Look == "bumper" || c.Look == "gate" || c.Look == "plunger" || c.Look == "outer") continue;
                double z1 = 24; uint top;
                switch (c.Look) { case "rubber": case "sling": m.Col(0xE8E2D8, 0.12); z1 = 17; top = 0xF4EFE6; break; case "post": m.Col(0xD9B45A, 0.7); z1 = 26; top = 0xFFE9A8; break; case "lane": m.Col(0x3E9A8C, 0.5); z1 = 24; top = 0x7FE0CE; break; case "rail": m.Col(0xB9C3D6, 0.85); z1 = 20; top = 0xE6ECF6; break; default: m.Col(0x8A93A8, 0.8); z1 = 25; top = 0xD8B878; break; }
                if (c is Seg s) m.Capsule(s.A, s.B, Math.Max(1.6, s.Rad), Math.Max(1.6, s.Rad), c.Look == "rubber" || c.Look == "sling" ? 7 : 0, z1, 0.9, top);
                else if (c is Circle q) { m.Lathe(q.C.X, q.C.Y, new[] { q.Rad, 0, q.Rad, z1 - 1, q.Rad * 0.6, z1, 0, z1 }, 16); if (c.Look == "post") { m.Col(0xF4EFE6, 0.15); m.Lathe(q.C.X, q.C.Y, new[] { q.Rad + 0.1, 7, q.Rad + 0.9, 12, q.Rad + 0.1, 17 }, 16); } }
                else if (c is Arc a) { int n = Math.Max(4, (int)((a.A1 - a.A0) * a.R / 9)); for (int i = 0; i < n; i++) { V2 p0 = a.C + V2.Polar(a.A0 + (a.A1 - a.A0) * i / n, a.R), p1 = a.C + V2.Polar(a.A0 + (a.A1 - a.A0) * (i + 1) / n, a.R); m.Capsule(p0, p1, a.Rad, a.Rad, 0, z1, 0.9, top); } }
            }
            // 바깥 테두리 · 모서리
            m.Col(0x5A2A20, 0.55); uint gold = 0xC8923C; Action<double, double, double, double, double> bar = (x0, y0, x1, y1, z) => m.Prism(new[] { new V2(x0, y0), new V2(x1, y0), new V2(x1, y1), new V2(x0, y1) }, -20, z, 2, null);
            bar(-16, -16, 8, 1088, 34); bar(506, -16, 530, 1088, 34); bar(8, -16, 506, 8, 34); bar(8, 1066, 506, 1088, 34); m.Col(gold, 0.8); bar(7, 262, 9.5, 1066, 35); bar(504.5, 262, 507, 1066, 35);
            for (int side = 0; side < 2; side++) for (int i = 0; i < 24; i++)
                { double a0 = side == 0 ? -Math.PI + i * Math.PI / 48 : -Math.PI / 2 + i * Math.PI / 48, a1 = a0 + Math.PI / 48; V2 c = new V2(257, 257), p0 = c + V2.Polar(a0, 246), p1 = c + V2.Polar(a1, 246), k = new V2(side == 0 ? 6 : 508, 6); m.Col(0x272350, 0.35); m.Tri(Mesh.W(k.X, k.Y, 28), Mesh.W(p0.X, p0.Y, 28), Mesh.W(p1.X, p1.Y, 28)); m.Col(gold, 0.8); m.Capsule(p0, p1, 2.2, 2.2, 0, 31, 0.9); }
            // 막힌 곳 덮개 (기와색 판) + 작은 가게
            Action<uint, double[]> plate = (col, xy) => { var p = new List<V2>(); for (int i = 0; i < xy.Length; i += 2) p.Add(new V2(xy[i], xy[i + 1])); m.Col(col, 0.35); Poly(m, p, 23); };
            plate(0x2C5D63, new double[] { 128, 416, 215, 413, 215, 388, 229, 372, 255, 372, 266, 382, 266, 353, 135, 302, 127, 330 }); plate(0x2C5D63, new double[] { 333, 436, 341, 440, 345, 416, 353, 330, 362, 303, 333, 353 });
            var tl = new List<double>(); for (int i = 0; i <= 14; i++) { V2 p = new V2(257, 257) + V2.Polar(-Math.PI + i * Math.PI * 0.245 / 14, 190); tl.Add(p.X); tl.Add(p.Y); } tl.AddRange(new double[] { 160, 90, 160, 127, 134, 168, 126, 240, 134, 300, 67, 312 }); plate(0x6E2E3A, tl.ToArray());
            plate(0x6E2E3A, new double[] { 313, 90, 361, 113, 397, 161, 407, 231, 407, 312, 361, 299, 366, 230, 346, 162, 313, 127 }); foreach (var d in t.Decos) { m.Col(d.Color, 0.45); var p = new List<V2>(d.Poly); Poly(m, p, d.Z); m.Col(gold, 0.8); for (int i = 0; i < p.Count; i++) m.Capsule(p[i], p[(i + 1) % p.Count], 1.2, 1.2, d.Z - 2, d.Z + 1.2, 0.5); }
            Stall(m, 168, 366, 34, 0xD0402E); Stall(m, 214, 384, 0, 0); Stall(m, 92, 222, 30, 0x2E8C7E); Stall(m, 385, 224, 28, 0xE0A030);
            // 앞 덮개
            m.Col(0x2A1A30, 0.3); m.Prism(new[] { new V2(8, 1006), new V2(465, 1006), new V2(465, 1067), new V2(8, 1067) }, 0, 12, 2); m.Col(gold, 0.7); m.Prism(new[] { new V2(8, 1004), new V2(465, 1004), new V2(465, 1007), new V2(8, 1007) }, 0, 13, 0.6);
            for (int i = 0; i < 9; i++) { m.Col(i % 2 == 0 ? 0xC43A2Cu : 0x1E7C70u, 0.3); m.Prism(new[] { new V2(36 + i * 46, 1018), new V2(72 + i * 46, 1018), new V2(64 + i * 46, 1054), new V2(44 + i * 46, 1054) }, 0, 13, 0.8); }
            foreach (var f in w.Flips) { m.Col(0xD9B45A, 0.7); m.Lathe(f.P.X, f.P.Y, new double[] { 5, 24, 5, 28, 2.5, 30, 0, 30 }, 14); }
            // 경사로: 앞부분은 반투명 판, 넘어간 뒤는 철사 두 줄
            _glass = new Mesh(); foreach (var r in w.Ramps)
            {
                int pk = 0; for (int i = 0; i < r.Z.Length; i++) if (r.Z[i] > r.Z[pk]) pk = i; pk = Math.Min(pk + 6, r.X.Length - 1); uint col = r.Look == "bridge" ? 0xFF9A3Cu : 0x46C8E0u; V3 pa = default(V3), pb = pa, wa = pa, wb = pa; var ra = new List<V3>(); var rb = new List<V3>(); var ta = new List<V3>(); var tb = new List<V3>();
                for (int i = 0; i < r.X.Length; i++)
                {
                    double x, y, z, tx, ty, tz; r.At(r.S[i], out x, out y, out z, out tx, out ty, out tz); double hw = i < 14 ? 20 + (r.MouthHalf - 20) * (1 - i / 14.0) : 20, l = Math.Sqrt(tx * tx + ty * ty); tx /= l; ty /= l; V3 a = Mesh.W(x - ty * hw, y + tx * hw, z + 0.4), b = Mesh.W(x + ty * hw, y - tx * hw, z + 0.4), h = new V3(0, 0, Math.Min(18, 4 + i)), k1 = Mesh.W(x - ty * 10, y + tx * 10, z - 0.6), k2 = Mesh.W(x + ty * 10, y - tx * 10, z - 0.6);
                    if (i > 0 && i <= pk) { _glass.Col(col, 0.55, 0.05, 0.26); _glass.Quad(pa, a, b, pb); _glass.Col(col, 0.6, 0.10, 0.34); _glass.Quad(pa, a, a + h, pa + h); _glass.Quad(pb, b, b + h, pb + h); }
                    if (i <= pk) { ta.Add(a + h); tb.Add(b + h); } if (i >= pk) { ra.Add(k1); rb.Add(k2); if (i % 12 == 0) { m.Col(0xC9D2E2, 0.95); m.Tube(new[] { Mesh.W(x - ty * 15, y + tx * 15, z + 15), Mesh.W(x - ty * 15, y + tx * 15, z + 4), k1 - new V3(0, 0, 1), k2 - new V3(0, 0, 1), Mesh.W(x + ty * 15, y - tx * 15, z + 4), Mesh.W(x + ty * 15, y - tx * 15, z + 15) }, 0.9, 5); } }
                    if (i >= pk) { wa = Mesh.W(x - ty * 15, y + tx * 15, z + 15); wb = Mesh.W(x + ty * 15, y - tx * 15, z + 15); _tmpA.Add(wa); _tmpB.Add(wb); } pa = a; pb = b;
                }
                m.Col(0xDCE3F0, 0.95); m.Tube(ra, 1.4); m.Tube(rb, 1.4); m.Tube(_tmpA, 1.1); m.Tube(_tmpB, 1.1); _tmpA.Clear(); _tmpB.Clear(); m.Col(col, 0.7); m.Tube(ta, 1.0); m.Tube(tb, 1.0);
            }
            // 등 줄
            m.Col(0x2B2030, 0.2); var gl = new List<V3>(); for (int i = 0; i <= 60; i++) { double a = -Math.PI * 0.97 + i * Math.PI * 0.94 / 60; V2 p = new V2(257, 257) + V2.Polar(a, 252); gl.Add(Mesh.W(p.X, p.Y, 56 - 4 * Math.Abs(Math.Sin(i * Math.PI * 26 / 60 / 1.0 * 0.5)))); } m.Tube(gl, 0.7, 4);
            m.Upload(_d); _glass.Upload(_d); _field.Upload(_d);
            const double CX = 257, CY = 533.5; _ball = new Mesh(); _ball.Col(0xFFFFFF); _ball.Sphere(World.R, 40); _ball.Upload(_d);
            _flip = new Mesh(); _flip.Col(0xC4362A, 0.25); _flip.Capsule(new V2(CX, CY), new V2(CX + 78, CY), 10, 5.5, 5, 20, 1.2, 0xC4362A); _flip.Col(0xF6E7C6, 0.6); _flip.Capsule(new V2(CX, CY), new V2(CX + 76, CY), 7.6, 3.4, 19, 25, 1.2, 0xFFF3D8); _flip.Col(0x1E7C70, 0.5); _flip.Capsule(new V2(CX + 14, CY), new V2(CX + 60, CY), 2.8, 1.6, 24, 25.8, 0.5); _flip.Upload(_d);
            _bump = new Mesh(); _bump.Col(0x2A2436, 0.5); _bump.Lathe(CX, CY, new double[] { 25, 0, 25, 5, 20, 8 }); _bump.Col(0xE8483A, 0.2, 1); _bump.Lathe(CX, CY, new double[] { 19, 8, 22.5, 14, 23.5, 22, 22.8, 30, 19, 38 }, 32, (i, k) => i < 2 ? (k % 4 == 0 ? 0x1A3F78u : 0x2C66C0u) : (k % 4 == 0 ? 0x9A241Cu : 0xE8483Au)); _bump.Col(0x33283A, 0.5, 0); _bump.Lathe(CX, CY, new double[] { 27, 38, 26, 40, 14, 47, 6, 49 }, 32, (i, k) => k % 4 == 0 ? 0xC8923Cu : 0x3A2C48u); _bump.Col(0xE0A840, 0.8, 0.25); _bump.Lathe(CX, CY, new double[] { 5, 48, 6, 52, 3, 56, 0, 57 }, 14); _bump.Upload(_d);
            _drum = new Mesh(); _drum.Col(0x9A3428, 0.4); _drum.Lathe(CX, CY, new double[] { 27, 0, 30, 10, 31, 20, 30, 30, 28, 36 }, 32, (i, k) => k % 8 == 0 ? 0xD9A03Cu : i % 2 == 0 ? 0x9A3428u : 0xB84434u); _drum.Col(0xF2E2BC, 0.15, 0.12); _drum.Lathe(CX, CY, new double[] { 28, 36, 26, 38, 18, 38.2 }, 32, (i, k) => i == 0 ? (k % 2 == 0 ? 0xD9A03Cu : 0x1E6C62u) : 0xF2E2BCu); _drum.Lathe(CX, CY, new double[] { 18, 38.2, 12, 38.5, 6, 38.7, 0, 38.8 }, 36, (i, k) => new[] { 0xC43A2Cu, 0x2C66C0u, 0xE8B040u }[((k + i * 4) % 36) / 12]); _drum.Upload(_d);
            _spin = new Mesh(); for (int i = 0; i < 6; i++) { _spin.Col(new[] { 0xE8483Au, 0xF6E7C6u, 0x2C9C8Cu, 0xF6E7C6u, 0xE0A030u, 0xF6E7C6u }[i], 0.4, 0.15); double x0 = -24 + i * 8, x1 = x0 + 8; _spin.Quad(new V3(x0, -0.6, -11), new V3(x1, -0.6, -11), new V3(x1, -0.6, 11), new V3(x0, -0.6, 11)); _spin.Quad(new V3(x0, 0.6, -11), new V3(x1, 0.6, -11), new V3(x1, 0.6, 11), new V3(x0, 0.6, 11)); } _spin.Col(0xC9D2E2, 0.9); _spin.Tube(new[] { new V3(-27, 0, 0), new V3(27, 0, 0) }, 1.2); _spin.Upload(_d);
            _lamp = new Mesh(); _lamp.Col(0xFFFFFF, 0.1, 1); _lamp.Lathe(CX, CY, new double[] { 2, -6, 5.4, -4, 6.4, 0, 5.4, 4, 2, 6 }, 14); _lamp.Col(0x3A2C48, 0.4); _lamp.Lathe(CX, CY, new double[] { 3, 6, 3, 7.5, 0, 8 }, 10); _lamp.Upload(_d);
            _rod = new Mesh(); _rod.Col(0xC9D2E2, 0.9); _rod.Tube(new[] { new V3(0, 0, 0), new V3(0, -64, 0) }, 3.2, 10); _rod.Col(0xC43A2C, 0.6); _rod.Tube(new[] { new V3(0, 0, 0), new V3(0, -5, 0) }, 8, 14); _rod.Upload(_d); _coil = new Mesh(); _coil.Col(0xB9C3D6, 0.9); var cl = new List<V3>(); for (int i = 0; i <= 90; i++) { double a = i * Math.PI * 2 / 12; cl.Add(new V3(Math.Cos(a) * 6.5, -i / 90.0, Math.Sin(a) * 6.5)); } _coil.Tube(cl, 0.9, 5); _coil.Upload(_d);
            _gate = new Mesh(); _gate.Col(0xDCE3F0, 0.95); foreach (var c in w.Cols) if (c.Look == "gate" && c is Seg gs) _gate.Tube(new[] { Mesh.W(gs.A.X + 3, gs.A.Y, 24), Mesh.W(gs.A.X + 4, gs.A.Y - 2, 8), Mesh.W(gs.B.X - 3, gs.B.Y + 2, 8), Mesh.W(gs.B.X - 2, gs.B.Y, 24) }, 1.0); _gate.Upload(_d);
            _drop = new Mesh[4]; _dropAt = new V2[4]; _kite = new Mesh[3]; foreach (var c in w.Cols)
            {
                if (c.Look == "drop") { var s = (Seg)c; int i = c.Id - LanternTable.DROP; _dropAt[i] = (s.A + s.B) * 0.5; var q = _drop[i] = new Mesh(); q.Col(new[] { 0xE8483Au, 0xE0A030u, 0x2C9C8Cu, 0x4A7CD0u }[i], 0.35, 0.12); q.Capsule(s.A, s.B, 2.6, 2.6, 0, 27, 0.8, 0xFFF1D0); q.Upload(_d); }
                if (c.Look == "kite") { var s = (Seg)c; int i = c.Id - LanternTable.KITE; var q = _kite[i] = new Mesh(); q.Col(new[] { 0x4FB4FFu, 0xF6E7C6u, 0x4FB4FFu }[i], 0.35, 0.3); q.Capsule(s.A, s.B, 3, 3, 0, 25, 0.8, 0xE8483A); q.Upload(_d); }
            }
        }
        readonly List<V3> _tmpA = new List<V3>(), _tmpB = new List<V3>();
        /// <summary>오목해도 되는 다각형 덮개 (귀 자르기) + 옆면</summary>
        static void Poly(Mesh m, List<V2> p, double z)
        {
            double area = 0; for (int i = 0; i < p.Count; i++) area += p[i].Cross(p[(i + 1) % p.Count]); if (area < 0) p.Reverse(); for (int i = 0; i < p.Count; i++) { V2 a = p[i], b = p[(i + 1) % p.Count]; m.Quad(Mesh.W(a.X, a.Y, 0), Mesh.W(b.X, b.Y, 0), Mesh.W(b.X, b.Y, z), Mesh.W(a.X, a.Y, z)); }
            var l = new List<V2>(p); V3 up = new V3(0, 0, 1); int guard = 0; while (l.Count > 2 && guard++ < 500) for (int i = 0; i < l.Count; i++) { V2 a = l[(i + l.Count - 1) % l.Count], b = l[i], c = l[(i + 1) % l.Count]; if ((b - a).Cross(c - b) <= 0) { if (Math.Abs((b - a).Cross(c - b)) < 1e-6) { l.RemoveAt(i); break; } continue; } bool ok = true; foreach (var q in l) if (!q.Equals(a) && !q.Equals(b) && !q.Equals(c) && (b - a).Cross(q - a) >= 0 && (c - b).Cross(q - b) >= 0 && (a - c).Cross(q - c) >= 0) { ok = false; break; } if (!ok) continue; m.Vtx(Mesh.W(a.X, a.Y, z), up); m.Vtx(Mesh.W(b.X, b.Y, z), up); m.Vtx(Mesh.W(c.X, c.Y, z), up); l.RemoveAt(i); break; }
        }
        static void Stall(Mesh m, double x, double y, double w, uint col)
        {
            if (w <= 0) return; double h = w / 2, d = 9; m.Col(0x6A4630, 0.2); m.Prism(new[] { new V2(x - h, y - d), new V2(x + h, y - d), new V2(x + h, y + d), new V2(x - h, y + d) }, 22, 34, 0.5); m.Col(0xFFC870, 0.1, 1.2); m.Quad(Mesh.W(x - h + 3, y + d + 0.3, 25), Mesh.W(x + h - 3, y + d + 0.3, 25), Mesh.W(x + h - 3, y + d + 0.3, 33), Mesh.W(x - h + 3, y + d + 0.3, 33));
            const int N = 6; for (int i = 0; i < N; i++) { double a = x - h - 2 + (w + 4) * i / N, b = x - h - 2 + (w + 4) * (i + 1) / N; m.Col(i % 2 == 0 ? col : 0xF6E7C6, 0.25, 0.06); m.Quad(Mesh.W(a, y + d + 6, 35), Mesh.W(b, y + d + 6, 35), Mesh.W(b, y, 46), Mesh.W(a, y, 46)); m.Quad(Mesh.W(a, y - d - 4, 36), Mesh.W(b, y - d - 4, 36), Mesh.W(b, y, 46), Mesh.W(a, y, 46)); }
        }

        // ───────────────────────── 연출 ─────────────────────────
        public void On(Cue c)
        {
            V3 p = Mesh.W(c.P.X, c.P.Y, 22);
            switch (c.Name)
            {
                case "bumper": _bumpHit[(int)c.Val] = 1; Burst(p + new V3(0, 0, 14), 7, 260, 0xFFB050, 4, 0.35f); break;
                case "sling": _slingHit[(int)c.Val] = 1; Burst(p, 4, 200, 0xFFFFFF, 3, 0.25f); break;
                case "drum": _drumHit = 1; Ring(p + new V3(0, 0, 18), 0xFFD080, 60, 0.45f); break;
                case "drop": Burst(p, 6, 180, 0xFFC060, 3.5f, 0.35f); break;
                case "kite": { int i = (int)c.Val; _kiteHit[i] = 1; Burst(p, 5, 160, 0x60C0FF, 3.5f, 0.35f); break; }
                case "spin": if (_r.Next(3) == 0) Burst(p + new V3(_r.Next(-20, 20), 0, 0), 1, 120, c.Val > 0 ? 0x60C0FFu : 0xFFE0A0u, 3, 0.4f); break;
                case "complete": case "bank": case "stage": Chase(0.8); Ring(p, 0xFFD080, 90, 0.6f); break;
                case "rampdone": Chase(0.6); break;
                case "skill": case "combo": Ring(p, 0x80FFC0, 70, 0.5f); break;
                case "secret": Flash(0.5, 0xB080FF); Fireworks(2, 0xB58CFF); break;
                case "lock": Flash(0.35, 0x3DDC97); Fireworks(1, 0x3DDC97); break;
                case "multi": Flash(0.8, 0xFFB060); Fireworks(6); break;
                case "jackpot": Flash(0.55, 0xFF6040); Fireworks(3); break;
                case "super": case "wizard": Flash(0.9, 0xFFD070); Fireworks(9); break;
                case "missiondone": case "extra": Flash(0.45, 0x60FFB0); Fireworks(4); break;
                case "mission": Flash(0.25, 0xFFB347); Chase(1); break;
                case "saved": Flash(0.3, 0x60C0FF); break;
                case "tilt": Flash(0.4, 0xFF2020); break;
                case "pts": if (c.Val >= 2500) { _pop.Add(new Pop { P = p + new V3(0, 0, 14), V = (long)c.Val, Big = c.Val >= 25000 }); if (_pop.Count > 8) _pop.RemoveAt(0); } break;
                case "well": Ring(p, 0x3DDC97, 34, 0.4f); break;
                case "nudge": _shake = 1; break;
            }
        }
        void Flash(double a, uint c) { _flash = Math.Max(_flash, a * (CalmFlash ? 0.18 : 1)); _flashCol = c; }
        void Chase(double a) => _shotGlow = Math.Max(_shotGlow, a * (CalmFlash ? 0.4 : 1));
        void Burst(V3 p, int n, double v, uint c, float size, float life) { if (CalmFlash) n = (n + 1) / 2; for (int i = 0; i < n && _sp.Count < 600; i++) { double a = _r.NextDouble() * 6.283, u = _r.NextDouble(); _sp.Add(new Spark { P = p, V = new V3(Math.Cos(a) * v * (0.4 + u), Math.Sin(a) * v * (0.4 + u), v * (0.2 + _r.NextDouble() * 0.7)), Life = life, Max = life, Size = size, C = c }); } }
        void Ring(V3 p, uint c, float size, float life) { if (_sp.Count < 600) _sp.Add(new Spark { P = p, Life = life, Max = life, Size = size, C = c, Ring = true }); }
        readonly List<KeyValuePair<double, uint>> _fw = new List<KeyValuePair<double, uint>>();
        void Fireworks(int n, uint col = 0) { if (CalmFlash) n = Math.Max(1, n / 3); for (int i = 0; i < n; i++) _fw.Add(new KeyValuePair<double, uint>(Time + i * 0.22, col != 0 ? col : new[] { 0xFF6A4Au, 0xFFC04Au, 0x60E0A0u, 0x60B0FFu, 0xE080FFu }[_r.Next(5)])); }
        public void Reset() { _sp.Clear(); _pop.Clear(); _fw.Clear(); _flash = 0; }

        public void Step(double dt, Game g) => Animate(dt, g);
        void Animate(double dt, Game g)
        {
            Time += dt; double k = Math.Exp(-dt * 9); for (int i = 0; i < 3; i++) { _bumpHit[i] *= Math.Exp(-dt * 7); _kiteHit[i] *= (float)k; } for (int i = 0; i < 2; i++) _slingHit[i] *= Math.Exp(-dt * 14); _drumHit *= Math.Exp(-dt * 6); _flash *= Math.Exp(-dt * 3.2); _shotGlow *= Math.Exp(-dt * 1.6); _shake *= Math.Exp(-dt * 8);
            for (int i = 0; i < 4; i++) { float to = ((LanternTable)g.T).DropDown(i) ? -26 : 0; _dropZ[i] += (to - _dropZ[i]) * (float)(1 - Math.Exp(-dt * 26)); }
            for (int i = _fw.Count - 1; i >= 0; i--) if (_fw[i].Key <= Time) { V3 p = new V3(_r.Next(-190, 190), _r.Next(-120, 420), 120 + _r.Next(60)); uint c = _fw[i].Value; for (int q = 0; q < 34 && _sp.Count < 600; q++) { double a = _r.NextDouble() * 6.283, z = _r.NextDouble() * 2 - 1, s = Math.Sqrt(1 - z * z), v = 190 + _r.NextDouble() * 60; _sp.Add(new Spark { P = p, V = new V3(Math.Cos(a) * s * v, Math.Sin(a) * s * v, z * v), Life = 0.9f, Max = 0.9f, Size = 4.6f, C = c }); } _fw.RemoveAt(i); }
            for (int i = _sp.Count - 1; i >= 0; i--) { var s = _sp[i]; s.Life -= (float)dt; if (s.Life <= 0) { _sp.RemoveAt(i); continue; } if (!s.Ring) { s.P += s.V * dt; s.V = s.V * Math.Exp(-dt * 2.2) - new V3(0, 60 * dt, 240 * dt); } _sp[i] = s; }
            for (int i = _pop.Count - 1; i >= 0; i--) { var p = _pop[i]; p.T += dt; if (p.T > (p.Big ? 1.4 : 0.9)) _pop.RemoveAt(i); else _pop[i] = p; }
        }
        public IEnumerable<(float x, float y, long v, float a, bool big)> Pops() { foreach (var p in _pop) { float x, y; Project(p.P + new V3(0, 30 + 40 * p.T, 0), out x, out y); double life = p.Big ? 1.4 : 0.9; yield return (x, y, p.V, (float)Math.Min(1, (life - p.T) * 4), p.Big); } }

        // ───────────────────────── 그리기 ─────────────────────────
        void Size(int w, int h)
        {
            if (w == _w && h == _h) return; _w = w; _h = h; Free(); _ms = _d.Texture(w, h, 10, 0x20, 1, 4, null, 0); _msRtv = _d.Rtv(_ms); _dep = _d.Texture(w, h, 39, 0x40, 1, 4, null, 0); _depDsv = _d.Dsv(_dep, 40, true); _hdr = _d.Texture(w, h, 10, 0x20 | 8, 1, 1, null, 0); _hdrSrv = _d.Srv(_hdr);
            for (int i = 0; i < 6; i++) { _bw[i] = Math.Max(1, w >> (i + 1)); _bh[i] = Math.Max(1, h >> (i + 1)); _bt[i] = _d.Texture(_bw[i], _bh[i], 10, 0x20 | 8, 1, 1, null, 0); _bs[i] = _d.Srv(_bt[i]); _br[i] = _d.Rtv(_bt[i]); }
        }
        void Free() { Dx.Rel(ref _msRtv); Dx.Rel(ref _ms); Dx.Rel(ref _depDsv); Dx.Rel(ref _dep); Dx.Rel(ref _hdrSrv); Dx.Rel(ref _hdr); for (int i = 0; i < 6; i++) { Dx.Rel(ref _bs[i]); Dx.Rel(ref _br[i]); Dx.Rel(ref _bt[i]); } }

        void Obj(float[] world, uint tint, double emR, double emG, double emB) { Buffer.BlockCopy(world, 0, _obj, 0, 64); _obj[16] = Mesh.Lin(tint >> 16); _obj[17] = Mesh.Lin(tint >> 8); _obj[18] = Mesh.Lin(tint); _obj[19] = 1; _obj[20] = (float)emR; _obj[21] = (float)emG; _obj[22] = (float)emB; _obj[23] = 0; _d.Write(_cbObj, _obj, 24); }
        void Put(Mesh m, float[] world, uint tint = 0xFFFFFF, double er = 1, double eg = 1, double eb = 1) { Obj(world, tint, er, eg, eb); _d.Verts(m.Buf, Mesh.Stride * 4); _d.Draw(m.N); }

        /// <summary>테이블이 (rx, ry, rw, rh) 픽셀 칸에 꽉 차게 들어가도록 눈 위치 · 배율을 정함</summary>
        void Camera(int w, int h, float rx, float ry, float rw, float rh)
        {
            double tilt = 0.60, dist = 2300; V3 at = new V3(0, 0, 0); _eye = new V3(0, -Math.Sin(tilt) * dist, Math.Cos(tilt) * dist); var view = Mx.Look(_eye, at, new V3(0, Math.Cos(tilt), Math.Sin(tilt)));
            float x0 = 9, x1 = -9, y0 = 9, y1 = -9; foreach (double x in new[] { -16.0, 530 }) foreach (double y in new[] { -16.0, 1088 }) foreach (double z in new[] { 0.0, 60 }) { if (z > 40 && y > 500) continue; V3 p = Mesh.W(x, y, z); float vx = p.X * view[0] + p.Y * view[4] + p.Z * view[8] + view[12], vy = p.X * view[1] + p.Y * view[5] + p.Z * view[9] + view[13], vz = -(p.X * view[2] + p.Y * view[6] + p.Z * view[10] + view[14]); x0 = Math.Min(x0, vx / vz); x1 = Math.Max(x1, vx / vz); y0 = Math.Min(y0, vy / vz); y1 = Math.Max(y1, vy / vz); }
            float k = Math.Min(rw / (x1 - x0), rh / (y1 - y0)); double sh = CalmShake ? 0 : 1; SX = k * 2 / w; SY = k * 2 / h; OX = (rx + rw / 2) / w * 2 - 1 - (x0 + x1) / 2 * SX; OY = 1 - (ry + rh / 2) / h * 2 - (y0 + y1) / 2 * SY;
            const float n = 800, f = 3600; var pr = new float[16]; pr[0] = SX; pr[5] = SY; pr[8] = -OX; pr[9] = -OY; pr[10] = f / (n - f); pr[11] = -1; pr[14] = n * f / (n - f); _vp = Mx.Mul(view, pr);
        }
        public void Project(V3 p, out float x, out float y) { float cx = p.X * _vp[0] + p.Y * _vp[4] + p.Z * _vp[8] + _vp[12], cy = p.X * _vp[1] + p.Y * _vp[5] + p.Z * _vp[9] + _vp[13], cw = p.X * _vp[3] + p.Y * _vp[7] + p.Z * _vp[11] + _vp[15]; x = (cx / cw + 1) / 2 * _w; y = (1 - cy / cw) / 2 * _h; }
        /// <summary>화면 점 → 테이블 바닥 좌표 (연습에서 공 놓기)</summary>
        public V2 Pick(float sx, float sy) { V2 q = new V2(257, 533); if (_vp == null) return q; for (int i = 0; i < 12; i++) { float x, y, xx, xy, yx, yy; Project(Mesh.W(q.X, q.Y, 13), out x, out y); Project(Mesh.W(q.X + 1, q.Y, 13), out xx, out xy); Project(Mesh.W(q.X, q.Y + 1, 13), out yx, out yy); double a = xx - x, b = yx - x, c = xy - y, d = yy - y, det = a * d - b * c, ex = sx - x, ey = sy - y; q = new V2(q.X + (ex * d - b * ey) / det, q.Y + (a * ey - c * ex) / det); } return q; }

        void Quad3(V3 c, V3 ax, V3 ay, uint col, float k0, float k1, float ext)
        {
            if (_dn + 6 * DecStride > _dec.Length) return; float r = (col >> 16 & 255) / 255f, g = (col >> 8 & 255) / 255f, b = (col & 255) / 255f; float[] us = { -1, -1, 1, -1, 1, 1, -1, -1, 1, 1, -1, 1 };
            for (int i = 0; i < 6; i++) { float u = us[i * 2] * ext, v = us[i * 2 + 1] * ext; V3 p = c + ax * u + ay * v; _dec[_dn++] = p.X; _dec[_dn++] = p.Y; _dec[_dn++] = p.Z; _dec[_dn++] = u; _dec[_dn++] = v; _dec[_dn++] = r; _dec[_dn++] = g; _dec[_dn++] = b; _dec[_dn++] = 1; _dec[_dn++] = k0; _dec[_dn++] = k1; }
        }
        double Level(Light l)
        {
            double fl = l.FlashT > 0 ? (CalmFlash ? 1.1 : 1.8) : 0, t = Time; double v = 0; switch (l.St) { case 1: v = 0.85; break; case 2: v = 0.15 + 0.85 * Math.Pow(0.5 + 0.5 * Math.Sin(t * 5.0), 1.5); break; case 3: v = CalmFlash ? 0.35 + 0.65 * (0.5 + 0.5 * Math.Sin(t * 6)) : (t * 5.0 % 1 < 0.55 ? 1.15 : 0.12); break; }
            return Math.Max(v, fl);
        }

        struct PL { public V3 P; public float R, Cr, Cg, Cb, I; } readonly List<PL> _pl = new List<PL>();
        void Lamp(V3 p, double r, uint c, double i) { if (i < 0.02) return; _pl.Add(new PL { P = p, R = (float)r, Cr = Mesh.Lin(c >> 16) * (float)i, Cg = Mesh.Lin(c >> 8) * (float)i, Cb = Mesh.Lin(c) * (float)i, I = (float)(i * r) }); }

        public void Render(Game g, double dt, int w, int h, float rx, float ry, float rw, float rh, uint back, bool light)
        {
            Size(w, h); Animate(dt, g); g.T.UpdateLights(); var W = g.W; double sh = CalmShake ? 0.25 : 1; Camera(w, h, rx + (float)(W.Shake.X * sh * rw / 514 * 1.2), ry + (float)(W.Shake.Y * sh * rh / 1067 * 1.2), rw, rh);
            bool dark = g.Tilted; double dim = dark ? 0.35 : 1;
            _pl.Clear(); double cz = CalmFlash ? 0.5 : 1; for (int i = 0; i < 3; i++) { var c = (Circle)W.Cols.Find(x => x.Id == LanternTable.BUMP + i); Lamp(Mesh.W(c.C.X, c.C.Y, 40), 130, 0xFFB060, (0.55 + 2.6 * cz * _bumpHit[i]) * dim); }
            foreach (var l in g.T.Lights) { double v = Level(l); if (v > 0.3) Lamp(Mesh.W(l.P.X, l.P.Y, 14), 34 + l.Size * 2.6, l.Color, v * 0.8); }
            for (int i = 0; i < 6; i++) { double a = -Math.PI * 0.95 + i * Math.PI * 0.9 / 5; Lamp(Mesh.W(257 + Math.Cos(a) * 235, 257 + Math.Sin(a) * 235, 50), 150, i % 2 == 0 ? 0xFF9A50u : 0xFFC880u, (0.75 + 1.2 * _shotGlow) * dim); }
            if (_flash > 0.02) { Lamp(new V3(0, 260, 170), 620, _flashCol, _flash * 1.6); Lamp(new V3(0, -200, 170), 620, _flashCol, _flash * 1.4); }
            if (_drumHit > 0.05) Lamp(Mesh.W(40, 592, 30), 120, 0xFFC060, _drumHit * 2 * cz);
            _pl.Sort((a, b) => b.I.CompareTo(a.I)); int np = Math.Min(20, _pl.Count);

            V3 sun = new V3(-0.32, 0.30, 0.90).Norm; var lview = Mx.Look(sun * 1500, new V3(0, 0, 0), new V3(0, 1, 0)); var lvp = Mx.Mul(lview, Mx.Ortho(620, 1180, 800, 2200));
            Buffer.BlockCopy(_vp, 0, _frame, 0, 64); Buffer.BlockCopy(lvp, 0, _frame, 64, 64); int o = 32; Action<double, double, double, double> put = (a, b, c, d) => { _frame[o++] = (float)a; _frame[o++] = (float)b; _frame[o++] = (float)c; _frame[o++] = (float)d; };
            double am = light ? 1.25 : 1.0; put(_eye.X, _eye.Y, _eye.Z, Time); put(sun.X, sun.Y, sun.Z, 0.95 * am * Bright * dim); put(0.44 * am * Bright * dim, 0.42 * am * Bright * dim, 0.58 * am * Bright * dim, light ? 1 : 0);
            for (int i = 0; i < 20; i++) if (i < np) put(_pl[i].P.X, _pl[i].P.Y, _pl[i].P.Z, 1 / _pl[i].R); else put(0, 0, 0, 1); for (int i = 0; i < 20; i++) if (i < np) put(_pl[i].Cr, _pl[i].Cg, _pl[i].Cb, 0); else put(0, 0, 0, 0); put(np, 0, 1, 0);
            _d.Write(_cbFrame, _frame, 208); _d.Const(0, _cbFrame); _d.Const(1, _cbObj); _d.Samp(0, _sLin); _d.Samp(1, _sCmp); _d.Samp(2, _sAniso);

            // 그림자
            _d.Tex(1, IntPtr.Zero); _d.Target(IntPtr.Zero, _shDsv); _d.ClearDepth(_shDsv); _d.Viewport(0, 0, 2048, 2048); _d.State(_bNone, _dOn, _rsShadow); _d.Shader(_vsShadow, IntPtr.Zero, _layMesh); Solid(g); Balls(g);
            // 본 그림
            _d.Target(_msRtv, _depDsv); _d.Clear(_msRtv, 0, 0, 0, 0); _d.ClearDepth(_depDsv); _d.Viewport(0, 0, w, h); _d.State(_bNone, _dOn, _rs); _d.Tex(0, _fieldSrv); _d.Tex(1, _shSrv);
            _d.Shader(_vsMesh, _psField, _layMesh); Put(_field, Mx.Id()); _d.Shader(_vsMesh, _psMesh, _layMesh); Solid(g); _d.Shader(_vsBall, _psBall, _layMesh); Balls(g);
            // 바닥 불빛
            _dn = 0; foreach (var l in g.T.Lights) { double v = Level(l); if (v <= 0.01) continue; double ca = Math.Cos(l.Ang), sa = Math.Sin(l.Ang), z = l.Size; Quad3(Mesh.W(l.P.X, l.P.Y, 0.4), new V3(ca * z, -sa * z, 0), new V3(sa * z, ca * z, 0), l.Color, (float)ShapeId(l.Shape), (float)v, 2.1f); }
            if (_dn > 0) { _d.State(_bAdd, _dRead, _rs); _d.Shader(_vsDecal, _psDecal, _layDecal); _d.Write(_vbDecal, _dec, _dn); _d.Verts(_vbDecal, DecStride * 4); _d.Draw(_dn / DecStride); }
            _d.State(_bAlpha, _dRead, _rs); _d.Shader(_vsMesh, _psMesh, _layMesh); Put(_glass, Mx.Id(), 0xFFFFFF, 0.6 + _shotGlow, 0.5 + _shotGlow, 0.4 + _shotGlow);
            // 불똥
            _dn = 0; V3 ax = new V3(1, 0, 0), ay = new V3(0, Math.Cos(0.6), Math.Sin(0.6)); foreach (var s in _sp) { float a = s.Life / s.Max; if (s.Ring) Quad3(s.P, new V3(s.Size * (1.15 - a), 0, 0), new V3(0, s.Size * (1.15 - a), 0), s.C, 1, a * (CalmFlash ? 0.5f : 1.2f), 1); else Quad3(s.P, ax * (s.Size * 1.6), ay * (s.Size * 1.6), s.C, 0, a * 2.4f, 1); }
            if (_dn > 0) { _d.State(_bAdd, _dRead, _rs); _d.Shader(_vsDecal, _psSpark, _layDecal); _d.Write(_vbDecal, _dec, _dn); _d.Verts(_vbDecal, DecStride * 4); _d.Draw(_dn / DecStride); }
            _d.Resolve(_hdr, _ms, 10);
            // 번짐
            _d.State(_bNone, _dOff, _rs); _d.Shader(_vsFull, _psDown, IntPtr.Zero); IntPtr src = _hdrSrv; int sw = w, shh = h; for (int i = 0; i < 6; i++) { _d.Tex(2, IntPtr.Zero); _d.Target(_br[i], IntPtr.Zero); _d.Viewport(0, 0, _bw[i], _bh[i]); Post(0.5f / sw, 0.5f / shh, i == 0 ? 0.95f : 0, 0); _d.Tex(2, src); _d.Draw(3); src = _bs[i]; sw = _bw[i]; shh = _bh[i]; }
            _d.State(_bAdd, _dOff, _rs); _d.Shader(_vsFull, _psUp, IntPtr.Zero); for (int i = 4; i >= 0; i--) { _d.Tex(2, IntPtr.Zero); _d.Target(_br[i], IntPtr.Zero); _d.Viewport(0, 0, _bw[i], _bh[i]); Post(1f / _bw[i + 1], 1f / _bh[i + 1], 0, 0.85f); _d.Tex(2, _bs[i + 1]); _d.Draw(3); }
            _d.State(_bNone, _dOff, _rs); _d.Tex(2, IntPtr.Zero); _d.Target(_d.BackRtv, IntPtr.Zero); _d.Viewport(0, 0, w, h); _obj[16] = CalmFlash ? 0.28f : 0.42f; _obj[17] = light ? 0.2f : 1; _obj[18] = _obj[19] = 0; _obj[20] = (back >> 16 & 255) / 255f; _obj[21] = (back >> 8 & 255) / 255f; _obj[22] = (back & 255) / 255f; _d.Write(_cbObj, _obj, 24); _d.Shader(_vsFull, _psFinal, IntPtr.Zero); _d.Tex(2, _hdrSrv); _d.Tex(3, _bs[0]); _d.Draw(3); _d.Tex(2, IntPtr.Zero); _d.Tex(3, IntPtr.Zero);
        }
        static int ShapeId(Sh s) { switch (s) { case Sh.Circle: return 0; case Sh.Arrow: return 1; case Sh.Bar: return 2; case Sh.Moon: return 3; case Sh.Sun: return 4; case Sh.Star: return 5; case Sh.Diamond: return 6; default: return 7; } }
        void Post(float a, float b, float c, float d) { _obj[16] = a; _obj[17] = b; _obj[18] = c; _obj[19] = d; _d.Write(_cbObj, _obj, 24); }

        void Solid(Game g)
        {
            var W = g.W; Put(_static, Mx.Id()); Put(_gate, Mx.Id());
            for (int i = 0; i < 3; i++) { var c = (Circle)W.Cols.Find(x => x.Id == LanternTable.BUMP + i); double b = _bumpHit[i], e = g.Tilted ? 0.05 : 0.45 + 0.1 * Math.Sin(Time * 2 + i * 2) + b * (CalmFlash ? 0.8 : 2.6); Put(_bump, Mx.Mul(Mx.Scale(1 + b * 0.05, 1 + b * 0.05, 1 - b * 0.10), Mx.Move(Mesh.W(c.C.X, c.C.Y, 0))), 0xFFFFFF, e * 1.0, e * 0.62, e * 0.34); }
            { double b = _drumHit; Put(_drum, Mx.Mul(Mx.Scale(1 + b * 0.04, 1 + b * 0.04, 1 - b * 0.12), Mx.Move(Mesh.W(6, 592, 0))), 0xFFFFFF, 0.6 + b * 3, 0.5 + b * 2.2, 0.35 + b); }
            foreach (var f in W.Flips) Put(_flip, Mx.Mul(Mx.RotZ(-f.Ang), Mx.Move(Mesh.W(f.P.X, f.P.Y, 0))));
            foreach (var s in W.Spinners) Put(_spin, Mx.Mul(Mx.RotX(s.Ang), Mx.Move(Mesh.W((s.A.X + s.B.X) / 2, s.A.Y, 19))));
            for (int i = 0; i < 4; i++) if (_dropZ[i] > -25) Put(_drop[i], Mx.Move(new V3(0, 0, _dropZ[i]))); for (int i = 0; i < 3; i++) Put(_kite[i], Mx.Move(new V3(_kiteHit[i] * 2.5, 0, 0)), 0xFFFFFF, 0.5 + _kiteHit[i] * 3, 0.5 + _kiteHit[i] * 3, 0.5 + _kiteHit[i] * 3);
            double pull = g.Pull * 46, py = 998 + pull; Put(_rod, Mx.Move(Mesh.W(484.5, py, 13))); Put(_coil, Mx.Mul(Mx.Scale(1, 60 - pull, 1), Mx.Move(Mesh.W(484.5, py + 5, 13))));
            for (int i = 0; i < 26; i++) { double a = -Math.PI * 0.955 + i * Math.PI * 0.91 / 25, tw = 0.75 + 0.25 * Math.Sin(Time * 1.7 + i * 1.3), ch = _shotGlow > 0.03 ? Math.Pow(0.5 + 0.5 * Math.Sin(Time * 14 - i * 0.7), 4) * _shotGlow * 2.5 : 0, e = (g.Tilted ? 0.05 : tw + ch); uint c = i % 3 == 0 ? 0xFF6A48u : i % 3 == 1 ? 0xFFD28Au : 0x6CB8FFu; Put(_lamp, Mx.Move(Mesh.W(257 + Math.Cos(a) * 252, 257 + Math.Sin(a) * 252, 46)), c, Mesh.Lin(c >> 16) * e * 1.5, Mesh.Lin(c >> 8) * e * 1.5, Mesh.Lin(c) * e * 1.5); }
        }
        void Balls(Game g)
        {
            foreach (var b in g.W.Balls)
            {
                double z = World.R + b.Z; if (b.St == BState.Hole) z = Math.Max(-20, World.R - b.HoldTick * 0.16); if (z < -12) continue; double q0 = b.Q0, x = b.Q1, y = b.Q2, zz = b.Q3; var m = Mx.Id();   // y 를 뒤집은 좌표로 (F R F)
                m[0] = (float)(1 - 2 * (y * y + zz * zz)); m[4] = -(float)(2 * (x * y - q0 * zz)); m[8] = (float)(2 * (x * zz + q0 * y)); m[1] = -(float)(2 * (x * y + q0 * zz)); m[5] = (float)(1 - 2 * (x * x + zz * zz)); m[9] = -(float)(2 * (y * zz - q0 * x)); m[2] = (float)(2 * (x * zz - q0 * y)); m[6] = -(float)(2 * (y * zz + q0 * x)); m[10] = (float)(1 - 2 * (x * x + y * y));
                V3 p = Mesh.W(b.P.X, b.P.Y, z); m[12] = p.X; m[13] = p.Y; m[14] = p.Z; Put(_ball, m);
            }
        }
        public void Dispose() { Free(); Dx.Rel(ref _fieldSrv); Dx.Rel(ref _fieldTex); }
    }
}
