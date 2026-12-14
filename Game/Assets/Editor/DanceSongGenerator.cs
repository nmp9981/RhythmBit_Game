using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEditor;
using static JumpBit.EditorTools.TestSongGenerator;

namespace JumpBit.EditorTools
{
    /// <summary>
    /// 「두근두근」: 밝은 2000년대 댄스곡 느낌으로 계산해 만드는 곡(132BPM, 약 54초).
    /// 멜로디와 구성은 이 파일에서 새로 지은 것이다.
    /// 구성: 전주 4마디 → 1절 8마디 → 상승 4마디 → 후렴 8마디 → 춤 구간 4마디 → 끝 2마디.
    /// 음악은 Generate(), 채보는 WriteChart() 로 만든다. 채보는 손으로 고칠 수 있게 GenerateAll 에서 다시 쓰지 않는다.
    /// </summary>
    public static class DanceSongGenerator
    {
        public const string Name = "Heartbeat";
        public const string Title = "두근두근";
        public const double Bpm = 132;
        const int Rate = 44100, Seed = 3;
        const int Verse = 16, Pre = 48, Chorus = 64, Break = 96, Outro = 112, End = 116;

        const int Dm = 0, Bb = 1, F = 2, C = 3, Am = 4;
        static readonly int[][] Chords =
        {
            new[] { 62, 65, 69 }, new[] { 58, 62, 65 }, new[] { 60, 65, 69 }, new[] { 60, 64, 67 }, new[] { 57, 60, 64 },
        };
        static readonly int[] Roots = { 38, 34, 41, 36, 33 };
        static readonly int[] BarChords =
        {
            Bb, C, Am, Dm,                    // 전주
            Dm, Bb, F, C, Dm, Bb, F, C,       // 1절
            Bb, C, Dm, C,                     // 상승
            Bb, C, Am, Dm, Bb, C, Am, Dm,     // 후렴
            Bb, C, Am, Dm,                    // 춤 구간
            C, Dm,                            // 끝
        };

        // (시작 박, 길이 박, 음 높이). 시작 박은 각 구간의 첫 박 기준이다.
        static readonly (double B, double L, int N)[] VerseA =
        {
            (0, 1, 69), (1, .5, 69), (1.5, .5, 67), (2, 1, 65), (3, 1, 67),
            (4, 1.5, 65), (5.5, .5, 67), (6, 2, 69),
            (8, 1, 72), (9, .5, 69), (9.5, .5, 67), (10, 1, 65), (11, 1, 69),
            (12, 3, 67),
        };
        static readonly (double B, double L, int N)[] VerseB =
        {
            (0, 1, 69), (1, .5, 69), (1.5, .5, 67), (2, 1, 65), (3, 1, 67),
            (4, 1.5, 65), (5.5, .5, 67), (6, 2, 69),
            (8, 1, 72), (9, .5, 69), (9.5, .5, 67), (10, 1, 65), (11, 1, 69),
            (12, 1, 67), (13, 1, 65), (14, 2, 64),
        };
        static readonly (double B, double L, int N)[] Rise =
        {
            (0, 1, 65), (1, 1, 67), (2, 1, 69), (3, 1, 70), (4, 1, 72), (5, 1, 70), (6, 1, 69), (7, 1, 67),
            (8, 1, 69), (9, 1, 70), (10, 1, 72), (11, 1, 74), (12, 2, 76),
        };
        static readonly (double B, double L, int N)[] ChorusA =
        {
            (0, .5, 74), (.5, .5, 72), (1, 1, 74), (2, .5, 77), (2.5, .5, 76), (3, 1, 74),
            (4, .5, 72), (4.5, .5, 74), (5, 1, 76), (6, 1.5, 72), (7.5, .5, 67),
            (8, 1, 76), (9, .5, 74), (9.5, .5, 72), (10, 1, 69), (11, .5, 72), (11.5, .5, 74),
            (12, 2, 74), (14, .5, 77), (14.5, .5, 76), (15, 1, 74),
        };
        static readonly (double B, double L, int N)[] ChorusB =
        {
            (0, .5, 74), (.5, .5, 72), (1, 1, 74), (2, .5, 77), (2.5, .5, 76), (3, 1, 74),
            (4, .5, 72), (4.5, .5, 74), (5, 1, 76), (6, 1.5, 72), (7.5, .5, 67),
            (8, .5, 72), (8.5, .5, 74), (9, 1, 76), (10, .5, 77), (10.5, .5, 76), (11, 1, 72),
            (12, 3, 74),
        };

        public static string WavPath => $"{Folder}/{Name}.wav";
        public static string ChartPath => $"{Folder}/{Name}.txt";

