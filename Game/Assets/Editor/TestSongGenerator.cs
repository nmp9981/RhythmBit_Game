using System;
using System.IO;
using UnityEditor;

namespace JumpBit.EditorTools
{
    /// <summary>저작권 걱정이 없도록 계산으로 만드는 110BPM, 60초짜리 시험용 곡.</summary>
    public static class TestSongGenerator
    {
        public const string Path = "Assets/Audio/FirstStep.wav";
        const int Rate = 44100;
        const double Bpm = 110;
        const int Beats = 110;

        // Am - F - C - G, 네 박마다 바뀐다.
        static readonly int[][] Chords =
        {
            new[] { 57, 60, 64 }, new[] { 53, 57, 60 }, new[] { 48, 52, 55 }, new[] { 55, 59, 62 },
        };

        [MenuItem("JumpBit/시험용 곡 다시 만들기")]
        public static void Generate()
        {
            double beat = 60.0 / Bpm;
            var mix = new double[(int)(Beats * beat * Rate)];
            var random = new Random(1);

            for (int b = 0; b < Beats; b++)
            {
                double t = b * beat;
                int[] chord = Chords[b / 4 % Chords.Length];
                // 킥의 시작이 정확히 박자 시각이다.
                Add(mix, t, 0.25, x => 0.75 * Math.Exp(-x * 16) * Math.Sin(2 * Math.PI * (48 * x + 4.5 * (1 - Math.Exp(-x * 30)))));
                if (b % 2 == 1) Add(mix, t, 0.18, x => 0.22 * Math.Exp(-x * 24) * (random.NextDouble() * 2 - 1));
                Add(mix, t + beat / 2, 0.05, x => 0.12 * Math.Exp(-x * 90) * (random.NextDouble() * 2 - 1));
                if (b < 8 || b >= Beats - 4) continue;

                double bass = Hz(chord[0] - 12);
                Add(mix, t, beat * 0.9, x => 0.22 * Math.Exp(-x * 4) * Math.Sin(2 * Math.PI * bass * x));
                for (int k = 0; k < 2; k++)
                {
                    double lead = Hz(chord[(b * 2 + k) % 3] + 12);
                    Add(mix, t + k * beat / 2, 0.3, x => 0.13 * Math.Exp(-x * 9)
                        * (Math.Sin(2 * Math.PI * lead * x) + 0.4 * Math.Sin(4 * Math.PI * lead * x)));
                }
            }
            Write(mix);
            AssetDatabase.ImportAsset(Path);
        }

        static double Hz(int midi) => 440 * Math.Pow(2, (midi - 69) / 12.0);

        static void Add(double[] mix, double start, double length, Func<double, double> wave)
        {
            int first = (int)Math.Round(start * Rate), count = (int)(length * Rate);
            for (int i = 0; i < count && first + i < mix.Length; i++)
            {
                double fadeOut = Math.Min(1, (count - i) / (0.005 * Rate));
                mix[first + i] += wave((double)i / Rate) * fadeOut;
            }
        }

        static void Write(double[] mix)
        {
            Directory.CreateDirectory("Assets/Audio");
            using var w = new BinaryWriter(File.Create(Path));
            int bytes = mix.Length * 2;
            w.Write(0x46464952); w.Write(36 + bytes); w.Write(0x45564157); // RIFF, WAVE
            w.Write(0x20746D66); w.Write(16); w.Write((short)1); w.Write((short)1);
            w.Write(Rate); w.Write(Rate * 2); w.Write((short)2); w.Write((short)16);
            w.Write(0x61746164); w.Write(bytes);
            foreach (double v in mix) w.Write((short)(Math.Max(-1, Math.Min(1, v)) * 32000));
        }
    }
}
