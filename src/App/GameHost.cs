// 게임 창: 입력 → 물리(1ms) → 그림 → 화면. 한 프레임마다 '화면을 낼 수 있을 때까지 기다림 → 지금까지의 입력으로 물리 진행 → 그리기' 순서라 지연이 작다.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Win32;
using NowKit;
using PinbNow.Core;

namespace PinbNow
{
    internal sealed partial class GameHost : Form
    {
        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int a, ref int v, int s);
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow(); [DllImport("avrt.dll", CharSet = CharSet.Unicode)] static extern IntPtr AvSetMmThreadCharacteristicsW(string n, ref int i);
        Dx _dx; Scene _sc; Draw2D _g; public readonly Dmd Dmd = new Dmd(); public Audio Snds; public Input In; Screens _ui; readonly bool _off; int _offW, _offH;
        public Game Game; Stepper _st; Bot _bot; bool _attract; double _simUs; long _realUs; public double Speed = 1; Mode _mode; int _players; public int Rank; bool _saved; ulong _seed = (ulong)DateTime.Now.Ticks;
        public static string DevTheme; public bool CalmFlash, CalmShake, VSync, ShowFps, Full; float _bright = 1; Skin _skin = Skin.D; bool _wasFg = true; double _idle; string _fpsText = ""; readonly List<double> _ft = new List<double>(); double _cpuMs; int _fpsN; double _fpsT; bool _closing; Rectangle _normal; FormWindowState _normalSt; bool _enNow; double _hideCursor; Point _lastMouse; bool _curHidden; V2 _dragFrom; bool _drag; Point _dragPx; int _padPrev; double _padRepeat; float _tx, _ty, _tw, _th;

