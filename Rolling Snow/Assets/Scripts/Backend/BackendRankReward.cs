using UnityEngine;
using System;
using System.Collections;
using System.Collections.Generic;
using Firebase.Functions;

public class BackendRankReward
{
    public const string DefaultFunctionName = "WeeklyRankReward";
    [Serializable]
    public struct RewardStatus
    {
        public bool IsSuccess, IsClaimable, IsClaimed;
        public int RewardGold, RemainingSeconds;
        public string WinnerNickname, RewardDate, Message, PrizeSkin;
        public List<BackendRank.WeekWinner> Winners;
    }
    public struct ClaimResult
    {
        public bool IsSuccess;
        public int RewardGold;
        public string WinnerNickname, RewardDate, Message, RewardSkin;
    }
    [Serializable]
    public class StatusCache
    {
        public string uid, dateKey;
        public long expiresAtUtcTicks;
        public RewardStatus status;
    }
    public static bool IsCacheUsable(StatusCache cache, string uid, string dateKey, DateTime utcNow) =>
        cache != null && !string.IsNullOrEmpty(uid) && cache.uid == uid && cache.dateKey == dateKey
        && !cache.status.IsClaimable && utcNow.Ticks < cache.expiresAtUtcTicks;
    public static StatusCache MakeCache(RewardStatus status, string uid, string dateKey, DateTime utcNow) =>
        new StatusCache { uid = uid, dateKey = dateKey, status = status,
            expiresAtUtcTicks = utcNow.AddSeconds(status.RemainingSeconds > 0 ? Math.Min(status.RemainingSeconds, 86400) : 600).Ticks };
    public static void ClearStatusCache() { }
    public string FunctionName { get; set; } = DefaultFunctionName;
    public string FunctionKey { get; set; } = string.Empty;
    string pendingWeek, pendingSkin;

    public IEnumerator TryGetStatus(Action<bool, RewardStatus> onComplete)
    {
        var status = new RewardStatus { Winners = new List<BackendRank.WeekWinner>() };
        var functions = GetFunctions();
        if (functions == null) { onComplete?.Invoke(false, status); yield break; }
        var task = functions.GetHttpsCallable(DefaultFunctionName).CallAsync(new Dictionary<string, object>
        { { "action", "status" }, { "leaderboardId", BackendRank.Instance.RankUuid } });
        yield return new WaitUntil(() => task.IsCompleted);
        if (task.Exception != null) { status.Message = "ServiceUnavailable"; onComplete?.Invoke(false, status); yield break; }
        var root = GetRootData(task.Result.Data);
        status.IsSuccess = ReadBool(root, "success");
        status.IsClaimable = ReadBool(root, "claimable");
        status.IsClaimed = ReadBool(root, "claimed");
        status.RewardDate = ReadString(root, "weekKey");
        status.PrizeSkin = ReadString(root, "prizeSkin");
        status.RemainingSeconds = ReadInt(root, "remainingSeconds");
        pendingWeek = status.RewardDate;
        pendingSkin = status.PrizeSkin;
        if (root.TryGetValue("winners", out object raw) && raw is System.Collections.IEnumerable rows)
            foreach (object row in rows)
            {
                var d = GetRootData(row);
                status.Winners.Add(new BackendRank.WeekWinner { weekKey = ReadString(d, "weekKey"), uid = ReadString(d, "uid"),
                    nickname = ReadString(d, "nickname"), score = ReadInt(d, "score"), claimed = ReadBool(d, "claimed"),
                    prizeSkin = ReadString(d, "prizeSkin"), rewardSkin = ReadString(d, "rewardSkin"), rewardGold = ReadInt(d, "rewardGold") });
            }
        onComplete?.Invoke(status.IsSuccess, status);
    }

