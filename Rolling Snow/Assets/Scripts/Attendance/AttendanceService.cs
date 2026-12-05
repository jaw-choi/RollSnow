using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

public class AttendanceService
{
    public const string AttendanceKey = "ATTENDANCE_DATA";
    public const string OwnedSkinsKey = "OWNED_SKINS";
    public const string DefaultDay7SkinId = "blacksesame";
    public const string DefaultSkinUnlockPrefix = "Skin.Unlocked.";
    public const int CycleLength = 30;
    const int ScheduleVersion = 2;

    [Serializable]
    public class AttendanceData
    {
        public string lastClaimDate;
        public int streak;
        public int cycleIndex;
        public int scheduleVersion;
    }

    [Serializable]
    private class OwnedSkinsData
    {
        public string[] skins = new string[0];
    }

    public struct ClaimResult
    {
        public bool success;
        public int dayIndex;
        public int hearts;
        public int gold;
        public string skinId;
        public bool usedGoldInsteadOfSkin;
    }

    private AttendanceData data;
    private HashSet<string> ownedSkins;
    readonly Func<DateTime> kstNow;
    readonly bool usesTrustedClock;

    public string Day7SkinId { get; set; } = DefaultDay7SkinId;
    public string SkinUnlockPrefix { get; set; } = DefaultSkinUnlockPrefix;

    public AttendanceService(string day7SkinId = null, Func<DateTime> kstNow = null)
    {
        usesTrustedClock = kstNow == null;
        this.kstNow = kstNow ?? GetKstNow;
        if (!string.IsNullOrEmpty(day7SkinId))
            Day7SkinId = day7SkinId;
        Load();
    }

    public AttendanceData Data => data;

    public void Load()
    {
        data = LoadData();
        ownedSkins = LoadOwnedSkins();
    }

    public void Save()
    {
        SaveData();
        SaveOwnedSkins();
    }

    public bool HasClaimedToday()
    {
        string today = Today;
        return !string.IsNullOrEmpty(data.lastClaimDate) && data.lastClaimDate == today;
    }

    // 폰 시계를 뒤로 돌린 상태(인터넷 시간 없음)면 출석을 막는다
    public bool ClockRolledBack => usesTrustedClock && TrustedClock.ClockRolledBack;

    public bool IsClaimableToday()
    {
        if (ClockRolledBack) return false;
        return !TryParseDate(data.lastClaimDate, out DateTime last) || last < kstNow().Date;
    }

    public int GetCurrentCycleIndex()
    {
        if (WasStreakBroken) return 0;
        return Mathf.Clamp(data.cycleIndex, 0, CycleLength - 1);
    }

    public int GetPreviousClaimIndex()
    {
        return (GetCurrentCycleIndex() + CycleLength - 1) % CycleLength;
    }

    public int GetClaimedCountInCycle()
    {
        int claimed = GetCurrentCycleIndex();
        if (HasClaimedToday() && claimed == 0)
            claimed = CycleLength;
        return Mathf.Clamp(claimed, 0, CycleLength);
    }

    string Today => kstNow().ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
    public bool WasStreakBroken => data.streak > 0 && TryParseDate(data.lastClaimDate, out DateTime last)
        && (kstNow().Date - last).TotalDays > 1;

    public struct Reward
    {
        public int gold, hearts;
        public bool skin;
    }

    public static Reward GetRewardForDay(int dayIndex)
    {
        int day = Mathf.Clamp(dayIndex + 1, 1, CycleLength);
        var reward = new Reward { gold = day * 5 };
        switch (day)
        {
            case 7: reward.gold = 100; reward.hearts = 1; break;
            case 14: reward.gold = 200; reward.hearts = 2; break;
            case 21: reward.gold = 350; reward.hearts = 3; break;
            case 28: reward.gold = 500; reward.hearts = 4; break;
            case 30: reward.gold = 750; reward.hearts = 5; reward.skin = true; break;
        }
        return reward;
    }

    public string GetRewardDisplayForDay(int dayIndex)
    {
        var reward = GetRewardForDay(dayIndex);
        bool korean = LocalizationUtility.GetCurrentLanguage() == GameLanguage.Korean;
        string text = $"{reward.gold}G";
        if (reward.hearts > 0) text += korean ? $"\n하트 +{reward.hearts}" : $"\n{reward.hearts} hearts";
        if (reward.skin) text += korean ? "\n+ 스킨" : "\n+ skin";
        return text;
    }

