using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

// AWS 유저 데이터 수집 클라이언트 (aws/analytics 참고).
// Resources/AnalyticsConfig 에셋에 endpoint가 비어 있으면 아무것도 보내지 않는다(기본값: 꺼짐).
// 비용 최소화: 이벤트는 기기에 모아 두었다가 앱이 백그라운드로 갈 때나 100개가 쌓였을 때만 보낸다(대개 세션당 요청 1번).
// 보내지 못한 이벤트는 파일로 저장해 다음 실행 때 보낸다.
public class AnalyticsClient : MonoBehaviour
{
    public static AnalyticsClient Instance { get; private set; }

    const int FlushCount = 100;
    const float FlushIntervalSeconds = 600f; // 앱을 오래 켜 둘 때를 위한 안전장치
    const int MaxQueue = 500;
    const int MaxBatch = 100;
    const int MaxRetries = 3;

    readonly List<string> queue = new List<string>();
    AnalyticsConfig config;
    string sessionId;
    string userHash;
    float nextFlushTime;
    bool sending;
    int failedAttempts;

    public bool Enabled => config != null && !string.IsNullOrEmpty(config.endpoint);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Bootstrap()
    {
        var cfg = Resources.Load<AnalyticsConfig>("AnalyticsConfig");
        if (cfg == null || string.IsNullOrEmpty(cfg.endpoint))
            return;

        var go = new GameObject("AnalyticsClient");
        DontDestroyOnLoad(go);
        var client = go.AddComponent<AnalyticsClient>();
        client.config = cfg;
        Instance = client;
        client.sessionId = Guid.NewGuid().ToString("N");
        client.userHash = Hash(SystemInfo.deviceUniqueIdentifier);
        client.nextFlushTime = Time.realtimeSinceStartup + FlushIntervalSeconds;
        client.LoadSavedQueue();
        Track("session_start", "lang", Application.systemLanguage.ToString());
    }

    // 사용 예: AnalyticsClient.Track("run_end", "score", 120, "seconds", 35.2f)
    // 꺼져 있으면 아무 일도 하지 않으므로 호출하는 쪽에서 확인할 필요 없음.
    public static void Track(string eventName, params object[] keyValues)
    {
        var client = Instance;
        if (client == null || !client.Enabled)
            return;
        client.Enqueue(eventName, keyValues);
    }

    void Enqueue(string eventName, object[] keyValues)
    {
        var sb = new StringBuilder(160);
        sb.Append("{\"name\":").Append(Quote(eventName));
        sb.Append(",\"ts\":").Append(DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
        sb.Append(",\"session\":").Append(Quote(sessionId));
        sb.Append(",\"user\":").Append(Quote(userHash));
        sb.Append(",\"ver\":").Append(Quote(Application.version));
        sb.Append(",\"platform\":").Append(Quote(Application.platform.ToString()));
        sb.Append(",\"props\":{");
        for (int i = 0; i + 1 < keyValues.Length; i += 2)
        {
            if (i > 0) sb.Append(',');
            sb.Append(Quote(keyValues[i]?.ToString() ?? "")).Append(':').Append(ToJsonValue(keyValues[i + 1]));
        }
        sb.Append("}}");

        if (queue.Count >= MaxQueue)
            queue.RemoveAt(0);
        queue.Add(sb.ToString());

        if (queue.Count >= FlushCount)
            Flush();
    }

    void Update()
    {
        if (Time.realtimeSinceStartup >= nextFlushTime)
            Flush();
    }

    void OnApplicationPause(bool paused)
    {
        if (!paused)
            return;
        SaveQueue();
        Flush();
    }

    void OnApplicationQuit()
    {
        SaveQueue();
    }

    static string QueuePath => Path.Combine(Application.persistentDataPath, "analytics_queue.txt");

    void SaveQueue()
    {
        try
        {
            if (queue.Count == 0) File.Delete(QueuePath);
            else File.WriteAllLines(QueuePath, queue);
        }
        catch (Exception) { }
    }

    void LoadSavedQueue()
    {
        try
        {
            if (!File.Exists(QueuePath)) return;
            foreach (var line in File.ReadAllLines(QueuePath))
                if (line.Length > 0 && queue.Count < MaxQueue) queue.Add(line);
            File.Delete(QueuePath);
        }
        catch (Exception) { }
    }

    void Flush()
    {
        nextFlushTime = Time.realtimeSinceStartup + FlushIntervalSeconds;
        if (sending || queue.Count == 0)
            return;
        StartCoroutine(Send());
    }

    IEnumerator Send()
    {
        sending = true;
        int count = Mathf.Min(MaxBatch, queue.Count);
        string body = "{\"events\":[" + string.Join(",", queue.GetRange(0, count)) + "]}";

        using (var req = new UnityWebRequest(config.endpoint, UnityWebRequest.kHttpVerbPOST))
        {
            req.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(body));
            req.downloadHandler = new DownloadHandlerBuffer();
            req.SetRequestHeader("Content-Type", "application/json");
            req.SetRequestHeader("x-api-key", config.apiKey ?? string.Empty);
            req.timeout = 10;
            yield return req.SendWebRequest();

            bool ok = req.result == UnityWebRequest.Result.Success;
            // 4xx(형식 오류 등)는 다시 보내도 실패하므로 버린다. 네트워크 오류·5xx는 재시도.
            bool permanent = req.responseCode >= 400 && req.responseCode < 500;
            if (ok || permanent || ++failedAttempts >= MaxRetries)
            {
                queue.RemoveRange(0, Mathf.Min(count, queue.Count));
                failedAttempts = 0;
                SaveQueue(); // 이미 보낸 이벤트가 다음 실행 때 중복 전송되지 않도록 저장본 갱신
            }
        }
        sending = false;
    }

    static string ToJsonValue(object v)
    {
        switch (v)
        {
            case null: return "null";
            case bool b: return b ? "true" : "false";
            case int i: return i.ToString(CultureInfo.InvariantCulture);
            case long l: return l.ToString(CultureInfo.InvariantCulture);
            case float f: return float.IsFinite(f) ? f.ToString("0.###", CultureInfo.InvariantCulture) : "null";
            case double d: return double.IsFinite(d) ? d.ToString("0.###", CultureInfo.InvariantCulture) : "null";
            default: return Quote(v.ToString());
        }
    }

    public static string Quote(string s)
    {
        if (s == null) return "\"\"";
        var sb = new StringBuilder(s.Length + 2);
        sb.Append('"');
        foreach (char c in s)
        {
            switch (c)
            {
                case '"': sb.Append("\\\""); break;
                case '\\': sb.Append("\\\\"); break;
                case '\n': sb.Append("\\n"); break;
                case '\r': sb.Append("\\r"); break;
                case '\t': sb.Append("\\t"); break;
                default:
                    if (c < 0x20) sb.Append("\\u").Append(((int)c).ToString("x4"));
                    else sb.Append(c);
                    break;
            }
        }
        return sb.Append('"').ToString();
    }

    // 기기 ID는 원문을 보내지 않고 해시만 보낸다.
    static string Hash(string s)
    {
        using (var sha = SHA256.Create())
        {
            var bytes = sha.ComputeHash(Encoding.UTF8.GetBytes("rollsnow:" + (s ?? "")));
            var sb = new StringBuilder(32);
            for (int i = 0; i < 16; i++) sb.Append(bytes[i].ToString("x2"));
            return sb.ToString();
        }
    }
}
