using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;
using Firebase.Auth;
using Firebase.Firestore;
#if UNITY_ANDROID
using GooglePlayGames;
using GooglePlayGames.BasicApi;
#endif

// 구글(Play 게임즈) 계정 연결과 진행 상황 클라우드 저장.
// - 연결: Play 게임즈 로그인 → 서버 인증 코드 → Firebase 계정에 구글 로그인 방식을 덧붙인다(uid 그대로).
// - 이미 다른 기기에서 쓰던 구글 계정이면 그 계정으로 바꿔 로그인하고, 기기 기록과 클라우드 기록 중 고르게 한다.
// - 연결된 뒤에는 앱을 내릴 때와 메뉴로 돌아올 때 saves/{uid}에 올린다(너무 잦지 않게 간격을 둔다).
// BackendManager와 같은 오브젝트에 붙어 함께 씬을 넘어간다.
public class GoogleAccount : MonoBehaviour
{
    public const string PlayGamesProviderId = "playgames.google.com";
    const string SavesCollection = "saves";
    const float UploadInterval = 30f;

    public static GoogleAccount Instance { get; private set; }

    [SerializeField] SkinCatalog skinCatalog;
    [SerializeField] AchievementCatalog achievementCatalog;

    public event Action StateChanged;
    public bool IsBusy { get; private set; }

    float lastUpload = -999f;
    bool uploadPending;

