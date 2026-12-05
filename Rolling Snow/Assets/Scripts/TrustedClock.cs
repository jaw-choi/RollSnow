using System;
using System.Globalization;
using UnityEngine;
using UnityEngine.Networking;

// 폰 시계 조작을 막기 위한 시계.
// - 인터넷이 되면 구글 서버 응답의 시각(Date 헤더, 무료)을 받아 쓰고, 그 뒤로는 기기 가동 시간으로 흐른 시간을 더한다
//   (폰 시계를 바꿔도 영향 없음).
// - 인터넷이 안 되면 폰 시계를 쓰되, 마지막으로 본 시각보다 뒤로 가 있으면 ClockRolledBack=true(출석 막음).
public static class TrustedClock
{
    const string LastSeenKey = "TrustedClock.LastSeenUtcTicks";
    const string TimeUrl = "https://www.google.com/generate_204";
    static readonly TimeSpan Tolerance = TimeSpan.FromMinutes(10);

    static DateTime? serverUtcAtSync;
    static double realtimeAtSync;
    static bool syncing;

    // 테스트에서 기기 시계·가동 시간을 바꿔 넣기 위한 자리
    public static Func<DateTime> DeviceUtcNow = () => DateTime.UtcNow;
    public static Func<double> Realtime = () => Time.realtimeSinceStartupAsDouble;

    public static event Action Synced;

    public static bool HasNetworkTime => serverUtcAtSync.HasValue;

    public static DateTime UtcNow
    {
        get
        {
            if (serverUtcAtSync.HasValue)
                return serverUtcAtSync.Value.AddSeconds(Realtime() - realtimeAtSync);
            var device = DeviceUtcNow();
            if (device > LastSeen + TimeSpan.FromMinutes(1)) LastSeen = device; // 앞으로 간 시각만 기억(1분 단위로 저장)
            return device;
        }
    }

    // 인터넷 시간이 없고, 폰 시계가 마지막으로 본 시각보다 뒤로 가 있음
    public static bool ClockRolledBack => !serverUtcAtSync.HasValue && DeviceUtcNow() < LastSeen - Tolerance;

    static DateTime LastSeen
    {
        get
        {
            string s = PlayerPrefs.GetString(LastSeenKey, "");
            return long.TryParse(s, out long ticks) ? new DateTime(ticks, DateTimeKind.Utc) : DateTime.MinValue;
        }
        set
        {
            PlayerPrefs.SetString(LastSeenKey, value.Ticks.ToString(CultureInfo.InvariantCulture));
            PlayerPrefs.Save();
        }
    }

    public static void ApplyServerTime(DateTime serverUtc)
    {
        serverUtcAtSync = serverUtc;
        realtimeAtSync = Realtime();
        LastSeen = serverUtc; // 서버 시각이 기준. 예전에 시계를 앞으로 돌렸던 기록도 바로잡는다
        Synced?.Invoke();
    }

    // 테스트용: 인터넷 시간을 받기 전 상태로
    public static void ResetForTests(bool keepLastSeen = false)
    {
        serverUtcAtSync = null;
        if (!keepLastSeen) PlayerPrefs.DeleteKey(LastSeenKey);
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Startup()
    {
        Sync();
        // 백그라운드에 있던 동안 가동 시간이 멈추는 기기도 있어, 돌아오면 다시 받는다(받기 전에는 폰 시계 + 되돌리기 감지)
        Application.focusChanged += focused =>
        {
            if (!focused) return;
            serverUtcAtSync = null;
            Sync();
        };
    }

    public static void Sync()
    {
        if (syncing) return;
        syncing = true;
        var request = UnityWebRequest.Head(TimeUrl);
        request.timeout = 5;
        request.SendWebRequest().completed += _ =>
        {
            syncing = false;
            string date = request.GetResponseHeader("Date");
            if (request.result == UnityWebRequest.Result.Success && DateTime.TryParseExact(date, "r",
                    CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out DateTime serverUtc))
                ApplyServerTime(serverUtc);
            request.Dispose();
        };
    }
}
