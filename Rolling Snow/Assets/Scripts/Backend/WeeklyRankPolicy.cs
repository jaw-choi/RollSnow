using System;
using System.Collections.Generic;
using System.Globalization;

// 주간 랭킹 규칙. Firebase·Unity에 의존하지 않아 EditMode 테스트로 검증한다.
// - 한 주: 한국 시간 월요일 00:00 ~ 다음 월요일 00:00. 주 이름(weekKey)은 그 주 월요일 날짜 "yyyyMMdd".
// - 점수: 그 주에 플레이한 판 중 최고 점수.
// - 1위 상품: 주마다 스킨이 번갈아 바뀌고, 이미 가진 스킨이면 골드로 대신 준다(서버 수령 기록으로 중복 지급 방지).
public static class WeeklyRankPolicy
{
    public const int PrizeGold = 500;
    public const int HistoryWeeks = 4;
    static readonly string[] PrizeSkins = { "honey", "mintchocolate" };
    static readonly DateTime FirstMonday = new DateTime(2026, 1, 5); // 상품 순서 기준(월요일)

    // 한국은 서머타임이 없어 UTC+9 고정
    static DateTime ToKorea(DateTime utc) => utc.AddHours(9);

    public static DateTime GetWeekStartKorea(DateTime utcNow)
    {
        var kst = ToKorea(utcNow).Date;
        int sinceMonday = ((int)kst.DayOfWeek + 6) % 7;
        return kst.AddDays(-sinceMonday);
    }

    public static string GetWeekKey(DateTime utcNow) => GetWeekStartKorea(utcNow).ToString("yyyyMMdd");

    public static DateTime ParseWeekKey(string weekKey) =>
        DateTime.ParseExact(weekKey, "yyyyMMdd", CultureInfo.InvariantCulture);

    public static string GetPreviousWeekKey(string weekKey, int weeksBack = 1) =>
        ParseWeekKey(weekKey).AddDays(-7 * weeksBack).ToString("yyyyMMdd");

    // 이번 주가 끝나는(정산되는) 순간, UTC
    public static DateTime GetWeekEndUtc(DateTime utcNow) => GetWeekStartKorea(utcNow).AddDays(7).AddHours(-9);

    public static string GetPrizeSkinId(string weekKey)
    {
        int weeks = (int)Math.Floor((ParseWeekKey(weekKey) - FirstMonday).TotalDays / 7.0);
        int i = ((weeks % PrizeSkins.Length) + PrizeSkins.Length) % PrizeSkins.Length;
        return PrizeSkins[i];
    }

    public static string GetSkinName(string skinId, bool korean)
    {
        switch (skinId)
        {
            case "honey": return korean ? "꿀 스킨" : "Honey skin";
            case "mintchocolate": return korean ? "민트초코 스킨" : "Mint Choco skin";
            case "blacksesame": return korean ? "흑임자 스킨" : "Black Sesame skin";
            default: return skinId;
        }
    }

    // "12/7(월) 00:00" / "Mon 12/7 00:00"
    public static string FormatSettleTime(DateTime utcNow, bool korean)
    {
        var end = ToKorea(GetWeekEndUtc(utcNow));
        return korean ? $"{end.Month}/{end.Day}(월) 00:00" : $"Mon {end.Month}/{end.Day} 00:00";
    }

    // "2일 3시간" / "3시간 12분" / "12분"
    public static string FormatRemaining(TimeSpan left, bool korean)
    {
        if (left < TimeSpan.Zero) left = TimeSpan.Zero;
        if (left.TotalDays >= 1)
            return korean ? $"{(int)left.TotalDays}일 {left.Hours}시간" : $"{(int)left.TotalDays}d {left.Hours}h";
        if (left.TotalHours >= 1)
            return korean ? $"{left.Hours}시간 {left.Minutes}분" : $"{left.Hours}h {left.Minutes}m";
        int minutes = Math.Max(1, (int)Math.Ceiling(left.TotalMinutes));
        return korean ? $"{minutes}분" : $"{minutes}m";
    }

    // "12/1~12/7"
    public static string FormatWeekRange(string weekKey)
    {
        var start = ParseWeekKey(weekKey);
        var end = start.AddDays(6);
        return $"{start.Month}/{start.Day}~{end.Month}/{end.Day}";
    }

    // 이번 주 최고 점수를 "weekKey|score" 한 줄로 저장한다(주마다 키가 쌓이지 않게).
    public static int DecodeWeekBest(string raw, string weekKey)
    {
        if (string.IsNullOrEmpty(raw)) return 0;
        var parts = raw.Split('|');
        if (parts.Length != 2 || parts[0] != weekKey) return 0;
        return int.TryParse(parts[1], out int score) ? Math.Max(0, score) : 0;
    }

    public static string EncodeWeekBest(string weekKey, int score) => $"{weekKey}|{score}";

    // 받은 주 목록: "20261123,20261130" (최근 것만 남김)
    public static bool IsClaimed(string claimedList, string weekKey) =>
        !string.IsNullOrEmpty(claimedList) && Array.IndexOf(claimedList.Split(','), weekKey) >= 0;

    public static string AddClaimed(string claimedList, string weekKey)
    {
        var list = new List<string>(string.IsNullOrEmpty(claimedList) ? new string[0] : claimedList.Split(','));
        if (!list.Contains(weekKey)) list.Add(weekKey);
        while (list.Count > HistoryWeeks * 2) list.RemoveAt(0);
        return string.Join(",", list);
    }

    // 상품 결정: 스킨이 없으면 스킨, 있으면 골드
    public static void DecidePrize(string weekKey, bool alreadyOwned, out string skinId, out int gold)
    {
        string prizeSkin = GetPrizeSkinId(weekKey);
        skinId = alreadyOwned ? null : prizeSkin;
        gold = alreadyOwned ? PrizeGold : 0;
    }
}
