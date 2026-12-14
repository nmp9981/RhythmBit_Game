using System;
using System.Collections.Generic;

namespace JumpBit.Core
{
    /// <summary>
    /// 카메라 영상으로 밟은 칸을 찾는다. 칸마다 표본 점의 밝기(0~1)를 받는다.
    /// 빈 바닥 모습(배경)과 비교해 밝기가 PixelDelta 이상 바뀐 점의 비율이 그 칸의 점수다.
    /// 점수가 OnFraction 을 넘는 순간을 밟음으로 보고, OnFraction × OffRatio 아래로
    /// 내려가야 다시 밟을 수 있다. 여러 칸이 한꺼번에 바뀌면 조명이 바뀐 것으로 보고 배경을 다시 익힌다.
    /// </summary>
    public sealed class StepDetector
    {
        public double PixelDelta = 0.1;
        public double OnFraction = 0.3;
        public double OffRatio = 0.5;
        /// <summary>쉬고 있는 칸의 배경을 조금씩 지금 모습에 맞춘다(서서히 바뀌는 조명 대응).</summary>
        public double AdaptRate = 0.05;
        /// <summary>이 개수 이상의 칸이 한꺼번에 바뀌면 조명 변화로 본다.</summary>
        public int LightingCells = 6;

        readonly int _samples;
        readonly double[] _background;
        readonly bool[] _active = new bool[9];
        bool _hasBackground;

        public double[] Scores { get; } = new double[9];
        public int LightingResets { get; private set; }

        public StepDetector(int samplesPerCell)
        {
            if (samplesPerCell <= 0) throw new ArgumentOutOfRangeException(nameof(samplesPerCell));
            _samples = samplesPerCell;
            _background = new double[9 * samplesPerCell];
        }

        public int SamplesPerCell => _samples;
        public bool IsActive(int pad) => _active[pad - 1];

        /// <summary>다음 영상을 빈 바닥으로 다시 익힌다.</summary>
        public void Relearn()
        {
            _hasBackground = false;
            Array.Clear(_active, 0, 9);
            Array.Clear(Scores, 0, 9);
        }

        /// <summary>
        /// 영상 한 장의 밝기를 넣는다. luminance[칸 * SamplesPerCell + 점].
        /// 이번에 새로 밟은 칸 번호(1~9)를 stepped 에 더한다.
        /// </summary>
        public void Feed(IReadOnlyList<double> luminance, List<int> stepped)
        {
            if (luminance.Count != 9 * _samples) throw new ArgumentException("표본 수가 맞지 않습니다.");
            if (!_hasBackground)
            {
                for (int i = 0; i < _background.Length; i++) _background[i] = luminance[i];
                _hasBackground = true;
                return;
            }

            int over = 0;
            for (int cell = 0; cell < 9; cell++)
            {
                int changed = 0;
                for (int k = 0; k < _samples; k++)
                {
                    int i = cell * _samples + k;
                    if (Math.Abs(luminance[i] - _background[i]) >= PixelDelta) changed++;
                }
                Scores[cell] = (double)changed / _samples;
                if (Scores[cell] >= OnFraction) over++;
            }

            if (over >= LightingCells)
            {
                LightingResets++;
                for (int i = 0; i < _background.Length; i++) _background[i] = luminance[i];
                Array.Clear(_active, 0, 9);
                return;
            }

            double off = OnFraction * OffRatio;
            for (int cell = 0; cell < 9; cell++)
            {
                if (!_active[cell] && Scores[cell] >= OnFraction)
                {
                    _active[cell] = true;
                    stepped.Add(cell + 1);
                }
                else if (_active[cell] && Scores[cell] <= off) _active[cell] = false;

                if (!_active[cell] && Scores[cell] <= off)
                    for (int k = 0; k < _samples; k++)
                    {
                        int i = cell * _samples + k;
                        _background[i] += (luminance[i] - _background[i]) * AdaptRate;
                    }
            }
        }
    }
}
