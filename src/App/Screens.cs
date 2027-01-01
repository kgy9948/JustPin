// 오른쪽 판: 메뉴 · 게임 중 안내 · 기록 · 설정 · 처음 설정. 키보드 · 마우스 · 게임패드로 모두 조작.
using System;
using System.Collections.Generic;
using System.Linq;
using NowKit;
using PinbNow.Core;

namespace PinbNow
{
    internal sealed class Skin { public bool Dark; public uint Back, Panel, Panel2, Line, Text, Sub, Accent, OnAccent, Good, Bad; public static readonly Skin D = new Skin { Dark = true, Back = 0x141416, Panel = 0x1E1E21, Panel2 = 0x29292D, Line = 0x3A3A40, Text = 0xF1F1F3, Sub = 0xA3A3AB, Accent = 0xE5765E, OnAccent = 0x101114, Good = 0x3DDC97, Bad = 0xFF6B5E }, L = new Skin { Back = 0xF1F1F3, Panel = 0xFFFFFF, Panel2 = 0xECECEF, Line = 0xD6D6DB, Text = 0x1B1B1E, Sub = 0x62626A, Accent = 0xBE3B1F, OnAccent = 0xFFFFFF, Good = 0x12805A, Bad = 0xC0392B }; }

    internal sealed partial class Screens
    {
        sealed class Item { public string Id; public float X, Y, W, H; public Action Ok, Left, Right; }
        readonly GameHost _h; readonly Draw2D _g; readonly List<Item> _it = new List<Item>(), _prev = new List<Item>(); public string Page = "main"; string _sel; public int Bind = -1, BindSlot; string _recTab = "normal3"; float _s, _x, _y, _w, _hh; Skin K; readonly Stack<KeyValuePair<string, string>> _back = new Stack<KeyValuePair<string, string>>(); public int Wizard; string _setTab = "screen"; public string Toast; public double ToastT;
        public Screens(GameHost h, Draw2D g) { _h = h; _g = g; }
        static string S(string ko, string en) => Tr.S(ko, en);

        // ── 조작 ──
        public void Go(string p) { _back.Push(new KeyValuePair<string, string>(Page, _sel)); Page = p; _sel = null; _h.Snd("ok"); }
        public void Select(string id) => _sel = id;
        public void Set(string p) { _back.Clear(); Page = p; _sel = null; }
        public void Esc() { if (Bind >= 0) { Bind = -1; return; } if (Page == "play") { _h.Pause(); return; } if (Page == "pause") { _h.Resume(); return; } if (Page == "watch") { _h.ToMenu(); OpenTapes(); _h.Snd("back"); return; } if (Page == "wizard") { if (Wizard > 0) { Wizard--; _sel = null; } return; } if (_back.Count > 0) { var b = _back.Pop(); Page = b.Key; _sel = b.Value; _h.Snd("back"); } }
        public void Nav(int dx, int dy)
        {
            if (_prev.Count == 0) return; int i = _prev.FindIndex(x => x.Id == _sel); if (dy != 0) { i = i < 0 ? 0 : (i + dy + _prev.Count) % _prev.Count; _sel = _prev[i].Id; _h.Snd("move"); return; }
            if (i >= 0) { var it = _prev[i]; if (dx < 0) { if (it.Left != null) { it.Left(); _h.Snd("move"); } } else if (it.Right != null) { it.Right(); _h.Snd("move"); } }
        }
        public void Ok() { var it = _prev.Find(x => x.Id == _sel) ?? _prev.FirstOrDefault(); if (it != null) { _sel = it.Id; (it.Ok ?? it.Right)?.Invoke(); } }
        public void Mouse(float x, float y, bool click) { foreach (var it in _prev) if (x >= it.X && y >= it.Y && x < it.X + it.W && y < it.Y + it.H) { if (_sel != it.Id) _sel = it.Id; if (click) { if (it.Left != null && x > it.X + it.W * 0.5f) { if (x < it.X + it.W * 0.72f) it.Left(); else it.Right(); _h.Snd("move"); } else (it.Ok ?? it.Right)?.Invoke(); } return; } }

