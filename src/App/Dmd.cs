// 점 화면(192×56): 점수 · 알림 · 연출을 낮은 해상도로 그려 점 하나하나로 보여 줌. 숫자 글꼴은 이 게임용으로 직접 찍은 것.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Linq;
using System.Runtime.InteropServices;
using PinbNow.Core;

namespace PinbNow
{
    internal sealed class Dmd
    {
        public const int W = Draw2D.DotW, H = Draw2D.DotH; public readonly byte[] Px = new byte[W * H]; readonly float[] _f = new float[W * H];
        static readonly string[] Num =
        {
            ".###. ##.## ##.## ##.## ##.## ##.## .###.", "..##. .###. ..##. ..##. ..##. ..##. .####", "####. ...## ...## .###. ##... ##... #####", "####. ...## ...## .###. ...## ...## ####.", "##.## ##.## ##.## ##### ...## ...## ...##",
            "##### ##... ####. ...## ...## ...## ####.", ".###. ##... ##... ####. ##.## ##.## .###.", "##### ...## ...## ..##. ..##. .##.. .##..", ".###. ##.## ##.## .###. ##.## ##.## .###.", ".###. ##.## ##.## .#### ...## ...## .###.",
        };
        readonly Bitmap _bmp = new Bitmap(W, H, PixelFormat.Format32bppRgb); readonly Graphics _g; readonly Font _big, _mid, _small; readonly byte[] _tmp = new byte[W * H * 4]; readonly Dictionary<string, float[]> _cache = new Dictionary<string, float[]>();
        double _shown; readonly Random _r = new Random(3); struct P { public double X, Y, Vx, Vy, L; } readonly List<P> _ps = new List<P>(); double _t, _fwT;
        public bool Calm;
        public Dmd() { _g = Graphics.FromImage(_bmp); _g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit; _big = new Font(Art.Font, 25, FontStyle.Bold, GraphicsUnit.Pixel); _mid = new Font(Art.Font, 17, FontStyle.Bold, GraphicsUnit.Pixel); _small = new Font(Art.Font, 12, FontStyle.Bold, GraphicsUnit.Pixel); }

        float[] Bake(string s, Font f, out int w)
        {
            string k = f.Size + s; float[] m; if (_cache.TryGetValue(k, out m)) { w = m.Length / 40; return m; } if (_cache.Count > 200) _cache.Clear();
            w = Math.Min(W, (int)Math.Ceiling(_g.MeasureString(s, f, 9999, StringFormat.GenericTypographic).Width) + 2); _g.Clear(Color.Black); _g.DrawString(s, f, Brushes.White, 1, 0, StringFormat.GenericTypographic); var b = _bmp.LockBits(new Rectangle(0, 0, W, H), ImageLockMode.ReadOnly, PixelFormat.Format32bppRgb); Marshal.Copy(b.Scan0, _tmp, 0, _tmp.Length); _bmp.UnlockBits(b); m = new float[w * 40]; for (int y = 0; y < 40; y++) for (int x = 0; x < w; x++) { float v = _tmp[(y * W + x) * 4] / 255f; m[y * w + x] = v < 0.35f ? 0 : v > 0.72f ? 1 : v; } _cache[k] = m; return m;
        }
        float TextW(string s, Font f) => _g.MeasureString(s, f, 9999, StringFormat.GenericTypographic).Width;
        void Text(string s, Font f, double x, double y, double align, float a = 1) { int w; var m = Bake(s, f, out w); int x0 = (int)Math.Round(x - w * align), y0 = (int)Math.Round(y); for (int j = 0; j < 40; j++) for (int i = 0; i < w; i++) if (m[j * w + i] > 0) Set(x0 + i, y0 + j, m[j * w + i] * a); }
        void Set(int x, int y, float v) { if (x >= 0 && y >= 0 && x < W && y < H) { int i = y * W + x; if (v > _f[i]) _f[i] = v; } }
        int Digits(string s, int x, int y, int k, float a, bool draw = true)
        {
            foreach (char c in s) { if (c == ',') { if (draw) for (int i = 0; i < k; i++) for (int j = 0; j < k + 1; j++) Set(x + i, y + 7 * k - 1 + j, a); x += 2 * k - (k > 2 ? 2 : k > 1 ? 1 : 0); continue; } int d = c - '0'; if (d < 0 || d > 9) { x += 3 * k; continue; } if (draw) { string g = Num[d]; for (int r = 0; r < 7; r++) for (int q = 0; q < 5; q++) if (g[r * 6 + q] == '#') for (int i = 0; i < k; i++) for (int j = 0; j < k; j++) Set(x + q * k + i, y + r * k + j, a); } x += 6 * k; } return x;
        }
        void Number(long v, double cx, int y, int max, float a = 1) { string s = LanternTable.N(v); int k = max; while (k > 1 && Digits(s, 0, 0, k, 0, false) > W - 6) k--; int w = Digits(s, 0, 0, k, 0, false) - k; Digits(s, (int)(cx - w / 2.0), y, k, a); }
        void Bar(int x, int y, int w, double f, float a = 0.9f) { for (int i = 0; i < w; i++) { Set(x + i, y, 0.25f); Set(x + i, y + 3, 0.25f); if (i < w * f) { Set(x + i, y + 1, a); Set(x + i, y + 2, a); } } }

