// 게임 창의 1.3 몫: 다시 보기 돌리기 · 놓친 공 다시 치기 · 최고 기록과 견주기 · 오늘의 판
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using NowKit;
using PinbNow.Core;

namespace PinbNow
{
    /// <summary>놓친 공 다시 치기: 같은 순간으로 몇 번이든. 다음 번을 미리 준비해 두어 기다림이 없음</summary>
    internal sealed class Take
    {
        public Tape T; public List<Loss> All; public int I, Tries, Saves; public bool Saved, Free; public int Base; public double Freeze, Ramp, Over = -1; Task<TapeRun> _next; int _for = -1; volatile bool _stop; public Loss L => All[I];
        public void Prepare() { if (_next != null && _for == I) return; int at = L.From; _for = I; var t = T; _next = Task.Run(() => { Thread.CurrentThread.Priority = ThreadPriority.BelowNormal; try { var r = new TapeRun(t); r.Seek(at, () => _stop); return r; } finally { Thread.CurrentThread.Priority = ThreadPriority.Normal; } }); }
        /// <summary>준비된 것을 꺼냄 (아직이면 null)</summary>
        public TapeRun Grab() { Prepare(); if (!_next.IsCompleted) return null; var r = _next.IsFaulted ? null : _next.Result; _next = null; return r; }
        public void Stop() => _stop = true;
    }

    internal sealed partial class GameHost
    {
        public static bool Silent;                      // 시험: 소리 장치를 열지 않음
        Tape _tape; public Tape LastTape; public int DayNow; List<long> _line; TapeRun _run; Task<TapeRun> _seek; public bool WatchPaused; public Take Take; public bool Watching => _run != null; public bool Seeking => _seek != null; public bool Rumble;
        public List<Loss> Lost; public float LostPart; Task<List<Loss>> _lostTask; Tape _lostOf; volatile bool _lostStop; public bool Missed; public string TapeFile;

        // ── 오늘의 판 ──
        public void StartDay(int day) => Start(Mode.Relay, 1, day);

        // ── 최고 기록과 견주기 ──
        void LoadLine() { _line = null; if (Game.Players.Count > 1 || Game.Mode == Mode.Practice) return; string f = DayNow > 0 ? Store.Day(DayNow)?.Tape : Store.Top(Store.ModeKey(Game)).FirstOrDefault()?.Tape; if (string.IsNullOrEmpty(f)) return; try { _line = Tape.Load(Store.TapePath(f), true).Line; } catch (Exception e) { Kit.Log("최고 기록 열기 실패: " + e.Message); } }
        /// <summary>최고 기록의 같은 때보다 얼마나 앞섰나. 견줄 것이 없으면 null</summary>
        public long? Ahead { get { if (_line == null || Game == null || Watching || Take != null) return null; int i = Game.Now / 1000; return i >= 2 && i < _line.Count ? Game.P.Score - _line[i] : (long?)null; } }

        // ── 다시 보기 ──
        public void Watch(Tape t, int from = 0, double speed = 1)
        {
            EndTake(); _run = new TapeRun(t); _attract = false; _bot = null; _st = null; _saved = true; Speed = speed; WatchPaused = false; Game = _run.G; _sc.Reset(); Dmd.SetShown(0); _ui.Set("watch"); In.Active = false; ResetClock(); if (from > 0) SeekTo(from);
        }
        public void SeekTo(int ms) { if (_run == null || _seek != null) return; var t = _run.T; int at = Math.Max(0, Math.Min(t.End - 1, ms)); _seek = Task.Run(() => { var r = new TapeRun(t); r.Seek(at, () => _closing); return r; }); }
        void StepWatch(long now)
        {
            if (_seek != null) { _realUs = now; if (!_seek.IsCompleted) return; if (!_seek.IsFaulted) { _run = _seek.Result; Game = _run.G; _sc.Reset(); Dmd.SetShown(Game.P.Score); } _seek = null; return; }
            if (WatchPaused || _ui.Page != "watch") { _realUs = now; return; } long us = (long)((now - _realUs) * Speed) + _left; _realUs = now; int n = (int)(us / 1000); _left = us - n * 1000L; for (int i = 0; i < n && !_run.Ended; i++) _run.Step();
        }
        long _left; public int WatchAt => _run == null ? 0 : _run.G.Now; public int WatchEnd => _run == null ? 1 : _run.T.End; public Tape WatchTape => _run?.T; public bool WatchDone => _run != null && _run.Ended;
        public void EndWatch() { _run = null; _seek = null; Speed = 1; }
        /// <summary>보던 순간부터 직접 침</summary>
        public void TakeHere() { var t = _run.T; int at = WatchAt; EndWatch(); StartTake(t, new List<Loss> { new Loss { From = at, At = at + 6000, Side = 9, Ball = Game.P.Ball } }, 0); }

