using System;
using System.Globalization;
using UnityEngine;
public enum AdRewardPlacement { Heart, Gold }
public static class AdRewardCooldown
{
    public static string Key(AdRewardPlacement placement) => "Ads.CooldownUntil." + placement;
    static double Now => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() / 1000d;
    public static double Remaining(AdRewardPlacement placement) => Remaining(placement, Now);
    public static double Remaining(AdRewardPlacement placement, double now) =>
        double.TryParse(PlayerPrefs.GetString(Key(placement), ""), NumberStyles.Float, CultureInfo.InvariantCulture, out double until)
            ? Math.Max(0, until - now) : 0;
    public static void Start(AdRewardPlacement placement, float seconds) => Start(placement, seconds, Now);
    public static void Start(AdRewardPlacement placement, float seconds, double now)
    {
        PlayerPrefs.SetString(Key(placement), (now + Math.Max(0, seconds)).ToString("R", CultureInfo.InvariantCulture));
        PlayerPrefs.Save();
    }
}
