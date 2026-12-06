using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

// 클라우드 저장 덩어리: 기기 값 담기 → JSON → 다른 기기에 그대로 풀기
public class SaveSnapshotTests
{
    static readonly string[] Skins = { "honey", "blacksesame" };
    static readonly string[] Achievements = { "distance_100" };
    static readonly string[] Keys =
    {
        "GoldSystem.Gold", "HighScore", "HeartSystem.Hearts", "HeartSystem.LastTimestamp", "Skin.Equipped",
        "Skin.Unlocked.honey", "Skin.Unlocked.blacksesame", "Achievement.Completed.distance_100",
        "Achievement.Claimed.distance_100", "Rank.PrizeApplied.List", "Rank.PrizeApplied.test.week1",
        "Tutorial.TapToTurn.Done", "Reward.SkinCount", "OWNED_SKINS", "ATTENDANCE_DATA",
    };
    readonly Dictionary<string, (bool has, int i, string s)> backup = new Dictionary<string, (bool, int, string)>();

    [SetUp]
    public void Backup()
    {
        backup.Clear();
        foreach (var k in Keys) backup[k] = (PlayerPrefs.HasKey(k), PlayerPrefs.GetInt(k, 0), PlayerPrefs.GetString(k, ""));
        foreach (var k in Keys) PlayerPrefs.DeleteKey(k);
    }

    [TearDown]
    public void Restore()
    {
        foreach (var k in Keys) PlayerPrefs.DeleteKey(k);
        foreach (var e in backup)
        {
            if (!e.Value.has) continue;
            if (e.Value.s != "") PlayerPrefs.SetString(e.Key, e.Value.s);
            else PlayerPrefs.SetInt(e.Key, e.Value.i);
        }
        PlayerPrefs.Save();
    }

    [Test]
    public void CaptureJsonApply_RestoresProgressOnAnotherDevice()
    {
        PlayerPrefs.SetInt("GoldSystem.Gold", 5400);
        PlayerPrefs.SetInt("HighScore", 8820);
        PlayerPrefs.SetString("Skin.Equipped", "honey");
        PlayerPrefs.SetInt("Skin.Unlocked.honey", 1);
        PlayerPrefs.SetInt("Achievement.Completed.distance_100", 1);
        PlayerPrefs.SetString("ATTENDANCE_DATA", "{\"day\":3,\"last\":\"2026-12-05\"}");
        PlayerPrefs.SetInt("Rank.PrizeApplied.test.week1", 1);
        SaveSnapshot.RememberReceipt("Rank.PrizeApplied.test.week1");

        string json = SaveSnapshot.Capture(Skins, Achievements).ToJson();

        // 다른 기기: 새로 시작한 상태 + 거기서만 있던 값
        foreach (var k in Keys) PlayerPrefs.DeleteKey(k);
        PlayerPrefs.SetInt("GoldSystem.Gold", 12);
        PlayerPrefs.SetInt("Skin.Unlocked.blacksesame", 1);

        var cloud = SaveSnapshot.FromJson(json);
        Assert.AreEqual(5400, cloud.Gold);
        Assert.AreEqual(1, cloud.UnlockedSkins);
        Assert.AreEqual(1, cloud.CompletedAchievements);
        cloud.ApplyToPrefs(Skins, Achievements);

        Assert.AreEqual(5400, PlayerPrefs.GetInt("GoldSystem.Gold"));
        Assert.AreEqual(8820, PlayerPrefs.GetInt("HighScore"));
        Assert.AreEqual("honey", PlayerPrefs.GetString("Skin.Equipped"));
        Assert.AreEqual(1, PlayerPrefs.GetInt("Skin.Unlocked.honey"));
        Assert.IsFalse(PlayerPrefs.HasKey("Skin.Unlocked.blacksesame"), "고른 기록에 없는 값은 지워져야 함");
        Assert.AreEqual("{\"day\":3,\"last\":\"2026-12-05\"}", PlayerPrefs.GetString("ATTENDANCE_DATA"));
        Assert.AreEqual(1, PlayerPrefs.GetInt("Rank.PrizeApplied.test.week1"), "주간 보상 영수증도 옮겨져야 두 번 받지 않음");
    }

    [Test]
    public void FromJson_RejectsGarbageAndNewerVersions()
    {
        Assert.IsNull(SaveSnapshot.FromJson(""));
        Assert.IsNull(SaveSnapshot.FromJson("not json"));
        Assert.IsNull(SaveSnapshot.FromJson("{\"v\":99,\"ints\":[]}"));
        Assert.IsNotNull(SaveSnapshot.FromJson("{\"v\":1}"));
    }

    [Test]
    public void RememberReceipt_DoesNotDuplicate()
    {
        SaveSnapshot.RememberReceipt("Rank.PrizeApplied.test.week1");
        SaveSnapshot.RememberReceipt("Rank.PrizeApplied.test.week1");
        Assert.AreEqual(1, SaveSnapshot.ReceiptKeys(PlayerPrefs.GetString("Rank.PrizeApplied.List")).Count);
    }
}