        public GameHost(bool offscreen = false, int w = 1440, int h = 900)
        {
            T("form"); _off = offscreen; _offW = w; _offH = h; Text = "JustPin"; BackColor = Color.Black; ImeMode = ImeMode.Disable; KeyPreview = true; StartPosition = FormStartPosition.CenterScreen; try { Icon = Icon.ExtractAssociatedIcon(Kit.ExePath); } catch { }
            T("icon"); SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.Opaque, true); var wa = Screen.FromPoint(Cursor.Position).WorkingArea; float d = DeviceDpi / 96f; ClientSize = new Size(Math.Min((int)(1320 * d), wa.Width - 40), Math.Min((int)(860 * d), wa.Height - 60)); MinimumSize = new Size(Math.Min((int)(860 * d), wa.Width - 40), Math.Min((int)(560 * d), wa.Height - 60));
            T("size"); Apply(); T("ctor");
        }
        protected override CreateParams CreateParams { get { var c = base.CreateParams; c.Style &= ~0x02000000; return c; } }

        public void InitGfx() { T("init"); Scene.Paint(Blank(), Tr.En, TexScale); T("paint-start"); _dx = _off ? new Dx(IntPtr.Zero, _offW, _offH) : new Dx(Handle, ClientSize.Width, ClientSize.Height); T("device"); _sc = new Scene(_dx); T("shaders"); _g = new Draw2D(_dx, _sc.UiVs, _sc.UiPs); _ui = _ui == null ? new Screens(this, _g) : new Screens(this, _g) { Page = _ui.Page, Wizard = _ui.Wizard }; Apply(); LoadTable(); T("table"); }
        static string _boot = ""; public static void T(string n) { _boot += n + " " + (DateTime.Now - Process.GetCurrentProcess().StartTime).TotalMilliseconds.ToString("0") + "; "; }
        public void SaveShaders(string f) { InitGfx(); _sc.SaveCode(f); }
        public void InitAll(bool audio)
        {
            InitGfx(); Snds = new Audio(audio); T("audio"); In = new Input(_off ? IntPtr.Zero : Handle); Apply(); Attract(); if (!Kit.GetBool("setup.done", false)) _ui.Set("wizard"); Updater.StateChanged += () => { if (IsHandleCreated && !_closing) BeginInvoke((Action)(() => { if (Updater.Pending != null) Toast(Tr.S("새 버전 v" + Updater.Pending.VerText + " 준비됨", "Update v" + Updater.Pending.VerText + " is ready")); })); };
        }
        static LanternTable Blank() { var t = new LanternTable(); new Game(t, Mode.Practice, 1, 3, 1); return t; } double TexScale => _off || Screen.PrimaryScreen.Bounds.Height > 1300 ? 3.4 : 3.0; void LoadTable() { _enNow = Tr.En; _sc.Load(Blank(), Tr.En, TexScale); }

        public void Apply()
        {
            Rumble = Kit.GetBool("rumble", true); CalmFlash = Kit.GetBool("calm.flash", false); CalmShake = Kit.GetBool("calm.shake", false); VSync = Kit.GetBool("vsync", true); ShowFps = Kit.GetBool("fps", false); _bright = (float)(Kit.GetNum("bright", 100) / 100); string th = DevTheme ?? Kit.Get("theme", "auto"); bool dark = th == "dark" || th != "light" && Kit.SystemDark; _skin = dark ? Skin.D : Skin.L;
            if (_sc != null) { _sc.CalmFlash = CalmFlash; _sc.CalmShake = CalmShake; _sc.Bright = _bright; } Dmd.Calm = CalmFlash; if (Snds != null) { Snds.Sfx = (float)Kit.GetNum("vol.sfx", 0.8); Snds.Mus = (float)Kit.GetNum("vol.music", 0.5); } if (IsHandleCreated) { int v = dark ? 1 : 0; DwmSetWindowAttribute(Handle, 20, ref v, 4); }
        }
        protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); int v = _skin.Dark ? 1 : 0; DwmSetWindowAttribute(Handle, 20, ref v, 4); }
        public void SetTheme(string t) { Kit.Set("theme", t); Apply(); Kit.ApplyTheme(); } public void SetLang(string l) { Kit.Set("lang", l); I18n.Init(l); if (_enNow != Tr.En) LoadTable(); }
        public void SetFull(bool f)
        {
            Kit.Set("full", f); if (f == Full || _off) return; Full = f; if (f) { _normalSt = WindowState; _normal = WindowState == FormWindowState.Normal ? Bounds : RestoreBounds; WindowState = FormWindowState.Normal; FormBorderStyle = FormBorderStyle.None; Bounds = Screen.FromControl(this).Bounds; } else { FormBorderStyle = FormBorderStyle.Sizable; Bounds = _normal.Width > 100 ? _normal : new Rectangle(100, 100, 1320, 860); WindowState = _normalSt; }
        }
        public string PlayerName { get { string n = Kit.Get("player", ""); return n == "" ? Tr.S("나", "Me") : n; } }
        public void Toast(string s) { _ui.Toast = s; _ui.ToastT = 2.6; }
        public void Snd(string n) => Snds?.Play(n, 0.8f);
        public static System.Threading.Tasks.Task Theme; public void Dialog(Action a) { try { Theme?.Wait(); } catch { } In.Active = false; ShowCur(true); Snds?.Roll(0, 0); NowKit.UI.T.DpiScale = NowKit.UI.T.FormScale(this); try { a(); } finally { ResetClock(); if (_ui.Page == "play") In.Active = true; } }
        public void AskName() => Dialog(() => { string n = Dialogs.Input(this, Tr.S("기록에 쓸 이름", "Name for your records"), PlayerName, "JustPin"); if (n == null) return; n = n.Trim(); if (n.Length > 16) n = n.Substring(0, 16); if (n == "") return; Kit.Set("player", n); if (_ui.Page == "over" && Rank > 0) Store.Rename(Store.ModeKey(Game), Rank, n); });
        public void AskClear() => Dialog(() => { if (Dialogs.Confirm(this, Tr.S("최고 점수 · 통계 · 다시 보기를 모두 지울까요? 되돌릴 수 없습니다.", "Erase all high scores, statistics and replays? This cannot be undone."), Tr.S("지우기", "Erase"), Tr.S("취소", "Cancel"), true)) { Store.Clear(); Toast(Tr.S("지웠습니다", "Erased")); } });
        /// <summary>업데이트 창 (공용 NowKit): 확인 → 달라진 점 → 받기 → 설치 → 다시 열기</summary>
        public void CheckNow() => Dialog(() => { using (var k = new KitForm()) using (var u = new UpdateForm(k, _demoRel)) u.ShowDialog(this); if (_closing) _updating = true; });
        public void UpdateNow() => CheckNow(); ReleaseInfo _demoRel; bool _updating; double _lastCpu;
        public int LiveKeys => In == null ? 0 : In.Held;

        // ── 게임 ──
        void Attract() { EndWatch(); EndTake(); _tape = null; _attract = true; Game = new Game(new LanternTable(), Mode.Normal, 1, 3, ++_seed); _bot = new Bot(Game, _seed, 0.85); _st = null; _sc.Reset(); Dmd.SetShown(0); Speed = 1; ResetClock(); Snds?.Song(0); }
        public void Start(Mode m, int players, int day = 0)
        {
            Record(); EndWatch(); EndTake(); DayNow = day; _attract = false; _mode = m; _players = players; _saved = false; Rank = 0; Game = new Game(new LanternTable(), m, players, m == Mode.Timed ? 3 : (int)Kit.GetNum("balls", 3) == 5 && m == Mode.Normal ? 5 : 3, day > 0 ? Daily.Seed(day) : ++_seed); if (players == 1) Game.P.Name = PlayerName;
            _tape = m == Mode.Practice ? null : new Tape(Game, day); LoadLine(); _st = new Stepper(Game, _tape); _bot = null; Speed = 1; _sc.Reset(); Dmd.SetShown(0); _ui.Set("play"); ResetClock(); In.Active = true; Snd("complete"); if (m == Mode.Practice) { Game.PracP = new V2(68, 700); Game.PracV = new V2(0, 60); Game.PlacePractice(); }
        }
        public void Restart() => Start(_mode, _players, DayNow);
        public void Pause() { if (_attract || _ui.Page != "play") return; In.Active = false; _st?.Clear(0); _ui.Set("pause"); Snd("back"); Snds.Roll(0, 0); }
        public void Resume() { _ui.Set("play"); ResetClock(); In.Active = true; Snd("ok"); }
        public void ToMenu() { Record(); _ui.Set("main"); Attract(); In.Active = false; }
        void Record()
        {
            if (Game == null || _attract || _saved || Watching || Take != null || Game.Mode == Mode.Practice || Game.Now < 1000 || Game.Launches == 0) return; _saved = true; Game.Quit(); string tf = null; if (_tape != null) { _tape.Close(Game); LastTape = _tape; tf = Store.SaveTape(_tape); } Store.Finish(Game); string k = Store.ModeKey(Game); if (DayNow > 0) Rank = Store.AddDay(DayNow, Game.P.Score, tf) ? 1 : 0; else if (Game.Players.Count == 1) Rank = Store.Add(k, PlayerName, Game.P.Score, tf); else foreach (var p in Game.Players.OrderByDescending(q => q.Score)) Store.Add(k, p.Name, p.Score);
        }
        void ResetClock() { _realUs = Input.NowUs; if (_st != null) { _simUs = Math.Floor(_simUs / 1000) * 1000; _st.Skip((long)_simUs); _st.Clear(0); } if (In != null) { Input.Edge e; while (In.Q.TryDequeue(out e)) { } } }

        /// <summary>실제 시간 us 까지 물리를 진행</summary>
        void Advance(long now)
        {
            long real = now - _realUs; if (real > 120000) { _realUs = now - 16000; real = 16000; if (_st == null) { } }
            if (_attract) { int n = (int)(real / 1000); _realUs += n * 1000; for (int i = 0; i < n; i++) Game.Step(_bot.Next()); return; }
            if (Watching) { StepWatch(now); return; } bool run = _ui.Page == "play"; if (!run) { _realUs = now; return; } if (Take != null && !StepTake(now)) return; real = now - _realUs;
            Input.Edge e; while (In.Q.TryDequeue(out e)) _st.Input((long)(_simUs + Math.Max(0, e.Us - _realUs) * Speed), e.B); _simUs += real * Speed; _realUs = now; _st.Advance((long)_simUs);
        }
        void Cues()
        {
            foreach (var c in Game.Cues)
            {
                _sc.On(c); Shake(c); if (Snds == null) continue; float pan = (float)((c.P.X - 257) / 257 * 0.6), v = _attract ? 0.35f : 1; double sp = c.Val;
                switch (c.Name) { case "pts": case "warnx": break; case "wall": case "rubber": case "land": Snds.Play(c.Name, v * (float)Math.Min(0.7, sp / 2600), pan, 0.94 + 0.12 * Math.Min(1, sp / 2500), -1, 18); break; case "fliphit": Snds.Play(c.Name, v * (float)Math.Min(0.5, sp / 3500), pan, 1, -1, 25); break; case "clack": Snds.Play(c.Name, v * (float)Math.Min(0.7, sp / 1800), pan, 1, -1, 15); break; case "flipup": case "flipdown": Snds.Play(c.Name, v * 0.75f, sp == 0 ? -0.35f : 0.35f); break; case "bumper": Snds.Play(c.Name, v * 0.9f, pan, 1, (int)sp); break; case "spin": Snds.Play(c.Name, v * 0.4f, pan, 1, (int)sp, 22); break; case "drum": Snds.Play(c.Name, v, -0.4f); break; case "lane": case "kite": Snds.Play(c.Name, v * 0.7f, pan, 1, (int)sp); break; case "combo": Snds.Play(c.Name, v * 0.8f, 0, 1, Math.Min(3, (int)sp - 1)); break; case "nudge": Snds.Play(c.Name, v, 0); break;
                    case "multi": case "wizard": case "super": case "jackpot": case "missiondone": case "over": case "tilt": case "secret": Snds.Play(c.Name, v, 0); if (!_attract) Snds.Duck(); break; case "launch": Snds.Play(c.Name, v * (0.5f + 0.5f * (float)sp), 0.5f); break; default: Snds.Play(c.Name, v * 0.75f, c.P.X > 0 ? pan : 0); break; }
            }
            Game.Cues.Clear();
        }
        void Music() { if (Snds == null) return; if (_attract) { Snds.Song(0); return; } var t = (LanternTable)Game.T; Snds.Song(Game.Phase == Phase.Over ? 0 : Game.Tilted ? -1 : t.Multi || t.Wizard ? 3 : t.MissionIndex >= 0 ? 2 : 1); double b = 0, x = 257; foreach (var q in Game.W.Balls) if (q.St != BState.Hole && q.Speed > b) { b = q.Speed; x = q.P.X; } Snds.Roll(_ui.Page == "play" ? (float)Math.Min(1, b / 2600) : 0, (float)((x - 257) / 257 * 0.6)); }

        public void Frame(double dt)
        {
            if (!_off) { bool fg = GetForegroundWindow() == Handle || Input.Fake != null; if (fg != _wasFg) { _wasFg = fg; if (!fg && _ui.Page == "play") Pause(); if (fg) ResetClock(); } Snds.Muted = !fg && Kit.GetBool("mute.bg", true); PadMenu(dt); }
            if (_enNow != Tr.En) LoadTable(); if (_ui.ToastT > 0) _ui.ToastT -= dt; Advance(Input.NowUs); Tail(dt);
        }
        void Tail(double dt)
        {
            Cues(); Music(); if (_attract && Game.Phase == Phase.Over) { _idle += dt; if (_idle > 3) { _idle = 0; Attract(); } } if (!_attract && Take == null && Game.Phase == Phase.Over && _ui.Page == "play") { _idle += dt; if (_idle > 1.6) { _idle = 0; Record(); In.Active = false; _ui.Set("over"); } } else if (!_attract) _idle = 0;
            Draw(dt);
        }
        public void Draw(double dt)
        {
            int w = _dx.W, h = _dx.H; float s = Math.Min(h / 1000f, w / 1230f), pw = 520 * s, gap = 44 * s, m = 14 * s; _th = h - 2 * m; _tw = Math.Min(_th * 0.66f, w - pw - gap - 3 * m - 12 * s); float tot = _tw + gap + pw; _tx = (w - tot) / 2; _ty = m;
            var ang = LiveFlip(); _sc.Render(Game, dt * (_ui.Page == "pause" ? 0.2 : Watching && WatchPaused ? 0 : 1), w, h, _tx, _ty, _tw, _th, _skin.Back, !_skin.Dark); ang?.Invoke();
            if (_attract) { if (_ui.Page == "wizard") Dmd.Update(null, Tr.En, dt, "JustPin", Tr.S("어서 오세요", "WELCOME")); else Dmd.Update(null, Tr.En, dt, Tr.S("등불 장터", "JustPin"), Tr.S("Enter 를 누르면 시작", "PRESS ENTER")); } else Dmd.Update(Game, Tr.En, dt, null, null);
            _g.Begin(w, h); if (_ui.Page == "play" || _ui.Page == "watch" || _attract) foreach (var p in _sc.Pops()) { string t = "+" + LanternTable.N(p.v); if (!_attract) { _g.Text(t, p.x + 1.5f, p.y + 1.5f, (p.big ? 26 : 17) * s, 0x000000, true, 0.5f, p.a * 0.7f); _g.Text(t, p.x, p.y, (p.big ? 26 : 17) * s, p.big ? 0xFFE28Au : 0xFFFFFFu, true, 0.5f, p.a); } }
            if (!_attract && Game.Mode == Mode.Practice && _ui.Page == "play") Practice(s); if (Take != null && _ui.Page == "play") TakeMark(s); if (_ui.Page == "pause") { string t = Tr.S("멈춤", "PAUSED"); _g.Box(_tx + _tw / 2 - 110 * s, _ty + _th * 0.5f, 220 * s, 66 * s, 0x101012, 0.85f, 14 * s); _g.Text(t, _tx + _tw / 2, _ty + _th * 0.5f + 14 * s, 28 * s, 0xFFFFFF, true, 0.5f); }
            _ui.Draw(_skin, _tx + _tw + gap, m + 14 * s, pw, h - 2 * m - 14 * s, s); if (ShowFps) { _g.Box(8, 8, 330, 26, 0x000000, 0.65f, 6); _g.Text(_fpsText, 16, 11, 14, 0xFFFFFF); } _g.Flush();
        }
        /// <summary>처음 설정에서 키를 눌러 보면 플리퍼가 움직여 보이게</summary>
        Action LiveFlip() { if (_ui.Page != "wizard" || In == null) return null; var f = Game.W.Flips; double a = f[0].Ang, b = f[1].Ang; if ((In.Held & 1) != 0) f[0].Ang = f[0].Up; if ((In.Held & 2) != 0) f[1].Ang = f[1].Up; return () => { f[0].Ang = a; f[1].Ang = b; }; }
        /// <summary>다시 치기를 막 시작했을 때: 공이 어디로 가고 있는지 화살로</summary>
        void TakeMark(float s)
        {
            string t = _taking ? Tr.S("되돌리는 중…", "Rewinding…") : Take.Freeze > 0 ? Tr.S("준비", "READY") : null; if (t != null) { _g.Box(_tx + _tw / 2 - 90 * s, _ty + _th * 0.47f, 180 * s, 56 * s, 0x101012, 0.85f, 14 * s); _g.Text(t, _tx + _tw / 2, _ty + _th * 0.47f + 13 * s, 23 * s, 0xFFFFFF, true, 0.5f); } if (_taking || Take.Freeze <= 0 && Take.Ramp > 0.5) return; float a = Take.Freeze > 0 ? 1 : (float)(1 - Take.Ramp * 2);
            foreach (var b in Game.W.Balls) { if (b.St != BState.Free) continue; float x, y, x2, y2; _sc.Project(Mesh.W(b.P.X, b.P.Y, 13), out x, out y); _sc.Project(Mesh.W(b.P.X + b.V.X * 0.16, b.P.Y + b.V.Y * 0.16, 13), out x2, out y2); _g.Box(x - 19 * s, y - 19 * s, 38 * s, 38 * s, 0x3DDC97, 0.95f * a, 19 * s, 3 * s); for (int i = 2; i <= 12; i++) _g.Dot(x + (x2 - x) * i / 12, y + (y2 - y) * i / 12, 3 * s, 0x3DDC97, 0.9f * a); }
        }
        void Practice(float s)
        {
            V2 p = _drag ? _dragFrom : Game.PracP, v = _drag ? DragV() : Game.PracV; float x, y, x2, y2; _sc.Project(Mesh.W(p.X, p.Y, 13), out x, out y); _sc.Project(Mesh.W(p.X + v.X * 0.14, p.Y + v.Y * 0.14, 13), out x2, out y2); uint c = _drag ? 0x3DDC97u : 0xFFFFFFu; _g.Box(x - 13 * s, y - 13 * s, 26 * s, 26 * s, c, 0.8f, 13 * s, 2 * s); for (int i = 1; i <= 14; i++) _g.Dot(x + (x2 - x) * i / 14, y + (y2 - y) * i / 14, 2.6f * s, c, 0.85f);
        }
        V2 DragV() { V2 q = _sc.Pick(_lastMouse.X, _lastMouse.Y), d = q - _dragFrom; double l = d.Len; return l < 8 ? default(V2) : d * (Math.Min(3200, l * 7) / l); }
        bool Free(V2 p) { if (p.X < 20 || p.X > 495 || p.Y < 20 || p.Y > 985) return false; foreach (var c in Game.W.Cols) { V2 n; if (c.On && c.Dist(p, World.R, out n) < 0.5) return false; } foreach (var f in Game.W.Flips) { V2 n; if (f.Dist(p, f.Ang, out n) < World.R + 0.5) return false; } return true; }

        // ── 창 입력 ──
        void ShowCur(bool on) { if (on == !_curHidden) return; _curHidden = !on; if (on) Cursor.Show(); else Cursor.Hide(); }
        protected override bool ProcessCmdKey(ref Message m, Keys k) { if ((k & Keys.Alt) != 0 && (k & Keys.KeyCode) == Keys.F4) { Close(); return true; } return OnKey(k, (m.LParam.ToInt64() & 0x40000000) != 0); }
        bool OnKey(Keys kd, bool repeat)
        {
            Keys k = kd & Keys.KeyCode; if (k == Keys.F11 || k == Keys.Enter && (kd & Keys.Alt) != 0) { if (!repeat) SetFull(!Full); return true; } if (_ui.Page != "play") _hideCursor = 0;
            if (_ui.Bind >= 0) { if (repeat) return true; if (k == Keys.Escape) _ui.Bind = -1; else if (_ui.BindSlot < 2) { int vk = (int)k; if (k == Keys.Delete) vk = 0; else if (k == Keys.ShiftKey) vk = Down(0xA1) ? 0xA1 : 0xA0; else if (k == Keys.ControlKey) vk = Down(0xA3) ? 0xA3 : 0xA2; else if (k == Keys.Menu) vk = Down(0xA5) ? 0xA5 : 0xA4; In.SetKey(_ui.Bind, _ui.BindSlot, vk); _ui.Bind = -1; Snd("ok"); } return true; }
            if (_ui.Page == "play")
            {
                if (repeat) return true; if (k == Keys.Escape || k == Keys.P) Pause(); else if (Take != null) { if (k == Keys.R) Retake(); else if (k == Keys.N) NextTake(1); else if (k == Keys.V) TakeWatch(); } else if (Game.Mode == Mode.Practice) { if (k == Keys.R) Game.PlacePractice(); else if (k == Keys.D1) Speed = 1; else if (k == Keys.D2) Speed = 0.5; else if (k == Keys.D3) Speed = 0.25; else if (k == Keys.C) { Game.PracP = Game.PracP.X < 230 ? new V2(406, 800) : new V2(68, 800); Game.PracV = new V2(0, 60); Game.PlacePractice(); } } return true;
            }
            switch (k) { case Keys.Up: _ui.Nav(0, -1); break; case Keys.Down: case Keys.Tab: _ui.Nav(0, 1); break; case Keys.Left: _ui.Nav(-1, 0); break; case Keys.Right: _ui.Nav(1, 0); break; case Keys.Enter: case Keys.Space: if (!repeat) _ui.Ok(); break; case Keys.Escape: case Keys.Back: if (!repeat) _ui.Esc(); break; }
            return true;
        }
        [DllImport("user32.dll")] static extern short GetKeyState(int vk); static bool Down(int vk) => GetKeyState(vk) < 0;
        void PadMenu(double dt)
        {
            int b = In.PadBits, d = b & ~_padPrev; _padPrev = b; if (_ui.Bind >= 0 && _ui.BindSlot == 2) { int bit = d & 0x3F3FF & ~0x10; if (bit != 0) { In.SetPad(_ui.Bind, bit); _ui.Bind = -1; Snd("ok"); } return; }
            if ((d & 0x10) != 0) { if (_ui.Page == "play") Pause(); else if (_ui.Page == "pause") Resume(); else _ui.Ok(); return; } if (_ui.Page == "play") return; int dir = b & (0xF | 0x1C0000 | 0x200000); if (dir == 0) _padRepeat = 0; bool go = (d & dir) != 0; if (go) _padRepeat = 0.4; else if (dir != 0 && (_padRepeat -= dt) <= 0) { go = true; _padRepeat = 0.12; }
            if (go) { if ((dir & (1 | 0x100000)) != 0) _ui.Nav(0, -1); else if ((dir & (2 | 0x200000)) != 0) _ui.Nav(0, 1); else if ((dir & (4 | 0x40000)) != 0) _ui.Nav(-1, 0); else _ui.Nav(1, 0); } if ((d & 0x1000) != 0) _ui.Ok(); if ((d & 0x2000) != 0) _ui.Esc();
        }
        bool OnTable(Point p) => p.X > _tx && p.X < _tx + _tw && p.Y > _ty && p.Y < _ty + _th;
        protected override void OnMouseMove(MouseEventArgs e) { if (e.Location != _lastMouse) { _lastMouse = e.Location; _hideCursor = 0; ShowCur(true); if (_ui != null && _ui.Page != "play") _ui.Mouse(e.X, e.Y, false); } }
        protected override void OnMouseDown(MouseEventArgs e) { if (_ui == null || e.Button != MouseButtons.Left) return; if (_ui.Page == "play") { if (Game.Mode == Mode.Practice && OnTable(e.Location)) { V2 q = _sc.Pick(e.X, e.Y); if (Free(q)) { _drag = true; _dragFrom = q; _dragPx = e.Location; } } return; } _ui.Click(e.X, e.Y); }
        protected override void OnMouseUp(MouseEventArgs e) { if (!_drag) return; _drag = false; if (_ui.Page != "play" || Game.Mode != Mode.Practice) return; Game.PracP = _dragFrom; Game.PracV = DragV(); Game.PlacePractice(); }
        protected override void OnPaint(PaintEventArgs e) { } protected override void OnPaintBackground(PaintEventArgs e) { }
        protected override void OnFormClosing(FormClosingEventArgs e) { Record(); _closing = true; base.OnFormClosing(e); }

        // ── 실행 ──
        /// <summary>bench: 초 동안 돌리며 프레임 시간을 재고 끝냄 (자동으로 침)</summary>
        public void Run(double bench = 0, string benchOut = null, bool playBot = false)
        {
            CreateHandle(); T("handle"); InitAll(!Silent); if (Kit.GetBool("full", false) && bench == 0) SetFull(true); if (bench == 0) Icon = Icon; long last = Input.NowUs; Snds.Song(0); Frame(0.001); _dx.Present(false); Show(); Activate();
            NowBoot.Load = () => Kit.GetBool("boot.anim", true); NowBoot.Save = v => Kit.Set("boot.anim", v);
            if (bench == 0) NowBoot.Play(this, null, true, _skin.Dark ? Color.FromArgb(0x11, 0x12, 0x16) : Color.FromArgb(0xF4, 0xF5, 0xF9));
            double boot = (DateTime.Now - Process.GetCurrentProcess().StartTime).TotalMilliseconds; if (benchOut != null) { _ui.Set("play"); _attract = true; In.Active = true; }
            try { int ti = 0; AvSetMmThreadCharacteristicsW("Games", ref ti); System.Threading.Thread.CurrentThread.Priority = System.Threading.ThreadPriority.AboveNormal; } catch { }
            var up = Stopwatch.StartNew(); bool chk = false; double t0 = 0; int late = 0; var work = new List<double>(); GC.Collect(); int gc0 = GC.CollectionCount(0), gc2 = GC.CollectionCount(2);
            while (!_closing)
            {
                _dx.WaitFrame(); Application.DoEvents(); if (_closing || IsDisposed) break; if (WindowState == FormWindowState.Minimized) { if (_ui.Page == "play" && !_attract) Pause(); System.Threading.Thread.Sleep(60); ResetClock(); last = Input.NowUs; continue; }
                if (ClientSize.Width != _dx.W || ClientSize.Height != _dx.H) _dx.Resize(ClientSize.Width, ClientSize.Height); if (_dx.Lost) { Kit.Log("그래픽 장치를 다시 만듭니다"); Recreate(); }
                _script?.Invoke(up.Elapsed.TotalSeconds); long now = Input.NowUs; double dt = Math.Min(0.1, (now - last) / 1e6); double raw = (now - last) / 1000.0; last = now; Frame(dt); double cpu = (Input.NowUs - now) / 1000.0; bool ok = _dx.Present(VSync); _shownUs = Input.NowUs; if (!ok && !_dx.Lost) System.Threading.Thread.Sleep(10);
                if (bench > 0 && raw > 14 && up.Elapsed.TotalSeconds > 1) _boot += "\n spike t=" + up.Elapsed.TotalSeconds.ToString("0.0") + " frame " + raw.ToString("0") + " cpu " + _lastCpu.ToString("0.0") + " gc " + (GC.CollectionCount(0) - gc0) + "/" + (GC.CollectionCount(2) - gc2) + " music " + Enumerable.Range(0, 4).Count(i => Snds.MusicReady(i)); _lastCpu = cpu;
                if (bench > 0) { if (up.Elapsed.TotalSeconds > 4) { if (t0 == 0) t0 = up.Elapsed.TotalSeconds; else { _ft.Add(raw); work.Add(cpu); } } if (up.Elapsed.TotalSeconds > bench) break; }
                _cpuMs += cpu; _fpsN++; _fpsT += raw; if (raw > 25) late++; if (_fpsT > 500) { _fpsText = (_fpsT / _fpsN).ToString("0.00") + " ms  ·  " + (1000 * _fpsN / _fpsT).ToString("0") + " fps  ·  CPU " + (_cpuMs / _fpsN).ToString("0.00") + " ms" + (_dx.Warp ? " · WARP" : ""); _fpsT = _cpuMs = 0; _fpsN = 0; }
                if (_ui.Page == "play" && !_attract) { _hideCursor += dt; if (_hideCursor > 1.5 && Game.Mode != Mode.Practice) ShowCur(false); } else ShowCur(true); if (!chk && up.Elapsed.TotalSeconds > 5 && bench == 0) { chk = true; var _ = Updater.CheckAsync(false); }
            }
            if (benchOut != null) { var a = _ft.OrderBy(x => x).ToArray(); var c = work.OrderBy(x => x).ToArray(); var p = Process.GetCurrentProcess(); p.Refresh(); File.WriteAllText(benchOut, string.Format(System.Globalization.CultureInfo.InvariantCulture, "frames {0}, size {1}x{2}, avg {3:0.00} ms, p50 {4:0.00}, p99 {5:0.00}, p99.9 {6:0.00}, max {7:0.00}; >1.5x avg: {8}; CPU work avg {9:0.00} p99 {10:0.00} max {11:0.00} ms; working set {12:0} MB, private {13:0} MB; gen0 {14} gen2 {15}; audio latency {16:0.0} ms err {17}; input polls {18}; warp {19}; music {20}; start-to-window {21:0} ms; {22}; foreground {23}", a.Length, _dx.W, _dx.H, a.Average(), a[a.Length / 2], a[(int)(a.Length * .99)], a[(int)(a.Length * .999)], a[a.Length - 1], a.Count(x => x > a.Average() * 1.5), c.Average(), c[(int)(c.Length * .99)], c[c.Length - 1], p.WorkingSet64 / 1048576.0, p.PrivateMemorySize64 / 1048576.0, GC.CollectionCount(0) - gc0, GC.CollectionCount(2) - gc2, Snds.LatencyMs, Snds.Error ?? "none", In.Polls, _dx.Warp, Enumerable.Range(0, 4).Count(i => Snds.MusicReady(i)), boot, _boot, GetForegroundWindow() == Handle)); }
            _closing = true; ShowCur(true); In.Dispose(); Snds.Dispose(); if (!IsDisposed) Close(); _sc.Dispose(); _dx.Dispose(); if (!_updating && Updater.Pending != null && Updater.AutoInstall && bench == 0) Updater.ApplyPending(false);
        }
        // ── 자동 조작 시험 (개발용): 진짜 창 · 메시지 · 입력 스레드를 거쳐 메뉴와 게임을 끝까지 눌러 봄 ──
        Action<double> _script; [DllImport("user32.dll")] static extern bool PostMessageW(IntPtr h, int m, IntPtr w, IntPtr l); [DllImport("user32.dll")] static extern void keybd_event(byte vk, byte scan, uint f, IntPtr x); [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h); long _shownUs;
        public void Drive(string dir)
        {
            Directory.CreateDirectory(dir); Input.Fake = new bool[256]; var log = new List<string>(); IEnumerator<double> it = Script(dir, log).GetEnumerator(); double next = 1; _script = t => { if (t < next) return; bool more; try { more = it.MoveNext(); } catch (Exception e) { log.Add("FAIL 예외 " + e); more = false; } if (!more) { _script = null; _closing = true; } else next = t + it.Current; };
            Run(9999, null); File.WriteAllLines(Path.Combine(dir, "log.txt"), log);
        }
        /// <summary>1.3: 과녁 잇기 → 놓친 공 다시 치기 → 다시 보기 → 그 순간부터 → 오늘의 판, 모두 실제 키 · 입력 스레드로</summary>
        IEnumerable<double> ScriptMore(string dir, Action<string, bool> ok, Action<string> pic)
        {
            Store.Clear(); _attract = false; ToMenu(); _ui.Set("main"); yield return 0.3; _ui.Select("relay"); Press(Keys.Enter); for (int i = 0; i < 30 && _ui.Page != "play"; i++) yield return 0.1; ok("메뉴 → 과녁 잇기", _ui.Page == "play" && Game.Mode == Mode.Relay && Ahead == null);
            for (int round = 0; round < 2; round++)
            {
                var bot = new Bot(Game, 5, 0.95); double until = 14; while (until > 0 && Game.Phase != Phase.Over) { until -= 0.004; var b = bot.Next(); Input.Fake['F'] = (b & Btn.Left) != 0; Input.Fake['J'] = (b & Btn.Right) != 0; Input.Fake[0x20] = (b & Btn.Plunge) != 0; yield return 0.004; } Input.Fake = new bool[256]; if (round == 0) pic("relay"); ok("과녁 " + Game.Run.Hits + "개, " + Game.P.Score + "점", Game.Launches > 0); if (round == 1) ok("최고 기록과 견줌 " + Ahead, Ahead != null || Store.Best("relay") == 0); int end = Game.Now;
                if (_ui.Page == "play") { Press(Keys.Escape); yield return 0.2; ToMenu(); } yield return 0.2; ok("판이 저장됨", LastTape != null && LastTape.End >= end && Store.Tapes().Count == round + 1); var r = new TapeRun(Tape.Load(Store.TapePath(Store.Tapes()[0].Key))); while (!r.Ended) { r.Step(); r.G.Cues.Clear(); } ok("저장된 판이 실제로 친 것과 똑같음", r.Same && r.G.P.Score == LastTape.Score); if (round == 0) { Start(Mode.Relay, 1); yield return 0.2; }
            }
            var tp = LastTape; _ui.Set("main"); _ui.OpenLost(tp); for (int i = 0; i < 60 && Lost == null; i++) yield return 0.1; ok("놓친 공 " + Lost?.Count, Lost != null); pic("lost");
            if (Lost != null && Lost.Count > 0)
            {
                int n = Lost.Count; Press(Keys.Enter); for (int i = 0; i < 50 && (_ui.Page != "play" || !TakeReady); i++) yield return 0.05; ok("그 순간으로 " + Lost[0].From + " ms", Take != null && Game.Now >= Lost[0].From && Game.Now < Lost[0].From + 60); int at = Game.Now; yield return 0.5; ok("잠깐 멈춰 있음", Game.Now == at); pic("take"); yield return 1.0; ok("천천히 풀림", Game.Now > at + 50 && Game.Now < at + 1100);
                int tries = Take.Tries; for (int i = 0; i < 200 && Take.Tries == tries; i++) yield return 0.1; ok("놓치면 저절로 다시 " + Take.Tries, Take.Tries == tries + 1); for (int i = 0; i < 50 && !TakeReady; i++) yield return 0.05; Press(Keys.R); for (int i = 0; i < 60 && Take.Tries < tries + 2; i++) yield return 0.05; ok("R 로 다시", Take.Tries == tries + 2); Press(Keys.Escape); yield return 0.2; ok("멈춤", _ui.Page == "pause"); pic("takepause"); Press(Keys.Escape); yield return 0.2; Press(Keys.V); yield return 0.2; for (int i = 0; i < 50 && Seeking; i++) yield return 0.05; ok("실제로 친 모습 (1/4)", Watching && Speed == 0.25 && Math.Abs(WatchAt - Lost[0].From) < 400);
            }
            else { Watch(tp); yield return 0.2; }
            double sc0 = Store.Stat("games"); pic("watch"); WatchPaused = true; yield return 0.1; int w0 = WatchAt; yield return 0.3; ok("보기 멈춤", WatchAt == w0); SeekTo(tp.End / 3); for (int i = 0; i < 50 && Seeking; i++) yield return 0.05; ok("건너뛰기 " + WatchAt, WatchAt == Math.Min(tp.End - 1, tp.End / 3)); WatchPaused = false; Speed = 4; yield return 0.5; ok("네 배", WatchAt > tp.End / 3 + 1200); int here = WatchAt; TakeHere(); for (int i = 0; i < 60 && !TakeReady; i++) yield return 0.05; ok("보던 순간부터 직접", Take != null && !Watching && Game.Now >= here && Game.Now < here + 300 && Store.Stat("games") == sc0); ToMenu(); yield return 0.2; ok("기록에 남지 않음", Store.Stat("games") == sc0 && Take == null);
            _ui.Set("main"); _ui.Select("daily"); Press(Keys.Enter); yield return 0.2; ok("오늘의 판 화면", _ui.Page == "daily"); pic("daily"); Press(Keys.Enter); yield return 0.4; ok("오늘의 판 시작", DayNow == Daily.Day(DateTime.Now) && Game.Seed == Daily.Seed(DayNow)); Input.Fake[0x20] = true; yield return 0.8; Input.Fake[0x20] = false; yield return 2.5; int dn = DayNow; ToMenu(); yield return 0.2; ok("오늘 기록", Store.Day(dn)?.Tries == 1); _ui.Set("main"); _ui.OpenTapes(); yield return 0.2; pic("tapes"); File.WriteAllText(Store.TapePath("20270101-000000-000.jpr"), "xx"); ok("망가진 파일은 목록에 없음", Store.Tapes().Count == 3); Store.Clear(); ok("모두 지우기", Store.Tapes().Count == 0);
        }
        void Press(Keys k) { PostMessageW(Handle, 0x100, (IntPtr)(int)k, (IntPtr)1); PostMessageW(Handle, 0x101, (IntPtr)(int)k, (IntPtr)unchecked((int)0xC0000001)); }
        IEnumerable<double> Script(string dir, List<string> log)
        {
            int n = 0; Action<string, bool> ok = (s, b) => log.Add((b ? "ok   " : "FAIL ") + s); Action<string> pic = s => Save(Path.Combine(dir, (++n).ToString("00") + "-" + s + ".png"));
            foreach (double w in ScriptMore(dir, ok, pic)) yield return w; _attract = false; ToMenu(); _ui.Set("main"); yield return 0.3; ok("첫 메뉴", _ui.Page == "main" && _attract); pic("menu");
            Press(Keys.Down); Press(Keys.Down); Press(Keys.Up); Press(Keys.Up); yield return 0.2; Press(Keys.Enter); for (int i = 0; i < 30 && _ui.Page != "play"; i++) yield return 0.1; yield return 0.2; ok("Enter 로 시작", _ui.Page == "play" && Game.Mode == Mode.Normal && Game.Phase == Phase.Ready);
            Input.Fake[0x20] = true; yield return 0.5; ok("플런저 당김", Game.Pull > 0.2); pic("plunge"); yield return 0.5; Input.Fake[0x20] = false; for (int i = 0; i < 30 && Game.Phase != Phase.Play; i++) yield return 0.1; ok("발사됨", Game.Phase == Phase.Play && Game.Launches == 1);
            Input.Fake['F'] = true; yield return 0.12; ok("왼쪽 플리퍼 (F)", Game.W.Flips[0].On && !Game.W.Flips[1].On); Input.Fake['F'] = false; Input.Fake[0x27] = true; yield return 0.12; ok("오른쪽 플리퍼 (→)", Game.W.Flips[1].On && !Game.W.Flips[0].On); Input.Fake[0x27] = false; yield return 0.1; ok("플리퍼 놓음", !Game.W.Flips[0].On && !Game.W.Flips[1].On);
            double tilt = Game.Tilt; Input.Fake['S'] = true; yield return 0.05; Input.Fake['S'] = false; yield return 0.05; ok("흔들기", Game.Tilt > tilt);
            Press(Keys.Escape); yield return 0.3; long at = Game.Now; ok("Esc 멈춤", _ui.Page == "pause"); pic("pause"); yield return 0.4; ok("멈춘 동안 시간이 안 감", Game.Now == at); Press(Keys.Escape); yield return 0.4; ok("이어 하기", _ui.Page == "play" && Game.Now > at && Game.Now < at + 700);
            var bot = new Bot(Game, 5, 0.95); double until = 16; while (until > 0 && Game.Phase != Phase.Over) { until -= 0.004; var b = bot.Next(); Input.Fake['F'] = (b & Btn.Left) != 0; Input.Fake['J'] = (b & Btn.Right) != 0; Input.Fake[0x20] = (b & Btn.Plunge) != 0; yield return 0.004; } Input.Fake = new bool[256]; ok("입력 스레드로 계속 침 (점수 " + Game.P.Score + ")", Game.P.Score > 1000); pic("play");
            Press(Keys.F11); yield return 0.8; ok("전체 화면 " + ClientSize, Full && ClientSize == Screen.FromControl(this).Bounds.Size); pic("full"); Press(Keys.F11); yield return 0.8; ok("창으로 돌아옴 " + ClientSize, !Full && ClientSize.Width < 1500);
            if (_ui.Page == "play") Press(Keys.Escape); yield return 0.2; var old = Size; Size = new Size(900, 620); yield return 0.4; pic("small"); Size = new Size(700, 1000); yield return 0.3; pic("tall"); Size = old; yield return 0.3; ToMenu(); yield return 0.2; Start(Mode.Normal, 3); yield return 0.3; ok("세 명", Game.Players.Count == 3); pic("three"); Press(Keys.Escape); yield return 0.2; ToMenu();
            Start(Mode.Practice, 1); yield return 0.5; ok("연습", Game.Mode == Mode.Practice && Game.W.Balls.Count >= 1); Press(Keys.D3); yield return 0.2; ok("느리게", Speed == 0.25); int tries = Game.PracCount; Press(Keys.R); yield return 0.2; ok("다시 놓기", Game.PracCount > tries);
            float x, y; _sc.Project(Mesh.W(250, 640, 13), out x, out y); int l = (int)y << 16 | (int)x & 0xFFFF; PostMessageW(Handle, 0x200, IntPtr.Zero, (IntPtr)l); PostMessageW(Handle, 0x201, (IntPtr)1, (IntPtr)l); yield return 0.1; int l2 = (int)(y - 90) << 16 | (int)(x + 40) & 0xFFFF; PostMessageW(Handle, 0x200, (IntPtr)1, (IntPtr)l2); yield return 0.1; pic("drag"); PostMessageW(Handle, 0x202, IntPtr.Zero, (IntPtr)l2); yield return 0.1; ok("마우스로 공 놓기 " + Game.PracP.X.ToString("0") + "," + Game.PracP.Y.ToString("0"), Math.Abs(Game.PracP.X - 250) < 3 && Math.Abs(Game.PracP.Y - 640) < 3 && Game.PracV.Y < -200); ToMenu();
            Start(Mode.Timed, 1); yield return 0.4; ok("제한 시간", Game.Mode == Mode.Timed && Game.TimeLeft > 0); Press(Keys.Escape); yield return 0.2; ToMenu(); yield return 0.2;
            _ui.Set("settings"); yield return 0.2; foreach (var k in new[] { Keys.Down, Keys.Right }) Press(k); yield return 0.2; pic("settings"); string th = Kit.Get("theme", "auto"); SetTheme("light"); yield return 0.2; pic("light"); SetTheme("dark"); yield return 0.2; SetLang("en"); yield return 0.5; ok("영어", Tr.En); pic("en"); SetLang("ko"); yield return 0.5; SetTheme(th); ok("한국어", !Tr.En); _ui.Go("keys"); yield return 0.2; Press(Keys.Enter); yield return 0.2; ok("키 바꾸기 대기", _ui.Bind == 0); Press(Keys.A); yield return 0.2; ok("키 바뀜", In.Keys[0, 0] == 'A'); In.Reset(); ok("키 되돌림", In.Keys[0, 0] == 'F');
            Func<string, Action, bool> dlg = (nm, act) => { bool seen = false; using (var tm = new Timer { Interval = 900 }) { tm.Tick += (q, z) => { var f = Application.OpenForms.Cast<Form>().LastOrDefault(w => w != this && w.Visible); if (f == null) return; seen = true; using (var bm = new Bitmap(f.Width, f.Height)) { f.DrawToBitmap(bm, new Rectangle(0, 0, f.Width, f.Height)); bm.Save(Path.Combine(dir, "dlg-" + nm + ".png")); } f.Close(); }; tm.Start(); act(); } return seen; };
            _demoRel = new ReleaseInfo { Ver = new Version(9, 9, 9), Notes = "## 달라진 점\n- 시험용 글입니다\n\n---\n\n- Test notes" }; ok("업데이트 창", dlg("update", CheckNow)); _demoRel = null; ok("이름 창", dlg("name", AskName)); ok("지우기 확인 창", dlg("clear", AskClear)); ok("창을 닫은 뒤 계속 돌아감", !_closing); yield return 0.3;
            Press(Keys.Escape); yield return 0.2; ok("Esc 뒤로 (" + _ui.Page + ")", _ui.Page != "keys"); Input.Fake = null; Input.Fake = new bool[256]; yield return 0.1;
            // 진짜 키보드 경로: 이 창이 맨 앞일 때만 키를 넣어(다른 앱에 안 들어가게) 누른 뒤 플리퍼가 움직인 프레임까지 걸린 시간을 잼
            Input.Fake = null; ToMenu(); Start(Mode.Practice, 1); Activate(); SetForegroundWindow(Handle); yield return 0.6; var lat = new List<double>(); bool real = !Silent && GetForegroundWindow() == Handle; if (!real) Input.Fake = new bool[256]; if (_ui.Page != "play") Resume();
            for (int i = 0; i < 30; i++)
            {
                if (real && GetForegroundWindow() != Handle) break; System.Threading.Thread.Sleep(i % 7); long t0 = Input.NowUs; if (real) keybd_event(0x46, 0x21, 0, IntPtr.Zero); else Input.Fake[0x46] = true; int w = 0; while (!Game.W.Flips[0].On && w++ < 60) yield return 0; if (Game.W.Flips[0].On) lat.Add((_shownUs - t0) / 1000.0); if (real) keybd_event(0x46, 0x21, 2, IntPtr.Zero); else Input.Fake[0x46] = false; yield return 0.05;
            }
            lat.Add(0); lat.Sort(); { ok((real ? "진짜 키" : "모의 키 (창이 뒤에 있어 OS 키 읽기만 빠짐)") + " F → 플리퍼: " + lat.Count + "번, 누른 뒤 화면을 넘길 때까지 가운데 " + lat[lat.Count / 2].ToString("0.0") + " ms, 가장 김 " + lat[lat.Count - 1].ToString("0.0") + " ms", lat.Count >= 5); }
            log.Add("부팅 " + _boot.Replace("\n", " | "));
        }
        void Recreate() { try { _sc.Dispose(); _dx.Dispose(); } catch { } InitGfx(); }

        // ── 화면 저장 (개발 · 사이트용): 창 없이 그려 PNG 로 ──
        public void Shots(string dir, string[] only)
        {
            Directory.CreateDirectory(dir); Store.ReadOnly = true; InitAll(false); foreach (var r in new[] { new { n = "Nari", s = 1284300L }, new { n = "Me", s = 968150L }, new { n = "Bora", s = 731900L }, new { n = "Me", s = 402750L } }) Store.Add("normal3", r.n, r.s);
            Action<string, Action> shot = (n, a) => { if (only != null && !only.Contains(n)) return; a(); for (int i = 0; i < 30; i++) { Tail(1 / 60.0); } Save(Path.Combine(dir, n + ".png")); }; Action<string, int, ulong> play = (nm, ms, seed) => shot(nm, () => { _attract = false; _mode = Mode.Normal; Game = new Game(new LanternTable(), Mode.Normal, 1, 3, seed); _st = new Stepper(Game); _ui.Set("play"); _sc.Reset(); _bot = new Bot(Game, seed, 0.9); for (int i = 0; i < ms && Game.Phase != Phase.Over; i++) { Game.Step(_bot.Next()); if (i % 16 == 0) { foreach (var c in Game.Cues) _sc.On(c); Game.Cues.Clear(); _sc.Step(0.016, Game); Dmd.Update(Game, Tr.En, 0.016, null, null); } } });
            foreach (var p in new[] { "main", "wizard", "records", "settings", "keys", "help", "multi" }) shot(p, () => { Attract(); for (int i = 0; i < 6000; i++) Game.Step(_bot.Next()); Game.Cues.Clear(); _ui.Set(p); }); play("play1", 9000, 11); play("play2", 24000, 12); play("play3", 60000, 21);
            Func<Func<LanternTable, Game, bool>, Game> find = f => { for (ulong sd = 1; sd < 400; sd++) { var g = new Game(new LanternTable(), Mode.Normal, 1, 3, sd); var b = new Bot(g, sd, 1); for (int i = 0; i < 400000 && g.Phase != Phase.Over; i++) { g.Step(b.Next()); if (i % 16 == 0) g.Cues.Clear(); if (f((LanternTable)g.T, g)) { _bot = b; return g; } } } return null; };
            Action<string, Func<LanternTable, Game, bool>, int> state = (nm, f, after) => shot(nm, () => { var g = find(f); if (g == null) { Console.WriteLine("no state " + nm); return; } _attract = false; Game = g; _st = new Stepper(g); _ui.Set("play"); _sc.Reset(); Dmd.SetShown(g.P.Score); for (int i = 0; i < after; i++) { g.Step(_bot.Next()); if (i % 16 == 0) { foreach (var c in g.Cues) _sc.On(c); g.Cues.Clear(); _sc.Step(0.016, g); Dmd.Update(g, Tr.En, 0.016, null, null); } } });
            state("multi1", (t, g) => t.Multi && g.W.Balls.Count >= 3, 1500); state("jackpot", (t, g) => t.Multi && g.Tal("jackpots") >= 1, 350); state("mission", (t, g) => t.MissionIndex == 4 && t.MissionGot >= 2 && !t.Multi, 200); state("feast", (t, g) => { if (g.Phase != Phase.Play || g.Now < 9000) return false; if (!t.Wizard) typeof(LanternTable).GetMethod("StartWizard", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(t, null); return g.W.Balls.Count >= 4; }, 700); shot("pause", () => _ui.Set("pause")); shot("over", () => { Rank = 2; Game.Quit(); _ui.Set("over"); }); shot("practice", () => { _attract = false; Game = new Game(new LanternTable(), Mode.Practice, 1, 3, 3); _st = new Stepper(Game); Game.PracP = new V2(150, 640); Game.PracV = new V2(500, 500); Game.PlacePractice(); _ui.Set("play"); });
            MoreShots(shot); _closing = true; In.Dispose(); Snds.Dispose();
        }
        /// <summary>컴퓨터가 친 판 하나를 테이프로</summary>
        static Tape BotTape(Mode m, ulong seed, int ms, double skill, int day = 0) { var g = new Game(new LanternTable(), m, 1, 3, seed); var t = new Tape(g, day); var st = new Stepper(g, t); var b = new Bot(g, seed + 9, skill); Btn was = 0; long us = 0; for (int i = 0; i < ms && g.Phase != Phase.Over; i++) { var k = b.Next(); if (k != was) { st.Input(us, k); was = k; } us += 1000; st.Advance(us); if ((i & 511) == 0) g.Cues.Clear(); } g.Quit(); t.Close(g); return t; }
        void MoreShots(Action<string, Action> shot)
        {
            int today = Daily.Day(DateTime.Now); Store.AddDay(today, 92220, null); Store.AddDay(Daily.Day(DateTime.Now.AddDays(-2)), 41330, null); Store.AddDay(Daily.Day(DateTime.Now.AddDays(-3)), 137360, null); Store.AddDay(today, 50100, null); Store.Add("relay", "Me", 137360);
            var tp = BotTape(Mode.Normal, 21, 400000, 0.6); var l = new List<KeyValuePair<string, Tape>>(); for (int i = 0; i < 9; i++) { var q = i == 0 ? tp : BotTape(i % 3 == 1 ? Mode.Relay : i % 3 == 2 ? Mode.Timed : Mode.Normal, (ulong)i * 7 + 3, 120000, 0.7, i == 4 ? today : 0); q.When = DateTime.Now.AddHours(-i * 5); l.Add(new KeyValuePair<string, Tape>("a" + i + ".jpr", q)); }
            shot("main2", () => { Attract(); for (int i = 0; i < 6000; i++) Game.Step(_bot.Next()); Game.Cues.Clear(); _ui.Set("main"); }); shot("daily", () => { Attract(); _ui.Set("daily"); }); shot("tapes", () => { Attract(); _ui.DemoTapes(l, tp); _ui.Set("tapes"); }); shot("tape", () => { Attract(); _ui.DemoTapes(l, tp); _ui.Set("tape"); });
            shot("relay", () => { _attract = false; DayNow = today; Game = new Game(new LanternTable(), Mode.Relay, 1, 3, Daily.Seed(today)); _bot = new Bot(Game, 5, 0.95); _ui.Set("play"); _sc.Reset(); while (Game.Run.Hits < 4 && Game.Phase != Phase.Over) { Game.Step(_bot.Next()); Game.Cues.Clear(); if (Game.Run.Left < 9000) Game.Run.Left = 31000; } Dmd.SetShown(Game.P.Score); for (int i = 0; i < 500; i++) { Game.Step(_bot.Next()); foreach (var c in Game.Cues) _sc.On(c); Game.Cues.Clear(); } }); shot("relayover", () => { LastTape = tp; Rank = 1; Game.Quit(); _ui.Set("over"); DayNow = today; });
            shot("watch", () => { Watch(tp); _run.Seek(tp.End / 2); Game = _run.G; WatchPaused = true; }); shot("lost", () => { Attract(); FindLost(tp); _lostTask.Wait(); PumpLost(); _ui.Set("lost"); });
            shot("take", () => { if (Lost == null) { FindLost(tp); _lostTask.Wait(); PumpLost(); } StartTake(tp, Lost, 0); while (_taking) { Advance(Input.NowUs); System.Threading.Thread.Sleep(5); } Take.Tries = 6; Take.Saves = 2; }); shot("takepause", () => _ui.Set("pause")); EndTake();
        }
        void Save(string f) { var px = _dx.Read(); using (var b = new Bitmap(_dx.W, _dx.H, System.Drawing.Imaging.PixelFormat.Format32bppRgb)) { var d = b.LockBits(new Rectangle(0, 0, b.Width, b.Height), System.Drawing.Imaging.ImageLockMode.WriteOnly, b.PixelFormat); for (int y = 0; y < b.Height; y++) Marshal.Copy(px, y * b.Width * 4, d.Scan0 + y * d.Stride, b.Width * 4); b.UnlockBits(d); b.Save(f, System.Drawing.Imaging.ImageFormat.Png); } }
    }
}
