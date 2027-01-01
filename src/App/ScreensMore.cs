// 오른쪽 판의 1.3 몫: 과녁 잇기 안내 · 오늘의 판 · 다시 보기 · 놓친 공 다시 치기
using System;
using System.Collections.Generic;
using System.Linq;
using NowKit;
using PinbNow.Core;

namespace PinbNow
{
    internal sealed partial class Screens
    {
        List<KeyValuePair<string, Tape>> _tapes; int _tapePage; Tape _pick; string _pickFile; int _day;
        static string Clock(int ms) => ms / 60000 + ":" + (ms / 1000 % 60).ToString("00");
        static string ModeName(Tape t) => t.Day > 0 ? S("오늘의 판 ", "Daily ") + Nice(Daily.Date(t.Day)) : t.Mode == Mode.Relay ? S("과녁 잇기", "Target run") : t.Mode == Mode.Timed ? S("제한 시간", "Time attack") : t.Players > 1 ? S(t.Players + "명 번갈아", t.Players + " players") : S("공 " + t.Balls + "개", t.Balls + " balls");
        static string Nice(DateTime d) => Tr.En ? d.ToString("MMM d", System.Globalization.CultureInfo.InvariantCulture) : d.Month + "월 " + d.Day + "일";
        static string SideName(int s) => s < 0 ? S("왼쪽 바깥 길로", "down the left outlane") : s == 0 ? S("플리퍼 사이로", "between the flippers") : s == 9 ? S("고른 순간", "the moment you picked") : S("오른쪽 바깥 길로", "down the right outlane");
        /// <summary>반 칸짜리 단추 둘을 나란히</summary>
        void Pair(string a, string ta, Action oa, string b, string tb, Action ob) { float x = _x, w = _w, y = _y; _w = (w - 9 * _s) / 2; Button(a, ta, oa); _y = y; _x = x + _w + 9 * _s; Button(b, tb, ob); _x = x; _w = w; }

        // ── 과녁 잇기 ──
        void RelayPanel(Game g)
        {
            var r = g.Run; float s = _s; uint c = r.Left < 10000 ? K.Bad : K.Accent; _g.Box(_x, _y, _w, 210 * s, K.Panel, 1, 14 * s); _g.Text(S("과녁 잇기", "TARGET RUN") + (_h.DayNow > 0 ? "  ·  " + S("오늘의 판 ", "Daily ") + Nice(Daily.Date(_h.DayNow)) : ""), _x + 22 * s, _y + 14 * s, 14 * s, K.Accent, true);
            _g.Text((r.Left / 1000.0).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture), _x + 22 * s, _y + 36 * s, 48 * s, r.Left < 10000 ? K.Bad : K.Text, true); _g.Text(S("남은 시간 (초)", "seconds left"), _x + 22 * s, _y + 100 * s, 14 * s, K.Sub); _g.Text(r.Hits.ToString(), _x + _w - 22 * s, _y + 36 * s, 48 * s, K.Text, true, 1); _g.Text(S("맞힌 과녁", "targets hit"), _x + _w - 22 * s, _y + 100 * s, 14 * s, K.Sub, false, 1);
            _g.Box(_x + 22 * s, _y + 128 * s, _w - 44 * s, 7 * s, K.Line, 1, 3.5f * s); _g.Box(_x + 22 * s, _y + 128 * s, Math.Max(7 * s, (_w - 44 * s) * Math.Min(1, r.Left / (float)Relay.MaxMs)), 7 * s, c, 1, 3.5f * s);
            _g.Fit(S("잇는 중 ", "Streak ") + r.Streak + S(" · 가장 길게 ", " · longest ") + r.Best + S(" · 맞히면 +", " · a hit adds +") + (r.Gain / 1000.0).ToString("0.#", System.Globalization.CultureInfo.InvariantCulture) + S("초", " s"), _x + 22 * s, _y + 150 * s, _w - 44 * s, 16 * s, K.Text, true); _g.Fit(S("다음 과녁 · ", "Next · ") + Relay.Names[r.Next].Get(Tr.En), _x + 22 * s, _y + 177 * s, _w - 44 * s, 15 * s, K.Sub); _y += 222 * s;
        }
        void Ahead(Game g) { var a = _h.Ahead; if (a == null) return; float s = _s; bool up = a >= 0; string t = S("최고 기록의 이맘때보다 ", "Against your best at this point ") + (up ? "+" : "−") + LanternTable.N(Math.Abs(a.Value)); _g.Box(_x, _y, _w, 38 * s, K.Panel, 1, 10 * s); _g.Fit(t, _x + 18 * s, _y + 9 * s, _w - 36 * s, 16 * s, up ? K.Good : K.Sub, true); _y += 48 * s; }

