using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Firebase.Auth;
using Firebase.Firestore;

public class BackendRank
{
    private static BackendRank _instance = null;

    public static BackendRank Instance
    {
        get
        {
            if (_instance == null)
            {
                _instance = new BackendRank();
            }

            return _instance;
        }
    }

    public struct RankEntry
    {
        public int Rank;
        public string Nickname;
        public int Score;
        public string GamerInDate;
        public int Index;
        public string UserId;
    }

    // 서버에서 정산한 주간 1위 및 실제 보상 수령 기록.
    [Serializable]
    public class WeekWinner
    {
        public string weekKey;
        public string uid;
        public string nickname;
        public int score;
        public bool claimed;
        public string prizeSkin;
        public string rewardSkin;
        public int rewardGold;
    }

    private const string DefaultRankUuid = "019beecc-63cc-7bc4-84c8-bdb15f588a51";
    public string RankUuid { get; set; } = DefaultRankUuid;

    const int DefaultLimit = 50;

    List<RankEntry> cachedEntries = new List<RankEntry>();
    float cachedAt;
    string cachedDateKey = string.Empty;
    int cachedLimit;
    bool hasListCache;

    const string LastSubmittedPrefKey = "Rank.Weekly.LastSubmitted";

    // 점수 제출을 Cloud Function(submitScore)으로 보낼지. 함수 배포 전에는 false로 둔다. (firebase/README.md 참고)
    public static bool UseSubmitScoreFunction = true;
    const string SubmitScoreFunctionName = "submitScore";

    string LocalWeekBestKey => "Rank.WeekBest." + (BackendManager.Instance != null ? BackendManager.Instance.UserId : "guest");

    public int GetLocalWeekBest() => WeeklyRankPolicy.DecodeWeekBest(PlayerPrefs.GetString(LocalWeekBestKey, ""), GetWeekKey());

    public void RecordLocalRunScore(int score)
    {
        PlayerPrefs.SetString(LocalWeekBestKey, WeeklyRankPolicy.EncodeWeekBest(GetWeekKey(), Mathf.Max(score, GetLocalWeekBest())));
        PlayerPrefs.Save();
    }

    public void InvalidateRankListCache()
    {
        hasListCache = false;
    }

    // force: 닉네임 변경처럼 점수가 같아도 랭킹 항목을 다시 써야 할 때 true.
    public IEnumerator RankInsert(int score, bool force = false)
    {
        if (!TryGetBackend(out FirebaseAuth auth, out FirebaseFirestore firestore))
        {
            Debug.LogWarning("Rank insert skipped: Firebase is not initialized.");
            yield break;
        }

        var user = auth.CurrentUser;
        if (user == null)
        {
            Debug.LogError("Rank insert failed: not logged in.");
            yield break;
        }

        string dateKey = GetWeekKey();
        score = Mathf.Max(score, GetLocalWeekBest());
        if (score <= 0) yield break;
        int alreadySubmitted = RankSubmitPolicy.DecodeSubmitted(
            PlayerPrefs.GetString(LastSubmittedPrefKey, string.Empty), user.UserId, dateKey);
        if (!RankSubmitPolicy.ShouldSubmit(score, alreadySubmitted, force))
            yield break;

        yield return BackendGameData.Instance.EnsureUserDocument();

        string nickname = BackendManager.Instance != null ? BackendManager.Instance.Nickname : string.Empty;

        Exception error;
        if (UseSubmitScoreFunction)
        {
            var functions = BackendManager.Instance != null ? BackendManager.Instance.Functions : null;
            if (functions == null)
            {
                Debug.LogWarning("Rank insert skipped: Functions is not initialized.");
                yield break;
            }

            var payload = new Dictionary<string, object>
            {
                { "leaderboardId", RankUuid },
                { "weekKey", dateKey },
                { "score", score },
                { "nickname", nickname ?? string.Empty }
            };
            var callTask = functions.GetHttpsCallable(SubmitScoreFunctionName).CallAsync(payload);
            yield return new WaitUntil(() => callTask.IsCompleted);
            error = callTask.Exception;
        }
        else
        {
            // 랭킹 항목과 사용자 문서를 한 번의 원자적 쓰기로 묶는다(예전: 쓰기 2번, 중간 실패 시 불일치).
            var entryRef = GetEntriesCollection(firestore, dateKey).Document(user.UserId);
            var entryData = new Dictionary<string, object>
            {
                { "uid", user.UserId },
                { "nickname", nickname ?? string.Empty },
                { "score", score },
                { "weekKey", dateKey },
                { "updatedAt", FieldValue.ServerTimestamp }
            };

            var batch = firestore.StartBatch();
            batch.Set(entryRef, entryData, SetOptions.MergeAll);
            // 사용자 문서의 score는 역대 최고점으로 유지한다(주간 점수로 덮어쓰지 않게).
            BackendGameData.Instance.AddScoreUpdate(batch, firestore, user.UserId, Mathf.Max(score, PlayerPrefs.GetInt("HighScore", 0)));
            var commitTask = batch.CommitAsync();
            yield return new WaitUntil(() => commitTask.IsCompleted);
            error = commitTask.Exception;
        }

        if (error != null)
        {
            Debug.LogError("Rank update failed: " + error.GetBaseException().Message);
            yield break;
        }

        PlayerPrefs.SetString(LastSubmittedPrefKey, RankSubmitPolicy.EncodeSubmitted(user.UserId, dateKey, score));
        PlayerPrefs.Save();
        BackendGameData.Instance.SetLocalScore(Mathf.Max(score, PlayerPrefs.GetInt("HighScore", 0)));
        InvalidateRankListCache();

        if (RankingPanelUI.Instance != null && RankingPanelUI.Instance.IsVisible())
            RankingPanelUI.Instance.RefreshRankings();
    }

