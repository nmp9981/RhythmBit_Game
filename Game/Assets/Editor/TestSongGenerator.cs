using System;
using System.IO;
using UnityEditor;

namespace JumpBit.EditorTools
{
    /// <summary>
    /// 저작권 걱정이 없도록 계산으로 만드는 시험용 곡. 곡 파일과 채보는 Assets/Resources/Songs 에
    /// 같은 이름(예: FirstStep.wav, FirstStep.txt)으로 둔다.
    /// </summary>
    public static class TestSongGenerator
    {
        public const string Folder = "Assets/Resources/Songs";
        const int Rate = 44100;

        sealed class Recipe
        {
            public string Name;
            public double Bpm;
            public int Beats;
            public int[][] Chords;   // 네 박마다 바뀐다.
            public int HatsPerBeat;  // 한 박에 하이햇을 몇 번 칠지(2 또는 4)
            public int Seed;
        }

        static readonly Recipe[] Recipes =
        {
            // 첫 걸음: 110BPM, 60초, Am - F - C - G
            new Recipe
            {
                Name = "FirstStep", Bpm = 110, Beats = 110, HatsPerBeat = 2, Seed = 1,
                Chords = new[] { new[] { 57, 60, 64 }, new[] { 53, 57, 60 }, new[] { 48, 52, 55 }, new[] { 55, 59, 62 } },
            },
            // 달리기: 128BPM, 60초, C - G - Am - F
            new Recipe
            {
                Name = "Run", Bpm = 128, Beats = 128, HatsPerBeat = 4, Seed = 2,
                Chords = new[] { new[] { 60, 64, 67 }, new[] { 55, 59, 62 }, new[] { 57, 60, 64 }, new[] { 53, 57, 60 } },
            },
        };

        public static string PathOf(string name) => $"{Folder}/{name}.wav";
        public static string[] Names => Array.ConvertAll(Recipes, r => r.Name);

        [MenuItem("JumpBit/시험용 곡 다시 만들기")]
        public static void GenerateAll()
        {
            foreach (var recipe in Recipes) Generate(recipe);
        }

        static void Generate(Recipe r)
        {
            double beat = 60.0 / r.Bpm;
            var mix = new double[(int)(r.Beats * beat * Rate)];
            var random = new Random(r.Seed);

            for (int b = 0; b < r.Beats; b++)
            {
                double t = b * beat;
                int[] chord = r.Chords[b / 4 % r.Chords.Length];
                // 킥의 시작이 정확히 박자 시각이다.
                Add(mix, t, 0.25, x => 0.75 * Math.Exp(-x * 16) * Math.Sin(2 * Math.PI * (48 * x + 4.5 * (1 - Math.Exp(-x * 30)))));
                if (b % 2 == 1) Add(mix, t, 0.18, x => 0.22 * Math.Exp(-x * 24) * (random.NextDouble() * 2 - 1));
                for (int h = 1; h < r.HatsPerBeat; h++)
                {
                    double level = h * 2 == r.HatsPerBeat ? 0.12 : 0.07;
                    Add(mix, t + h * beat / r.HatsPerBeat, 0.05, x => level * Math.Exp(-x * 90) * (random.NextDouble() * 2 - 1));
                }
                if (b < 8 || b >= r.Beats - 4) continue;

                double bass = Hz(chord[0] - 12);
                Add(mix, t, beat * 0.9, x => 0.22 * Math.Exp(-x * 4) * Math.Sin(2 * Math.PI * bass * x));
                for (int k = 0; k < 2; k++)
                {
                    double lead = Hz(chord[(b * 2 + k) % 3] + 12);
                    Add(mix, t + k * beat / 2, 0.3, x => 0.13 * Math.Exp(-x * 9)
                        * (Math.Sin(2 * Math.PI * lead * x) + 0.4 * Math.Sin(4 * Math.PI * lead * x)));
                }
            }
            Write(mix, PathOf(r.Name));
            AssetDatabase.ImportAsset(PathOf(r.Name));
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

        static void Write(double[] mix, string path)
        {
            Directory.CreateDirectory(Folder);
            using var w = new BinaryWriter(File.Create(path));
            int bytes = mix.Length * 2;
            w.Write(0x46464952); w.Write(36 + bytes); w.Write(0x45564157); // RIFF, WAVE
            w.Write(0x20746D66); w.Write(16); w.Write((short)1); w.Write((short)1);
            w.Write(Rate); w.Write(Rate * 2); w.Write((short)2); w.Write((short)16);
            w.Write(0x61746164); w.Write(bytes);
            foreach (double v in mix) w.Write((short)(Math.Max(-1, Math.Min(1, v)) * 32000));
        }
    }
}