    public IEnumerator TryClaim(Action<bool, ClaimResult> onComplete)
    {
        var result = new ClaimResult();
        var functions = GetFunctions();
        if (functions == null || string.IsNullOrEmpty(pendingWeek)) { onComplete?.Invoke(false, result); yield break; }
        string requestedWeek = pendingWeek;
        bool owned = SkinStorage.IsUnlocked(pendingSkin, string.Empty, SkinStorage.DefaultUnlockPrefix);
        var task = functions.GetHttpsCallable(DefaultFunctionName).CallAsync(new Dictionary<string, object>
        { { "action", "claim" }, { "leaderboardId", BackendRank.Instance.RankUuid }, { "weekKey", requestedWeek }, { "preferGold", owned } });
        yield return new WaitUntil(() => task.IsCompleted);
        if (task.Exception != null) { onComplete?.Invoke(false, result); yield break; }
        var root = GetRootData(task.Result.Data);
        result.IsSuccess = ReadBool(root, "success") && ReadBool(root, "claimed") && ReadString(root, "weekKey") == requestedWeek;
        result.RewardDate = requestedWeek;
        result.RewardGold = ReadInt(root, "rewardGold");
        result.RewardSkin = ReadString(root, "rewardSkin");
        result.WinnerNickname = ReadString(root, "nickname");
        onComplete?.Invoke(result.IsSuccess, result);
    }
    static FirebaseFunctions GetFunctions()
    {
        var manager = BackendManager.Instance;
        if (manager != null && manager.IsInitialized)
            return manager.Functions;

        return null;
    }

    static IDictionary<string, object> GetRootData(object data)
    {
        var result = new Dictionary<string, object>();
        // Firebase Unity 13.7 converts callable maps to Dictionary<object, object>,
        // including nested winner records. Accept its non-generic IDictionary contract.
        if (data is System.Collections.IDictionary map)
        {
            foreach (System.Collections.DictionaryEntry entry in map)
                if (entry.Key is string key) result[key] = entry.Value;
        }
        if (result.TryGetValue("data", out object nested) && nested is System.Collections.IDictionary)
            return GetRootData(nested);
        return result;
    }

    static bool ReadBool(IDictionary<string, object> data, params string[] keys)
    {
        if (data == null || keys == null)
            return false;

        for (int i = 0; i < keys.Length; i++)
        {
            if (TryReadBool(data, keys[i], out bool value))
                return value;
        }

        return false;
    }

    static bool TryReadBool(IDictionary<string, object> data, string key, out bool value)
    {
        value = false;
        if (data == null || string.IsNullOrEmpty(key))
            return false;

        if (!data.TryGetValue(key, out object raw) || raw == null)
            return false;

        if (raw is bool b)
        {
            value = b;
            return true;
        }

        if (bool.TryParse(raw.ToString(), out bool parsed))
        {
            value = parsed;
            return true;
        }

        return false;
    }

    static int ReadInt(IDictionary<string, object> data, params string[] keys)
    {
        if (data == null || keys == null)
            return 0;

        for (int i = 0; i < keys.Length; i++)
        {
            if (TryReadInt(data, keys[i], out int value))
                return value;
        }

        return 0;
    }

    static bool TryReadInt(IDictionary<string, object> data, string key, out int value)
    {
        value = 0;
        if (data == null || string.IsNullOrEmpty(key))
            return false;

        if (!data.TryGetValue(key, out object raw) || raw == null)
            return false;

        if (raw is long l)
        {
            value = (int)l;
            return true;
        }

        if (raw is int i)
        {
            value = i;
            return true;
        }

        if (raw is double d)
        {
            value = Mathf.RoundToInt((float)d);
            return true;
        }

        if (int.TryParse(raw.ToString(), out int parsed))
        {
            value = parsed;
            return true;
        }

        return false;
    }

    static string ReadString(IDictionary<string, object> data, params string[] keys)
    {
        if (data == null || keys == null)
            return string.Empty;

        for (int i = 0; i < keys.Length; i++)
        {
            string value = ReadString(data, keys[i]);
            if (!string.IsNullOrEmpty(value))
                return value;
        }

        return string.Empty;
    }

    static string ReadString(IDictionary<string, object> data, string key)
    {
        if (data == null || string.IsNullOrEmpty(key))
            return string.Empty;

        if (!data.TryGetValue(key, out object raw) || raw == null)
            return string.Empty;

        return raw.ToString();
    }
}
