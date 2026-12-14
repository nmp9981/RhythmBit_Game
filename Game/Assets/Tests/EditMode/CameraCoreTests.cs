using System.Collections.Generic;
using JumpBit.Core;
using NUnit.Framework;

public class CameraCoreTests
{
    static readonly (double, double) TL = (0.2, 0.9), TR = (0.8, 0.9), BR = (0.95, 0.1), BL = (0.05, 0.1);

    [Test]
    public void 원근_변환은_네_모서리를_그대로_잇는다()
    {
        var m = new FloorMapping(TL, TR, BR, BL);
        AssertNear(TL, m.ToImage(0, 0));
        AssertNear(TR, m.ToImage(1, 0));
        AssertNear(BR, m.ToImage(1, 1));
        AssertNear(BL, m.ToImage(0, 1));
        // 사다리꼴에서 가운데는 모니터 쪽(먼 쪽)으로 치우치지 않고 대각선의 교점에 온다.
        var center = m.ToImage(0.5, 0.5);
        Assert.AreEqual(0.5, center.X, 1e-9);
        Assert.Greater(center.Y, 0.5, "먼 쪽 변이 짧으면 가운데가 먼 쪽으로 올라간다");
    }

    [Test]
    public void 꼬인_모서리는_거부한다()
    {
        Assert.Throws<System.ArgumentException>(() => new FloorMapping((0, 0), (1, 0), (2, 0), (3, 0)));
    }

    [Test]
    public void 칸_표본은_자기_칸_안에만_있다()
    {
        var m = new FloorMapping((0, 1), (1, 1), (1, 0), (0, 0)); // 영상 그대로(위쪽 줄이 y 큼)
        var cells = m.CellSamples(6);
        Assert.AreEqual(9, cells.Length);
        for (int c = 0; c < 9; c++)
        {
            Assert.AreEqual(36, cells[c].Length);
            double left = (c % 3) / 3.0, top = 1 - (c / 3) / 3.0;
            foreach (var p in cells[c])
            {
                Assert.That(p.X, Is.InRange(left + 0.04, left + 1 / 3.0 - 0.04), $"{c + 1}번 칸 x");
                Assert.That(p.Y, Is.InRange(top - 1 / 3.0 + 0.04, top - 0.04), $"{c + 1}번 칸 y");
            }
        }
    }

    const int N = 36;

    static double[] Floor(double value = 0.5)
    {
        var lum = new double[9 * N];
        for (int i = 0; i < lum.Length; i++) lum[i] = value + (i % 7) * 0.01;
        return lum;
    }

    static double[] With(double[] floor, int pad, double fraction, double value = 0.1)
    {
        var lum = (double[])floor.Clone();
        for (int k = 0; k < (int)(N * fraction); k++) lum[(pad - 1) * N + k] = value;
        return lum;
    }

    static List<int> Feed(StepDetector d, double[] lum)
    {
        var stepped = new List<int>();
        d.Feed(lum, stepped);
        return stepped;
    }

    [Test]
    public void 밟은_순간에_한_번만_알린다()
    {
        var d = new StepDetector(N);
        var floor = Floor();
        CollectionAssert.IsEmpty(Feed(d, floor), "첫 영상은 빈 바닥으로 익힌다");
        CollectionAssert.IsEmpty(Feed(d, floor));
        CollectionAssert.AreEqual(new[] { 5 }, Feed(d, With(floor, 5, 0.6)));
        CollectionAssert.IsEmpty(Feed(d, With(floor, 5, 0.6)), "계속 서 있으면 다시 알리지 않는다");
        CollectionAssert.IsEmpty(Feed(d, With(floor, 5, 0.2)), "점수가 기준의 절반보다 높으면 아직 밟고 있는 것");
        Assert.IsTrue(d.IsActive(5));
        CollectionAssert.IsEmpty(Feed(d, floor));
        Assert.IsFalse(d.IsActive(5));
        CollectionAssert.AreEqual(new[] { 5 }, Feed(d, With(floor, 5, 0.6)), "발을 뗐다가 다시 밟으면 다시 알린다");
    }

    [Test]
    public void 두_칸을_함께_밟을_수_있다()
    {
        var d = new StepDetector(N);
        var floor = Floor();
        Feed(d, floor);
        CollectionAssert.AreEqual(new[] { 1, 9 }, Feed(d, With(With(floor, 1, 0.5), 9, 0.5)));
    }

    [Test]
    public void 기준보다_작은_변화는_밟음이_아니다()
    {
        var d = new StepDetector(N) { OnFraction = 0.3 };
        var floor = Floor();
        Feed(d, floor);
        CollectionAssert.IsEmpty(Feed(d, With(floor, 3, 0.25)));
        CollectionAssert.IsEmpty(Feed(d, With(floor, 3, 0.6, 0.55)), "밝기 차이가 PixelDelta 보다 작으면 바뀐 점이 아니다");
    }

    [Test]
    public void 조명이_한꺼번에_바뀌면_무시하고_배경을_다시_익힌다()
    {
        var d = new StepDetector(N);
        Feed(d, Floor(0.5));
        CollectionAssert.IsEmpty(Feed(d, Floor(0.8)));
        Assert.AreEqual(1, d.LightingResets);
        CollectionAssert.IsEmpty(Feed(d, Floor(0.8)), "새 밝기가 배경이 된다");
        CollectionAssert.AreEqual(new[] { 2 }, Feed(d, With(Floor(0.8), 2, 0.6)));
    }

    [Test]
    public void 서서히_바뀌는_밝기는_따라간다()
    {
        var d = new StepDetector(N);
        Feed(d, Floor(0.5));
        for (int i = 1; i <= 100; i++)
            CollectionAssert.IsEmpty(Feed(d, Floor(0.5 + i * 0.002)), $"{i}번째 영상");
        CollectionAssert.AreEqual(new[] { 7 }, Feed(d, With(Floor(0.7), 7, 0.6)));
    }

    [Test]
    public void 다시_익히기_뒤_첫_영상이_배경이다()
    {
        var d = new StepDetector(N);
        var floor = Floor();
        Feed(d, floor);
        Feed(d, With(floor, 4, 0.6));
        d.Relearn();
        var withBox = With(floor, 4, 0.6);
        CollectionAssert.IsEmpty(Feed(d, withBox));
        CollectionAssert.IsEmpty(Feed(d, withBox), "칸 위에 놓인 물건은 배경으로 익힌다");
    }

    static void AssertNear((double X, double Y) expected, (double X, double Y) actual)
    {
        Assert.AreEqual(expected.X, actual.X, 1e-9);
        Assert.AreEqual(expected.Y, actual.Y, 1e-9);
    }
}
