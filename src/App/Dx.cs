// Direct3D 11 을 직접 부르는 얇은 층 (추가 DLL 없음: d3d11 · dxgi · d3dcompiler_47 은 Windows 10/11 에 들어 있음).
// COM 함수표를 함수 포인터로 부른다. 그래픽 카드가 없으면 소프트웨어(WARP)로 돈다.
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;

namespace PinbNow
{
    internal unsafe sealed class Dx : IDisposable
    {
        [DllImport("d3d11.dll")] static extern int D3D11CreateDevice(IntPtr adapter, int type, IntPtr sw, uint flags, int[] levels, int n, int sdk, out IntPtr dev, out int level, out IntPtr ctx);
        [DllImport("dxgi.dll")] static extern int CreateDXGIFactory1(ref Guid iid, out IntPtr f);
        [DllImport("d3dcompiler_47.dll")] static extern int D3DCompile(byte[] src, IntPtr len, string name, IntPtr defs, IntPtr inc, string entry, string target, uint f1, uint f2, out IntPtr code, out IntPtr err);
        [DllImport("kernel32.dll")] static extern int WaitForSingleObjectEx(IntPtr h, int ms, bool alert);
        [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);

        public IntPtr Dev, Ctx, Swap, Swap2, Back, BackRtv; IntPtr _wait; bool _tear; public bool Warp; public int W, H; public string Error; public bool Lost;
        const uint SwapFlags = 64 | 2048;

        static void* Fn(IntPtr o, int i) => (*(void***)o)[i];
        public static void Rel(ref IntPtr o) { if (o != IntPtr.Zero) { ((delegate* unmanaged[Stdcall]<IntPtr, uint>)Fn(o, 2))(o); o = IntPtr.Zero; } }
        static IntPtr QI(IntPtr o, string iid) { Guid g = new Guid(iid); IntPtr r; return ((delegate* unmanaged[Stdcall]<IntPtr, Guid*, IntPtr*, int>)Fn(o, 0))(o, &g, &r) >= 0 ? r : IntPtr.Zero; }
        static void Chk(int hr, string what) { if (hr < 0) throw new InvalidOperationException(what + " 0x" + hr.ToString("X8")); }

        [StructLayout(LayoutKind.Sequential)] struct ScDesc { public int W, H, Fmt, Stereo, Cnt, Qual, Usage, Buffers, Scaling, Effect, Alpha; public uint Flags; }
        [StructLayout(LayoutKind.Sequential)] struct TexDesc { public int W, H, Mips, Arr, Fmt, Cnt, Qual, Usage, Bind, Cpu, Misc; }
        [StructLayout(LayoutKind.Sequential)] struct BufDesc { public int Size, Usage, Bind, Cpu, Misc, Stride; }
        [StructLayout(LayoutKind.Sequential)] struct Sub { public IntPtr P; public int Pitch, Slice; }
        [StructLayout(LayoutKind.Sequential)] struct Mapped { public IntPtr P; public int Pitch, Slice; }
        [StructLayout(LayoutKind.Sequential)] struct Vp { public float X, Y, W, H, N, F; }