        // ── 오늘의 판 ──
        void DailyPage()
        {
            int today = Daily.Day(DateTime.Now); if (_day == 0) _day = today; var r = Store.Day(_day); Head(S("오늘의 판", "Daily game"), S("과녁 잇기를 모두가 같은 차례로. 날짜가 곧 판이라 인터넷이 없어도 됩니다.", "A target run with the same target order for everyone. The date is the game, so no internet is needed."));
            _g.Box(_x, _y, _w, 92 * _s, K.Panel, 1, 12 * _s); _g.Text((_day == today ? S("오늘 · ", "Today · ") : "") + Nice(Daily.Date(_day)), _x + 20 * _s, _y + 13 * _s, 20 * _s, K.Text, true); _g.Fit(r == null ? S("아직 하지 않았습니다", "Not played yet") : S("최고 ", "Best ") + LanternTable.N(r.Best) + S(" · 첫 판 ", " · first try ") + LanternTable.N(r.First) + " · " + S(r.Tries + "번 했음", "played " + r.Tries + "×"), _x + 20 * _s, _y + 50 * _s, _w - 40 * _s, 16 * _s, r == null ? K.Sub : K.Accent, true); _y += 104 * _s;
            Button("start", _day == today ? S("시작", "Play") : S("이 날의 판 시작", "Play this day"), () => _h.StartDay(_day), null, true); _g.Text(S("지난 이레", "Last seven days"), _x, _y + 4 * _s, 15 * _s, K.Sub, true); _y += 30 * _s;
            for (int i = 0; i < 7; i++) { int d = Daily.Day(DateTime.Now.AddDays(-i)); var q = Store.Day(d); float h = 42 * _s; string id = "d" + i; bool on = _sel == id; Add(id, h, () => { _day = d; _sel = "start"; _h.Snd("ok"); }); _g.Box(_x, _y, _w, h, K.Panel, 1, 9 * _s); if (on || d == _day) _g.Box(_x, _y, _w, h, on ? K.Accent : K.Line, 1, 9 * _s, 2 * _s); _g.Text(Nice(Daily.Date(d)), _x + 18 * _s, _y + 10 * _s, 16 * _s, K.Text, true); _g.Text(q == null ? "—" : LanternTable.N(q.Best), _x + _w - 18 * _s, _y + 9 * _s, 17 * _s, q == null ? K.Sub : K.Accent, true, 1); _y += h + 6 * _s; }
            _y += 4 * _s; Button("back", S("뒤로", "Back"), Esc);
        }

