using System;
using System.Collections.Generic;
using UnityEngine;

// 기기에 저장된 진행 상황(PlayerPrefs) 중 클라우드로 옮길 값들을 한 덩어리로 담는다.
// 구글 계정에 연결하면 이 덩어리를 Firestore saves/{uid} 문서에 JSON 하나로 올리고, 다른 기기에서 그대로 내려받는다.
[Serializable]
public class SaveSnapshot
{
    public const int Version = 1;
    public const string PrizeReceiptListKey = "Rank.PrizeApplied.List"; // 주간 보상 영수증 키 목록(키 이름이 날짜마다 달라 따로 모아 둔다)

    static readonly string[] IntKeys =
    {
        "GoldSystem.Gold", "HeartSystem.Hearts", "HighScore", "Tutorial.TapToTurn.Done", "Reward.SkinCount",
    };
    static readonly string[] StringKeys =
    {
        "HeartSystem.LastTimestamp", SkinStorage.DefaultEquippedKey, AttendanceService.OwnedSkinsKey,
        AttendanceService.AttendanceKey, PrizeReceiptListKey,
    };

    [Serializable] public struct IntEntry { public string key; public int value; }
    [Serializable] public struct StringEntry { public string key; public string value; }

    public int v = Version;
    public List<IntEntry> ints = new List<IntEntry>();
    public List<StringEntry> strings = new List<StringEntry>();

    // 저장 대상 키 전체. 스킨·업적 키는 id마다 따로 있어 목록(카탈로그)에서 만든다.
    public static List<string> IntKeysFor(IEnumerable<string> skinIds, IEnumerable<string> achievementIds, IEnumerable<string> receiptKeys)
    {
        var keys = new List<string>(IntKeys);
        if (skinIds != null)
            foreach (var id in skinIds) keys.Add(SkinStorage.DefaultUnlockPrefix + id);
        if (achievementIds != null)
            foreach (var id in achievementIds)
            {
                keys.Add(AchievementStorage.DefaultCompletedPrefix + id);
                keys.Add(AchievementStorage.DefaultClaimedPrefix + id);
            }
        if (receiptKeys != null) keys.AddRange(receiptKeys);
        return keys;
    }

    public static List<string> ReceiptKeys(string list)
    {
        var keys = new List<string>();
        if (string.IsNullOrEmpty(list)) return keys;
        foreach (var k in list.Split('\n'))
            if (!string.IsNullOrEmpty(k)) keys.Add(k);
        return keys;
    }

    public static void RememberReceipt(string receiptKey)
    {
        var keys = ReceiptKeys(PlayerPrefs.GetString(PrizeReceiptListKey, string.Empty));
        if (keys.Contains(receiptKey)) return;
        keys.Add(receiptKey);
        PlayerPrefs.SetString(PrizeReceiptListKey, string.Join("\n", keys));
    }

    public static SaveSnapshot Capture(IEnumerable<string> skinIds, IEnumerable<string> achievementIds)
    {
        var snap = new SaveSnapshot();
        var receipts = ReceiptKeys(PlayerPrefs.GetString(PrizeReceiptListKey, string.Empty));
        foreach (var key in IntKeysFor(skinIds, achievementIds, receipts))
            if (PlayerPrefs.HasKey(key)) snap.ints.Add(new IntEntry { key = key, value = PlayerPrefs.GetInt(key) });
        foreach (var key in StringKeys)
            if (PlayerPrefs.HasKey(key)) snap.strings.Add(new StringEntry { key = key, value = PlayerPrefs.GetString(key) });
        return snap;
    }

    // 이 기기의 값을 스냅샷 내용으로 바꾼다. 스냅샷에 없는 키는 지워서 "처음 상태"로 맞춘다.
    public void ApplyToPrefs(IEnumerable<string> skinIds, IEnumerable<string> achievementIds)
    {
        var receipts = ReceiptKeys(PlayerPrefs.GetString(PrizeReceiptListKey, string.Empty));
        receipts.AddRange(ReceiptKeys(GetString(PrizeReceiptListKey)));
        foreach (var key in IntKeysFor(skinIds, achievementIds, receipts)) PlayerPrefs.DeleteKey(key);
        foreach (var key in StringKeys) PlayerPrefs.DeleteKey(key);
        foreach (var e in ints) PlayerPrefs.SetInt(e.key, e.value);
        foreach (var e in strings) PlayerPrefs.SetString(e.key, e.value);
        PlayerPrefs.Save();
    }

    public const string HighScoreKey = "HighScore";

    // 최고 점수는 고르지 않고 두 기록 중 높은 쪽을 남긴다. 고른 기록(chosen)에 반영한다.
    public void KeepBestHighScore(SaveSnapshot other)
    {
        int best = Mathf.Max(HighScore, other != null ? other.HighScore : 0);
        if (best <= 0) return;
        ints.RemoveAll(e => e.key == HighScoreKey);
        ints.Add(new IntEntry { key = HighScoreKey, value = best });
    }

    public int GetInt(string key, int fallback = 0)
    {
        foreach (var e in ints) if (e.key == key) return e.value;
        return fallback;
    }

    public string GetString(string key)
    {
        foreach (var e in strings) if (e.key == key) return e.value;
        return string.Empty;
    }

    // 고르기 창에 보여 줄 요약
    public int Gold => GetInt("GoldSystem.Gold");
    public int HighScore => GetInt(HighScoreKey);
    public int UnlockedSkins
    {
        get
        {
            int n = 0;
            foreach (var e in ints) if (e.key.StartsWith(SkinStorage.DefaultUnlockPrefix) && e.value > 0) n++;
            return n;
        }
    }
    public int CompletedAchievements
    {
        get
        {
            int n = 0;
            foreach (var e in ints) if (e.key.StartsWith(AchievementStorage.DefaultCompletedPrefix) && e.value > 0) n++;
            return n;
        }
    }

    public string ToJson() => JsonUtility.ToJson(this);

    public static SaveSnapshot FromJson(string json)
    {
        if (string.IsNullOrEmpty(json)) return null;
        try
        {
            var snap = JsonUtility.FromJson<SaveSnapshot>(json);
            if (snap == null || snap.v > Version) return null; // 더 새 버전 앱이 쓴 저장은 건드리지 않는다
            if (snap.ints == null) snap.ints = new List<IntEntry>();
            if (snap.strings == null) snap.strings = new List<StringEntry>();
            return snap;
        }
        catch (Exception ex)
        {
            Debug.LogWarning("[SaveSnapshot] Bad cloud save: " + ex.Message);
            return null;
        }
    }
}
