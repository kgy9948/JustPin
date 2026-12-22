// 자동으로 치는 컴퓨터: 시험(오래 돌려 끼임 · 이상 점수 찾기)과 메뉴 뒤 구경 화면에 씀.
// 느린 공은 플리퍼로 잡았다가 굴려 불 켜진 길을 노리고, 빠른 공은 닿을 때 바로 친다. 일부러 오차와 실수를 섞는다.
using System;
using System.Collections.Generic;

namespace PinbNow.Core
{
    public sealed class Bot
    {
        readonly Rng _r; readonly Game _g; readonly double _err, _miss;
        readonly int[] _hold = new int[2], _wait = new int[2], _st = new int[2], _t = new int[2]; readonly double[] _aim = { 0.7, 0.7 }; int _pull = -1, _nudgeWait;
        // 천천히 굴러 내려오는 공을 이 위치에서 치면 가는 곳 (tests: shots 로 잰 값)
        static readonly Dictionary<string, double>[] Aim =
        {
            new Dictionary<string, double> { { "well", 0.52 }, { "alley", 0.62 }, { "rampr", 0.74 }, { "orbr", 0.86 }, { "kites", 0.97 } },
            new Dictionary<string, double> { { "well", 0.45 }, { "drops", 0.65 }, { "rampl", 0.75 }, { "orbl", 0.86 }, { "drum", 0.98 } },
        };
        /// <summary>skill 0(서툶) … 1(잘함)</summary>
        public Bot(Game g, ulong seed, double skill = 0.7) { _g = g; _r = new Rng(seed); _err = 0.07 - 0.055 * skill; _miss = 0.10 - 0.08 * skill; }
        double Pick(int side)
        {
            _g.T.UpdateLights(); var c = new List<double>(); foreach (var k in Aim[side]) { foreach (var l in _g.T.Lights) if (l.Key == k.Key && l.St > 0) for (int i = 0; i < l.St * l.St; i++) c.Add(k.Value); }
            double a = c.Count > 0 && _r.D() < 0.85 ? c[_r.Int(c.Count)] : _r.Range(0.42, 1.0); return a + _r.Range(-_err, _err);
        }
        public Btn Next()
        {
            Btn b = 0; var w = _g.W;
            if (_g.Phase == Phase.Bonus || _g.Phase == Phase.Over) return 0;
            if (_g.Auto == 0 && w.LaneBall() != null) { if (_pull < 0) _pull = 200 + _r.Int(1250); if (_pull-- > 1) b |= Btn.Plunge; else _pull = -1; }
            int low = 0; foreach (var x in w.Balls) if (x.St == BState.Free && x.P.Y > 640 && x.P.X < 464) low++;
            for (int i = 0; i < w.Flips.Count; i++)
            {
                var f = w.Flips[i]; Btn k = i == 0 ? Btn.Left : Btn.Right; _t[i]++;
                Ball q = null; double bd = 1e9, bu = 0; foreach (var x in w.Balls) { if (x.St != BState.Free || x.P.Y < 800 || x.P.Y > 990) continue; V2 n; double d = f.Dist(x.P, f.Ang, out n) - World.R, u = f.Along(x.P); if (u > -0.3 && u < 1.1 && d < bd) { bd = d; bu = u; q = x; } }
                if (_hold[i] > 0) { _hold[i]--; b |= k; continue; }
                if (_wait[i] > 0) { _wait[i]--; continue; }
                switch (_st[i])
                {
                    case 1:     // 잡는 중
                        b |= k; if (q == null || low > 1 && _t[i] > 300 || _t[i] > 4000) { _st[i] = 0; break; }
                        if (bd < 1 && q.V.Len < 25 && _t[i] > 200) { _st[i] = 2; _t[i] = 0; _aim[i] = Pick(i); b &= ~k; }
                        break;
                    case 2:     // 놓고 굴러 내려오기를 기다림
                        if (q == null || _t[i] > 2500) { _st[i] = 0; break; }
                        if (bu >= _aim[i] || (bu > 0.9 && q.V.Y > 300)) { _st[i] = 0; _hold[i] = 150; b |= k; }
                        break;
                    default:
                        if (q == null) break; double sp = q.V.Len;
                        bool fromLane = bu < 0.35 && bd < 40;
                        if (low <= 1 && sp < 1100 && fromLane && _r.D() < 0.5) { _st[i] = 1; _t[i] = 0; b |= k; break; }
                        V2 m; f.Dist(q.P, f.Ang, out m); double toward = -q.V.Dot(m), lead = toward > 0 ? toward * 0.010 : 0;
                        if (bd > 3 + lead || bu < 0.15) break;
                        if (bu >= _aim[i] - 0.05 || (toward > 250 && bu > 0.35))
                        {
                            if (_r.D() < _miss) { _wait[i] = 60; break; }
                            _hold[i] = 130 + _r.Int(80); _aim[i] = Pick(i); b |= k;
                        }
                        break;
                }
            }
            if (_nudgeWait > 0) _nudgeWait--;
            else foreach (var x in w.Balls) if (x.St == BState.Free && x.P.Y > 700 && x.P.Y < 760 && (x.P.X < 40 || (x.P.X > 434 && x.P.X < 462)) && _g.Tilt < 0.3 && _r.D() < 0.5) { b |= x.P.X < 200 ? Btn.NudgeR : Btn.NudgeL; _nudgeWait = 900; break; }
            return b;
        }
    }
}