    // 테스트·에디터용: 서버 인증 코드를 대신 돌려주는 함수(기기에서는 Play 게임즈가 준다)
    public static Func<Action<string>, bool> AuthCodeOverride;

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(this);
            return;
        }
        Instance = this;
        SceneManager.sceneLoaded += HandleSceneLoaded;
    }

    void OnDestroy()
    {
        if (Instance != this) return;
        Instance = null;
        SceneManager.sceneLoaded -= HandleSceneLoaded;
    }

    // Play Console·Firebase 설정(앱 ID, 웹 클라이언트 ID)이 들어가 있어야 버튼을 보여 준다.
    public static bool IsConfigured
    {
        get
        {
            if (AuthCodeOverride != null) return true;
#if UNITY_ANDROID
            var settings = PlayGamesSettings.LoadInstance();
            return settings != null && !string.IsNullOrEmpty(settings.AppId) && !string.IsNullOrEmpty(settings.WebClientId);
#else
            return false;
#endif
        }
    }

    public static bool IsLinked
    {
        get
        {
            var user = FirebaseAuth.DefaultInstance != null ? FirebaseAuth.DefaultInstance.CurrentUser : null;
            if (user == null) return false;
            foreach (var p in user.ProviderData)
                if (p.ProviderId == PlayGamesProviderId) return true;
            return false;
        }
    }

    IEnumerable<string> SkinIds()
    {
        if (skinCatalog == null || skinCatalog.skins == null) return Enumerable.Empty<string>();
        return skinCatalog.skins.Select((s, i) => SkinStorage.GetSkinId(s, i)).Where(id => !string.IsNullOrEmpty(id));
    }

    IEnumerable<string> AchievementIds()
    {
        if (achievementCatalog == null || achievementCatalog.achievements == null) return Enumerable.Empty<string>();
        return achievementCatalog.achievements.Where(a => a != null && !string.IsNullOrEmpty(a.id)).Select(a => a.id);
    }

    public SaveSnapshot CaptureLocal() => SaveSnapshot.Capture(SkinIds(), AchievementIds());

    // ---------- 연결 ----------

    public void Connect()
    {
        if (IsBusy) return;
        StartCoroutine(ConnectRoutine());
    }

    IEnumerator ConnectRoutine()
    {
        var backend = BackendManager.Instance;
        if (backend == null || !backend.IsLoggedIn || backend.Auth == null || backend.Auth.CurrentUser == null)
        {
            AdFeedback.Show(L("서버에 연결 중이에요. 잠시 후 다시 눌러 주세요.", "Still connecting. Please try again shortly."));
            yield break;
        }

        IsBusy = true;
        StateChanged?.Invoke();
        try
        {
            string code = null;
            bool done = false;
            RequestAuthCode(c => { code = c; done = true; });
            yield return new WaitUntil(() => done);
            if (string.IsNullOrEmpty(code))
            {
                AdFeedback.Show(L("구글 로그인을 하지 못했어요.", "Google sign-in failed."));
                yield break;
            }

            var credential = PlayGamesAuthProvider.GetCredential(code);
            var linkTask = backend.Auth.CurrentUser.LinkWithCredentialAsync(credential);
            yield return new WaitUntil(() => linkTask.IsCompleted);

            if (linkTask.Exception == null)
            {
                // 지금 계정에 구글을 붙였다 → 지금 기록을 그대로 클라우드에 올린다
                yield return Upload();
                AdFeedback.Show(L("구글 계정에 연결했어요. 기록이 자동으로 저장돼요.", "Linked to Google. Progress is saved automatically."));
                yield break;
            }

            var updated = FindUpdatedCredential(linkTask.Exception);
            if (updated == null)
            {
                Debug.LogWarning("[GoogleAccount] Link failed: " + linkTask.Exception.GetBaseException().Message);
                AdFeedback.Show(L("연결하지 못했어요. 네트워크를 확인해 주세요.", "Could not link. Check your connection."));
                yield break;
            }

            // 이 구글 계정은 이미 다른 기록(다른 기기 등)에 연결돼 있다 → 그 계정으로 바꿔 로그인
            var local = CaptureLocal();
            var signInTask = backend.Auth.SignInWithCredentialAsync(updated);
            yield return new WaitUntil(() => signInTask.IsCompleted);
            if (signInTask.Exception != null)
            {
                Debug.LogWarning("[GoogleAccount] Sign-in failed: " + signInTask.Exception.GetBaseException().Message);
                AdFeedback.Show(L("구글 계정으로 로그인하지 못했어요.", "Could not sign in with Google."));
                yield break;
            }

            backend.ForgetGuestCredentials(); // 다음 실행부터 이 구글 계정으로 그대로 들어오게

            SaveSnapshot cloud = null;
            yield return Download(s => cloud = s);

            bool useCloud = false;
            if (cloud != null)
            {
                bool chosen = false;
                SaveChoicePopup.Show(local, cloud, pickCloud => { useCloud = pickCloud; chosen = true; });
                yield return new WaitUntil(() => chosen);
            }

            // 최고 점수는 어느 쪽을 골라도 더 높은 값을 남긴다
            if (useCloud)
            {
                cloud.KeepBestHighScore(local);
                ApplySnapshot(cloud);
            }
            else
            {
                if (cloud != null && cloud.HighScore > local.HighScore)
                {
                    PlayerPrefs.SetInt(SaveSnapshot.HighScoreKey, cloud.HighScore);
                    PlayerPrefs.Save();
                }
                yield return Upload();
            }

            yield return backend.RefreshAfterAccountSwitch();
            AdFeedback.Show(useCloud
                ? L("클라우드 기록을 불러왔어요.", "Cloud progress loaded.")
                : L("구글 계정에 연결했어요. 기록이 자동으로 저장돼요.", "Linked to Google. Progress is saved automatically."));
            if (useCloud) SceneManager.LoadScene(SceneManager.GetActiveScene().name); // 화면의 골드·스킨 표시를 새로 그린다
        }
        finally
        {
            IsBusy = false;
            StateChanged?.Invoke();
        }
    }

    static Credential FindUpdatedCredential(AggregateException ex)
    {
        foreach (var inner in ex.Flatten().InnerExceptions)
            if (inner is FirebaseAccountLinkException link && link.UserInfo != null
                && link.UserInfo.UpdatedCredential != null && link.UserInfo.UpdatedCredential.IsValid())
                return link.UserInfo.UpdatedCredential;
        return null;
    }

    void RequestAuthCode(Action<string> done)
    {
        if (AuthCodeOverride != null && AuthCodeOverride(done)) return;
#if UNITY_ANDROID && !UNITY_EDITOR
        PlayGamesPlatform.Activate();
        PlayGamesPlatform.Instance.ManuallyAuthenticate(status =>
        {
            if (status != SignInStatus.Success)
            {
                Debug.LogWarning("[GoogleAccount] Play Games sign-in: " + status);
                done(null);
                return;
            }
            PlayGamesPlatform.Instance.RequestServerSideAccess(false, code => done(code));
        });
#else
        AdFeedback.Show(L("구글 계정 연결은 휴대폰에서만 돼요.", "Google linking works on phones only."));
        done(null);
#endif
    }

    // ---------- 클라우드 저장 ----------

    DocumentReference SaveDoc()
    {
        var backend = BackendManager.Instance;
        var uid = backend != null && backend.Auth != null && backend.Auth.CurrentUser != null ? backend.Auth.CurrentUser.UserId : null;
        if (backend == null || backend.Firestore == null || string.IsNullOrEmpty(uid)) return null;
        return backend.Firestore.Collection(SavesCollection).Document(uid);
    }

    IEnumerator Upload()
    {
        var doc = SaveDoc();
        if (doc == null) yield break;
        lastUpload = Time.realtimeSinceStartup;
        uploadPending = false;
        var task = doc.SetAsync(new Dictionary<string, object>
        {
            { "v", SaveSnapshot.Version },
            { "data", CaptureLocal().ToJson() },
            { "updatedAt", FieldValue.ServerTimestamp },
        });
        yield return new WaitUntil(() => task.IsCompleted);
        if (task.Exception != null)
            Debug.LogWarning("[GoogleAccount] Cloud save failed: " + task.Exception.GetBaseException().Message);
    }

    IEnumerator Download(Action<SaveSnapshot> done)
    {
        var doc = SaveDoc();
        if (doc == null) { done(null); yield break; }
        var task = doc.GetSnapshotAsync(Source.Server);
        yield return new WaitUntil(() => task.IsCompleted);
        if (task.Exception != null || !task.Result.Exists || !task.Result.TryGetValue("data", out string json))
        {
            done(null);
            yield break;
        }
        done(SaveSnapshot.FromJson(json));
    }

    public void ApplySnapshot(SaveSnapshot snapshot)
    {
        snapshot.ApplyToPrefs(SkinIds(), AchievementIds());
        if (GoldSystem.Instance != null) GoldSystem.Instance.ReloadFromSaved();
        if (HeartSystem.Instance != null) HeartSystem.Instance.ReloadFromSaved();
    }

    // 연결된 계정만, 30초에 한 번 이하로 올린다. 앱을 내릴 때는 바로 올린다.
    public void RequestUpload(bool now = false)
    {
        if (!IsLinked || IsBusy) return;
        if (!now && Time.realtimeSinceStartup - lastUpload < UploadInterval)
        {
            uploadPending = true;
            return;
        }
        StartCoroutine(Upload());
    }

    void Update()
    {
        if (uploadPending && Time.realtimeSinceStartup - lastUpload >= UploadInterval)
            RequestUpload();
    }

    void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.name == "01_MainMenu") RequestUpload(); // 한 판 끝내고 메뉴로 돌아왔을 때
    }

    void OnApplicationPause(bool paused)
    {
        if (paused) RequestUpload(now: true);
    }

    static string L(string korean, string english) => LocalizationUtility.Resolve(new LocalizedString { korean = korean, english = english }, korean);
}
