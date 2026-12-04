using System;
using NUnit.Framework;

public class RankSubmitPolicyTests
{
    [Test]
    public void Submit_WhenNothingSubmittedToday_EvenZero()
    {
        Assert.IsTrue(RankSubmitPolicy.ShouldSubmit(0, RankSubmitPolicy.NotSubmitted, false));
    }

    [Test]
    public void Skip_WhenSameOrLowerAlreadySubmitted()
    {
        Assert.IsFalse(RankSubmitPolicy.ShouldSubmit(100, 100, false));
        Assert.IsFalse(RankSubmitPolicy.ShouldSubmit(90, 100, false));
    }

    [Test]
    public void Submit_WhenHigher_OrForced()
    {
        Assert.IsTrue(RankSubmitPolicy.ShouldSubmit(101, 100, false));
        Assert.IsTrue(RankSubmitPolicy.ShouldSubmit(50, 100, true));
    }

    [Test]
    public void Submitted_RoundTrips_ForSameUserAndDay()
    {
        string raw = RankSubmitPolicy.EncodeSubmitted("uid1", "20261204", 345);
        Assert.AreEqual(345, RankSubmitPolicy.DecodeSubmitted(raw, "uid1", "20261204"));
    }

    [Test]
    public void Submitted_IsIgnored_ForOtherDayOrUserOrGarbage()
    {
        string raw = RankSubmitPolicy.EncodeSubmitted("uid1", "20261204", 345);
        Assert.AreEqual(RankSubmitPolicy.NotSubmitted, RankSubmitPolicy.DecodeSubmitted(raw, "uid1", "20261205"));
        Assert.AreEqual(RankSubmitPolicy.NotSubmitted, RankSubmitPolicy.DecodeSubmitted(raw, "uid2", "20261204"));
        Assert.AreEqual(RankSubmitPolicy.NotSubmitted, RankSubmitPolicy.DecodeSubmitted("garbage", "uid1", "20261204"));
        Assert.AreEqual(RankSubmitPolicy.NotSubmitted, RankSubmitPolicy.DecodeSubmitted(null, "uid1", "20261204"));
    }

    [Test]
    public void ListCache_FreshWithin60Seconds_SameDay()
    {
        Assert.IsTrue(RankSubmitPolicy.IsListCacheFresh(130f, 100f, "20261204", "20261204", 50, 50, true));
    }

    [Test]
    public void ListCache_Stale_WhenExpiredOrNewDayOrBiggerRequestOrEmpty()
    {
        Assert.IsFalse(RankSubmitPolicy.IsListCacheFresh(161f, 100f, "20261204", "20261204", 50, 50, true));
        Assert.IsFalse(RankSubmitPolicy.IsListCacheFresh(110f, 100f, "20261204", "20261205", 50, 50, true));
        Assert.IsFalse(RankSubmitPolicy.IsListCacheFresh(110f, 100f, "20261204", "20261204", 10, 50, true));
        Assert.IsFalse(RankSubmitPolicy.IsListCacheFresh(110f, 100f, "20261204", "20261204", 50, 50, false));
    }

    [Test]
    public void KoreaDateKey_RollsOverAt15UTC()
    {
        Assert.AreEqual("20261204", RankSubmitPolicy.GetKoreaDateKey(new DateTime(2026, 12, 4, 14, 59, 0, DateTimeKind.Utc)));
        Assert.AreEqual("20261205", RankSubmitPolicy.GetKoreaDateKey(new DateTime(2026, 12, 4, 15, 0, 0, DateTimeKind.Utc)));
    }
}