        /// <summary>hwnd 가 0 이면 창 없이 (화면 저장 · 시험용)</summary>
        public Dx(IntPtr hwnd, int w, int h, bool warp = false)
        {
            int lv; int[] lvs = { 0xb000, 0xa100, 0xa000 }; int hr = -1;
            if (!warp) hr = D3D11CreateDevice(IntPtr.Zero, 1, IntPtr.Zero, 0x20, lvs, 3, 7, out Dev, out lv, out Ctx);
            if (hr < 0) { Warp = true; Chk(D3D11CreateDevice(IntPtr.Zero, 5, IntPtr.Zero, 0x20, lvs, 3, 7, out Dev, out lv, out Ctx), "D3D11CreateDevice"); }
            W = Math.Max(1, w); H = Math.Max(1, h);
            if (hwnd != IntPtr.Zero)
            {
                Guid g = new Guid("50c83a1c-e072-4c48-87b0-3630fa36a6d0"); IntPtr f; Chk(CreateDXGIFactory1(ref g, out f), "CreateDXGIFactory");
                var d = new ScDesc { W = W, H = H, Fmt = 28, Cnt = 1, Usage = 0x20, Buffers = 2, Scaling = 1, Effect = 4, Alpha = 3, Flags = SwapFlags }; IntPtr sc;
                hr = ((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, IntPtr, ScDesc*, IntPtr, IntPtr, IntPtr*, int>)Fn(f, 15))(f, Dev, hwnd, &d, IntPtr.Zero, IntPtr.Zero, &sc); _tear = hr >= 0;
                if (hr < 0) { d.Flags = 64; hr = ((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, IntPtr, ScDesc*, IntPtr, IntPtr, IntPtr*, int>)Fn(f, 15))(f, Dev, hwnd, &d, IntPtr.Zero, IntPtr.Zero, &sc); }
                Chk(hr, "CreateSwapChain"); Swap = sc; ((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, uint, int>)Fn(f, 8))(f, hwnd, 3); Rel(ref f);
                Swap2 = QI(Swap, "a8be2ac4-199f-4946-b331-79599fb98de7");
                if (Swap2 != IntPtr.Zero) { ((delegate* unmanaged[Stdcall]<IntPtr, uint, int>)Fn(Swap2, 31))(Swap2, 1); _wait = ((delegate* unmanaged[Stdcall]<IntPtr, IntPtr>)Fn(Swap2, 33))(Swap2); }
            }
            GetBack();
        }
        void GetBack()
        {
            if (Swap == IntPtr.Zero) { Back = Texture(W, H, 28, 0x20 | 8, 1, 1, null, 0); BackRtv = Rtv(Back); return; }
            Guid g = new Guid("6f15aaf2-d208-4e89-9ab4-489535d34f9c"); IntPtr t; Chk(((delegate* unmanaged[Stdcall]<IntPtr, uint, Guid*, IntPtr*, int>)Fn(Swap, 9))(Swap, 0, &g, &t), "GetBuffer"); Back = t; BackRtv = Rtv(t);
        }
        public bool Resize(int w, int h)
        {
            if (w < 1 || h < 1 || (w == W && h == H)) return false; W = w; H = h; Target(IntPtr.Zero, IntPtr.Zero); Rel(ref BackRtv); Rel(ref Back);
            if (Swap != IntPtr.Zero) { ((delegate* unmanaged[Stdcall]<IntPtr, void>)Fn(Ctx, 110))(Ctx); int hr = ((delegate* unmanaged[Stdcall]<IntPtr, uint, uint, uint, int, uint, int>)Fn(Swap, 13))(Swap, 0, (uint)w, (uint)h, 0, _tear ? SwapFlags : 64); if (hr < 0) { Lost = true; return false; } }
            GetBack(); return true;
        }
        /// <summary>다음 화면을 그릴 수 있을 때까지 기다림 (대기열을 쌓지 않아 입력 지연이 작음)</summary>
        public void WaitFrame() { if (_wait != IntPtr.Zero) WaitForSingleObjectEx(_wait, 100, false); }
        public bool Present(bool vsync)
        {
            if (Swap == IntPtr.Zero) return true; int hr = ((delegate* unmanaged[Stdcall]<IntPtr, uint, uint, int>)Fn(Swap, 8))(Swap, vsync ? 1u : 0u, !vsync && _tear ? 0x200u : 0u);
            if (hr == unchecked((int)0x887A0005) || hr == unchecked((int)0x887A0007)) Lost = true; return hr == 0;      // 0 이 아니면 가려져 있음 등
        }

