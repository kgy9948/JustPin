// 소리 내기: WASAPI 공유 모드(이벤트 방식)에 직접 섞어 보냄. 기본 장치가 바뀌면 따라감.
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;

namespace PinbNow
{
    internal sealed class Audio : IDisposable
    {
        [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] class Enumerator { }
        [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IMMDeviceEnumerator { [PreserveSig] int EnumAudioEndpoints(int f, int m, out IntPtr c); [PreserveSig] int GetDefaultAudioEndpoint(int f, int r, out IMMDevice d); }
        [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IMMDevice { [PreserveSig] int Activate(ref Guid iid, int ctx, IntPtr p, [MarshalAs(UnmanagedType.IUnknown)] out object o); [PreserveSig] int OpenPropertyStore(int a, out IntPtr p); [PreserveSig] int GetId([MarshalAs(UnmanagedType.LPWStr)] out string id); }
        [ComImport, Guid("1CB9AD4C-DBFA-4c32-B178-C2F568A703B2"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IAudioClient { [PreserveSig] int Initialize(int mode, uint flags, long dur, long per, IntPtr fmt, IntPtr sess); [PreserveSig] int GetBufferSize(out int n); [PreserveSig] int GetStreamLatency(out long l); [PreserveSig] int GetCurrentPadding(out int n); [PreserveSig] int IsFormatSupported(int m, IntPtr f, out IntPtr c); [PreserveSig] int GetMixFormat(out IntPtr f); [PreserveSig] int GetDevicePeriod(out long d, out long m); [PreserveSig] int Start(); [PreserveSig] int Stop(); [PreserveSig] int Reset(); [PreserveSig] int SetEventHandle(IntPtr h); [PreserveSig] int GetService(ref Guid iid, [MarshalAs(UnmanagedType.IUnknown)] out object o); }
        [ComImport, Guid("F294ACFC-3146-4483-A7BF-ADDCA7C260E2"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IAudioRenderClient { [PreserveSig] int GetBuffer(int n, out IntPtr p); [PreserveSig] int ReleaseBuffer(int n, int flags); }

        struct Voice { public float[] S; public double Pos, Rate; public float L, R; }
        readonly List<Voice> _v = new List<Voice>(); readonly object _lk = new object(); Dictionary<string, float[][]> _fx; readonly short[][] _music = new short[4][]; int _cur = -1, _next = -1; double _mp; float _fade = 1; volatile bool _stop; readonly Thread _th; public string Error; public double LatencyMs;
        public volatile float Sfx = 0.8f, Mus = 0.55f; public volatile bool Muted; volatile float _roll, _rollPan; float _rollNow, _duck = 1; uint _rs = 1; float _r1, _r2;
        readonly Dictionary<string, long> _last = new Dictionary<string, long>(); readonly System.Diagnostics.Stopwatch _sw = System.Diagnostics.Stopwatch.StartNew(); readonly Random _rnd = new Random();

        public Audio(bool open = true)
        {
            var mk = new Thread(() => { try { _fx = Synth.Effects(); for (int i = 0; i < 4; i++) { if (_stop) return; _music[i] = Synth.Music(i); } } catch (Exception e) { Error = e.Message; } }) { IsBackground = true, Priority = ThreadPriority.BelowNormal, Name = "synth" }; mk.Start();
            if (open) { _th = new Thread(Loop) { IsBackground = true, Priority = ThreadPriority.Highest, Name = "audio" }; _th.SetApartmentState(ApartmentState.MTA); _th.Start(); }
        }
        public bool Ready => _fx != null; public bool MusicReady(int i) => _music[i] != null;

        public void Play(string name, float vol = 1, float pan = 0, double rate = 1, int pick = -1, int gapMs = 0)
        {
            float[][] a; if (_fx == null || Muted || !_fx.TryGetValue(name, out a)) return; if (gapMs > 0) { long t; if (_last.TryGetValue(name, out t) && _sw.ElapsedMilliseconds - t < gapMs) return; _last[name] = _sw.ElapsedMilliseconds; } pan = Math.Max(-1, Math.Min(1, pan)); var s = a[pick >= 0 ? pick % a.Length : _rnd.Next(a.Length)];
            lock (_lk) { if (_v.Count > 40) _v.RemoveAt(0); _v.Add(new Voice { S = s, Rate = rate, L = vol * (float)Math.Cos((pan + 1) * Math.PI / 4) * 1.2f, R = vol * (float)Math.Sin((pan + 1) * Math.PI / 4) * 1.2f }); }
        }
        /// <summary>공 구르는 소리 (0..1)</summary>
        public void Roll(float v, float pan) { _roll = Muted ? 0 : v; _rollPan = pan; }
        /// <summary>곡 바꾸기 (-1 = 끔). 부드럽게 이어짐</summary>
        public void Song(int i) { if (_next != i && !(_next < 0 && _cur == i)) { _next = i; } }
        public void Duck() => _duck = 0.35f;

        public void Mix(float[] o, int n)
        {
            Array.Clear(o, 0, n * 2); float mv = Muted ? 0 : Mus * 0.62f, sv = Muted ? 0 : Sfx; int want = _next; if (want != _cur && (want < 0 || _music[want] != null)) { _fade -= n / (0.35f * Synth.SR); if (_fade <= 0) { _cur = want; _mp = 0; _fade = 1; } } _duck += (1 - _duck) * Math.Min(1, n / (0.7f * Synth.SR));
            if (_cur >= 0 && _music[_cur] != null) { var m = _music[_cur]; float g = mv * Math.Max(0, Math.Min(1, _fade)) * _duck / 32768f; int p = (int)_mp; for (int i = 0; i < n; i++) { o[i * 2] += m[p * 2] * g; o[i * 2 + 1] += m[p * 2 + 1] * g; if (++p * 2 >= m.Length) p = 0; } _mp = p; }
            lock (_lk) for (int k = _v.Count - 1; k >= 0; k--) { var v = _v[k]; double p = v.Pos; var s = v.S; int i = 0; for (; i < n; i++) { int q = (int)p; if (q + 1 >= s.Length) break; float f = (float)(p - q), x = (s[q] + (s[q + 1] - s[q]) * f) * sv; o[i * 2] += x * v.L; o[i * 2 + 1] += x * v.R; p += v.Rate; } if (i < n) _v.RemoveAt(k); else { v.Pos = p; _v[k] = v; } }
            float rt = _roll * sv * 0.16f, pl = (float)Math.Cos((_rollPan + 1) * Math.PI / 4), pr = (float)Math.Sin((_rollPan + 1) * Math.PI / 4), cut = 0.02f + _roll * 0.16f; for (int i = 0; i < n; i++) { _rollNow += (rt - _rollNow) * 0.0008f; _rs ^= _rs << 13; _rs ^= _rs >> 17; _rs ^= _rs << 5; float w = _rs / 2147483648f - 1; _r1 += (w - _r1) * cut; _r2 += (_r1 - _r2) * 0.012f; float x = (_r1 - _r2) * _rollNow * 3; o[i * 2] += x * pl; o[i * 2 + 1] += x * pr; }
            for (int i = 0; i < n * 2; i++) { float x = o[i]; o[i] = x > 0.8f ? 0.8f + (float)Math.Tanh((x - 0.8f) * 3) * 0.19f : x < -0.8f ? -0.8f + (float)Math.Tanh((x + 0.8f) * 3) * 0.19f : x; }
        }

        [StructLayout(LayoutKind.Sequential, Pack = 2)] struct Wfx { public short Tag, Ch; public int Rate, Bps; public short Align, Bits, Cb; }
        void Loop()
        {
            while (!_stop) { try { Run(); Error = null; } catch (Exception e) { Error = e.Message; } if (!_stop) Thread.Sleep(700); }
        }
        void Run()
        {
            var en = (IMMDeviceEnumerator)new Enumerator(); IMMDevice dev; if (en.GetDefaultAudioEndpoint(0, 0, out dev) < 0) throw new InvalidOperationException("no audio device"); string id; dev.GetId(out id); object o; Guid g = typeof(IAudioClient).GUID; Marshal.ThrowExceptionForHR(dev.Activate(ref g, 23, IntPtr.Zero, out o)); var c = (IAudioClient)o;
            var f = new Wfx { Tag = 3, Ch = 2, Rate = Synth.SR, Bps = Synth.SR * 8, Align = 8, Bits = 32 }; IntPtr pf = Marshal.AllocHGlobal(32); Marshal.StructureToPtr(f, pf, false); try { Marshal.ThrowExceptionForHR(c.Initialize(0, 0x88040000, 0, 0, pf, IntPtr.Zero)); } finally { Marshal.FreeHGlobal(pf); }
            using (var ev = new AutoResetEvent(false))
            {
                Marshal.ThrowExceptionForHR(c.SetEventHandle(ev.SafeWaitHandle.DangerousGetHandle())); int size; c.GetBufferSize(out size); long lat, per, mn; c.GetStreamLatency(out lat); c.GetDevicePeriod(out per, out mn); LatencyMs = (lat + per) / 10000.0; Guid gr = typeof(IAudioRenderClient).GUID; object ro; Marshal.ThrowExceptionForHR(c.GetService(ref gr, out ro)); var r = (IAudioRenderClient)ro; var buf = new float[size * 2]; int target = Math.Min(size, (int)(per * Synth.SR / 10000000 * 2)); c.Start(); long chk = _sw.ElapsedMilliseconds;
                try { while (!_stop) { ev.WaitOne(200); int pad; Marshal.ThrowExceptionForHR(c.GetCurrentPadding(out pad)); int n = target - pad; if (n > 0) { IntPtr p; Marshal.ThrowExceptionForHR(r.GetBuffer(n, out p)); Mix(buf, n); Marshal.Copy(buf, 0, p, n * 2); r.ReleaseBuffer(n, 0); } if (_sw.ElapsedMilliseconds - chk > 2000) { chk = _sw.ElapsedMilliseconds; IMMDevice d2; string id2; if (en.GetDefaultAudioEndpoint(0, 0, out d2) >= 0 && d2.GetId(out id2) >= 0 && id2 != id) return; } } } finally { c.Stop(); Marshal.ReleaseComObject(c); }
            }
        }
        public void Dispose() { _stop = true; _th?.Join(500); }
    }
}
