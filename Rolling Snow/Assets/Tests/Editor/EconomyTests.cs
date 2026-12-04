using System;
using NUnit.Framework;
using UnityEngine;

// 재화(골드)와 하트 회복 로직의 EditMode 테스트.
// 실제 PlayerPrefs 키를 쓰므로 테스트 전 값을 백업하고 끝나면 되돌린다.
public class EconomyTests
{
    const string GoldKey = "GoldSystem.Gold";
    const string HeartsKey = "HeartSystem.Hearts";
    const string TimestampKey = "HeartSystem.LastTimestamp";
    const int RecoverySeconds = 10 * 60; // HeartSystem 기본값 10분
    const int MaxHearts = 5;

    string savedGold, savedHearts, savedTimestamp;
    GameObject go;

    [SetUp]
    public void SetUp()
    {
        savedGold = Backup(GoldKey);
        savedHearts = Backup(HeartsKey);
        savedTimestamp = Backup(TimestampKey);
        PlayerPrefs.DeleteKey(GoldKey);
        PlayerPrefs.DeleteKey(HeartsKey);
        PlayerPrefs.DeleteKey(TimestampKey);
        go = new GameObject("EconomyTests");
    }

    [TearDown]
    public void TearDown()
    {
        UnityEngine.Object.DestroyImmediate(go);
        Restore(GoldKey, savedGold, isInt: true);
        Restore(HeartsKey, savedHearts, isInt: true);
        Restore(TimestampKey, savedTimestamp, isInt: false);
        PlayerPrefs.Save();
    }

    // ---------- Gold ----------

    [Test]
    public void Gold_StartsAtZero_WhenNothingSaved()
    {
        Assert.AreEqual(0, go.AddComponent<GoldSystem>().GetGold());
    }

    [Test]
    public void Gold_AddGold_IsPersisted()
    {
        go.AddComponent<GoldSystem>().AddGold(120);
        Assert.AreEqual(120, PlayerPrefs.GetInt(GoldKey));
    }

    [Test]
    public void Gold_AddGold_IgnoresZeroAndNegative()
    {
        var gold = go.AddComponent<GoldSystem>();
        gold.AddGold(50);
        gold.AddGold(0);
        gold.AddGold(-30);
        Assert.AreEqual(50, gold.GetGold());
    }

    [Test]
    public void Gold_TrySpend_FailsWithoutChange_WhenInsufficient()
    {
        var gold = go.AddComponent<GoldSystem>();
        gold.AddGold(10);
        Assert.IsFalse(gold.TrySpendGold(11));
        Assert.AreEqual(10, gold.GetGold());
    }

    [Test]
    public void Gold_TrySpend_Deducts_WhenEnough()
    {
        var gold = go.AddComponent<GoldSystem>();
        gold.AddGold(10);
        Assert.IsTrue(gold.TrySpendGold(10));
        Assert.AreEqual(0, gold.GetGold());
    }

    [Test]
    public void Gold_IsClampedToMax()
    {
        var gold = go.AddComponent<GoldSystem>();
        gold.SetGold(int.MaxValue);
        Assert.AreEqual(999999, gold.GetGold());
    }

    [Test]
    public void Gold_LoadsSavedValue()
    {
        PlayerPrefs.SetInt(GoldKey, 777);
        Assert.AreEqual(777, go.AddComponent<GoldSystem>().GetGold());
    }

    // ---------- Hearts ----------

    [Test]
    public void Hearts_StartFull_WhenNothingSaved()
    {
        var status = go.AddComponent<HeartSystem>().GetStatus();
        Assert.AreEqual(MaxHearts, status.Current);
        Assert.IsTrue(status.IsFull);
    }

    [Test]
    public void Hearts_Consume_RemovesOne()
    {
        var hearts = go.AddComponent<HeartSystem>();
        Assert.IsTrue(hearts.TryConsumeHeart());
        Assert.AreEqual(MaxHearts - 1, hearts.GetStatus().Current);
    }

    [Test]
    public void Hearts_Consume_Fails_WhenEmpty()
    {
        SaveHearts(0, NowSeconds());
        Assert.IsFalse(go.AddComponent<HeartSystem>().TryConsumeHeart());
    }

    [Test]
    public void Hearts_RecoverOnePerInterval_AfterRestart()
    {
        // 2개 남은 상태에서 25분 경과 → 2개 회복, 다음 회복까지 약 5분
        SaveHearts(2, NowSeconds() - (RecoverySeconds * 2 + RecoverySeconds / 2));
        var status = go.AddComponent<HeartSystem>().GetStatus();
        Assert.AreEqual(4, status.Current);
        Assert.That(status.SecondsToNext, Is.InRange(RecoverySeconds / 2 - 5, RecoverySeconds / 2 + 5));
    }

    [Test]
    public void Hearts_RecoveryIsCappedAtMax()
    {
        SaveHearts(1, NowSeconds() - RecoverySeconds * 100);
        var status = go.AddComponent<HeartSystem>().GetStatus();
        Assert.AreEqual(MaxHearts, status.Current);
        Assert.IsTrue(status.IsFull);
    }

    [Test]
    public void Hearts_TimestampInFuture_GivesNoHearts()
    {
        // 기기 시계를 미래로 돌렸다가 되돌린 경우: 회복 없음
        SaveHearts(1, NowSeconds() + 3600);
        Assert.AreEqual(1, go.AddComponent<HeartSystem>().GetStatus().Current);
    }

    [Test]
    public void Hearts_Grant_CanExceedMax_AsExtra()
    {
        var hearts = go.AddComponent<HeartSystem>();
        hearts.GrantHearts(2);
        var status = hearts.GetStatus();
        Assert.AreEqual(MaxHearts + 2, status.Current);
        Assert.AreEqual(2, status.Extra);
    }

    // ---------- helpers ----------

    static long NowSeconds() => DateTimeOffset.UtcNow.ToUnixTimeSeconds();

    static void SaveHearts(int hearts, long timestamp)
    {
        PlayerPrefs.SetInt(HeartsKey, hearts);
        PlayerPrefs.SetString(TimestampKey, timestamp.ToString());
    }

    static string Backup(string key)
    {
        if (!PlayerPrefs.HasKey(key)) return null;
        string s = PlayerPrefs.GetString(key, null);
        return string.IsNullOrEmpty(s) ? PlayerPrefs.GetInt(key).ToString() : s;
    }

    static void Restore(string key, string value, bool isInt)
    {
        if (value == null) { PlayerPrefs.DeleteKey(key); return; }
        if (isInt) PlayerPrefs.SetInt(key, int.Parse(value));
        else PlayerPrefs.SetString(key, value);
    }
}