        /// <summary>노래하는 멜로디(전체 곡 기준 박).</summary>
        static List<(double B, double L, int N)> Melody()
        {
            var notes = new List<(double, double, int)>();
            void Put((double B, double L, int N)[] part, int at)
            {
                foreach (var n in part) notes.Add((at + n.B, n.L, n.N));
            }
            Put(VerseA, Verse);
            Put(VerseB, Verse + 16);
            Put(Rise, Pre);
            Put(ChorusA, Chorus);
            Put(ChorusB, Chorus + 16);
            return notes;
        }

        public static void Generate()
        {
            double beat = 60.0 / Bpm;
            var mix = new double[(int)((End + 8) * beat * Rate)];
            var random = new Random(Seed);
            double Noise() => random.NextDouble() * 2 - 1;

            for (int b = 0; b < End; b++)
            {
                double t = b * beat;
                int bar = b / 4;
                int[] chord = Chords[BarChords[bar]];
                double root = Hz(Roots[BarChords[bar]]);
                bool loud = b >= Chorus && b < Outro;

                Kick(mix, t);
                if (bar >= 2 && b % 2 == 1)
                    Add(mix, t, 0.2, x => 0.3 * Math.Exp(-x * 30) * Noise() + 0.08 * Math.Exp(-x * 40) * Math.Sin(2 * Math.PI * 190 * x));
                Add(mix, t + beat / 2, 0.12, x => 0.09 * Math.Exp(-x * 28) * Noise());
                if (loud)
                    foreach (double q in new[] { 0.25, 0.75 })
                        Add(mix, t + q * beat, 0.04, x => 0.045 * Math.Exp(-x * 110) * Noise());

                // 한 박에 낮은 음, 반 박에 한 옥타브 높은 음(댄스곡의 통통 튀는 베이스).
                for (int k = 0; k < 2; k++)
                {
                    double f = root * (k == 0 ? 1 : 2);
                    Add(mix, t + k * beat / 2, beat * 0.45, x => 0.16 * Math.Exp(-x * 5) * Saw(f, x, 6));
                }

                if (b >= Verse)
                {
                    double level = b >= Pre ? 0.04 : 0.025;
                    foreach (int n in chord)
                    {
                        double f = Hz(n);
                        Add(mix, t + beat / 2, 0.16, x => level * Math.Exp(-x * 14) * Saw(f, x, 5));
                    }
                }
            }

            // 상승 구간: 점점 커지는 바람 소리와 마지막 마디의 스네어 몰아치기.
            double riseLength = (Chorus - Pre) * beat;
            Add(mix, Pre * beat, riseLength, x => 0.07 * Math.Pow(x / riseLength, 2) * Noise());
            for (int i = 0; i < 16; i++)
            {
                double level = 0.08 + 0.14 * i / 15.0;
                Add(mix, (Chorus - 4 + i / 4.0) * beat, 0.1, x => level * Math.Exp(-x * 35) * Noise());
            }
            foreach (int at in new[] { Chorus, Break, End }) Add(mix, at * beat, 1.6, x => 0.11 * Math.Exp(-x * 2.5) * Noise());

            foreach (var n in Melody())
            {
                double f = Hz(n.N);
                Add(mix, n.B * beat, n.L * beat * 0.92, x => 0.11 * Lead(f, x));
            }
            // 춤 구간: 후렴 앞부분을 짧게 튕기는 소리로 두 번.
            foreach (int at in new[] { Break, Break + 8 })
                foreach (var n in ChorusA)
                {
                    if (n.B >= 8) break;
                    double f = Hz(n.N);
                    Add(mix, (at + n.B) * beat, 0.3, x => 0.12 * Math.Exp(-x * 9) * Square(f, x));
                }

            // 끝: 마지막 화음을 길게.
            double endAt = End * beat;
            Kick(mix, endAt);
            Add(mix, endAt, 1.5, x => 0.2 * Math.Exp(-x * 2) * Saw(Hz(Roots[Dm]), x, 6));
            foreach (int n in Chords[Dm])
            {
                double f = Hz(n);
                Add(mix, endAt, 1.5, x => 0.06 * Math.Exp(-x * 2) * Saw(f, x, 5));
            }

            double peak = 0;
            foreach (double v in mix) peak = Math.Max(peak, Math.Abs(v));
            for (int i = 0; i < mix.Length; i++) mix[i] *= 0.9 / peak;
            Write(mix, WavPath);
            AssetDatabase.ImportAsset(WavPath);
        }

        static void Kick(double[] mix, double t) =>
            Add(mix, t, 0.25, x => 0.75 * Math.Exp(-x * 16) * Math.Sin(2 * Math.PI * (48 * x + 4.5 * (1 - Math.Exp(-x * 30)))));