        // ── 놓친 공 다시 치기 ──
        public void FindLost(Tape t)
        {
            if (_lostOf == t && (Lost != null || _lostTask != null)) return; _lostStop = true; _lostStop = false; _lostOf = t; Lost = null; LostPart = 0; var id = t; _lostTask = Task.Run(() => { Thread.CurrentThread.Priority = ThreadPriority.BelowNormal; try { return Takes.Find(t, () => _closing || _lostOf != id, v => LostPart = v); } finally { Thread.CurrentThread.Priority = ThreadPriority.Normal; } });
        }
        public void PumpLost() { if (_lostTask == null || !_lostTask.IsCompleted) return; if (_lostTask.IsFaulted) { Kit.Log("놓친 공 찾기 실패: " + _lostTask.Exception.GetBaseException()); Lost = new List<Loss>(); } else Lost = _lostTask.Result; _lostTask = null; }
        public Tape LostTape => _lostOf;
        public void StartTake(Tape t, List<Loss> all, int i) { EndWatch(); EndTake(); Take = new Take { T = t, All = all, I = i }; _attract = false; _bot = null; _saved = true; _ui.Set("play"); In.Active = true; Retake(); }
        public void Retake() { var k = Take; k.Prepare(); k.Over = -1; k.Freeze = 9; _taking = true; _st = null; }
        bool _taking; public bool TakeReady => !_taking;
        public void NextTake(int d) { var k = Take; if (k == null || k.All.Count < 2) return; k.I = (k.I + d + k.All.Count) % k.All.Count; k.Tries = k.Saves = 0; Retake(); Snd("move"); }
        void EndTake() { if (Take == null) return; Take.Stop(); Take = null; Speed = 1; _taking = false; }
        public void LeaveTake(string page) { var t = Take; EndTake(); ToMenu(); if (page != null) _ui.Go(page); }
        /// <summary>실제로 친 모습을 1/4 속도로</summary>
        public void TakeWatch() { var k = Take; var t = k.T; int at = k.L.From; Watch(t, at, 0.25); }
        /// <summary>놓기 직전의 모습으로 잠깐 멈췄다가 천천히 풀림 → 손이 준비할 틈. 돌려주는 값 = 이번 화면에 물리를 진행해도 되는가</summary>
        bool StepTake(long now)
        {
            var k = Take; double dt = (now - _realUs) / 1e6;
            if (_taking)
            {
                _realUs = now; var r = k.Grab(); if (r == null) return false; _taking = false; Game = r.G; k.Base = Game.Losses.Count; k.Saved = false; k.Tries++; k.Freeze = 0.9; k.Ramp = 0; k.Over = -1; _st = new Stepper(Game); _simUs = Game.Now * 1000.0; _st.Skip(Game.Now * 1000L); _st.Clear(r.Now); _sc.Reset(); Dmd.SetShown(Game.P.Score); k.Prepare(); Input.Edge e; while (In.Q.TryDequeue(out e)) { } if (In.Held != 0) _st.Clear((Btn)In.Held); return false;
            }
            if (k.Freeze > 0) { k.Freeze -= dt; _realUs = now; Input.Edge e; while (In.Q.TryDequeue(out e)) _st.Clear(e.B); return false; }
            k.Ramp += dt; Speed = Math.Min(1, 0.3 + k.Ramp * 0.9);
            if (k.Over < 0 && (Game.Losses.Count > k.Base || Game.Phase == Phase.Over || Game.Tilted)) { k.Over = 0; if (!k.Saved) Snd("warn"); }
            else if (k.Over < 0 && !k.Saved && Game.Now > k.L.At + 2500) { k.Saved = true; k.Saves++; Snd("complete"); Toast(Tr.S("살렸습니다!", "Saved!")); }
            if (k.Over >= 0 && (k.Over += dt) > 0.9) { Retake(); return false; } return true;
        }

        // ── 게임패드 떨림 ──
        void Shake(Cue c) { if (!Rumble || _attract || Watching || In == null) return; switch (c.Name) { case "flipup": In.Buzz(0, 0.22f, 45); break; case "nudge": In.Buzz(0.7f, 0.3f, 130); break; case "bumper": case "sling": In.Buzz(0.15f, 0.3f, 50); break; case "launch": In.Buzz(0.5f, 0.2f, 120); break; case "jackpot": case "super": case "missiondone": case "multi": case "secret": In.Buzz(0.6f, 0.6f, 260); break; case "drain": In.Buzz(0.5f, 0, 220); break; } }
    }
}