        // ── 만들기 ──
        public IntPtr Texture(int w, int h, int fmt, int bind, int mips, int samples, byte[] data, int pitch, bool dynamic = false, bool staging = false)
        {
            var d = new TexDesc { W = w, H = h, Mips = mips, Arr = 1, Fmt = fmt, Cnt = samples, Bind = bind, Usage = dynamic ? 2 : staging ? 3 : 0, Cpu = dynamic ? 0x10000 : staging ? 0x20000 : 0, Misc = mips == 0 ? 1 : 0 }; IntPtr r;
            fixed (byte* p = data) { var s = new Sub { P = (IntPtr)p, Pitch = pitch }; Chk(((delegate* unmanaged[Stdcall]<IntPtr, TexDesc*, Sub*, IntPtr*, int>)Fn(Dev, 5))(Dev, &d, data == null || mips == 0 ? null : &s, &r), "CreateTexture2D"); }
            if (mips == 0 && data != null) Update(r, data, pitch); return r;
        }
        public void Update(IntPtr tex, byte[] data, int pitch) { fixed (byte* p = data) ((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, uint, IntPtr, void*, uint, uint, void>)Fn(Ctx, 48))(Ctx, tex, 0, IntPtr.Zero, p, (uint)pitch, 0); }
        public void UpdateRect(IntPtr tex, int x, int y, int w, int h, byte[] data, int pitch) { int* b = stackalloc int[6]; b[0] = x; b[1] = y; b[2] = 0; b[3] = x + w; b[4] = y + h; b[5] = 1; fixed (byte* p = data) ((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, uint, int*, void*, uint, uint, void>)Fn(Ctx, 48))(Ctx, tex, 0, b, p, (uint)pitch, 0); }
        public IntPtr Srv(IntPtr tex, int fmt = 0, bool ms = false)
        {
            IntPtr r; if (fmt == 0) { Chk(((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, IntPtr, IntPtr*, int>)Fn(Dev, 7))(Dev, tex, IntPtr.Zero, &r), "CreateSRV"); return r; }
            int* d = stackalloc int[6]; d[0] = fmt; d[1] = ms ? 6 : 4; d[2] = 0; d[3] = 1; Chk(((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, int*, IntPtr*, int>)Fn(Dev, 7))(Dev, tex, d, &r), "CreateSRV"); return r;
        }
        public IntPtr Rtv(IntPtr tex) { IntPtr r; Chk(((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, IntPtr, IntPtr*, int>)Fn(Dev, 9))(Dev, tex, IntPtr.Zero, &r), "CreateRTV"); return r; }
        public IntPtr Dsv(IntPtr tex, int fmt, bool ms) { int* d = stackalloc int[6]; d[0] = fmt; d[1] = ms ? 5 : 3; d[2] = 0; d[3] = 0; IntPtr r; Chk(((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, int*, IntPtr*, int>)Fn(Dev, 10))(Dev, tex, d, &r), "CreateDSV"); return r; }
        public IntPtr Buffer(int size, int bind, bool dynamic, float[] data = null)
        {
            var d = new BufDesc { Size = size, Bind = bind, Usage = dynamic ? 2 : 0, Cpu = dynamic ? 0x10000 : 0 }; IntPtr r;
            fixed (float* p = data) { var s = new Sub { P = (IntPtr)p }; Chk(((delegate* unmanaged[Stdcall]<IntPtr, BufDesc*, Sub*, IntPtr*, int>)Fn(Dev, 3))(Dev, &d, data == null ? null : &s, &r), "CreateBuffer"); } return r;
        }
        public void Write(IntPtr buf, float[] data, int count) { Mapped m; if (((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, uint, int, uint, Mapped*, int>)Fn(Ctx, 14))(Ctx, buf, 0, 4, 0, &m) < 0) return; Marshal.Copy(data, 0, m.P, count); ((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, uint, void>)Fn(Ctx, 15))(Ctx, buf, 0); }
        public byte[] Compile(byte[] src, string entry, string target)
        {
            IntPtr code, err; int hr = D3DCompile(src, (IntPtr)src.Length, "shaders.hlsl", IntPtr.Zero, IntPtr.Zero, entry, target, (1u << 15) | (1u << 11), 0, out code, out err);
            if (hr < 0) { string m = err != IntPtr.Zero ? Marshal.PtrToStringAnsi(((delegate* unmanaged[Stdcall]<IntPtr, IntPtr>)Fn(err, 3))(err)) : hr.ToString("X8"); throw new InvalidOperationException("shader " + entry + ": " + m); }
            Rel(ref err); IntPtr p = ((delegate* unmanaged[Stdcall]<IntPtr, IntPtr>)Fn(code, 3))(code); int n = (int)((delegate* unmanaged[Stdcall]<IntPtr, IntPtr>)Fn(code, 4))(code); var b = new byte[n]; Marshal.Copy(p, b, 0, n); Rel(ref code); return b;
        }
        public IntPtr VS(byte[] c) { IntPtr r; fixed (byte* p = c) Chk(((delegate* unmanaged[Stdcall]<IntPtr, void*, IntPtr, IntPtr, IntPtr*, int>)Fn(Dev, 12))(Dev, p, (IntPtr)c.Length, IntPtr.Zero, &r), "CreateVS"); return r; }
        public IntPtr PS(byte[] c) { IntPtr r; fixed (byte* p = c) Chk(((delegate* unmanaged[Stdcall]<IntPtr, void*, IntPtr, IntPtr, IntPtr*, int>)Fn(Dev, 15))(Dev, p, (IntPtr)c.Length, IntPtr.Zero, &r), "CreatePS"); return r; }
        [StructLayout(LayoutKind.Sequential)] struct Elem { public IntPtr Name; public int Index, Fmt, Slot, Off, Cls, Step; }
        /// <summary>요소 = (이름, float 수) 를 차례로</summary>
        public IntPtr Layout(byte[] vs, params object[] el)
        {
            int n = el.Length / 2, off = 0; var e = stackalloc Elem[n]; var names = new List<IntPtr>();
            for (int i = 0; i < n; i++) { int c = (int)el[i * 2 + 1]; string nm = (string)el[i * 2]; int ix = 0; if (char.IsDigit(nm[nm.Length - 1])) { ix = nm[nm.Length - 1] - 48; nm = nm.Substring(0, nm.Length - 1); } IntPtr s = Marshal.StringToHGlobalAnsi(nm); names.Add(s); e[i] = new Elem { Name = s, Index = ix, Fmt = c == 1 ? 41 : c == 2 ? 16 : c == 3 ? 6 : 2, Off = off }; off += c * 4; }
            IntPtr r; fixed (byte* p = vs) Chk(((delegate* unmanaged[Stdcall]<IntPtr, Elem*, uint, void*, IntPtr, IntPtr*, int>)Fn(Dev, 11))(Dev, e, (uint)n, p, (IntPtr)vs.Length, &r), "CreateInputLayout"); foreach (var s in names) Marshal.FreeHGlobal(s); return r;
        }
        /// <summary>0 덮어쓰기 · 1 알파 섞기 · 2 더하기</summary>
        public IntPtr Blend(int mode)
        {
            int* d = stackalloc int[2 + 8 * 8]; for (int i = 0; i < 66; i++) d[i] = 0; d[2] = mode > 0 ? 1 : 0; d[3] = mode == 0 ? 2 : mode == 1 ? 5 : 2; d[4] = mode == 0 ? 1 : mode == 1 ? 6 : 2; d[5] = 1; d[6] = 2; d[7] = mode == 2 ? 2 : 6; d[8] = 1; ((byte*)d)[36] = 15;
            IntPtr r; Chk(((delegate* unmanaged[Stdcall]<IntPtr, int*, IntPtr*, int>)Fn(Dev, 20))(Dev, d, &r), "CreateBlend"); return r;
        }
        public IntPtr Depth(bool test, bool write) { int* d = stackalloc int[13]; for (int i = 0; i < 13; i++) d[i] = 0; d[0] = test ? 1 : 0; d[1] = write ? 1 : 0; d[2] = 4; for (int k = 0; k < 2; k++) { d[5 + k * 4] = d[6 + k * 4] = d[7 + k * 4] = 1; d[8 + k * 4] = 8; } IntPtr r; Chk(((delegate* unmanaged[Stdcall]<IntPtr, int*, IntPtr*, int>)Fn(Dev, 21))(Dev, d, &r), "CreateDepth"); return r; }
        public IntPtr Raster(int bias, float slope, bool scissor = false) { int* d = stackalloc int[10]; d[0] = 3; d[1] = 1; d[2] = 0; d[3] = bias; ((float*)d)[4] = 0; ((float*)d)[5] = slope; d[6] = 1; d[7] = scissor ? 1 : 0; d[8] = 1; d[9] = 0; IntPtr r; Chk(((delegate* unmanaged[Stdcall]<IntPtr, int*, IntPtr*, int>)Fn(Dev, 22))(Dev, d, &r), "CreateRaster"); return r; }
        /// <summary>filter: 0x15 선형 · 0x55 비등방 · 0x94 그림자 비교</summary>
        public IntPtr Sampler(int filter, int addr) { int* d = stackalloc int[13]; d[0] = filter; d[1] = d[2] = d[3] = addr; ((float*)d)[4] = 0; d[5] = filter == 0x55 ? 8 : 1; d[6] = filter == 0x94 ? 4 : 8; for (int i = 7; i < 11; i++) ((float*)d)[i] = 1; ((float*)d)[11] = 0; ((float*)d)[12] = 1000; IntPtr r; Chk(((delegate* unmanaged[Stdcall]<IntPtr, int*, IntPtr*, int>)Fn(Dev, 23))(Dev, d, &r), "CreateSampler"); return r; }

