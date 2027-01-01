using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using NowKit;
using NowKit.UI;

namespace PinbNow
{
    static class Program
    {
        [STAThread]
        static int Main(string[] a)
        {
            GameHost.T("main"); Kit.Meta = new AppMeta { Name = "JustPin", OldNames = new[] { "PinbNow" }, Repo = "kgy9948/JustPin", Brand = Color.FromArgb(0xBE, 0x3B, 0x1F), BrandDark = Color.FromArgb(0xE5, 0x76, 0x5E), DescKo = "밤 장터 핀볼", DescEn = "A night-market pinball game", Cli = false, UpdateKo = "하던 판은 지금 점수로 기록하고 끝납니다. 기록과 설정은 그대로 남습니다.", UpdateEn = "A game in progress ends with its current score. Your records and settings are kept." };
            if (Updater.HandleApplyUpdate(a)) return 0;
            bool dev = a.Length >= 2 && (a[0] == "--shot" || a[0] == "--bench" || a[0] == "--wav" || a[0] == "--shaders" || a[0] == "--drive"); if (!dev && !Kit.SingleInstance()) return 0;
            Application.EnableVisualStyles(); Application.SetCompatibleTextRenderingDefault(false); Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException); Application.ThreadException += (s, e) => { Kit.Log("오류: " + e.Exception); }; AppDomain.CurrentDomain.UnhandledException += (s, e) => Kit.Log("치명적 오류: " + e.ExceptionObject);
            System.Runtime.GCSettings.LatencyMode = System.Runtime.GCLatencyMode.SustainedLowLatency; string opt(string k) { int i = Array.IndexOf(a, k); return i >= 0 && i + 1 < a.Length ? a[i + 1] : null; }
            GameHost.Silent = a.Contains("--silent"); GameHost.T("vis"); I18n.Init(opt("--lang") ?? Kit.Get("lang", "auto")); GameHost.T("i18n"); GameHost.Theme = System.Threading.Tasks.Task.Run(() => Kit.ApplyTheme());
            try
            {
                if (dev && a[0] == "--shaders") { new GameHost(true, 64, 64).SaveShaders(a[1]); return 0; }
                if (dev && a[0] == "--wav") { Wav(a[1]); return 0; }
                if (dev && a[0] == "--shot") { var sz = (opt("--size") ?? "1600x1000").Split('x').Select(int.Parse).ToArray(); if (opt("--theme") != null) GameHost.DevTheme = opt("--theme"); new GameHost(true, sz[0], sz[1]).Shots(a[1], opt("--only")?.Split(',')); return 0; }
                if (dev && a[0] == "--drive") { new GameHost().Drive(a[1]); return 0; }
                new GameHost().Run(dev ? double.Parse(a[1], System.Globalization.CultureInfo.InvariantCulture) : 0, dev ? a[2] : null); return 0;
            }
            catch (Exception e) { Kit.Log("실행 실패: " + e); if (dev) { File.WriteAllText(Path.Combine(Path.GetTempPath(), "justpin-dev-error.txt"), e.ToString()); return 1; } Dialogs.Error(null, Tr.S("그래픽을 시작하지 못했습니다.\n\n", "Could not start graphics.\n\n") + e.Message, "JustPin"); return 1; }
        }
        /// <summary>(개발용) 만든 소리 · 음악을 WAV 로 저장해 확인</summary>
        static void Wav(string dir)
        {
            Directory.CreateDirectory(dir); Action<string, short[], int> w = (n, d, ch) => { using (var b = new BinaryWriter(File.Create(Path.Combine(dir, n + ".wav")))) { int c = d.Length * 2; b.Write(0x46464952); b.Write(36 + c); b.Write(0x45564157); b.Write(0x20746D66); b.Write(16); b.Write((short)1); b.Write((short)ch); b.Write(Synth.SR); b.Write(Synth.SR * 2 * ch); b.Write((short)(2 * ch)); b.Write((short)16); b.Write(0x61746164); b.Write(c); foreach (short s in d) b.Write(s); } };
            foreach (var k in Synth.Effects()) for (int i = 0; i < k.Value.Length; i++) w("fx-" + k.Key + i, k.Value[i].Select(f => (short)(f * 32000)).ToArray(), 1); for (int i = 0; i < 4; i++) w("music" + i, Synth.Music(i), 2);
        }
    }
}