        // ── 다시 보기 목록 ──
        public void DemoTapes(List<KeyValuePair<string, Tape>> l, Tape pick) { _tapes = l; _pick = pick; }
        public void OpenTapes() { _tapes = null; _tapePage = 0; Go("tapes"); }
        void TapesPage()
        {
            if (_tapes == null) _tapes = Store.Tapes(); Head(S("다시 보기", "Replays"), S("최근 판과 기록에 오른 판이 저장됩니다. 공 하나까지 똑같이 다시 돌아갑니다.", "Recent games and games in your records are kept, and they replay exactly.")); const int per = 6; int pages = Math.Max(1, (_tapes.Count + per - 1) / per); _tapePage = Math.Min(_tapePage, pages - 1); if (_tapes.Count == 0) { _g.Text(S("아직 저장된 판이 없습니다", "No saved games yet"), _x, _y + 8 * _s, 18 * _s, K.Sub); _y += 48 * _s; }
            foreach (var q in _tapes.Skip(_tapePage * per).Take(per)) { var t = q.Value; var f = q.Key; Button("t" + f, (t.Players > 1 ? ModeName(t) : LanternTable.N(t.Score)), () => OpenTape(f), (t.Players > 1 ? "" : ModeName(t) + " · ") + Clock(t.End) + " · " + Nice(t.When) + " " + t.When.ToString("HH:mm")); }
            if (pages > 1) Choice("page", S("쪽", "Page"), _tapePage + 1 + " / " + pages, () => _tapePage = (_tapePage + pages - 1) % pages, () => _tapePage = (_tapePage + 1) % pages); Button("back", S("뒤로", "Back"), Esc);
        }
        void OpenTape(string f) { try { _pick = Tape.Load(Store.TapePath(f)); _pickFile = f; Go("tape"); } catch (NotSupportedException) { _h.Toast(S("예전 버전의 판이라 똑같이 다시 돌릴 수 없습니다", "This game is from another version and cannot be replayed")); } catch (Exception e) { Kit.Log("다시 보기 열기 실패: " + e.Message); _h.Toast(S("이 파일은 열 수 없습니다", "This file cannot be opened")); } }
        void TapePage()
        {
            var t = _pick; if (t == null) { Esc(); return; } Head(t.Players > 1 ? ModeName(t) : LanternTable.N(t.Score), (t.Players > 1 ? "" : ModeName(t) + " · ") + Clock(t.End) + " · " + Nice(t.When) + " " + t.When.ToString("HH:mm"));
            Button("watch", S("다시 보기", "Watch"), () => _h.Watch(t), S("멈추고 · 늦추고 · 그 순간부터 직접 칠 수 있습니다", "Pause, slow down, or take over at any moment"), true); Button("lost", S("놓친 공 다시 치기", "Retry lost balls"), () => OpenLost(t), S("공을 놓치기 몇 초 전으로 되돌려 몇 번이든", "Go back to seconds before each drain, as often as you like")); Button("back", S("뒤로", "Back"), Esc);
        }
        void WatchPage()
        {
            var g = _h.Game; float s = _s; var t = _h.WatchTape; if (t == null || g == null) { Set("main"); return; } int at = _h.WatchAt, end = Math.Max(1, _h.WatchEnd); Head(S("다시 보기", "Replay"), ModeName(t) + " · " + Nice(t.When)); _g.Fit(LanternTable.N(g.P.Score), _x, _y, _w, 38 * s, K.Text, true); _y += 54 * s;
            _g.Box(_x, _y, _w, 8 * s, K.Line, 1, 4 * s); _g.Box(_x, _y, Math.Max(8 * s, _w * Math.Min(1, at / (float)end)), 8 * s, K.Accent, 1, 4 * s); foreach (var l in _h.LostTape == t && _h.Lost != null ? _h.Lost : new List<Loss>()) _g.Dot(_x + _w * l.At / end, _y - 9 * s, 4 * s, K.Bad); _g.Text(Clock(at), _x, _y + 15 * s, 15 * s, K.Sub, true); _g.Text(_h.Seeking ? S("찾는 중…", "Seeking…") : g.Players.Count > 1 ? g.P.Name : "", _x + _w / 2, _y + 15 * s, 15 * s, K.Sub, false, 0.5f); _g.Text(Clock(end), _x + _w, _y + 15 * s, 15 * s, K.Sub, true, 1); _y += 48 * s;
            Button("pause", _h.WatchDone ? S("처음부터", "From the start") : _h.WatchPaused ? S("이어서 보기", "Resume") : S("멈추기", "Pause"), () => { if (_h.WatchDone) { _h.SeekTo(0); _h.WatchPaused = false; } else _h.WatchPaused = !_h.WatchPaused; }, null, true);
            Choice("seek", S("5초씩 넘기기", "Skip 5 s"), Clock(at), () => _h.SeekTo(at - 5000), () => _h.SeekTo(at + 5000)); var sp = new[] { 0.25, 0.5, 1, 2, 4 }; int si = Math.Max(0, Array.IndexOf(sp, _h.Speed)); Choice("speed", S("빠르기", "Speed"), "×" + sp[si].ToString("0.##", System.Globalization.CultureInfo.InvariantCulture), () => _h.Speed = sp[Math.Max(0, si - 1)], () => _h.Speed = sp[Math.Min(4, si + 1)]);
            if (!_h.WatchDone && g.Phase == Phase.Play) Button("here", S("이 순간부터 직접 치기", "Play from this moment"), () => _h.TakeHere(), S("점수는 기록되지 않습니다", "Not added to your records")); Button("lost", S("놓친 공 다시 치기", "Retry lost balls"), () => { _h.EndWatch(); _h.ToMenu(); _pick = t; OpenLost(t); }); Button("quit", S("그만 보기", "Stop watching"), () => { _h.ToMenu(); OpenTapes(); });
        }

