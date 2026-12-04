using System;

// 랭킹 기록·조회 횟수를 줄이기 위한 판단 로직. Firebase에 의존하지 않아 EditMode 테스트로 검증한다.
public static class RankSubmitPolicy
{
    public const float RankListCacheSeconds = 300f; // 비용 최소화: 랭킹 목록 읽기(문서 50개)를 5분에 한 번으로
    public const int NotSubmitted = -1;

    // 같은 날 이미 같거나 높은 점수를 올렸으면 다시 쓰지 않는다. 닉네임 변경처럼 강제할 때만 예외.
    public static bool ShouldSubmit(int score, int alreadySubmitted, bool force)
    {
        return force || score > alreadySubmitted;
    }

    // "uid|yyyyMMdd|score" 형식으로 마지막 제출을 한 줄에 저장한다(날짜마다 키가 쌓이지 않게).
    public static string EncodeSubmitted(string uid, string dateKey, int score)
    {
        return $"{uid}|{dateKey}|{score}";
    }

    public static int DecodeSubmitted(string raw, string uid, string dateKey)
    {
        if (string.IsNullOrEmpty(raw))
            return NotSubmitted;

        var parts = raw.Split('|');
        if (parts.Length != 3 || parts[0] != uid || parts[1] != dateKey)
            return NotSubmitted;

        return int.TryParse(parts[2], out int score) ? score : NotSubmitted;
    }

    public static bool IsListCacheFresh(float now, float cachedAt, string cachedDateKey, string dateKey,
                                        int cachedLimit, int requestedLimit, bool hasCache)
    {
        return hasCache
               && cachedDateKey == dateKey
               && requestedLimit <= cachedLimit
               && now - cachedAt >= 0f
               && now - cachedAt < RankListCacheSeconds;
    }

    // 한국은 서머타임이 없어 UTC+9 고정. TimeZoneInfo는 모바일에서 ID가 달라 예외가 나므로 쓰지 않는다.
    public static string GetKoreaDateKey(DateTime utcNow)
    {
        return utcNow.AddHours(9).ToString("yyyyMMdd");
    }
}