        Item Add(string id, float h, Action ok, Action l = null, Action r = null) { var i = new Item { Id = id, X = _x, Y = _y, W = _w, H = h, Ok = ok, Left = l, Right = r }; _it.Add(i); if (_sel == null) _sel = id; return i; }
        void Button(string id, string t, Action ok, string sub = null, bool big = false)
        {
            float h = (sub != null ? 74 : big ? 62 : 52) * _s; bool on = _sel == id; Add(id, h, ok); _g.Box(_x, _y, _w, h, on ? K.Accent : K.Panel, 1, 12 * _s); uint c = on ? K.OnAccent : K.Text; if (sub == null) _g.Fit(t, _x + 22 * _s, _y + h / 2 - (big ? 17 : 15) * _s, _w - 40 * _s, (big ? 24 : 21) * _s, c, true); else { _g.Fit(t, _x + 22 * _s, _y + 11 * _s, _w - 40 * _s, 22 * _s, c, true); _g.Fit(sub, _x + 22 * _s, _y + 42 * _s, _w - 40 * _s, 15 * _s, on ? K.OnAccent : K.Sub); } _y += h + 9 * _s;
        }
        void Choice(string id, string t, string val, Action l, Action r, string sub = null)
        {
            float h = (sub != null ? 64 : 48) * _s; bool on = _sel == id; Add(id, h, r, l, r); _g.Box(_x, _y, _w, h, K.Panel, 1, 11 * _s); if (on) _g.Box(_x, _y, _w, h, K.Accent, 1, 11 * _s, 2.2f * _s); float ty = sub != null ? _y + 9 * _s : _y + h / 2 - 13 * _s; _g.Fit(t, _x + 18 * _s, ty, _w * 0.48f, 18 * _s, K.Text, true); if (sub != null) _g.Fit(sub, _x + 18 * _s, _y + 36 * _s, _w * 0.95f - 20 * _s, 13.5f * _s, K.Sub);
            float vx = _x + _w * 0.75f, my = sub != null ? _y + 20 * _s : _y + h / 2; _g.Text("‹", _x + _w * 0.54f, my - 19 * _s, 25 * _s, on ? K.Accent : K.Sub, true, 0.5f); _g.Text("›", _x + _w * 0.96f, my - 19 * _s, 25 * _s, on ? K.Accent : K.Sub, true, 0.5f); _g.Fit(val, vx, my - 12 * _s, _w * 0.36f, 17 * _s, K.Text, false, 0.5f); _y += h + 7 * _s;
        }
        void Toggle(string id, string t, bool v, Action<bool> set, string sub = null)
        {
            float h = (sub != null ? 64 : 48) * _s; bool on = _sel == id; Action f = () => { set(!v); _h.Snd("move"); }; Add(id, h, f); _g.Box(_x, _y, _w, h, K.Panel, 1, 11 * _s); if (on) _g.Box(_x, _y, _w, h, K.Accent, 1, 11 * _s, 2.2f * _s); _g.Fit(t, _x + 18 * _s, sub != null ? _y + 9 * _s : _y + h / 2 - 13 * _s, _w - 120 * _s, 18 * _s, K.Text, true); if (sub != null) _g.Fit(sub, _x + 18 * _s, _y + 36 * _s, _w - 116 * _s, 13.5f * _s, K.Sub);
            float bw = 50 * _s, bh = 27 * _s, bx = _x + _w - bw - 18 * _s, by = _y + h / 2 - bh / 2; _g.Box(bx, by, bw, bh, v ? K.Accent : K.Line, 1, bh / 2); _g.Dot(v ? bx + bw - bh / 2 : bx + bh / 2, by + bh / 2, bh / 2 - 3.5f * _s, v ? K.OnAccent : K.Dark ? 0xDDDDDDu : 0xFFFFFFu); _y += h + 7 * _s;
        }
        void Head(string t, string sub = null) { _g.Text(t, _x, _y, 31 * _s, K.Text, true); _y += 46 * _s; if (sub != null) { _y += _g.Wrap(sub, _x, _y, _w, 16 * _s, K.Sub) + 8 * _s; } }
        void Tabs(string[] ids, string[] names, string cur, Action<string> set) { float w = _w / ids.Length; int ci = Array.IndexOf(ids, cur); var it = Add("tabs", 42 * _s, () => set(ids[(ci + 1) % ids.Length])); it.Left = null; it.Right = () => set(ids[(ci + 1) % ids.Length]); _g.Box(_x, _y, _w, 42 * _s, K.Panel2, 1, 10 * _s); if (_sel == "tabs") _g.Box(_x, _y, _w, 42 * _s, K.Accent, 1, 10 * _s, 2 * _s); for (int i = 0; i < ids.Length; i++) { if (i == ci) _g.Box(_x + i * w + 4 * _s, _y + 4 * _s, w - 8 * _s, 34 * _s, K.Accent, 1, 7 * _s); _g.Fit(names[i], _x + i * w + w / 2, _y + 9 * _s, w - 12 * _s, 16 * _s, i == ci ? K.OnAccent : K.Text, i == ci, 0.5f); } _tabX = _x; _tabW = w; _tabIds = ids; _tabSet = set; _y += 52 * _s; }
        float _tabX, _tabW; string[] _tabIds; Action<string> _tabSet;
        public void Click(float x, float y) { var t = _prev.Find(i => i.Id == "tabs"); if (t != null && y >= t.Y && y < t.Y + t.H && x >= t.X && x < t.X + t.W) { int k = (int)((x - _tabX) / _tabW); if (k >= 0 && k < _tabIds.Length) { _tabSet(_tabIds[k]); _h.Snd("move"); } return; } Mouse(x, y, true); }

        // ── 화면 ──
        public void Draw(Skin k, float x, float y, float w, float h, float s)
        {
            K = k; _s = s; _x = x; _y = y; _w = w; _hh = h; _it.Clear(); if (Page != "play") _tabIds = _tabIds ?? new string[0];
            float dh = w * Draw2D.DotH / Draw2D.DotW; _g.Box(x - 8 * s, y - 8 * s, w + 16 * s, dh + 16 * s, 0x0B0A0C, 1, 12 * s); if (!k.Dark) _g.Box(x - 8 * s, y - 8 * s, w + 16 * s, dh + 16 * s, K.Line, 1, 12 * s, 1.5f); _g.Dots(x, y, w, dh, _h.Dmd.Px, 0xFFA038); _y += dh + 24 * s;
            switch (Page) { case "play": Play(); break; case "main": Main(); break; case "pause": Paused(); break; case "over": Over(); break; case "records": Records(); break; case "settings": Settings(); break; case "keys": KeysPage(); break; case "help": Help(); break; case "wizard": WizardPage(); break; case "multi": Multi(); break; case "daily": DailyPage(); break; case "tapes": TapesPage(); break; case "tape": TapePage(); break; case "watch": WatchPage(); break; case "lost": LostPage(); break; }
            if (Toast != null && ToastT > 0) { float tw = _g.Width(Toast, 17 * s, true) + 36 * s; _g.Box(x + w / 2 - tw / 2, y + h - 46 * s, tw, 40 * s, K.Accent, 1, 20 * s); _g.Text(Toast, x + w / 2, y + h - 38 * s, 17 * s, K.OnAccent, true, 0.5f); }
            _prev.Clear(); _prev.AddRange(_it); if (_sel != null && _prev.Count > 0 && !_prev.Exists(i => i.Id == _sel)) _sel = _prev[0].Id;
        }

