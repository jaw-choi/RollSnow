using System;
using NUnit.Framework;
using UnityEngine;

public class WeeklyRankPolicyTests
{
    [Test]
    public void MondayMidnightKorea_SwitchesWeek()
    {
        var boundary = new DateTime(2026, 12, 6, 15, 0, 0, DateTimeKind.Utc);
        Assert.AreEqual("20261130", WeeklyRankPolicy.GetWeekKey(boundary.AddTicks(-1)));
        Assert.AreEqual("20261207", WeeklyRankPolicy.GetWeekKey(boundary));
        Assert.AreEqual(boundary.AddDays(7), WeeklyRankPolicy.GetWeekEndUtc(boundary));
        Assert.AreEqual("20261130", WeeklyRankPolicy.GetPreviousWeekKey("20261207"));
    }

    [Test]
    public void WeekBest_DoesNotCarryLifetimeOrPreviousWeekScore()
    {
        string saved = WeeklyRankPolicy.EncodeWeekBest("20261130", 900);
        Assert.AreEqual(900, WeeklyRankPolicy.DecodeWeekBest(saved, "20261130"));
        Assert.AreEqual(0, WeeklyRankPolicy.DecodeWeekBest(saved, "20261207"));
        Assert.AreEqual(0, WeeklyRankPolicy.DecodeWeekBest("bad", "20261207"));
    }

    [Test]
    public void PrizeRotation_MatchesServer()
    {
        Assert.AreEqual("honey", WeeklyRankPolicy.GetPrizeSkinId("20260105"));
        Assert.AreEqual("mintchocolate", WeeklyRankPolicy.GetPrizeSkinId("20260112"));
        Assert.AreEqual("mintchocolate", WeeklyRankPolicy.GetPrizeSkinId("20251229"));
    }

    [Test]
    public void RecoveredReceipt_AddsGoldOnlyOnce()
    {
        const string key = "Test.WeeklyReceipt";
        var gold = GoldSystem.GetOrCreate();
        int original = gold.GetGold();
        PlayerPrefs.DeleteKey(key);
        try
        {
            gold.SetGold(0);
            Assert.IsTrue(gold.ApplyRankPrizeOnce(key, 500, ""));
            Assert.IsFalse(gold.ApplyRankPrizeOnce(key, 500, ""));
            Assert.AreEqual(500, gold.GetGold());
        }
        finally { PlayerPrefs.DeleteKey(key); gold.SetGold(original); }
    }
}
