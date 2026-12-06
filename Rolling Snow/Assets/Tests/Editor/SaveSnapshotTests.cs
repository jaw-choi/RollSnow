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

    // 최고 점수는 고르지 않고 높은 쪽이 남는다(2026-12-06 요청)
    [Test]
    public void KeepBestHighScore_KeepsHigherScoreWhicheverSideIsChosen()
    {
        var device = new SaveSnapshot();
        device.ints.Add(new SaveSnapshot.IntEntry { key = "HighScore", value = 9000 });
        device.ints.Add(new SaveSnapshot.IntEntry { key = "GoldSystem.Gold", value = 10 });
        var cloud = new SaveSnapshot();
        cloud.ints.Add(new SaveSnapshot.IntEntry { key = "HighScore", value = 1200 });
        cloud.ints.Add(new SaveSnapshot.IntEntry { key = "GoldSystem.Gold", value = 5400 });

        cloud.KeepBestHighScore(device);
        Assert.AreEqual(9000, cloud.HighScore, "클라우드를 골라도 기기의 더 높은 점수가 남아야 함");
        Assert.AreEqual(5400, cloud.Gold, "점수 말고 다른 값은 고른 쪽 그대로");
        Assert.AreEqual(1, cloud.ints.FindAll(e => e.key == "HighScore").Count);

        var low = new SaveSnapshot();
        low.ints.Add(new SaveSnapshot.IntEntry { key = "HighScore", value = 50 });
        cloud.KeepBestHighScore(low);
        Assert.AreEqual(9000, cloud.HighScore, "낮은 쪽으로 내려가면 안 됨");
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