        void Main()
        {
            int b = (int)Kit.GetNum("balls", 3); long best = Store.Best(b == 5 ? "normal5" : "normal3");
            Button("start", S("게임 시작", "Play"), () => _h.Start(Mode.Normal, 1), S("공 " + b + "개", b + " balls") + (best > 0 ? S(" · 최고 ", " · best ") + LanternTable.N(best) : ""));
            Button("timed", S("제한 시간", "Time attack"), () => _h.Start(Mode.Timed, 1), S("3분 동안 공은 무제한 · 가게를 마치면 +15초", "3 minutes, endless balls · +15 s per stall"));
            { long rb = Store.Best("relay"); Button("relay", S("과녁 잇기", "Target run"), () => _h.Start(Mode.Relay, 1), S("켜진 과녁을 시계가 다 되기 전에", "Hit the lit target before the clock runs out") + (rb > 0 ? S(" · 최고 ", " · best ") + LanternTable.N(rb) : "")); } { var td = Store.Day(Daily.Day(DateTime.Now)); Button("daily", S("오늘의 판", "Daily game"), () => { _day = 0; Go("daily"); }, td == null ? S("모두에게 같은 과녁 차례 · 하루 하나", "The same targets for everyone, one a day") : S("오늘 최고 ", "Today's best ") + LanternTable.N(td.Best)); }
            Pair("multi", S("번갈아 하기", "Take turns"), () => Go("multi"), "practice", S("연습", "Practice"), () => _h.Start(Mode.Practice, 1));
            Pair("records", S("기록 · 통계", "Records & stats"), () => Go("records"), "tapes", S("다시 보기", "Replays"), OpenTapes); Pair("help", S("조작 · 규칙", "How to play"), () => Go("help"), "settings", S("설정", "Settings"), () => Go("settings")); if (Updater.Pending != null) Button("update", S("새 버전 v", "Update to v") + Updater.Pending.VerText + S(" 설치", ""), () => _h.UpdateNow()); Button("quit", S("끝내기", "Quit"), () => _h.Close());
            _g.Text("JustPin v" + Kit.Version, _x, _y + 4 * _s, 14 * _s, K.Sub);
        }
        void Multi() { Head(S("번갈아 하기", "Take turns"), S("공을 잃을 때마다 다음 사람 차례가 됩니다.", "The turn passes whenever a ball drains.")); for (int n = 2; n <= 4; n++) { int q = n; Button("p" + n, S(n + "명", n + " players"), () => _h.Start(Mode.Normal, q), null, true); } Button("back", S("뒤로", "Back"), Esc); }