        // ── 놓친 공 다시 치기 ──
        bool _lostNew; public void OpenLost(Tape t) { _h.FindLost(t); _lostNew = true; Go("lost"); }
        void LostPage()
        {
            _h.PumpLost(); Head(S("놓친 공 다시 치기", "Retry lost balls"), S("공을 놓치기 몇 초 전으로 똑같이 되돌아갑니다. 잠깐 멈췄다가 천천히 풀리니, 이번에는 다르게 쳐 보세요. 점수는 기록되지 않습니다.", "Goes back to exactly the same spot, seconds before the drain. It holds for a moment and eases in, so try something different. Scores are not recorded.")); var l = _h.Lost; var t = _h.LostTape; if (l != null && _lostNew) { _lostNew = false; if (l.Count > 0) _sel = "l0"; }   // 다 찾으면 첫 공을 골라 둠
            if (l == null) { _g.Text(S("판을 다시 돌려 보는 중…", "Going through the game…"), _x, _y + 6 * _s, 17 * _s, K.Text, true); _g.Box(_x, _y + 40 * _s, _w, 8 * _s, K.Line, 1, 4 * _s); _g.Box(_x, _y + 40 * _s, Math.Max(8 * _s, _w * _h.LostPart), 8 * _s, K.Accent, 1, 4 * _s); _y += 70 * _s; }
            else if (l.Count == 0) { _g.Text(S("놓친 공이 없습니다", "No lost balls in this game"), _x, _y + 6 * _s, 18 * _s, K.Sub); _y += 46 * _s; }
            else for (int i = 0; i < l.Count; i++) { int k = i; var q = l[i]; float h = 50 * _s; string id = "l" + i; bool on = _sel == id; Add(id, h, () => _h.StartTake(t, l, k)); _g.Box(_x, _y, _w, h, on ? K.Accent : K.Panel, 1, 10 * _s); uint c = on ? K.OnAccent : K.Text; _g.Text(Clock(q.At), _x + 18 * _s, _y + 13 * _s, 18 * _s, c, true); _g.Fit((t.Mode == Mode.Normal ? (t.Players > 1 ? "P" + (q.Player + 1) + " · " : "") + S(q.Ball + "번 공 · ", "Ball " + q.Ball + " · ") : "") + SideName(q.Side), _x + 84 * _s, _y + 14 * _s, _w * 0.5f, 16.5f * _s, c); _g.Text(LanternTable.N(q.Score), _x + _w - 16 * _s, _y + 14 * _s, 15 * _s, on ? K.OnAccent : K.Sub, false, 1); _y += h + 7 * _s; }
            _y += 4 * _s; Button("back", S("뒤로", "Back"), Esc);
        }
        void TakePanel(Game g)
        {
            var k = _h.Take; var q = k.L; float s = _s; _g.Box(_x, _y, _w, 250 * s, K.Panel, 1, 14 * s); _g.Text(S("놓친 공 다시 치기", "RETRY A LOST BALL"), _x + 22 * s, _y + 14 * s, 14 * s, K.Accent, true); if (k.All.Count > 1) _g.Text(k.I + 1 + " / " + k.All.Count, _x + _w - 20 * s, _y + 14 * s, 14 * s, K.Sub, true, 1);
            _g.Fit(q.Side == 9 ? S("고른 순간부터", "From the moment you picked") : Tr.En ? "Lost " + SideName(q.Side) + " at " + Clock(q.At) : Clock(q.At) + " · " + SideName(q.Side) + " 놓침", _x + 22 * s, _y + 42 * s, _w - 44 * s, 19 * s, K.Text, true); float cw = (_w - 54 * s) / 2; for (int i = 0; i < 2; i++) { float cx = _x + 22 * s + i * (cw + 10 * s); _g.Box(cx, _y + 82 * s, cw, 84 * s, K.Panel2, 1, 10 * s); _g.Text((i == 0 ? k.Tries : k.Saves).ToString(), cx + cw / 2, _y + 90 * s, 34 * s, i == 1 && k.Saves > 0 ? K.Good : K.Text, true, 0.5f); _g.Fit(i == 0 ? S("해 본 횟수", "tries") : S("살린 횟수", "saves"), cx + cw / 2, _y + 138 * s, cw - 10 * s, 14 * s, K.Sub, false, 0.5f); }
            _g.Fit(k.Saved ? S("살렸습니다! 놓칠 때까지 이어서 칩니다", "Saved! Keep playing until you lose it") : S("놓쳐도 바로 같은 순간으로 돌아갑니다", "If you lose it, you go straight back to the same moment"), _x + 22 * s, _y + 180 * s, _w - 44 * s, 15.5f * s, k.Saved ? K.Good : K.Text, k.Saved); _g.Fit(S("R 바로 다시 · V 실제로 친 모습 (1/4 속도)", "R again · V watch what happened (¼ speed)") + (k.All.Count > 1 ? S(" · N 다음 공", " · N next ball") : ""), _x + 22 * s, _y + 210 * s, _w - 44 * s, 15 * s, K.Sub); _y += 262 * s;
        }
        void TakePaused() { var k = _h.Take; Head(S("멈춤", "Paused")); Button("resume", S("계속하기", "Resume"), () => _h.Resume(), null, true); Button("again", S("이 공 다시", "This ball again"), () => { _h.Resume(); _h.Retake(); }); if (k.All.Count > 1) Button("next", S("다음 놓친 공", "Next lost ball"), () => { _h.Resume(); _h.NextTake(1); }); Button("see", S("실제로 친 모습 보기", "Watch what happened"), () => _h.TakeWatch()); Button("settings", S("설정", "Settings"), () => Go("settings")); Button("menu", S("그만하기", "Stop"), () => { _h.ToMenu(); if (_h.LostTape != null && k.L.Side != 9) Go("lost"); }); }
    }
}