        public void Update(Game g, bool en, double dt, string idle, string idle2)
        {
            _t += dt; Array.Clear(_f, 0, _f.Length); double c = W / 2.0;
            if (g == null) { Text(idle, _big, c, 3, 0.5); Text(idle2, _small, c, 38, 0.5, 0.35f + 0.6f * (float)Math.Pow(0.5 + 0.5 * Math.Sin(_t * 3), 1)); Done(); return; }
            var t = (LanternTable)g.T; long sc = g.P.Score; _shown = sc < _shown ? sc : _shown + (sc - _shown) * (1 - Math.Exp(-dt * 11)); if (Math.Abs(sc - _shown) < 1) _shown = sc; var m = g.Top;
            if (g.Phase == Phase.Bonus && !g.Tilted) DrawBonus(g, en);
            else if (g.Phase == Phase.Over) { Text(en ? "GAME OVER" : "게임 끝", _mid, c, 1, 0.5); Number(g.P.Score, c, 27, 3); }
            else if (m != null)
            {
                double age = (g.Now - m.From) / 1000.0, slide = Math.Max(0, 1 - age * 7); string big = m.Big.Get(en), small = m.Small.Empty ? null : m.Small.Get(en); bool blink = m.Flash && !Calm && age < 1.2 && (int)(age * 10) % 2 == 1; Font f = TextW(big, _big) > W - 8 ? TextW(big, _mid) > W - 8 ? _small : _mid : _big;
                if (m.Flash) Sparks(dt); Text(big, f, c + slide * W * 0.5, (small == null ? 13 : 4) + (f == _big ? 0 : 5), 0.5, blink ? 0.35f : 1f); if (small != null) Text(small, _small, c - slide * W * 0.5, 38, 0.5, 0.85f);
            }
            else
            {
                Number((long)_shown, c, 13, 3);
                string l = g.Mode == Mode.Timed ? (en ? "TIME " : "시간 ") + g.TimeLeft / 60000 + ":" + (g.TimeLeft / 1000 % 60).ToString("00") : g.Mode == Mode.Practice ? (en ? "PRACTICE" : "연습") : (g.Players.Count > 1 ? g.P.Name + " · " : "") + (en ? "BALL " : "공 ") + g.P.Ball; Text(l, _small, 3, -2, 0, 0.75f); string r = t.BonusX > 1 ? (en ? "BONUS ×" : "보너스 ×") + t.BonusX : ""; if (g.DoubleMs > 0) r = (en ? "DOUBLE " : "두 배 ") + (g.DoubleMs / 1000 + 1); Text(r, _small, W - 3, -2, 1, 0.75f);
                if (t.MissionIndex >= 0) { string s = LanternTable.Stall[t.MissionIndex].Get(en) + "  " + t.MissionGot + "/" + t.MissionNeed; Text(s, _small, 3, 38, 0, 0.95f); Text((t.MissionLeft / 1000 + 1).ToString(), _small, W - 3, 38, 1, t.MissionLeft < 10000 && (int)(_t * 4) % 2 == 0 ? 0.4f : 1f); Bar(3, 52, W - 6, t.MissionLeft / (double)Math.Max(1, t.MissionMax)); }
                else if (t.Multi || t.Wizard) { Sparks(dt); Text(t.Wizard ? (en ? "THE GRAND FEAST" : "큰잔치") : t.SuperLit ? (en ? "SUPER: WELL!" : "우물에 슈퍼 잭팟!") : (en ? "JACKPOT " : "잭팟 ") + LanternTable.N(t.JackValue), _small, c, 39, 0.5, (int)(_t * 3) % 2 == 0 || Calm ? 1f : 0.55f); }
                else if (g.Phase == Phase.Ready) { Text(en ? "PLUNGE!" : "발사하세요", _small, c, 39, 0.5, 0.35f + 0.6f * (float)(0.5 + 0.5 * Math.Sin(_t * 5))); }
                else { Lanterns(); }
            }
            Done();
        }
        void DrawBonus(Game g, bool en)
        {
            double age = (g.Now - g.BonusAt) / 1000.0; if (age > 90) age = 90; int n = g.BonusItems.Count, i = (int)((age - 0.5) / 0.42); double c = W / 2.0; if (age < 0.5) { Text(en ? "BONUS" : "보너스", _big, c, 10, 0.5); return; }
            if (i < n) { long sum = 0; for (int k = 0; k <= i; k++) sum += g.BonusItems[k].Value; Text(g.BonusItems[i].Key.Get(en) + " " + LanternTable.N(g.BonusItems[i].Value), _small, c, 2, 0.5); Number(sum, c, 24, 3); } else { Text((en ? "BONUS ×" : "보너스 ×") + g.BonusMult, _small, c, 2, 0.5); Number(g.BonusTotal, c, 24, 3); }
        }
        void Lanterns() { for (int k = 0; k < 9; k++) { double x = 12 + k * 21, sw = Math.Sin(_t * 1.3 + k * 0.9) * 1.4; float a = 0.30f + 0.22f * (float)Math.Sin(_t * 2 + k); for (int y = 0; y < 6; y++) for (int i = -3; i <= 3; i++) if (Math.Abs(i) <= (y == 0 || y == 5 ? 1 : y == 1 || y == 4 ? 2 : 3)) Set((int)(x + i + sw), 48 + y, a); } }
        void Sparks(double dt) { _fwT -= dt; if (_fwT <= 0) { _fwT = Calm ? 0.9 : 0.32; double x = _r.Next(16, W - 16), y = _r.Next(8, 40); for (int i = 0; i < 18; i++) { double a = i * 6.283 / 18; _ps.Add(new P { X = x, Y = y, Vx = Math.Cos(a) * 26, Vy = Math.Sin(a) * 26, L = 1 }); } } for (int i = _ps.Count - 1; i >= 0; i--) { var p = _ps[i]; p.X += p.Vx * dt; p.Y += p.Vy * dt; p.Vy += 18 * dt; p.L -= dt * 1.5; if (p.L <= 0) { _ps.RemoveAt(i); continue; } _ps[i] = p; Set((int)p.X, (int)p.Y, (float)p.L * 0.6f); } }
        void Done() { for (int i = 0; i < _f.Length; i++) { byte v = (byte)(Math.Min(1, _f[i]) * 255); Px[i] = v > Px[i] ? v : (byte)Math.Max(v, Px[i] - 46); } }
        public void SetShown(long v) { _shown = v; _ps.Clear(); }
    }
}