    public IEnumerator FetchRankList(Action<bool, List<RankEntry>> onComplete, int limit = DefaultLimit)
    {
        if (onComplete == null)
            yield break;

        var entries = new List<RankEntry>();
        if (!TryGetBackend(out FirebaseAuth _, out FirebaseFirestore firestore))
        {
            Debug.LogWarning("Rank list fetch skipped: Firebase is not initialized.");
            onComplete(false, entries);
            yield break;
        }

        string dateKey = GetWeekKey();
        limit = Mathf.Max(1, limit);
        if (RankSubmitPolicy.IsListCacheFresh(Time.realtimeSinceStartup, cachedAt, cachedDateKey, dateKey,
                                              cachedLimit, limit, hasListCache))
        {
            int count = Mathf.Min(limit, cachedEntries.Count);
            onComplete(true, cachedEntries.GetRange(0, count));
            yield break;
        }

        var query = GetEntriesCollection(firestore, dateKey).OrderByDescending("score").Limit(limit);
        var task = query.GetSnapshotAsync(Source.Server);
        yield return new WaitUntil(() => task.IsCompleted);

        if (task.Exception != null)
        {
            Debug.LogWarning("Rank list server fetch failed. Fallback to default source: " + task.Exception.GetBaseException().Message);
            task = query.GetSnapshotAsync();
            yield return new WaitUntil(() => task.IsCompleted);
            if (task.Exception != null)
            {
                Debug.LogError("Rank list fetch failed: " + task.Exception.GetBaseException().Message);
                onComplete(false, entries);
                yield break;
            }
        }

        int index = 0;
        var snapshot = task.Result;
        if (snapshot != null)
        {
            foreach (var doc in snapshot.Documents)
            {
                index++;
                string nickname = ReadString(doc, "nickname");
                int score = ReadInt(doc, "score");
                string uidField = ReadString(doc, "uid");
                string uid = !string.IsNullOrEmpty(uidField) ? uidField : doc.Id;

                entries.Add(new RankEntry
                {
                    Rank = index,
                    Nickname = nickname,
                    Score = score,
                    GamerInDate = uid,
                    Index = index - 1,
                    UserId = uid
                });
            }
        }

        cachedEntries = entries;
        cachedAt = Time.realtimeSinceStartup;
        cachedDateKey = dateKey;
        cachedLimit = limit;
        hasListCache = true;
        onComplete(true, new List<RankEntry>(entries));
    }

    public bool TryGetRankList(out List<RankEntry> entries)
    {
        entries = new List<RankEntry>(cachedEntries);
        return entries.Count > 0;
    }

    public bool TryGetMyRank(out RankEntry entry)
    {
        var auth = BackendManager.Instance != null && BackendManager.Instance.IsInitialized
            ? BackendManager.Instance.Auth
            : null;

        entry = FindMyEntry(cachedEntries,
            auth != null && auth.CurrentUser != null ? auth.CurrentUser.UserId : string.Empty,
            BackendManager.Instance != null ? BackendManager.Instance.Nickname : string.Empty);

        return entry.Rank > 0;
    }

    public RankEntry FindMyEntry(List<RankEntry> entries, string userId, string nickname)
    {
        if (entries != null)
        {
            for (int i = 0; i < entries.Count; i++)
            {
                var entry = entries[i];
                if (!string.IsNullOrEmpty(userId) && entry.UserId == userId)
                    return entry;
                if (!string.IsNullOrEmpty(nickname) && entry.Nickname == nickname)
                    return entry;
            }
        }

        return new RankEntry
        {
            Rank = 0,
            Nickname = nickname ?? string.Empty,
            Score = 0,
            GamerInDate = userId ?? string.Empty,
            Index = -1,
            UserId = userId ?? string.Empty
        };
    }

    static int ReadInt(DocumentSnapshot doc, string key)
    {
        if (doc == null || !doc.ContainsField(key))
            return 0;

        try
        {
            object raw = doc.GetValue<object>(key);
            if (raw is long l)
                return (int)l;
            if (raw is int i)
                return i;
            if (raw is double d)
                return Mathf.RoundToInt((float)d);
            if (raw is string s && int.TryParse(s, out int value))
                return value;
        }
        catch { }

        return 0;
    }

    static string ReadString(DocumentSnapshot doc, string key)
    {
        if (doc == null || !doc.ContainsField(key))
            return string.Empty;

        try
        {
            return doc.GetValue<string>(key) ?? string.Empty;
        }
        catch
        {
            return string.Empty;
        }
    }

    static string GetWeekKey()
    {
        return WeeklyRankPolicy.GetWeekKey(DateTime.UtcNow);
    }

    static bool TryGetBackend(out FirebaseAuth auth, out FirebaseFirestore firestore)
    {
        var manager = BackendManager.Instance;
        if (manager != null && manager.IsInitialized)
        {
            auth = manager.Auth;
            firestore = manager.Firestore;
            if (auth != null && firestore != null)
                return true;
        }

        auth = null;
        firestore = null;
        return false;
    }

    CollectionReference GetEntriesCollection(FirebaseFirestore firestore, string dateKey)
    {
        return firestore.Collection("leaderboards")
            .Document(RankUuid)
            .Collection("weekly")
            .Document(dateKey)
            .Collection("entries");
    }
}
