// 과녁 잇기: 한 번에 하나씩 켜지는 과녁을 시계가 다 되기 전에 맞혀 잇는다. 공은 무제한, 과녁 차례는 씨앗으로 정해져 같은 날의 판은 누구에게나 같다.
using System;

namespace PinbNow.Core
{
    public sealed class Relay
    {
        /// <summary>왼쪽 궤도 · 왼쪽 경사로 · 골목 · 오른쪽 경사로 · 오른쪽 궤도 · 우물 · 큰북 · 연 표적 · 등불장터 표적</summary>
        public static readonly string[] Keys = { "orbl", "rampl", "alley", "rampr", "orbr", "well", "drum", "kites", "drops" };
        public static readonly Txt[] Names = { new Txt("왼쪽 끝 길", "Left orbit"), new Txt("왼쪽 경사로", "Left ramp"), new Txt("골목", "Alley"), new Txt("오른쪽 경사로", "Right ramp"), new Txt("오른쪽 끝 길", "Right orbit"), new Txt("가운데 우물", "Center well"), new Txt("왼쪽 큰북", "Big drum"), new Txt("오른쪽 연 표적", "Kite targets"), new Txt("가운데 떨어지는 표적", "Drop targets") };
        public const int StartMs = 60000, MaxMs = 90000, StaleMs = 25000;
        public int Target, Next, Left = StartMs, Wait, Hits, Streak, Best, Skipped; public long LastPts; Rng _r;
        public Relay(ulong seed) { _r = new Rng(seed ^ 0x9E37UL); Target = Pick(-1, -1); Next = Pick(Target, -1); }
        int Pick(int a, int b) { int k; do k = _r.Int(Keys.Length); while (k == a || k == b); return k; }
        void Move() { int was = Target; Target = Next; Next = Pick(Target, was); Wait = 0; }
        /// <summary>과녁 하나를 맞힘: 빠를수록 · 놓치지 않고 이을수록 점수가 크고, 시계가 늘어남. 켜진 과녁이 아니면 false</summary>
        public bool Hit(int k)
        {
            if (k != Target) return false; Hits++; Streak++; Best = Math.Max(Best, Streak); LastPts = 5000 + Math.Max(0, 15000 - Wait) / 3 / 10 * 10 + Math.Min(Streak - 1, 20) * 500; Left = Math.Min(MaxMs, Left + Gain); Move(); return true;
        }
        /// <summary>이번 과녁을 맞히면 늘어나는 시간: 8초에서 시작해 네 개마다 0.5초씩 줄어 3초까지</summary>
        public int Gain => Math.Max(3000, 8000 - Hits / 4 * 500);
        /// <summary>1ms. 다 됐으면 true. 한 과녁을 오래 못 맞히면 다음으로 넘어감 (잇기는 끊김)</summary>
        public bool Tick() { if (++Wait >= StaleMs) { Skipped++; Streak = 0; Move(); } return --Left <= 0; }
        public void Lost() { Streak = 0; }
    }

    /// <summary>오늘의 판: 날짜가 곧 씨앗. 서버 없이 같은 날이면 어느 PC 에서나 같은 과녁 차례</summary>
    public static class Daily
    {
        public static int Day(DateTime d) => d.Year * 10000 + d.Month * 100 + d.Day;
        public static DateTime Date(int day) => new DateTime(day / 10000, day / 100 % 100, day % 100);
        public static ulong Seed(int day) => (ulong)day * 7919UL + 20270102UL;
    }
}
