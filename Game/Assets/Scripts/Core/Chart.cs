using System;
using System.Collections.Generic;
using System.Globalization;

namespace JumpBit.Core
{
    public readonly struct Note
    {
        public readonly double Time;
        public readonly int Pad;
        public Note(double time, int pad) { Time = time; Pad = pad; }
    }

    /// <summary>
    /// 채보. 글 파일 한 줄에 "박 번호  칸 번호"를 적는다. 첫 박은 0이고 소수도 된다.
    /// 머리글은 "title=", "bpm=", "offset="(첫 박의 노래 시각, 초), "preview="(미리듣기 시작 시각, 초)이며
    /// #부터는 설명이다.
    /// </summary>
    public sealed class Chart
    {
        public string Title { get; }
        public double Bpm { get; }
        public double Offset { get; }
        /// <summary>미리듣기를 시작할 노래 시각(초). 채보에 없으면 null 이다.</summary>
        public double? PreviewTime { get; }
        public IReadOnlyList<Note> Notes { get; }
        public double SecondsPerBeat => 60.0 / Bpm;

        Chart(string title, double bpm, double offset, double? preview, List<Note> notes)
        {
            Title = title; Bpm = bpm; Offset = offset; PreviewTime = preview; Notes = notes;
        }

        public double BeatAt(double songTime) => (songTime - Offset) / SecondsPerBeat;

        public static Chart Parse(string text)
        {
            string title = "";
            double bpm = 0, offset = 0;
            double? preview = null;
            var rows = new List<(double beat, int pad)>();
            string[] lines = text.TrimStart('﻿').Split('\n');

            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i];
                int comment = line.IndexOf('#');
                if (comment >= 0) line = line.Substring(0, comment);
                line = line.Trim();
                if (line.Length == 0) continue;

                int eq = line.IndexOf('=');
                if (eq > 0)
                {
                    string value = line.Substring(eq + 1).Trim();
                    switch (line.Substring(0, eq).Trim())
                    {
                        case "title": title = value; break;
                        case "bpm": bpm = Number(value, i); break;
                        case "offset": offset = Number(value, i); break;
                        case "preview": preview = Number(value, i); break;
                        default: throw Error(i, "모르는 머리글입니다");
                    }
                    continue;
                }

                string[] parts = line.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length != 2) throw Error(i, "\"박 번호  칸 번호\" 두 값이 필요합니다");
                if (!int.TryParse(parts[1], out int pad) || pad < 1 || pad > 9)
                    throw Error(i, "칸 번호는 1~9여야 합니다");
                rows.Add((Number(parts[0], i), pad));
            }

            if (bpm <= 0) throw new FormatException("채보에 0보다 큰 bpm이 필요합니다.");

            var notes = new List<Note>(rows.Count);
            foreach (var (beat, pad) in rows) notes.Add(new Note(offset + beat * 60.0 / bpm, pad));
            notes.Sort((a, b) => a.Time != b.Time ? a.Time.CompareTo(b.Time) : a.Pad.CompareTo(b.Pad));
            return new Chart(title, bpm, offset, preview, notes);
        }

        static double Number(string s, int line) =>
            double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out double v)
            && !double.IsNaN(v) && !double.IsInfinity(v)
                ? v : throw Error(line, "숫자가 아닙니다");

        static FormatException Error(int line, string message) =>
            new FormatException($"채보 {line + 1}번째 줄: {message}.");
    }
}