        static readonly uint[] StallCol = { 0xD0402E, 0x2E8C7E, 0x8A5CC0, 0xE0A030, 0x3A78C8 };
        void Play()
        {
            var g = _h.Game; if (g == null) return; var t = (LanternTable)g.T; float s = _s;
            if (g.Players.Count > 1) { float w = (_w - 8 * s * (g.Players.Count - 1)) / g.Players.Count; for (int i = 0; i < g.Players.Count; i++) { float px = _x + i * (w + 8 * s); bool on = i == g.Cur; _g.Box(px, _y, w, 58 * s, on ? K.Accent : K.Panel, 1, 10 * s); _g.Text(g.Players[i].Name + (g.Players[i].Done ? "" : S(" · 공 ", " · ball ") + g.Players[i].Ball), px + 12 * s, _y + 7 * s, 13.5f * s, on ? K.OnAccent : K.Sub, true); _g.Fit(LanternTable.N(g.Players[i].Score), px + 12 * s, _y + 27 * s, w - 20 * s, 19 * s, on ? K.OnAccent : K.Text, true); } _y += 68 * s; }
            if (_h.Take != null) { TakePanel(g); } else if (g.Mode == Mode.Practice) { Practice(g); } else Ahead(g); if (g.Mode == Mode.Relay && _h.Take == null) RelayPanel(g);
            // 지금 노릴 곳
            float gh = _g.Wrap(t.Goal.Get(Tr.En), 0, 0, _w - 44 * s, 21 * s, 0, true, 0, 1.4f, false); _g.Box(_x, _y, _w, gh + 56 * s, K.Panel, 1, 14 * s); _g.Box(_x, _y + 14 * s, 5 * s, gh + 28 * s, K.Accent, 1, 2 * s); _g.Text(S("지금 노릴 곳", "AIM FOR"), _x + 22 * s, _y + 13 * s, 14 * s, K.Accent, true); _g.Wrap(t.Goal.Get(Tr.En), _x + 22 * s, _y + 37 * s, _w - 44 * s, 21 * s, K.Text, true, 0, 1.4f); _y += gh + 68 * s;
            if (g.Mode == Mode.Relay) { var n2 = _h.In; _g.Fit(S("플리퍼 ", "Flippers ") + n2.Name(0) + "  |  " + n2.Name(1) + S("   쏘기 ", "   Plunger ") + n2.Name(2) + S("   멈춤 Esc", "   Pause Esc"), _x, _y, _w, 14.5f * s, K.Sub); _y += 26 * s; if (_h.Take == null) _g.Wrap(S("빠를수록, 공을 놓치지 않고 이을수록 점수가 큽니다. 공은 무제한이고, 시계는 공이 움직일 때만 갑니다. 25초 안에 못 맞히면 과녁이 바뀝니다.", "Faster hits and unbroken streaks score more. Balls are endless and the clock only runs while the ball is moving. A target you can't hit within 25 seconds moves on."), _x, _y, _w, 15 * s, K.Sub, false, 0, 1.45f); return; }
            // 가게 다섯
            _g.Box(_x, _y, _w, 5 * 37 * s + 46 * s, K.Panel, 1, 14 * s); _g.Text(S("장터 가게 다섯 곳", "MARKET STALLS"), _x + 22 * s, _y + 12 * s, 14 * s, K.Sub, true); _g.Text(t.Wizard ? S("큰잔치!", "FEAST!") : t.WizardReady ? S("큰잔치 준비!", "FEAST READY!") : S("다 돌면 큰잔치", "All five open the feast"), _x + _w - 20 * s, _y + 12 * s, 14 * s, t.Wizard || t.WizardReady ? K.Accent : K.Sub, true, 1); float yy = _y + 40 * s;
            for (int i = 0; i < 5; i++)
            {
                bool now = t.MissionIndex == i, next = t.MissionIndex < 0 && t.NextStall == i && !t.IsPlayed(i) && !t.WizardReady && !t.Wizard; if (now) _g.Box(_x + 8 * s, yy - 1 * s, _w - 16 * s, 35 * s, K.Panel2, 1, 8 * s); bool lit = t.IsDone(i) || now || next && t.StallOpen; _g.Icon(_x + 34 * s, yy + 16 * s, 11 * s, 7, StallCol[i], lit ? 1 : t.IsPlayed(i) ? 0.55f : 0.28f); _g.Text(LanternTable.Stall[i].Get(Tr.En), _x + 60 * s, yy + 4 * s, 18 * s, now || next ? K.Text : K.Sub, now || next);
                string st = now ? t.MissionGot + " / " + t.MissionNeed + "  ·  " + (t.MissionLeft / 1000 + 1) + S("초", "s") : t.IsDone(i) ? S("성공", "Done") : t.IsPlayed(i) ? S("해 봄", "Played") : next ? (t.StallOpen ? S("우물에 넣으면 시작", "Start at the well") : S("다음", "Next")) : ""; _g.Text(st, _x + _w - 22 * s, yy + 5 * s, 16 * s, now ? K.Accent : t.IsDone(i) ? K.Good : K.Sub, now, 1); if (now) _g.Box(_x + 60 * s, yy + 30 * s, (_w - 90 * s) * Math.Max(0, t.MissionLeft / (float)Math.Max(1, t.MissionMax)), 2.6f * s, K.Accent); yy += 37 * s;
            }
            _y += 5 * 37 * s + 56 * s;
            // 상태 네 칸
            float cw = (_w - 10 * s) / 2, ch = 64 * s; Action<int, string, string, float, uint> cell = (i, a, b, f, c) => { float cx = _x + (i % 2) * (cw + 10 * s), cy = _y + (i / 2) * (ch + 9 * s); _g.Box(cx, cy, cw, ch, K.Panel, 1, 12 * s); _g.Fit(a, cx + 16 * s, cy + 9 * s, cw - 30 * s, 13.5f * s, K.Sub, true); _g.Fit(b, cx + 16 * s, cy + 28 * s, cw - 30 * s, 20 * s, c, true); if (f >= 0) { _g.Box(cx + 16 * s, cy + ch - 9 * s, cw - 32 * s, 3 * s, K.Line, 1, 1); _g.Box(cx + 16 * s, cy + ch - 9 * s, (cw - 32 * s) * Math.Min(1, f), 3 * s, c, 1, 1); } };
            cell(0, S("불꽃놀이 (공 셋)", "Fireworks multiball"), t.Multi ? S("잭팟 ", "Jackpot ") + LanternTable.N(t.JackValue) : t.LockLit > 0 ? S("폭죽 " + t.Locks + "/3 · 우물로!", "Rockets " + t.Locks + "/3 · to the well!") : S("표적 " + t.DropCount + "/4 넘기기", "Drop targets " + t.DropCount + "/4"), t.Multi ? -1 : t.LockLit > 0 ? t.Locks / 3f : t.DropCount / 4f, t.Multi || t.LockLit > 0 ? K.Accent : K.Text);
            cell(1, S("공 살리기", "Ball save"), g.SaveMs > 0 ? (g.SaveMs / 1000 + 1) + S("초 남음", " s left") : S("꺼짐", "Off"), g.SaveMs / (float)Math.Max(1, g.SaveMax), g.SaveMs > 0 ? K.Good : K.Sub); cell(2, S("보너스 공", "Extra ball"), g.P.Extra > 0 ? S("받아 둠 ", "Held ") + g.P.Extra : t.ExtraLit ? S("골목으로!", "Shoot the alley!") : S("경사로 " + t.Ramps + "/" + t.RampGoal, "Ramps " + t.Ramps + "/" + t.RampGoal), t.ExtraLit ? -1 : t.Ramps / (float)t.RampGoal, t.ExtraLit || g.P.Extra > 0 ? K.Accent : K.Text);
            string tl = g.Mode == Mode.Timed ? S("남은 시간", "Time left") : S("테이블 흔들기", "Tilt meter"); if (g.Mode == Mode.Timed) cell(3, tl, g.TimeLeft / 60000 + ":" + (g.TimeLeft / 1000 % 60).ToString("00"), g.TimeLeft / 180000f, g.TimeLeft < 15000 ? K.Bad : K.Text); else cell(3, tl, g.Tilted ? S("틸트!", "TILT!") : g.Tilt > 0.6 ? S("위험", "Danger") : S("괜찮음", "Fine"), (float)g.Tilt, g.Tilt > 0.6 ? K.Bad : K.Text); _y += 2 * (ch + 9 * s) + 4 * s;
            var n = _h.In; _g.Fit(S("플리퍼 ", "Flippers ") + n.Name(0) + "  |  " + n.Name(1) + S("   쏘기 ", "   Plunger ") + n.Name(2) + S("   멈춤 Esc", "   Pause Esc"), _x, _y, _w, 14.5f * s, K.Sub); _y += 22 * s; if (g.Mode != Mode.Practice) _g.Fit(S("흔들기 ", "Nudge ") + n.Name(3) + " · " + n.Name(5) + " · " + n.Name(4) + S("   최고 ", "   Best ") + LanternTable.N(Math.Max(Store.Best(Store.ModeKey(g)), g.P.Score)), _x, _y, _w, 14.5f * s, K.Sub);
        }
        void Practice(Game g)
        {
            float s = _s; _g.Box(_x, _y, _w, 122 * s, K.Panel, 1, 14 * s); _g.Text(S("연습", "PRACTICE"), _x + 22 * s, _y + 12 * s, 14 * s, K.Accent, true); _g.Text(S("속도 ", "Speed ") + Math.Round(_h.Speed * 100) + "%", _x + _w - 20 * s, _y + 12 * s, 14 * s, K.Text, true, 1);
            _g.Fit(S("테이블을 누르면 공이 놓이고, 끌면 그 방향으로 쏩니다", "Click the table to place the ball, drag to give it speed"), _x + 22 * s, _y + 38 * s, _w - 44 * s, 15.5f * s, K.Text); _g.Fit(S("R 다시 · 1 보통 · 2 절반 · 3 느리게(1/4) · C 플리퍼 위에 놓기", "R repeat · 1 normal · 2 half · 3 quarter · C ball on flipper"), _x + 22 * s, _y + 63 * s, _w - 44 * s, 15.5f * s, K.Text); _g.Fit(S("시작 위치 ", "Start ") + (int)g.PracP.X + ", " + (int)g.PracP.Y + S(" · 속도 ", " · speed ") + (g.PracV.Len / 1000).ToString("0.0") + " m/s · " + g.PracCount + S("번째", " tries"), _x + 22 * s, _y + 89 * s, _w - 44 * s, 14 * s, K.Sub); _y += 132 * s;
        }
        void Paused() { if (_h.Take != null) { TakePaused(); return; } Head(S("멈춤", "Paused")); Button("resume", S("계속하기", "Resume"), () => _h.Resume(), null, true); Button("restart", S("처음부터 다시", "Restart"), () => _h.Restart()); Button("help", S("조작 · 규칙", "How to play"), () => Go("help")); Button("settings", S("설정", "Settings"), () => Go("settings")); Button("menu", S("메뉴로 나가기", "Quit to menu"), () => _h.ToMenu(), S("지금까지의 점수를 기록합니다", "Your score so far is recorded")); }
        void Over()
        {
            var g = _h.Game; if (g == null) { Set("main"); return; } bool multi = g.Players.Count > 1; Head(multi ? S("경기 끝", "Match over") : S("게임 끝", "Game over"));
            if (multi) { int r = 1; foreach (var p in g.Players.OrderByDescending(q => q.Score)) { _g.Box(_x, _y, _w, 50 * _s, r == 1 ? K.Accent : K.Panel, 1, 10 * _s); uint c = r == 1 ? K.OnAccent : K.Text; _g.Text(r + ".  " + p.Name, _x + 18 * _s, _y + 11 * _s, 20 * _s, c, true); _g.Text(LanternTable.N(p.Score), _x + _w - 18 * _s, _y + 11 * _s, 20 * _s, c, true, 1); _y += 58 * _s; r++; } }
            else { _g.Fit(LanternTable.N(g.P.Score), _x, _y, _w, 46 * _s, K.Text, true); _y += 66 * _s; if (_h.Rank > 0) { _g.Fit(_h.Rank == 1 ? _h.DayNow > 0 ? S("이 날의 새 최고!", "New best for this day!") : S("새 최고 점수!", "New best score!") : S(_h.Rank + "위에 올랐습니다", "Ranked #" + _h.Rank), _x, _y, _w, 21 * _s, K.Accent, true); _y += 36 * _s; } }
            string[] a = g.Run != null ? new[] { S("맞힌 과녁", "Targets"), S("가장 길게", "Streak"), S("놓친 과녁", "Missed"), S("걸린 시간", "Time") } : new[] { S("경사로", "Ramps"), S("가게 성공", "Stalls done"), S("잭팟", "Jackpots"), S("가장 긴 콤보", "Best combo") }; string[] b = g.Run != null ? new[] { g.Run.Hits.ToString(), g.Run.Best.ToString(), g.Run.Skipped.ToString(), Clock(g.Now) } : new[] { g.Tal("ramps").ToString(), g.Tal("completed").ToString(), (g.Tal("jackpots") + g.Tal("supers")).ToString(), g.Tal("combo") > 0 ? "×" + g.Tal("combo") : "—" }; float cw = (_w - 30 * _s) / 4; for (int i = 0; i < 4; i++) { float cx = _x + i * (cw + 10 * _s); _g.Box(cx, _y, cw, 66 * _s, K.Panel, 1, 10 * _s); _g.Text(b[i], cx + cw / 2, _y + 9 * _s, 22 * _s, K.Text, true, 0.5f); _g.Fit(a[i], cx + cw / 2, _y + 41 * _s, cw - 8 * _s, 13 * _s, K.Sub, false, 0.5f); } _y += 82 * _s;
            Button("again", S("다시 하기", "Play again"), () => _h.Restart(), null, true); var lt = _h.LastTape; if (lt != null) { Button("lost", S("놓친 공 다시 치기", "Retry lost balls"), () => OpenLost(lt), S("공을 놓치기 몇 초 전으로 되돌려 몇 번이든", "Go back to seconds before each drain, as often as you like")); Button("watch", S("다시 보기", "Watch the replay"), () => _h.Watch(lt)); } if (!multi && _h.Rank > 0 && _h.DayNow == 0) Button("name", S("기록 이름: ", "Name: ") + _h.PlayerName, () => _h.AskName()); Button("records", S("기록 보기", "Records"), () => Go("records")); Button("menu", S("메뉴로", "Menu"), () => _h.ToMenu());
        }
        void Records()
        {
            Head(S("기록 · 통계", "Records & stats")); Tabs(new[] { "normal3", "normal5", "timed", "relay", "stats" }, new[] { S("공 3개", "3 balls"), S("공 5개", "5 balls"), S("시간", "Timed"), S("과녁", "Targets"), S("통계", "Stats") }, _recTab, t => _recTab = t);
            if (_recTab != "stats") { var l = Store.Top(_recTab); _g.Box(_x, _y, _w, 10 * 36 * _s + 20 * _s, K.Panel, 1, 12 * _s); if (l.Count == 0) _g.Text(S("아직 기록이 없습니다", "No scores yet"), _x + _w / 2, _y + 160 * _s, 18 * _s, K.Sub, false, 0.5f); for (int i = 0; i < l.Count; i++) { float yy = _y + 12 * _s + i * 36 * _s; _g.Text((i + 1).ToString(), _x + 38 * _s, yy + 4 * _s, 17 * _s, i == 0 ? K.Accent : K.Sub, true, 1); _g.Fit(l[i].Name, _x + 58 * _s, yy + 4 * _s, _w * 0.32f, 17 * _s, K.Text); _g.Text(LanternTable.N(l[i].Score), _x + _w * 0.74f, yy + 3 * _s, 19 * _s, K.Text, true, 1); _g.Text(l[i].Date, _x + _w - 18 * _s, yy + 6 * _s, 13 * _s, K.Sub, false, 1); } _y += 10 * 36 * _s + 32 * _s; }
            else
            {
                Func<string, string> n = k => LanternTable.N((long)Store.Stat(k)); double sec = Store.Stat("seconds"); var r = new[] { new[] { S("한 판 수", "Games"), n("games") }, new[] { S("친 시간", "Time played"), (int)(sec / 3600) + S("시간 ", "h ") + (int)(sec / 60 % 60) + S("분", "m") }, new[] { S("경사로", "Ramps"), n("ramps") }, new[] { S("범퍼", "Bumpers"), n("bumpers") }, new[] { S("바람개비", "Pinwheel spins"), n("spins") }, new[] { S("가게 성공", "Stalls done"), n("completed") }, new[] { S("불꽃놀이", "Fireworks"), n("multiballs") }, new[] { S("잭팟 · 슈퍼", "Jackpots · super"), n("jackpots") + " · " + n("supers") }, new[] { S("큰잔치", "Grand Feasts"), n("feasts") }, new[] { S("가장 긴 콤보", "Best combo"), Store.Stat("combo") > 0 ? "×" + n("combo") : "—" }, new[] { S("맞힌 과녁 · 가장 길게", "Targets hit · longest streak"), n("targets") + " · " + n("relay.streak") } }; _g.Box(_x, _y, _w, r.Length * 30 * _s + 18 * _s, K.Panel, 1, 12 * _s); for (int i = 0; i < r.Length; i++) { _g.Text(r[i][0], _x + 20 * _s, _y + (11 + i * 30) * _s, 16 * _s, K.Sub); _g.Text(r[i][1], _x + _w - 20 * _s, _y + (10 + i * 30) * _s, 17 * _s, K.Text, true, 1); } _y += r.Length * 30 * _s + 28 * _s;
                string[] sk = { "rabbit", "goblin", "backdoor" }, sn = { S("달토끼 — 달만 켜 두고 큰북", "Moon Rabbit — drum with only the moon lit"), S("도깨비 — 큰북을 잇달아 네 번", "Goblin — four drum hits in a row"), S("비밀 뒷문 — 끝까지 쏜 공이 돌아 내려온 직후 골목", "Back Door — alley right after a full plunge") }; int f = sk.Count(q => Store.Stat("secret." + q) > 0); _g.Text(S("숨은 요소 ", "Secrets ") + f + " / 3", _x, _y, 17 * _s, K.Text, true); _y += 28 * _s; for (int i = 0; i < 3; i++) { bool got = Store.Stat("secret." + sk[i]) > 0; _g.Fit(got ? "✓ " + sn[i] : S("? 아직 찾지 못함", "? Not found yet"), _x + 6 * _s, _y, _w - 10 * _s, 15 * _s, got ? K.Good : K.Sub); _y += 25 * _s; } _y += 10 * _s;
            }
            Button("back", S("뒤로", "Back"), Esc);
        }
        static readonly string[] Themes = { "auto", "light", "dark" }, Langs = { "auto", "ko", "en" };
        void Cycle(string[] a, string cur, int d, Action<string> set) { int i = Array.IndexOf(a, cur); if (i < 0) i = 0; set(a[(i + d + a.Length) % a.Length]); }
        void ThemeRow() { string th = Kit.Get("theme", "auto"); Choice("theme", S("테마", "Theme"), th == "auto" ? S("자동 (Windows)", "Auto (Windows)") : th == "light" ? S("라이트", "Light") : S("다크", "Dark"), () => Cycle(Themes, th, -1, _h.SetTheme), () => Cycle(Themes, th, 1, _h.SetTheme)); }
        void LangRow() { string la = Kit.Get("lang", "auto"); Choice("lang", S("언어 · Language", "Language · 언어"), la == "auto" ? S("자동 (Windows)", "Auto (Windows)") : la == "ko" ? "한국어" : "English", () => Cycle(Langs, la, -1, _h.SetLang), () => Cycle(Langs, la, 1, _h.SetLang)); }
        void Vol(string id, string t, float v, Action<float> set) { Choice(id, t, Math.Round(v * 100) + "%", () => set(Math.Max(0, v - 0.1f)), () => set(Math.Min(1, v + 0.1f))); }
        void Calm() { Toggle("flash", S("번쩍임 줄이기", "Reduce flashing"), _h.CalmFlash, v => { Kit.Set("calm.flash", v); _h.Apply(); }, S("빠른 깜빡임 · 화면 번쩍임 · 불꽃을 줄임", "Softer blinking, flashes and sparks")); Toggle("shake", S("흔들림 줄이기", "Reduce shaking"), _h.CalmShake, v => { Kit.Set("calm.shake", v); _h.Apply(); }, S("테이블을 흔들 때 화면이 덜 움직임", "The picture moves less when you nudge")); }
        void Settings()
        {
            Head(S("설정", "Settings")); Tabs(new[] { "screen", "sound", "game", "etc" }, new[] { S("화면", "Display"), S("소리", "Sound"), S("게임 · 조작", "Game & keys"), S("기타", "Other") }, _setTab, t => _setTab = t);
            switch (_setTab)
            {
                case "screen": ThemeRow(); LangRow(); Toggle("full", S("전체 화면", "Full screen") + " (F11)", _h.Full, v => _h.SetFull(v)); Toggle("vsync", S("수직 동기", "V-Sync"), _h.VSync, v => { Kit.Set("vsync", v); _h.Apply(); }, S("켜면 고르게, 끄면 입력이 조금 더 빠름", "On: smoothest. Off: slightly faster input")); { double br = Kit.GetNum("bright", 100); Choice("bright", S("테이블 밝기", "Table brightness"), br + "%", () => { Kit.Set("bright", Math.Max(60, br - 10)); _h.Apply(); }, () => { Kit.Set("bright", Math.Min(160, br + 10)); _h.Apply(); }); } Calm(); Toggle("fps", S("프레임 시간 표시", "Show frame time"), _h.ShowFps, v => { Kit.Set("fps", v); _h.Apply(); }); break;
                case "sound": Vol("sfx", S("효과음", "Effects"), _h.Snds.Sfx, v => { Kit.Set("vol.sfx", v); _h.Apply(); _h.Snd("bumper"); }); Vol("mus", S("음악", "Music"), _h.Snds.Mus, v => { Kit.Set("vol.music", v); _h.Apply(); }); Toggle("bg", S("창을 벗어나면 소리 끄기", "Mute in background"), Kit.GetBool("mute.bg", true), v => { Kit.Set("mute.bg", v); _h.Apply(); }); if (_h.Snds.Error != null) _g.Wrap(S("소리 장치 문제: ", "Sound device: ") + _h.Snds.Error, _x, _y, _w, 14 * _s, K.Bad); break;
                case "game": { int b = (int)Kit.GetNum("balls", 3); Choice("balls", S("한 판의 공", "Balls per game"), S(b + "개", b.ToString()), () => Kit.Set("balls", b == 3 ? 5 : 3), () => Kit.Set("balls", b == 3 ? 5 : 3), S("3개 · 5개 기록은 따로 저장", "Separate records for 3 and 5")); Button("name", S("기록에 쓸 이름: ", "Name for records: ") + _h.PlayerName, () => _h.AskName()); Button("keys", S("키 · 게임패드 바꾸기", "Change keys & gamepad"), () => Go("keys")); Toggle("rumble", S("게임패드 떨림", "Gamepad rumble"), _h.Rumble, v => { Kit.Set("rumble", v); _h.Apply(); }, S("플리퍼 · 범퍼 · 흔들기 · 잭팟을 손으로 느낌", "Feel the flippers, bumpers, nudges and jackpots")); break; }
                case "etc": Toggle("boot", S("앱을 켤 때 부팅 애니메이션 보기", "Startup animation"), Kit.GetBool("boot.anim", true), v => Kit.Set("boot.anim", v)); Toggle("upd", S("새 버전 자동 확인", "Check for updates"), Updater.AutoCheck, v => Kit.Set("update.auto", v), S("받아 두었다가 끝낼 때 설치", "Downloads and installs when you quit")); Toggle("again", S("업데이트한 뒤 다시 켜기", "Reopen after updating"), Kit.GetBool("update.relaunch", true), v => Kit.Set("update.relaunch", v), S("끄면 새 버전으로 바꾸기만 함", "When off, it only installs the new version")); Button("check", S("지금 새 버전 확인", "Check now"), () => _h.CheckNow()); Button("wiz", S("처음 설정 다시", "Run first setup again"), () => { Wizard = 0; Go("wizard"); }); Button("bug", S("버그 리포트", "Report a bug"), () => _h.Dialog(() => Support.BugReport(_h))); Button("site", S("웹사이트 · 문의", "Website & contact"), () => Kit.Open("https://kgy9948.github.io/JustPin/")); Button("clear", S("기록 모두 지우기", "Erase all records"), () => _h.AskClear()); break;
            }
            _y += 6 * _s; Button("back", S("뒤로", "Back"), Esc);
        }
        void KeysPage()
        {
            Head(S("키 바꾸기", "Controls"), Bind >= 0 ? S("새 키를 누르세요 (Esc 취소 · Delete 비우기)", "Press a new key (Esc cancel · Delete clear)") : S("칸을 고르고 Enter 를 누르면 바꿀 수 있습니다", "Select a box and press Enter to change it")); float cw = _w * 0.19f;
            for (int a = 0; a < 6; a++)
            {
                _g.Fit(Input.ActName[a].Get(Tr.En), _x, _y + 11 * _s, _w * 0.37f, 16 * _s, K.Text, true); for (int c = 0; c < 3; c++) { int aa = a, cc = c; string id = "b" + a + c; float bx = _x + _w - (3 - c) * (cw + 7 * _s) + 7 * _s; bool on = _sel == id, bd = Bind == a && BindSlot == c; _it.Add(new Item { Id = id, X = bx, Y = _y, W = cw, H = 42 * _s, Ok = () => { Bind = aa; BindSlot = cc; } }); if (_sel == null) _sel = id; _g.Box(bx, _y, cw, 42 * _s, bd ? K.Accent : K.Panel, 1, 9 * _s); if (on) _g.Box(bx, _y, cw, 42 * _s, K.Accent, 1, 9 * _s, 2.2f * _s); _g.Fit(bd ? "…" : c < 2 ? Input.KeyName(_h.In.Keys[a, c]) : Input.PadName(_h.In.Pad[a]), bx + cw / 2, _y + 10 * _s, cw - 10 * _s, 16 * _s, bd ? K.OnAccent : c == 2 ? K.Sub : K.Text, c < 2, 0.5f); } _y += 50 * _s;
            }
            _g.Wrap((_h.In.PadThere ? S("게임패드가 연결되어 있습니다.", "A gamepad is connected.") : S("게임패드가 없습니다 (Xbox 방식 지원).", "No gamepad found (Xbox-style pads are supported).")) + S(" 왼쪽 스틱을 확 밀어도 테이블이 흔들립니다.", " A quick push of the left stick also nudges."), _x, _y, _w, 14.5f * _s, K.Sub); _y += 46 * _s; Button("def", S("처음 값으로", "Reset to defaults"), () => { _h.In.Reset(); _h.Snd("ok"); }); Button("back", S("뒤로", "Back"), Esc);
        }
        void Rule(string t, string d) { _g.Dot(_x + 6 * _s, _y + 11 * _s, 4 * _s, K.Accent); _g.Text(t, _x + 20 * _s, _y, 16.5f * _s, K.Text, true); _y += 23 * _s; _y += _g.Wrap(d, _x + 20 * _s, _y, _w - 20 * _s, 14.5f * _s, K.Sub, false, 0, 1.4f) + 7 * _s; }
        void KeyLine() { var n = _h.In; float cw = (_w - 20 * _s) / 3; for (int i = 0; i < 6; i++) { float cx = _x + (i % 3) * (cw + 10 * _s), cy = _y + (i / 3) * 62 * _s; bool on = (_h.LiveKeys & (1 << i)) != 0; _g.Box(cx, cy, cw, 54 * _s, on ? K.Accent : K.Panel, 1, 10 * _s); _g.Fit(n.Name(i), cx + cw / 2, cy + 6 * _s, cw - 12 * _s, 18 * _s, on ? K.OnAccent : K.Text, true, 0.5f); _g.Fit(new[] { S("왼쪽 플리퍼", "Left flipper"), S("오른쪽 플리퍼", "Right flipper"), S("쏘기 (당겼다 놓기)", "Plunger (hold)"), S("왼쪽 흔들기", "Nudge left"), S("오른쪽 흔들기", "Nudge right"), S("위로 흔들기", "Nudge up") }[i], cx + cw / 2, cy + 31 * _s, cw - 8 * _s, 13 * _s, on ? K.OnAccent : K.Sub, false, 0.5f); } _y += 132 * _s; }
        void Help()
        {
            Head(S("조작 · 규칙", "How to play")); KeyLine();
            Rule(S("가게 (임무)", "Stalls (missions)"), S("가운데 우물에 공을 넣으면 불 켜진 가게가 시작됩니다. 화살표가 깜빡이는 길을 노리세요. 다섯 곳을 돌면 큰잔치!", "Shoot the center well to start the lit stall, then aim at blinking arrows. Play all five for the Grand Feast."));
            Rule(S("불꽃놀이 (공 셋)", "Fireworks (3 balls)"), S("'등 불 장 터' 표적 넷을 넘긴 뒤 우물에 세 번 넣으면 시작. 경사로가 잭팟, 네 번이면 우물에 슈퍼 잭팟.", "Drop all four L-A-M-P targets, then shoot the well three times. Ramps score jackpots; after four, the well is a super jackpot."));
            Rule(S("기술 발사 · 콤보", "Skill shot · combos"), S("플런저를 절반쯤 당기면 윗길로 떨어집니다. 플리퍼로 불을 옮길 수 있습니다. 다른 길을 4초 안에 이어 치면 콤보.", "About half a pull drops the ball into the top lanes; flippers move the light. Shoot different lanes within 4 s for combos."));
            Rule(S("과녁 잇기 · 오늘의 판", "Target run · daily game"), S("초록으로 빠르게 깜빡이는 과녁 하나를 맞히면 시계가 늘고 다음 과녁이 켜집니다. 오늘의 판은 모두에게 같은 차례입니다.", "Hit the one target blinking green to add time and light the next. The daily game has the same order for everyone."));
            Rule(S("놓친 공 다시 치기", "Retry lost balls"), S("게임이 끝난 화면이나 다시 보기에서, 공을 놓치기 몇 초 전으로 몇 번이든 되돌아갑니다.", "From the game-over screen or a replay, go back to seconds before a drain as often as you like."));
            Rule(S("플리퍼 요령", "Flipper tips"), S("누르고 있으면 공을 잡아 둘 수 있습니다. 놓아서 굴린 뒤 끝쪽에서 칠수록 바깥으로 멀리 갑니다.", "Hold to cradle the ball. Release and let it roll: the closer to the tip you flip, the wider the shot.")); Rule(S("흔들기", "Nudging"), S("공이 옆길로 빠질 때 살짝 미세요. 잇달아 세 번 흔들면 틸트로 그 공이 끝납니다.", "Nudge to save a ball from the side lanes. Three quick nudges tilt the table and end the ball.")); _y += 4 * _s; Button("back", S("뒤로", "Back"), Esc);
        }
        void WizardPage()
        {
            if (_sel == null) _sel = "next";   // Enter 만 눌러도 넘어가게
            _g.Text((Wizard + 1) + " / 3", _x + _w, _y + 10 * _s, 15 * _s, K.Sub, true, 1); Action<string> next = t => Button("next", t, () => { if (Wizard < 2) { Wizard++; _sel = null; _h.Snd("ok"); } else { Kit.Set("setup.done", true); Set("main"); _h.Snd("complete"); } }, null, true);
            switch (Wizard)
            {
                case 0: Head(S("등불 장터에 오신 것을 환영합니다", "Welcome to Lantern Market"), S("몇 가지만 정하면 바로 칠 수 있습니다. 설정에서 언제든 바꿀 수 있습니다.", "A few choices and you're ready. You can change them later in Settings.")); LangRow(); ThemeRow(); Toggle("full", S("전체 화면", "Full screen") + " (F11)", _h.Full, v => _h.SetFull(v)); next(S("다음", "Next")); break;
                case 1: Head(S("손을 올려 보세요", "Hands on"), S("눌러 보면 불이 들어옵니다. 옆 테이블의 플리퍼도 움직입니다.", "Press the keys: the boxes light up and the flippers move.")); KeyLine(); if (_h.In.PadThere) { _g.Text(S("게임패드도 쓸 수 있습니다: LB/LT · RB/RT · A", "Gamepad ready: LB/LT · RB/RT · A"), _x, _y, 15 * _s, K.Good, true); _y += 30 * _s; } Button("keys", S("키 바꾸기", "Change keys"), () => Go("keys")); next(S("다음", "Next")); break;
                default: Head(S("편안하게", "Comfort"), S("빛이나 움직임에 민감하면 켜 두세요.", "Turn these on if you are sensitive to light or motion.")); Calm(); Vol("sfx", S("효과음", "Effects"), _h.Snds.Sfx, v => { Kit.Set("vol.sfx", v); _h.Apply(); _h.Snd("bumper"); }); Vol("mus", S("음악", "Music"), _h.Snds.Mus, v => { Kit.Set("vol.music", v); _h.Apply(); }); next(S("장터로 들어가기", "Enter the market")); break;
            }
        }
    }
}
