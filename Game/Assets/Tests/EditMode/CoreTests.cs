using System;
using System.IO;
using System.Linq;
using JumpBit.Core;
using NUnit.Framework;

public class CoreTests
{
    static Judge NewJudge(params Note[] notes) => new Judge(notes, 0.08, 0.15);

    [TestCase(0.0, Grade.Perfect)]
    [TestCase(0.08, Grade.Perfect)]
    [TestCase(-0.08, Grade.Perfect)]
    [TestCase(0.081, Grade.Good)]
    [TestCase(-0.15, Grade.Good)]
    [TestCase(0.15, Grade.Good)]
    public void 시각_차이로_등급을_정한다(double error, Grade expected)
    {
        var judge = NewJudge(new Note(10, 5));
        Judgement result = default;
        judge.Judged += j => result = j;
        Assert.IsTrue(judge.Hit(5, 10 + error));
        Assert.AreEqual(expected, result.Grade);
        Assert.AreEqual(error, result.Error, 1e-9);
    }

    [Test]
    public void 너무_이르거나_다른_칸이면_노트가_남는다()
    {
        var judge = NewJudge(new Note(10, 5));
        Assert.IsFalse(judge.Hit(5, 9.84));
        Assert.IsFalse(judge.Hit(4, 10));
        Assert.IsTrue(judge.Hit(5, 10));
        Assert.IsFalse(judge.Hit(5, 10), "같은 노트를 두 번 맞힐 수 없다");
    }

    [Test]
    public void 지나간_노트는_Miss가_되고_콤보가_끊긴다()
    {
        var judge = NewJudge(new Note(1, 1), new Note(2, 2), new Note(3, 3));
        judge.Hit(1, 1);
        judge.Advance(2.15);
        Assert.AreEqual(0, judge.Score.Miss);
        judge.Advance(2.16);
        Assert.AreEqual(1, judge.Score.Miss);
        Assert.AreEqual(0, judge.Score.Combo);
        judge.Hit(3, 3.1);
        Assert.IsTrue(judge.Finished);
        Assert.AreEqual(150, judge.Score.Points);
        Assert.AreEqual(1, judge.Score.MaxCombo);
        Assert.AreEqual(0.05, judge.Score.AverageError, 1e-9);
    }

    [Test]
    public void 동시에_나온_두_칸은_순서와_상관없이_맞는다()
    {
        var judge = NewJudge(new Note(1, 1), new Note(1, 3));
        Assert.IsTrue(judge.Hit(3, 1));
        Assert.IsTrue(judge.Hit(1, 1));
        Assert.IsTrue(judge.Finished);
    }

    [Test]
    public void 채보의_박_번호를_시각으로_바꾼다()
    {
        var chart = Chart.Parse("﻿# 설명\r\ntitle = 곡\r\nbpm = 120\r\noffset = 0.5\r\npreview = 12.5\r\n4 9\r\n2.5 1 # 끝\r\n");
        Assert.AreEqual("곡", chart.Title);
        Assert.AreEqual(12.5, chart.PreviewTime);
        Assert.IsNull(Chart.Parse("bpm=100\n1 5").PreviewTime, "preview 가 없으면 비워 둔다");
        Assert.AreEqual(1.75, chart.Notes[0].Time, 1e-9);
        Assert.AreEqual(1, chart.Notes[0].Pad);
        Assert.AreEqual(2.5, chart.Notes[1].Time, 1e-9);
    }

    [TestCase("1 5")]
    [TestCase("bpm=120\n1 10")]
    [TestCase("bpm=120\n1")]
    [TestCase("bpm=120\nx 5")]
    public void 잘못된_채보는_거부한다(string text) =>
        Assert.Throws<FormatException>(() => Chart.Parse(text));

    [TestCase("FirstStep", "첫 걸음", 110)]
    [TestCase("Heartbeat", "두근두근", 124)]
    public void 곡마다_발로_따라갈_수_있다(string name, string title, int count)
    {
        var chart = Chart.Parse(File.ReadAllText($"Assets/Resources/Songs/{name}.txt"));
        Assert.AreEqual(title, chart.Title);
        Assert.AreEqual(count, chart.Notes.Count);
        foreach (var (a, b) in chart.Notes.Zip(chart.Notes.Skip(1), (a, b) => (a, b)))
        {
            Assert.GreaterOrEqual(b.Time - a.Time, 0.2, "노트 간격은 0.2초 이상");
            Assert.AreNotEqual(a.Pad, b.Pad, "같은 칸을 연달아 밟지 않는다");
            int dx = Math.Abs((a.Pad - 1) % 3 - (b.Pad - 1) % 3), dy = Math.Abs((a.Pad - 1) / 3 - (b.Pad - 1) / 3);
            Assert.LessOrEqual(Math.Max(dx, dy), 1, "한 번에 이웃 칸까지만 움직인다");
        }
    }

    [Test]
    public void 효과음은_짧고_소리가_깨지지_않는다()
    {
        foreach (var samples in new[] { SoundSynth.Perfect(48000), SoundSynth.Good(48000), SoundSynth.Miss(48000) })
        {
            Assert.That(samples.Length, Is.InRange(48000 / 20, 48000 / 4), "0.05~0.25초");
            Assert.LessOrEqual(samples.Max(Math.Abs), 1f);
            Assert.Greater(samples.Max(Math.Abs), 0.2f, "들릴 만큼 커야 한다");
            Assert.AreEqual(0f, samples[0], 1e-6f, "시작이 0이어야 딸깍 소리가 없다");
            Assert.AreEqual(0f, samples[samples.Length - 1], 1e-6f);
        }
    }

    [Test]
    public void 계단처럼_늘어나는_오디오_시계도_매끄럽게_따라간다()
    {
        const double step = 512 / 48000.0;
        double Dsp(double t) => Math.Floor((100 + t) / step) * step;
        var clock = new SongClock(103, Dsp(0), 0);
        double previous = double.NegativeInfinity;
        for (double t = 0; t < 60; t += 1 / 60.0)
        {
            clock.Sync(Dsp(t), t);
            double song = clock.ToSongTime(t);
            Assert.Greater(song, previous);
            Assert.AreEqual(t - 3, song, step + 1e-6);
            previous = song;
        }
    }
}
