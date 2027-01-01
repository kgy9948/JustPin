// 실제 시각(µs)과 1ms 물리 간격을 잇는다. 입력은 눌린 시각이 속한 간격에 들어가므로 화면 주사율과 무관하게 같은 결과가 나온다.
using System.Collections.Generic;

namespace PinbNow.Core
{
    public sealed class Stepper
    {
        readonly Game _g; long _tick; Btn _cur; readonly Queue<KeyValuePair<long, Btn>> _q = new Queue<KeyValuePair<long, Btn>>();
        public Stepper(Game g, Tape tape = null) { _g = g; _tape = tape; } readonly Tape _tape;
        /// <summary>시각 us(µs)에 입력 상태가 b 로 바뀜</summary>
        public void Input(long us, Btn b) => _q.Enqueue(new KeyValuePair<long, Btn>(us, b));
        public Btn Current => _cur;
        /// <summary>시각 us 까지 진행. 진행한 ms 수를 돌려줌</summary>
        public int Advance(long us)
        {
            int n = 0;
            while ((_tick + 1) * 1000 <= us)
            {
                // 아주 짧게 눌렀다 뗀 것도 놓치지 않게 간격마다 한 변화씩 적용 (같은 간격에 여럿이면 뒤 간격으로 밀림)
                if (_q.Count > 0 && _q.Peek().Key < (_tick + 1) * 1000) _cur = _q.Dequeue().Value;
                _tape?.Note(_g, _cur); _g.Step(_cur); _tick++; n++;
            }
            return n;
        }
        /// <summary>멈춤 뒤 이어서: 물리 시각을 us 에 맞춤 (그동안은 진행하지 않음)</summary>
        public void Skip(long us) { _tick = us / 1000; _q.Clear(); }
        public void Clear(Btn b) { _q.Clear(); _cur = b; }
    }
}
