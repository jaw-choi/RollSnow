using System;
using NUnit.Framework;

public class RankRewardCacheTests
{
    static readonly DateTime Now = new DateTime(2026, 12, 4, 0, 0, 0, DateTimeKind.Utc);

    static BackendRankReward.RewardStatus Status(bool claimable, int remaining)
    {
        return new BackendRankReward.RewardStatus { IsSuccess = true, IsClaimable = claimable, RemainingSeconds = remaining };
    }

    [Test]
    public void Cache_Usable_UntilReset_ForSameUserAndDay()
    {
        var c = BackendRankReward.MakeCache(Status(false, 3600), "u1", "20261204", Now);
        Assert.IsTrue(BackendRankReward.IsCacheUsable(c, "u1", "20261204", Now.AddMinutes(59)));
        Assert.IsFalse(BackendRankReward.IsCacheUsable(c, "u1", "20261204", Now.AddMinutes(61)));
    }

    [Test]
    public void Cache_NotUsable_ForOtherUserOrDayOrClaimable()
    {
        var c = BackendRankReward.MakeCache(Status(false, 3600), "u1", "20261204", Now);
        Assert.IsFalse(BackendRankReward.IsCacheUsable(c, "u2", "20261204", Now));
        Assert.IsFalse(BackendRankReward.IsCacheUsable(c, "u1", "20261205", Now));
        Assert.IsFalse(BackendRankReward.IsCacheUsable(c, null, "20261204", Now));
        var claimable = BackendRankReward.MakeCache(Status(true, 3600), "u1", "20261204", Now);
        Assert.IsFalse(BackendRankReward.IsCacheUsable(claimable, "u1", "20261204", Now));
    }

    [Test]
    public void Cache_UsesFallback_WhenServerGivesNoResetTime()
    {
        var c = BackendRankReward.MakeCache(Status(false, 0), "u1", "20261204", Now);
        Assert.IsTrue(BackendRankReward.IsCacheUsable(c, "u1", "20261204", Now.AddMinutes(9)));
        Assert.IsFalse(BackendRankReward.IsCacheUsable(c, "u1", "20261204", Now.AddMinutes(11)));
    }
}