        // ── 그리기 ──
        public void Target(IntPtr rtv, IntPtr dsv) { IntPtr r = rtv; ((delegate* unmanaged[Stdcall]<IntPtr, uint, IntPtr*, IntPtr, void>)Fn(Ctx, 33))(Ctx, rtv == IntPtr.Zero ? 0u : 1u, &r, dsv); }
        public void Viewport(float x, float y, float w, float h) { var v = new Vp { X = x, Y = y, W = w, H = h, F = 1 }; ((delegate* unmanaged[Stdcall]<IntPtr, uint, Vp*, void>)Fn(Ctx, 44))(Ctx, 1, &v); }
        public void Scissor(int x, int y, int w, int h) { int* r = stackalloc int[4]; r[0] = x; r[1] = y; r[2] = x + w; r[3] = y + h; ((delegate* unmanaged[Stdcall]<IntPtr, uint, int*, void>)Fn(Ctx, 45))(Ctx, 1, r); }
        public void Clear(IntPtr rtv, float r, float g, float b, float a) { float* c = stackalloc float[4]; c[0] = r; c[1] = g; c[2] = b; c[3] = a; ((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, float*, void>)Fn(Ctx, 50))(Ctx, rtv, c); }
        public void ClearDepth(IntPtr dsv) => ((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, uint, float, byte, void>)Fn(Ctx, 53))(Ctx, dsv, 1, 1f, 0);
        public void State(IntPtr blend, IntPtr depth, IntPtr raster) { ((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, float*, uint, void>)Fn(Ctx, 35))(Ctx, blend, null, 0xffffffff); ((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, uint, void>)Fn(Ctx, 36))(Ctx, depth, 0); ((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, void>)Fn(Ctx, 43))(Ctx, raster); }
        public void Shader(IntPtr vs, IntPtr ps, IntPtr layout) { ((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, IntPtr*, uint, void>)Fn(Ctx, 11))(Ctx, vs, null, 0); ((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, IntPtr*, uint, void>)Fn(Ctx, 9))(Ctx, ps, null, 0); ((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, void>)Fn(Ctx, 17))(Ctx, layout); ((delegate* unmanaged[Stdcall]<IntPtr, int, void>)Fn(Ctx, 24))(Ctx, 4); }
        public void Const(int slot, IntPtr b) { ((delegate* unmanaged[Stdcall]<IntPtr, uint, uint, IntPtr*, void>)Fn(Ctx, 7))(Ctx, (uint)slot, 1, &b); ((delegate* unmanaged[Stdcall]<IntPtr, uint, uint, IntPtr*, void>)Fn(Ctx, 16))(Ctx, (uint)slot, 1, &b); }
        public void Tex(int slot, IntPtr srv) => ((delegate* unmanaged[Stdcall]<IntPtr, uint, uint, IntPtr*, void>)Fn(Ctx, 8))(Ctx, (uint)slot, 1, &srv);
        public void Samp(int slot, IntPtr s) => ((delegate* unmanaged[Stdcall]<IntPtr, uint, uint, IntPtr*, void>)Fn(Ctx, 10))(Ctx, (uint)slot, 1, &s);
        public void Verts(IntPtr b, int stride) { uint s = (uint)stride, o = 0; ((delegate* unmanaged[Stdcall]<IntPtr, uint, uint, IntPtr*, uint*, uint*, void>)Fn(Ctx, 18))(Ctx, 0, 1, &b, &s, &o); }
        public void Draw(int n, int start = 0) => ((delegate* unmanaged[Stdcall]<IntPtr, uint, uint, void>)Fn(Ctx, 13))(Ctx, (uint)n, (uint)start);
        public void Resolve(IntPtr dst, IntPtr src, int fmt) => ((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, uint, IntPtr, uint, int, void>)Fn(Ctx, 57))(Ctx, dst, 0, src, 0, fmt);
        public void Mips(IntPtr srv) => ((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, void>)Fn(Ctx, 54))(Ctx, srv);
        /// <summary>지금 그린 화면을 픽셀(BGRA)로 읽어 옴</summary>
        public byte[] Read()
        {
            IntPtr s = Texture(W, H, 28, 0, 1, 1, null, 0, false, true); ((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, IntPtr, void>)Fn(Ctx, 47))(Ctx, s, Back); Mapped m; Chk(((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, uint, int, uint, Mapped*, int>)Fn(Ctx, 14))(Ctx, s, 0, 1, 0, &m), "Map");
            var o = new byte[W * H * 4]; for (int y = 0; y < H; y++) { byte* p = (byte*)m.P + y * m.Pitch; int q = y * W * 4; for (int x = 0; x < W; x++, p += 4, q += 4) { o[q] = p[2]; o[q + 1] = p[1]; o[q + 2] = p[0]; o[q + 3] = 255; } }
            ((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, uint, void>)Fn(Ctx, 15))(Ctx, s, 0); Rel(ref s); return o;
        }
        public void Dispose() { Rel(ref BackRtv); Rel(ref Back); if (_wait != IntPtr.Zero) { CloseHandle(_wait); _wait = IntPtr.Zero; } Rel(ref Swap2); Rel(ref Swap); Rel(ref Ctx); Rel(ref Dev); }
    }
}