    public ClaimResult TryClaimToday()
    {
        var result = new ClaimResult
        {
            success = false,
            dayIndex = GetCurrentCycleIndex(),
            hearts = 0,
            gold = 0,
            skinId = string.Empty,
            usedGoldInsteadOfSkin = false
        };

        if (!IsClaimableToday())
            return result;

        string today = Today;
        bool isConsecutive = IsYesterday(data.lastClaimDate, today);

        if (!isConsecutive)
        {
            data.streak = 1;
            data.cycleIndex = 0;
        }
        else
        {
            data.streak = Mathf.Max(1, data.streak + 1);
        }

        int rewardIndex = GetCurrentCycleIndex();
        result.dayIndex = rewardIndex;

        var reward = GetRewardForDay(rewardIndex);
        result.gold = reward.gold;
        result.hearts = reward.hearts;
        if (reward.skin && !string.IsNullOrEmpty(Day7SkinId))
        {
            if (HasSkin(Day7SkinId))
            {
                result.gold += 200;
                result.usedGoldInsteadOfSkin = true;
            }
            else result.skinId = Day7SkinId;
        }

        if (result.hearts > 0)
            AddHearts(result.hearts);
        if (result.gold > 0)
            AddGold(result.gold);
        if (!string.IsNullOrEmpty(result.skinId))
            UnlockSkin(result.skinId);

        data.lastClaimDate = today;
        data.cycleIndex = (data.cycleIndex + 1) % CycleLength;
        SaveData();

        result.success = true;
        return result;
    }

    AttendanceData LoadData()
    {
        if (PlayerPrefs.HasKey(AttendanceKey))
        {
            string json = PlayerPrefs.GetString(AttendanceKey, string.Empty);
            if (!string.IsNullOrEmpty(json))
            {
                var loaded = JsonUtility.FromJson<AttendanceData>(json);
                if (loaded != null)
                {
                    loaded.streak = Mathf.Max(0, loaded.streak);
                    if (loaded.scheduleVersion < ScheduleVersion)
                        loaded.cycleIndex = loaded.streak % CycleLength;
                    loaded.scheduleVersion = ScheduleVersion;
                    loaded.cycleIndex = Mathf.Clamp(loaded.cycleIndex, 0, CycleLength - 1);
                    if (loaded.lastClaimDate == null)
                        loaded.lastClaimDate = string.Empty;
                    return loaded;
                }
            }
        }

        return new AttendanceData
        {
            lastClaimDate = string.Empty,
            streak = 0,
            cycleIndex = 0,
            scheduleVersion = ScheduleVersion
        };
    }

    void SaveData()
    {
        if (data == null)
            return;

        string json = JsonUtility.ToJson(data);
        PlayerPrefs.SetString(AttendanceKey, json);
        PlayerPrefs.Save();
    }

    HashSet<string> LoadOwnedSkins()
    {
        if (!PlayerPrefs.HasKey(OwnedSkinsKey))
            return new HashSet<string>();

        string json = PlayerPrefs.GetString(OwnedSkinsKey, string.Empty);
        if (string.IsNullOrEmpty(json))
            return new HashSet<string>();

        var loaded = JsonUtility.FromJson<OwnedSkinsData>(json);
        if (loaded == null || loaded.skins == null)
            return new HashSet<string>();

        return new HashSet<string>(loaded.skins);
    }

    void SaveOwnedSkins()
    {
        if (ownedSkins == null)
            return;

        var data = new OwnedSkinsData
        {
            skins = new List<string>(ownedSkins).ToArray()
        };

        string json = JsonUtility.ToJson(data);
        PlayerPrefs.SetString(OwnedSkinsKey, json);
        PlayerPrefs.Save();
    }

    public static string GetTodayKstString()
    {
        return GetKstNow().ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
    }

    public static DateTime GetKstNow()
    {
        DateTime utc = TrustedClock.UtcNow; // 인터넷 시간 우선(폰 시계 조작 방지)
        try
        {
            var tz = TimeZoneInfo.FindSystemTimeZoneById("Korea Standard Time");
            return TimeZoneInfo.ConvertTimeFromUtc(utc, tz);
        }
        catch
        {
            return utc + TimeSpan.FromHours(9);
        }
    }

    static bool IsYesterday(string lastDateString, string todayString)
    {
        if (!TryParseDate(lastDateString, out DateTime lastDate))
            return false;
        if (!TryParseDate(todayString, out DateTime todayDate))
            return false;

        return lastDate.AddDays(1) == todayDate;
    }

    static bool TryParseDate(string dateString, out DateTime date)
    {
        return DateTime.TryParseExact(
            dateString,
            "yyyy-MM-dd",
            CultureInfo.InvariantCulture,
            DateTimeStyles.None,
            out date);
    }

    // Stub hooks for reward application.
    public virtual void AddGold(int amount)
    {
        var gold = GoldSystem.GetOrCreate();
        if (gold != null)
            gold.AddGold(amount);
    }

    public virtual void AddHearts(int amount)
    {
        var hearts = HeartSystem.GetOrCreate();
        if (hearts != null)
            hearts.GrantHearts(amount);
    }

    public virtual bool HasSkin(string skinId)
    {
        if (string.IsNullOrEmpty(skinId))
            return false;

        if (SkinStorage.IsUnlocked(skinId, string.Empty, SkinUnlockPrefix))
            return true;

        if (ownedSkins == null)
            ownedSkins = LoadOwnedSkins();

        return ownedSkins.Contains(skinId);
    }

    public virtual void UnlockSkin(string skinId)
    {
        if (string.IsNullOrEmpty(skinId))
            return;

        SkinStorage.Unlock(skinId, SkinUnlockPrefix);

        if (ownedSkins == null)
            ownedSkins = LoadOwnedSkins();

        if (ownedSkins.Add(skinId))
            SaveOwnedSkins();
    }
}
