// 테이블 바닥 그림: 모두 코드로 그린다 (밤 장터 · 달 · 산 · 천막 · 꽃무늬 단청 색). 알파 = 불빛 창에 찍힌 글자 자리.
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Linq;
using System.Runtime.InteropServices;
using PinbNow.Core;

namespace PinbNow
{
    internal static class Art
    {
        static readonly Color Navy = Color.FromArgb(17, 22, 52), Plum = Color.FromArgb(62, 28, 62), Teal = Color.FromArgb(30, 124, 112), Red = Color.FromArgb(196, 58, 44), Ochre = Color.FromArgb(222, 158, 52), Cream = Color.FromArgb(246, 226, 186);
        public static FontFamily Font = new[] { "Malgun Gothic", "Segoe UI", "Arial" }.Select(n => { try { return new FontFamily(n); } catch { return null; } }).First(f => f != null);

        static Color C(uint c, int a = 255) => Color.FromArgb(a, (int)(c >> 16 & 255), (int)(c >> 8 & 255), (int)(c & 255));
        static Color Mix(Color a, Color b, double t) => Color.FromArgb((int)(a.R + (b.R - a.R) * t), (int)(a.G + (b.G - a.G) * t), (int)(a.B + (b.B - a.B) * t));

        public static byte[] Field(Table t, bool en, double s, out int w, out int h)
        {
            w = (int)(514 * s); h = (int)(1067 * s); var data = new byte[w * h * 4];
            using (var bmp = new Bitmap(w, h, PixelFormat.Format32bppRgb)) using (var lab = new Bitmap(w, h, PixelFormat.Format32bppRgb))
            {
                using (var g = Graphics.FromImage(bmp)) { g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = TextRenderingHint.AntiAlias; g.PixelOffsetMode = PixelOffsetMode.HighQuality; g.ScaleTransform((float)s, (float)s); Paint(g, t, en); Inserts(g, t); }
                using (var g = Graphics.FromImage(lab)) { g.Clear(Color.White); g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = TextRenderingHint.AntiAlias; g.ScaleTransform((float)s, (float)s); foreach (var l in t.Lights) if (!l.Label.Empty) Label(g, l, en, Brushes.Black); }
                var r = new Rectangle(0, 0, w, h); var a = bmp.LockBits(r, ImageLockMode.ReadOnly, PixelFormat.Format32bppRgb); var b = lab.LockBits(r, ImageLockMode.ReadOnly, PixelFormat.Format32bppRgb); var ra = new byte[w * 4]; var rb = new byte[w * 4];
                for (int y = 0; y < h; y++) { Marshal.Copy(a.Scan0 + y * a.Stride, ra, 0, w * 4); Marshal.Copy(b.Scan0 + y * b.Stride, rb, 0, w * 4); int o = y * w * 4; for (int x = 0; x < w * 4; x += 4) { data[o + x] = ra[x + 2]; data[o + x + 1] = ra[x + 1]; data[o + x + 2] = ra[x]; data[o + x + 3] = rb[x]; } }
                bmp.UnlockBits(a); lab.UnlockBits(b);
            }
            return data;
        }

        static void Glow(Graphics g, float x, float y, float r, Color c, int a) { using (var p = new GraphicsPath()) { p.AddEllipse(x - r, y - r, r * 2, r * 2); using (var b = new PathGradientBrush(p) { CenterColor = Color.FromArgb(a, c), SurroundColors = new[] { Color.FromArgb(0, c) } }) g.FillPath(b, p); } }
        static void Petals(Graphics g, float x, float y, float r, int n, Color a, Color b, float turn = 0)
        {
            for (int i = 0; i < n; i++)
            {
                var st = g.Save(); g.TranslateTransform(x, y); g.RotateTransform(360f * i / n + turn); float w = r * 2.6f / n;
                using (var p = new GraphicsPath()) { p.AddBezier(0, 0, -w * 1.3f, -r * 0.45f, -w, -r * 0.95f, 0, -r); p.AddBezier(0, -r, w, -r * 0.95f, w * 1.3f, -r * 0.45f, 0, 0); using (var br = new SolidBrush(a)) g.FillPath(br, p); using (var pen = new Pen(b, 0.9f)) g.DrawPath(pen, p); }
                g.Restore(st);
            }
        }
        static void Cloud(Graphics g, float x, float y, float s, Color c)
        {
            using (var pen = new Pen(c, 2.0f * s) { StartCap = LineCap.Round, EndCap = LineCap.Round }) { g.DrawArc(pen, x, y, 22 * s, 22 * s, 120, 270); g.DrawArc(pen, x + 6 * s, y + 6 * s, 10 * s, 10 * s, 40, 290); g.DrawArc(pen, x + 17 * s, y - 7 * s, 26 * s, 26 * s, 150, 240); g.DrawArc(pen, x + 25 * s, y + 1 * s, 11 * s, 11 * s, 60, 290); g.DrawArc(pen, x + 39 * s, y + 2 * s, 19 * s, 19 * s, 200, 230); g.DrawLine(pen, x + 4 * s, y + 21 * s, x + 54 * s, y + 21 * s); }
        }
        static void Awning(Graphics g, float x, float y, float w, float h, Color a, Color b, float rot)
        {
            var st = g.Save(); g.TranslateTransform(x, y); g.RotateTransform(rot); const int N = 6; float k = w / N;
            for (int i = 0; i < N; i++) using (var p = new GraphicsPath()) { float l = -w / 2 + i * k, tl = l * 0.74f, tr = (l + k) * 0.74f; p.AddLine(tl, -h, tr, -h); p.AddLine(tr, -h, l + k, 0); p.AddArc(l, -k / 2, k, k, 0, 180); p.CloseFigure(); using (var br = new SolidBrush(i % 2 == 0 ? a : b)) g.FillPath(br, p); }
            using (var pen = new Pen(Color.FromArgb(120, 20, 10, 20), 1)) g.DrawLine(pen, -w / 2, 0, w / 2, 0); g.Restore(st);
        }