        static double Saw(double f, double x, int harmonics)
        {
            double sum = 0;
            for (int k = 1; k <= harmonics; k++) sum += Math.Sin(2 * Math.PI * k * f * x) / k;
            return sum;
        }

        static double Square(double f, double x) =>
            Math.Sin(2 * Math.PI * f * x) + Math.Sin(6 * Math.PI * f * x) / 3 + Math.Sin(10 * Math.PI * f * x) / 5;

        static double Lead(double f, double x)
        {
            double vibrato = 1 + 0.004 * Math.Sin(2 * Math.PI * 5.5 * x) * Math.Min(1, x / 0.3);
            double envelope = (1 - Math.Exp(-x * 200)) * (0.7 + 0.3 * Math.Exp(-x * 6));
            return envelope * Square(f * vibrato, x);
        }

        /// <summary>
        /// 채보: 전주 뒤쪽과 1절은 한 박마다, 상승 구간 끝은 반 박, 후렴은 멜로디 리듬 그대로,
        /// 춤 구간은 한 박마다에 반 박을 조금 섞는다. 칸은 이웃 칸으로만 옮기고,
        /// 멜로디가 높으면 위쪽 줄, 낮으면 아래쪽 줄로 간다.
        /// </summary>
        [MenuItem("JumpBit/두근두근 채보 다시 쓰기")]
        public static void WriteChart()
        {
            var melody = Melody();
            var beats = new List<double>();
            for (int b = 8; b < Pre + 12; b++) beats.Add(b);
            for (double b = Pre + 12; b < Chorus; b += 0.5) beats.Add(b);
            foreach (var n in melody) if (n.B >= Chorus) beats.Add(n.B);
            for (int b = Break; b < Outro; b++)
            {
                beats.Add(b);
                if (b % 4 == 2) beats.Add(b + 0.5);
            }
            for (int b = Outro; b <= End; b++) beats.Add(b);
            beats.Sort();

            int? PitchAt(double b)
            {
                int? pitch = null;
                foreach (var n in melody)
                    if (n.B <= b + 1e-9 && b < n.B + n.L + 1e-9) pitch = n.N;
                return pitch;
            }

            var random = new Random(Seed);
            int previous = 5, before = 0;
            var text = new StringBuilder();
            text.AppendLine("# 한 줄에 \"박 번호  칸 번호\"를 적는다. 첫 박은 0이고 0.5 같은 소수도 된다.");
            text.AppendLine("# 칸 번호(위쪽 줄부터):");
            text.AppendLine("#   1 2 3");
            text.AppendLine("#   4 5 6");
            text.AppendLine("#   7 8 9");
            text.AppendLine($"title = {Title}");
            text.AppendLine($"bpm = {Bpm}");
            text.AppendLine("# 노래 파일에서 첫 박이 나오는 시각(초)");
            text.AppendLine("offset = 0");
            text.AppendLine("# 곡 선택 화면에서 미리듣기를 시작할 시각(초). 후렴 시작(64박)");
            text.AppendLine($"preview = {(Chorus * 60 / Bpm).ToString("0.00", CultureInfo.InvariantCulture)}");
            text.AppendLine();
            text.AppendLine("# 생성기: Assets/Editor/DanceSongGenerator.cs (메뉴 JumpBit/두근두근 채보 다시 쓰기)");
            text.AppendLine("# 8~59박: 한 박마다, 60~63.5박: 반 박, 64~95박: 후렴 멜로디 리듬, 96~111박: 한 박마다와 반 박 조금, 112~116박: 끝");
            foreach (double b in beats)
            {
                int? pitch = PitchAt(b);
                int targetRow = pitch == null ? random.Next(3) : pitch >= 74 ? 0 : pitch >= 69 ? 1 : 2;
                var choices = new List<int>();
                int best = int.MaxValue;
                for (int pad = 1; pad <= 9; pad++)
                {
                    if (pad == previous) continue;
                    int dx = Math.Abs((pad - 1) % 3 - (previous - 1) % 3), dy = Math.Abs((pad - 1) / 3 - (previous - 1) / 3);
                    if (Math.Max(dx, dy) > 1) continue;
                    int cost = Math.Abs((pad - 1) / 3 - targetRow) * 2 + (pad == before ? 1 : 0);
                    if (cost < best) { best = cost; choices.Clear(); }
                    if (cost == best) choices.Add(pad);
                }
                int next = choices[random.Next(choices.Count)];
                text.AppendLine($"{b.ToString(CultureInfo.InvariantCulture)} {next}");
                before = previous;
                previous = next;
            }
            File.WriteAllText(ChartPath, text.ToString(), new UTF8Encoding(false));
            AssetDatabase.ImportAsset(ChartPath);
        }
    }
}
