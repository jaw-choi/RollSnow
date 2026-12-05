using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

// 맵 구간 순서(MapPlanner) 규칙 검사. 시드 1,000개로 확인한다.
public class MapPlannerTests
{
    // 지금 게임의 구간 4개(장애물 수 13, 13, 12, 9)와 구간이 많아졌을 때(12개)
    static readonly int[] GameDifficulty = { 13, 13, 12, 9 };
    static readonly int[] ManyDifficulty = { 3, 9, 5, 12, 7, 1, 8, 10, 4, 6, 11, 2 };

    static List<int> Take(MapPlanner planner, int count, int window = 0)
    {
        var picked = new List<int>();
        for (int i = 0; i < count; i++)
        {
            var recent = picked.Skip(Math.Max(0, picked.Count - window)).ToList();
            picked.Add(planner.Next(index => !recent.Contains(index)));
        }
        return picked;
    }

    [Test]
    public void SameSeed_GivesSameMap_DifferentDaysDiffer()
    {
        var a = Take(new MapPlanner(ManyDifficulty, 20261205), 60, 2);
        var b = Take(new MapPlanner(ManyDifficulty, 20261205), 60, 2);
        var c = Take(new MapPlanner(ManyDifficulty, 20261206), 60, 2);
        CollectionAssert.AreEqual(a, b, "같은 날은 모두 같은 맵이어야 함");
        CollectionAssert.AreNotEqual(a, c, "다른 날은 다른 맵이어야 함");
    }

    [Test]
    public void DailySeed_UsesKoreanDate()
    {
        Assert.AreEqual(20261205, MapPlanner.DailySeed(new DateTime(2026, 12, 5, 23, 59, 0)));
    }

    [Test]
    public void FirstRound_GoesFromEasyToHard([Values(0, 1)] int set)
    {
        var difficulty = set == 0 ? GameDifficulty : ManyDifficulty;
        for (int seed = 0; seed < 1000; seed++)
        {
            var planner = new MapPlanner(difficulty, seed);
            var first = Take(planner, difficulty.Length);
            for (int i = 1; i < first.Count; i++)
                Assert.LessOrEqual(planner.Tier(first[i - 1]), planner.Tier(first[i]), $"seed {seed}: 첫 바퀴가 쉬운 순이 아님");
        }
    }

    [Test]
    public void EveryRound_UsesEverySegmentOnce_AndNeverRepeatsBackToBack([Values(0, 1)] int set)
    {
        var difficulty = set == 0 ? GameDifficulty : ManyDifficulty;
        int n = difficulty.Length;
        for (int seed = 0; seed < 1000; seed++)
        {
            var seq = Take(new MapPlanner(difficulty, seed), n * 10);
            for (int r = 0; r < 10; r++)
                CollectionAssert.AreEquivalent(Enumerable.Range(0, n), seq.Skip(r * n).Take(n), $"seed {seed}: {r}번째 바퀴에 빠진 구간이 있음");
            for (int i = 1; i < seq.Count; i++)
                Assert.AreNotEqual(seq[i - 1], seq[i], $"seed {seed}: 같은 구간이 연달아 나옴");
        }
    }

    [Test]
    public void LaterRounds_DoNotPutHardSegmentsBackToBack()
    {
        for (int seed = 0; seed < 1000; seed++)
        {
            var planner = new MapPlanner(ManyDifficulty, seed);
            int n = ManyDifficulty.Length;
            var seq = Take(planner, n * 10);
            for (int i = n + 1; i < seq.Count; i++)
                Assert.IsFalse(planner.Tier(seq[i - 1]) == 2 && planner.Tier(seq[i]) == 2, $"seed {seed}: 어려운 구간이 {i}번째에서 연달아 나옴");
        }
    }

    [Test]
    public void SkipsSegmentsAlreadyOnScreen_AndOrderStillVaries()
    {
        // 게임처럼 화면에 깔린 구간(최근 2개)은 고르지 않는다
        var orders = new HashSet<string>();
        for (int seed = 0; seed < 1000; seed++)
        {
            var seq = Take(new MapPlanner(GameDifficulty, seed), 40, 2);
            Assert.IsFalse(seq.Contains(-1), $"seed {seed}: 고를 구간이 없음");
            for (int i = 2; i < seq.Count; i++)
                Assert.IsFalse(seq[i] == seq[i - 1] || seq[i] == seq[i - 2], $"seed {seed}: 화면에 있는 구간을 또 고름");
            orders.Add(string.Join(",", seq.Skip(4).Take(12)));
        }
        Assert.Greater(orders.Count, 50, "두 번째 바퀴부터 순서가 충분히 다양해야 함(예전에는 같은 4개 순서 반복)");
    }
}