        static void Paint(Graphics g, Table t, bool en)
        {
            var R = new Random(20); using (var b = new LinearGradientBrush(new Rectangle(0, -2, 514, 1072), Navy, Plum, 90f)) { b.InterpolationColors = new ColorBlend { Positions = new[] { 0f, .34f, .5f, .78f, 1f }, Colors = new[] { Color.FromArgb(14, 20, 50), Color.FromArgb(30, 34, 80), Color.FromArgb(74, 36, 74), Color.FromArgb(56, 24, 48), Color.FromArgb(26, 14, 30) } }; g.FillRectangle(b, 0, 0, 514, 1067); }
            // 별
            for (int i = 0; i < 240; i++) { float x = R.Next(514), y = (float)(Math.Pow(R.NextDouble(), 1.4) * 430), r = 0.3f + (float)R.NextDouble() * 0.9f; using (var b = new SolidBrush(Color.FromArgb(90 + R.Next(130), 255, 244, 214))) g.FillEllipse(b, x - r, y - r, r * 2, r * 2); }
            // 큰 달 (범퍼 마당 아래) + 토끼 그림자
            Glow(g, 243, 218, 210, Color.FromArgb(255, 226, 160), 110); using (var p = new GraphicsPath()) { p.AddEllipse(243 - 112, 218 - 112, 224, 224); using (var b = new PathGradientBrush(p) { CenterPoint = new PointF(215, 180), CenterColor = Color.FromArgb(252, 236, 196), SurroundColors = new[] { Color.FromArgb(222, 176, 104) } }) g.FillPath(b, p); }
            using (var b = new SolidBrush(Color.FromArgb(46, 150, 104, 60))) { g.FillEllipse(b, 160, 236, 40, 30); g.FillEllipse(b, 300, 130, 26, 20); g.FillEllipse(b, 180, 130, 18, 14); g.FillEllipse(b, 290, 272, 34, 24); }
            using (var b = new SolidBrush(Color.FromArgb(70, 120, 76, 50))) { g.FillEllipse(b, 214, 214, 56, 40); g.FillEllipse(b, 254, 196, 30, 28); g.FillEllipse(b, 262, 160, 9, 42); g.FillEllipse(b, 274, 162, 9, 40); g.FillEllipse(b, 206, 236, 14, 14); }
            foreach (var c in new[] { new[] { 24f, 300, 0.9f }, new[] { 400f, 150, 0.8f }, new[] { 90f, 110, 0.7f }, new[] { 330f, 330, 0.9f }, new[] { 70f, 380, 0.8f } }) Cloud(g, c[0], c[1], c[2], Color.FromArgb(70, 190, 200, 240));
            // 산 세 겹
            Color[] mc = { Color.FromArgb(56, 58, 112), Color.FromArgb(48, 40, 88), Color.FromArgb(40, 26, 62) }; for (int k = 0; k < 3; k++) using (var p = new GraphicsPath())
                { var pts = new PointF[60]; for (int i = 0; i < 58; i++) { double x = i * 9.02; pts[i] = new PointF((float)x, (float)(392 + k * 30 - 30 * Math.Abs(Math.Sin(x * 0.0115 + k * 1.7)) - 16 * Math.Abs(Math.Sin(x * 0.031 + k)))); } pts[58] = new PointF(514, 620); pts[59] = new PointF(0, 620); p.AddPolygon(pts); using (var b = new LinearGradientBrush(new Rectangle(0, 340, 514, 290), mc[k], Color.FromArgb(0, 74, 36, 74), 90f)) g.FillPath(b, p); }
            // 돌바닥 고리
            const float cx = 237, cy = 700; for (int ring = 0; ring < 9; ring++) { float r = 128 + ring * 24; int n = 20 + ring * 4; for (int i = 0; i < n; i++) using (var p = new Pen(Color.FromArgb(26 - ring * 2, 255, 220, 190), 18) { StartCap = LineCap.Flat }) g.DrawArc(p, cx - r, cy - r, r * 2, r * 2, i * 360f / n + ring * 7, 360f / n - 2.2f); }
            Glow(g, cx, cy, 190, Color.FromArgb(255, 150, 70), 80);
            // 길 안내선: 플리퍼 → 각 길
            var to = new[] { "orbl", "rampl", "well", "alley", "rampr", "orbr" }; for (int i = 0; i < to.Length; i++) { var l = t.L(to[i]); float x0 = 237 + (i - 2.5f) * 14, x1 = (float)l.P.X, y1 = (float)l.P.Y + 26; for (int k = 0; k < 26; k++) { float f = k / 25f, x = x0 + (x1 - x0) * f, y = 860 + (y1 - 860) * f, r = 1.1f + 0.9f * f; if (Math.Pow(x - cx, 2) + Math.Pow(y - cy, 2) < 134 * 134) continue; using (var b = new SolidBrush(Color.FromArgb(110, 255, 206, 130))) g.FillEllipse(b, x - r, y - r, r * 2, r * 2); } }
            // 가운데 꽃무늬 광장
            using (var b = new SolidBrush(Color.FromArgb(235, 30, 22, 52))) g.FillEllipse(b, cx - 124, cy - 124, 248, 248); using (var p = new Pen(Ochre, 3)) g.DrawEllipse(p, cx - 124, cy - 124, 248, 248); using (var p = new Pen(Teal, 5)) g.DrawEllipse(p, cx - 118, cy - 118, 236, 236); using (var p = new Pen(Color.FromArgb(170, Cream), 1)) g.DrawEllipse(p, cx - 113.5f, cy - 113.5f, 227, 227);
            for (int i = 0; i < 36; i++) { double a = i * Math.PI / 18; float x = cx + (float)Math.Cos(a) * 118, y = cy + (float)Math.Sin(a) * 118; using (var b = new SolidBrush(i % 2 == 0 ? Red : Ochre)) g.FillEllipse(b, x - 2.1f, y - 2.1f, 4.2f, 4.2f); }
            Petals(g, cx, cy, 110, 16, Color.FromArgb(120, 30, 90, 100), Color.FromArgb(130, 90, 180, 170)); Petals(g, cx, cy, 74, 12, Color.FromArgb(150, 140, 40, 46), Color.FromArgb(150, 240, 160, 90), 15); Petals(g, cx, cy, 52, 8, Color.FromArgb(200, 40, 40, 90), Color.FromArgb(160, Cream));
            // 천막 다섯
            Color[] aw = { Red, Teal, Color.FromArgb(120, 70, 150), Ochre, Color.FromArgb(44, 98, 160) }; for (int i = 0; i < 5; i++) { double a = (-90 + (i - 2) * 33) * Math.PI / 180; Awning(g, cx + (float)Math.Cos(a) * 131, cy + (float)Math.Sin(a) * 131, 58, 20, aw[i], Cream, (i - 2) * 33); }
            // 아래쪽 단청 띠
            for (int m = 0; m < 2; m++) { Func<float, float> X = x => m == 0 ? x : 474 - x; using (var p = new GraphicsPath()) { p.AddPolygon(new[] { new PointF(X(8), 872), new PointF(X(140), 950), new PointF(X(160), 1067), new PointF(X(8), 1067) }); using (var b = new SolidBrush(Color.FromArgb(230, 32, 20, 40))) g.FillPath(b, p); } for (int i = 0; i < 6; i++) { float x = X(22 + i * 21), y = 905 + i * 12.4f; Petals(g, x, y, 10, 6, i % 2 == 0 ? Red : Teal, Cream); } }
            Cloud(g, 30, 670, 1.1f, Color.FromArgb(60, 255, 200, 150)); Cloud(g, 374, 660, 1.1f, Color.FromArgb(60, 255, 200, 150));
            // 발사 길
            using (var b = new SolidBrush(Color.FromArgb(200, 18, 14, 30))) g.FillRectangle(b, 466, 300, 40, 767); for (int i = 0; i < 12; i++) using (var p = new Pen(Color.FromArgb(150, Mix(Teal, Ochre, i / 11.0)), 3) { LineJoin = LineJoin.Round }) g.DrawLines(p, new[] { new PointF(475, 920 - i * 46), new PointF(484.5f, 910 - i * 46), new PointF(494, 920 - i * 46) });
            // 제목
            using (var f = new Font(Font, en ? 15 : 20, FontStyle.Bold, GraphicsUnit.Pixel)) using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center }) { g.DrawString(t.Name.Get(en), f, new SolidBrush(Color.FromArgb(235, Ochre)), new PointF(237, 838), sf); }
        }

        /// <summary>꺼진 불빛 창 (켜진 빛은 셰이더가 더함)</summary>
        static void Inserts(Graphics g, Table t)
        {
            foreach (var l in t.Lights)
            {
                var st = g.Save(); g.TranslateTransform((float)l.P.X, (float)l.P.Y); g.RotateTransform((float)(l.Ang * 57.29578)); float z = (float)l.Size; Color c = C(l.Color);
                using (var p = Path(l.Shape)) using (var m = new Matrix(z, 0, 0, z, 0, 0)) { p.Transform(m); using (var pen = new Pen(Color.FromArgb(150, 0, 0, 0), 3.2f)) g.DrawPath(pen, p); using (var b = new SolidBrush(Mix(Color.FromArgb(34, 26, 34), c, 0.22))) g.FillPath(b, p); using (var pen = new Pen(Mix(Color.FromArgb(90, 80, 80), c, 0.45), 1.0f)) g.DrawPath(pen, p); }
                g.Restore(st);
            }
        }
        public static GraphicsPath Path(Sh s)
        {
            var p = new GraphicsPath(FillMode.Winding);
            switch (s)
            {
                case Sh.Arrow: p.AddPolygon(new[] { new PointF(0, -1.12f), new PointF(0.98f, 0.35f), new PointF(0.36f, 0.35f), new PointF(0.36f, 0.96f), new PointF(-0.36f, 0.96f), new PointF(-0.36f, 0.35f), new PointF(-0.98f, 0.35f) }); break;
                case Sh.Bar: p.AddRectangle(new RectangleF(-1.2f, -0.6f, 2.4f, 1.2f)); break;
                case Sh.Diamond: p.AddPolygon(new[] { new PointF(0, -1.15f), new PointF(0.93f, 0), new PointF(0, 1.15f), new PointF(-0.93f, 0) }); break;
                case Sh.Star: { var q = new PointF[10]; for (int i = 0; i < 10; i++) { double a = i * Math.PI / 5 - Math.PI / 2, r = i % 2 == 0 ? 1.05 : 0.46; q[i] = new PointF((float)(Math.Cos(a) * r), (float)(Math.Sin(a) * r)); } p.AddPolygon(q); break; }
                case Sh.Sun: { var q = new PointF[64]; for (int i = 0; i < 64; i++) { double a = i * Math.PI / 32, r = 0.76 + 0.18 * Math.Cos(a * 8); q[i] = new PointF((float)(Math.Cos(a) * r), (float)(Math.Sin(a) * r)); } p.AddPolygon(q); break; }
                case Sh.Moon: { p.AddArc(-0.95f, -0.95f, 1.9f, 1.9f, 20, 250); var q = new PointF[16]; for (int i = 0; i < 16; i++) { double a = (238 - i * 9.6) * Math.PI / 180; q[i] = new PointF((float)(0.42 + Math.Cos(a) * 0.8), (float)(-0.18 + Math.Sin(a) * 0.8)); } p.AddLines(q); p.CloseFigure(); break; }
                case Sh.Lantern: p.AddEllipse(-0.86f, -0.86f, 1.72f, 1.72f); p.AddRectangle(new RectangleF(-0.42f, -0.96f, 0.84f, 0.2f)); p.AddRectangle(new RectangleF(-0.34f, 0.76f, 0.68f, 0.18f)); break;
                default: p.AddEllipse(-1, -1, 2, 2); break;
            }
            return p;
        }
        static void Label(Graphics g, Light l, bool en, Brush b)
        {
            string s = l.Label.Get(en); if (string.IsNullOrEmpty(s)) return; float w = (float)l.Size * (l.Shape == Sh.Star ? 1.35f : 1.66f); var st = g.Save(); g.TranslateTransform((float)l.P.X, (float)l.P.Y);
            using (var f0 = new Font(Font, 10, FontStyle.Bold, GraphicsUnit.Pixel)) { var z = g.MeasureString(s, f0, 999, StringFormat.GenericTypographic); float k = Math.Min(w / z.Width, w * 0.62f / (z.Height * 0.74f)); using (var f = new Font(Font, 10 * k, FontStyle.Bold, GraphicsUnit.Pixel)) using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center }) g.DrawString(s, f, b, 0, l.Shape == Sh.Star ? 0.8f : 0.4f, sf); }
            g.Restore(st);
        }
    }
}
