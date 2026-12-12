using System;

namespace JumpBit.Core
{
    /// <summary>판정 효과음 파형을 계산으로 만든다. 저작권 걱정 없이 쓰고, 값은 -1~1 이다.</summary>
    public static class SoundSynth
    {
        /// <summary>밝은 두 음이 겹친 짧은 "띵".</summary>
        public static float[] Perfect(int rate) => Make(rate, 0.16, t =>
            Math.Exp(-t * 28) * (0.5 * Math.Sin(2 * Math.PI * 1318.5 * t) + 0.35 * Math.Sin(2 * Math.PI * 1975.5 * t)));

        /// <summary>조금 낮고 부드러운 한 음.</summary>
        public static float[] Good(int rate) => Make(rate, 0.12, t =>
            Math.Exp(-t * 32) * 0.55 * Math.Sin(2 * Math.PI * 880 * t));

        /// <summary>낮게 떨어지는 둔한 소리.</summary>
        public static float[] Miss(int rate) => Make(rate, 0.18, t =>
        {
            double phase = 2 * Math.PI * (160 * t - 120 * t * t);
            return Math.Exp(-t * 14) * 0.35 * (Math.Sin(phase) + 0.3 * Math.Sin(2 * phase));
        });

        static float[] Make(int rate, double seconds, Func<double, double> wave)
        {
            int count = (int)(rate * seconds);
            var samples = new float[count];
            int attack = Math.Max(1, rate / 1000); // 1ms 로 시작해 딸깍 소리를 없앤다.
            for (int i = 0; i < count; i++)
            {
                double fade = Math.Min(1.0, Math.Min((double)i / attack, (double)(count - 1 - i) / attack));
                samples[i] = (float)(wave((double)i / rate) * fade);
            }
            return samples;
        }
    }
}
