// 입력: 게임 중에는 따로 도는 스레드가 약 1ms 마다 키 · 게임패드를 읽어 '눌린 시각' 과 함께 넘긴다 → 화면 주사율과 상관없이 정확한 순간에 플리퍼가 움직인다.
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using NowKit;
using PinbNow.Core;

namespace PinbNow
{
    internal sealed class Input : IDisposable
    {
        [DllImport("user32.dll")] static extern short GetAsyncKeyState(int vk);
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("winmm.dll")] static extern int timeBeginPeriod(int ms);
        // 고해상도 대기 타이머 (Windows 10 1803+): 시스템 타이머 간격과 관계없이 약 1ms 마다 깨어남
        [DllImport("kernel32.dll")] static extern IntPtr CreateWaitableTimerExW(IntPtr sa, IntPtr name, uint flags, uint access); [DllImport("kernel32.dll")] static extern bool SetWaitableTimer(IntPtr h, ref long due, int period, IntPtr cb, IntPtr arg, bool resume); [DllImport("kernel32.dll")] static extern uint WaitForSingleObject(IntPtr h, uint ms); [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
        IntPtr _tm = CreateWaitableTimerExW(IntPtr.Zero, IntPtr.Zero, 2, 0x1F0003); void Nap() { long due = -9000; if (_tm == IntPtr.Zero || !SetWaitableTimer(_tm, ref due, 0, IntPtr.Zero, IntPtr.Zero, false)) Thread.Sleep(1); else WaitForSingleObject(_tm, 50); }
        [DllImport("winmm.dll")] static extern int timeEndPeriod(int ms);
        [StructLayout(LayoutKind.Sequential)] struct XPad { public uint Packet; public ushort Buttons; public byte Lt, Rt; public short Lx, Ly, Rx, Ry; }
        [DllImport("xinput1_4.dll")] static extern int XInputGetState(int i, out XPad s);

        public static readonly string[] Act = { "left", "right", "plunge", "nudgel", "nudger", "nudgeu" };
        public static readonly Txt[] ActName = { new Txt("왼쪽 플리퍼", "Left flipper"), new Txt("오른쪽 플리퍼", "Right flipper"), new Txt("공 쏘기 (누르고 있다 놓기)", "Plunger (hold, release)"), new Txt("왼쪽으로 흔들기", "Nudge left"), new Txt("오른쪽으로 흔들기", "Nudge right"), new Txt("위로 흔들기", "Nudge up") };
        static readonly int[,] Def = { { 0x46, 0x25 }, { 0x4A, 0x27 }, { 0x20, 0x28 }, { 0x53, 0 }, { 0x4C, 0 }, { 0x26, 0x48 } };      // F ← · J → · 스페이스 ↓ · S · L · ↑ H
        static readonly int[] DefPad = { 0x10100, 0x20200, 0x1000, 0x4000, 0x2000, 0x8000 };   // LB+LT · RB+RT · A · X · B · Y
        public readonly int[,] Keys = new int[6, 2]; public readonly int[] Pad = new int[6];
        public struct Edge { public long Us; public Btn B; } public readonly ConcurrentQueue<Edge> Q = new ConcurrentQueue<Edge>();
        volatile bool _on, _stop; Thread _th; IntPtr _hwnd; public static readonly Stopwatch Clock = Stopwatch.StartNew(); public static long NowUs => Clock.ElapsedTicks * 1000000 / Stopwatch.Frequency;
        volatile int _padBits; public int PadBits => _padBits; public volatile bool PadThere; int _padIx = -1; long _padNext; public volatile int Held; public long Polls;

        public Input(IntPtr hwnd) { _hwnd = hwnd; Load(); timeBeginPeriod(1); _th = new Thread(Loop) { IsBackground = true, Priority = ThreadPriority.Highest, Name = "input" }; _th.Start(); }
        public void Load() { for (int i = 0; i < 6; i++) { for (int k = 0; k < 2; k++) Keys[i, k] = (int)Kit.GetNum("key." + Act[i] + k, Def[i, k]); Pad[i] = (int)Kit.GetNum("pad." + Act[i], DefPad[i]); } }
        public void SetKey(int a, int slot, int vk) { for (int i = 0; i < 6; i++) for (int k = 0; k < 2; k++) if (vk != 0 && Keys[i, k] == vk) { Keys[i, k] = 0; Kit.Set("key." + Act[i] + k, 0); } Keys[a, slot] = vk; Kit.Set("key." + Act[a] + slot, vk); }
        public void SetPad(int a, int bits) { for (int i = 0; i < 6; i++) if ((Pad[i] & bits) != 0) { Pad[i] &= ~bits; Kit.Set("pad." + Act[i], Pad[i]); } Pad[a] = bits; Kit.Set("pad." + Act[a], bits); }
        public void Reset() { for (int i = 0; i < 6; i++) { for (int k = 0; k < 2; k++) Kit.Set("key." + Act[i] + k, null); Kit.Set("pad." + Act[i], null); } Load(); }
        /// <summary>게임 입력 읽기 켜기 / 끄기 (메뉴에서는 끔)</summary>
        public bool Active { get => _on; set { if (value && !_on) { Edge e; while (Q.TryDequeue(out e)) { } Held = 0; } _on = value; } }

        /// <summary>(시험용) 실제 키 대신 쓸 누른 키 목록</summary>
        public static volatile bool[] Fake; static bool Dn(int vk) { var f = Fake; return f != null ? f[vk & 255] : GetAsyncKeyState(vk) < 0; }
        void Loop()
        {
            int last = 0;
            while (!_stop)
            {
                long now = NowUs; bool fg = GetForegroundWindow() == _hwnd || Fake != null; Polls++; ReadPad(now);
                if (_on)
                {
                    int b = 0; if (fg) for (int i = 0; i < 6; i++) { for (int k = 0; k < 2; k++) if (Keys[i, k] != 0 && Dn(Keys[i, k])) b |= 1 << i; if ((_padBits & Pad[i]) != 0) b |= 1 << i; }
                    if (fg) { if ((_padBits & 0x40000) != 0) b |= 8; if ((_padBits & 0x80000) != 0) b |= 16; if ((_padBits & 0x100000) != 0) b |= 32; }       // 왼쪽 스틱을 확 밀기 = 흔들기
                    if (b != last) { last = b; Held = b; Q.Enqueue(new Edge { Us = now, B = (Btn)b }); }
                }
                else last = 0;
                if (_on) Nap(); else Thread.Sleep(8);
            }
        }
        // 떨림: 게임 중에만, 정한 시간이 지나면 읽기 스레드가 끔
        [StructLayout(LayoutKind.Sequential)] struct XVib { public ushort L, R; } [DllImport("xinput1_4.dll")] static extern int XInputSetState(int i, ref XVib v); long _buzzEnd; float _bl, _br; readonly object _bk = new object();
        public void Buzz(float low, float high, int ms) { if (_padIx < 0 || Fake != null || !Active) return; lock (_bk) { long now = NowUs; if (now >= _buzzEnd) _bl = _br = 0; _bl = Math.Max(_bl, low); _br = Math.Max(_br, high); _buzzEnd = Math.Max(_buzzEnd, now + ms * 1000L); Vib(_bl, _br); } }
        void Vib(float l, float r) { var v = new XVib { L = (ushort)(l * 65535), R = (ushort)(r * 65535) }; try { XInputSetState(_padIx, ref v); } catch (DllNotFoundException) { } }
        void BuzzOff(long now) { if (_buzzEnd == 0 || now < _buzzEnd && Active) return; lock (_bk) { _buzzEnd = 0; _bl = _br = 0; if (_padIx >= 0) Vib(0, 0); } }
        void ReadPad(long now)
        {
            XPad s; if (_padIx < 0) { if (now < _padNext) return; _padNext = now + 2000000; try { for (int i = 0; i < 4; i++) if (XInputGetState(i, out s) == 0) { _padIx = i; break; } } catch (DllNotFoundException) { _padNext = long.MaxValue; } PadThere = _padIx >= 0; if (_padIx < 0) { _padBits = 0; return; } }
            BuzzOff(now);
            if (XInputGetState(_padIx, out s) != 0) { _padIx = -1; PadThere = false; _padBits = 0; return; } int b = s.Buttons; if (s.Lt > 60) b |= 0x10000; if (s.Rt > 60) b |= 0x20000; if (s.Lx < -22000) b |= 0x40000; if (s.Lx > 22000) b |= 0x80000; if (s.Ly > 22000) b |= 0x100000; if (s.Ly < -22000) b |= 0x200000; _padBits = b;
        }
        public static string KeyName(int vk)
        {
            switch (vk) { case 0: return "—"; case 0x20: return Tr.En ? "Space" : "스페이스"; case 0x25: return "←"; case 0x26: return "↑"; case 0x27: return "→"; case 0x28: return "↓"; case 0x0D: return "Enter"; case 0xA0: return "L Shift"; case 0xA1: return "R Shift"; case 0xA2: return "L Ctrl"; case 0xA3: return "R Ctrl"; case 0xA4: return "L Alt"; case 0xA5: return "R Alt"; case 0xBF: return "/"; case 0xBE: return "."; case 0xBC: return ","; case 0xBA: return ";"; case 0xDE: return "'"; case 0xDB: return "["; case 0xDD: return "]"; case 0xDC: return "\\"; case 0xBD: return "-"; case 0xBB: return "="; case 0xC0: return "`"; case 0x09: return "Tab"; case 0x08: return "Backspace"; }
            if (vk >= 0x30 && vk <= 0x5A) return ((char)vk).ToString(); if (vk >= 0x60 && vk <= 0x69) return "Num " + (vk - 0x60); return ((System.Windows.Forms.Keys)vk).ToString();
        }
        static readonly KeyValuePair<int, string>[] PadN = { new KeyValuePair<int, string>(0x100, "LB"), new KeyValuePair<int, string>(0x10000, "LT"), new KeyValuePair<int, string>(0x200, "RB"), new KeyValuePair<int, string>(0x20000, "RT"), new KeyValuePair<int, string>(0x1000, "A"), new KeyValuePair<int, string>(0x2000, "B"), new KeyValuePair<int, string>(0x4000, "X"), new KeyValuePair<int, string>(0x8000, "Y"), new KeyValuePair<int, string>(0x20, "Back"), new KeyValuePair<int, string>(0x40, "LS"), new KeyValuePair<int, string>(0x80, "RS"), new KeyValuePair<int, string>(1, "↑"), new KeyValuePair<int, string>(2, "↓"), new KeyValuePair<int, string>(4, "←"), new KeyValuePair<int, string>(8, "→") };
        public static string PadName(int bits) { var l = new List<string>(); foreach (var k in PadN) if ((bits & k.Key) != 0) l.Add(k.Value); return l.Count == 0 ? "—" : string.Join(" · ", l); }
        public string Name(int a) { string s = Keys[a, 0] != 0 ? KeyName(Keys[a, 0]) : ""; if (Keys[a, 1] != 0) s += (s == "" ? "" : " / ") + KeyName(Keys[a, 1]); return s == "" ? "—" : s; }
        public void Dispose() { _stop = true; _th.Join(200); timeEndPeriod(1); }
    }
    internal static class Tr { public static bool En => I18n.En; public static string S(string ko, string en) => I18n.En ? en : ko; }
}
