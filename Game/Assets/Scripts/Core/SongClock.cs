using System;

namespace JumpBit.Core
{
    /// <summary>
    /// 오디오 시계(dsp)를 기준으로 노래 시각을 계산한다.
    /// 오디오 시계는 버퍼 단위로 계단처럼 늘어나므로, 매끄러운 실행 시계에 평균 차이를 더해 쓴다.
    /// 입력 시각(실행 시계)도 같은 식으로 노래 시각으로 바꿀 수 있다.
    /// </summary>
    public sealed class SongClock
    {
        const double FollowPerSecond = 3.0;
        const double JumpThreshold = 0.1;

        readonly double _dspStart;
        double _offset;
        double _lastRealtime;

        public SongClock(double dspStart, double dspNow, double realtimeNow)
        {
            _dspStart = dspStart;
            _offset = dspNow - realtimeNow;
            _lastRealtime = realtimeNow;
        }

        /// <summary>매 프레임 한 번 부른다.</summary>
        public void Sync(double dspNow, double realtimeNow)
        {
            double diff = dspNow - realtimeNow - _offset;
            double dt = Math.Max(0, realtimeNow - _lastRealtime);
            _lastRealtime = realtimeNow;
            if (Math.Abs(diff) > JumpThreshold) _offset += diff;
            else _offset += diff * (1 - Math.Exp(-FollowPerSecond * dt));
        }

        /// <summary>실행 시계의 시각을 노래 시각(초)으로 바꾼다. 노래 시작 전이면 음수다.</summary>
        public double ToSongTime(double realtime) => realtime + _offset - _dspStart;
    }
}
