using System;
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

using Firebase;
using Firebase.AppCheck;
using Firebase.Auth;
using Firebase.Firestore;
using Firebase.Functions;

public class BackendManager : MonoBehaviour
{
    const string LogTag = "[BackendManager]";

    // 릴리스 빌드에서는 호출과 문자열 생성 자체가 빠진다. 경고·에러는 그대로 Debug.LogWarning/LogError 사용.
    [System.Diagnostics.Conditional("UNITY_EDITOR"), System.Diagnostics.Conditional("DEVELOPMENT_BUILD")]
    static void Log(string message) => Debug.Log(message);

    public static BackendManager Instance { get; private set; }

    [Header("Auto Login")]
    [SerializeField] private bool autoLoginOnStart = true;
    [SerializeField] private bool forceEnableIfDisabledAtRuntime = true;
    [SerializeField] private bool persistBetweenScenes = true;
    [SerializeField] private string idPrefKey = "Backend.CustomId";
    [SerializeField] private string pwPrefKey = "Backend.CustomPw";
    [SerializeField] private string nicknamePrefKey = "Backend.Nickname";
    [SerializeField] private string functionSignatureKey = "c2110ff1-f8e6-11f0-b5b6-e5df1ba1698210893";
    [SerializeField] private int signupRetryCount = 3;
    [SerializeField] private float signupRetryDelay = 0.2f;

    public bool IsInitialized { get; private set; }
    public bool IsLoggedIn { get; private set; }
    public string UserId { get; private set; }
    public string Nickname { get; private set; }
    public bool HasNickname => !string.IsNullOrEmpty(Nickname);

    public event Action LoginCompleted;
    public event Action<string> NicknameChanged;

    public string FunctionSignatureKey => functionSignatureKey;

    public FirebaseAuth Auth { get; private set; }
    public FirebaseFirestore Firestore { get; private set; }
    public FirebaseFunctions Functions { get; private set; }

    static bool pendingAutoOpenRanking;
    static bool pendingRequireNickname;
    bool isHookedToGameManager;

    static string Mask(string value, int keep = 8)
    {
        if (string.IsNullOrEmpty(value))
            return "(empty)";

        if (value.Length <= keep)
            return value;

        return value.Substring(0, keep) + "...";
    }

    static string PrefState(string key)
    {
        bool hasKey = PlayerPrefs.HasKey(key);
        string value = PlayerPrefs.GetString(key, string.Empty);
        return $"{key}: hasKey={hasKey}, value={Mask(value)}";
    }

    void Awake()
    {
        Log($"{LogTag} Awake. object={name}, enabled={enabled}, activeInHierarchy={gameObject.activeInHierarchy}");
        if (!enabled)
        {
            Debug.LogWarning($"{LogTag} Component is disabled. OnEnable/Start will not run unless enabled.");
            if (forceEnableIfDisabledAtRuntime)
            {
                enabled = true;
                Debug.LogWarning($"{LogTag} Auto-enabled component. forceEnableIfDisabledAtRuntime={forceEnableIfDisabledAtRuntime}");
            }
        }

        if (Instance != null)
        {
            if (Instance != this)
            {
                Debug.LogWarning("Duplicate BackendManager detected. Destroying this instance.");
                Destroy(gameObject);
            }
            return;
        }

        Instance = this;
        if (persistBetweenScenes)
            DontDestroyOnLoad(gameObject);

        Log($"{LogTag} Awake complete. persistBetweenScenes={persistBetweenScenes}");
        Log($"{LogTag} Pref snapshot @Awake -> {PrefState(idPrefKey)} | {PrefState(pwPrefKey)} | {PrefState(nicknamePrefKey)}");
    }

    void OnEnable()
    {
        Log($"{LogTag} OnEnable.");
        SceneManager.sceneLoaded += HandleSceneLoaded;
        TryHookGameManager();
    }

    void OnDisable()
    {
        Log($"{LogTag} OnDisable.");
        SceneManager.sceneLoaded -= HandleSceneLoaded;
        UnhookGameManager();
    }

    IEnumerator Start()
    {
        Log($"{LogTag} Start. autoLoginOnStart={autoLoginOnStart}");
        if (!autoLoginOnStart)
        {
            Debug.LogWarning($"{LogTag} Auto login skipped because autoLoginOnStart=false.");
            yield break;
        }

        yield return InitializeAndLogin();
    }

    void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        TryHookGameManager();
        if (pendingRequireNickname)
            TryOpenNicknamePanel();
    }

    void TryHookGameManager()
    {
        if (isHookedToGameManager)
            return;

        if (GameManager.Instance == null)
            return;

        GameManager.Instance.RunScoreRecorded += HandleRunScoreRecorded;
        GameManager.Instance.HighScoreUpdated += HandleHighScoreUpdated;
        isHookedToGameManager = true;
    }

    void UnhookGameManager()
    {
        if (!isHookedToGameManager)
            return;

        if (GameManager.Instance != null)
        {
            GameManager.Instance.RunScoreRecorded -= HandleRunScoreRecorded;
            GameManager.Instance.HighScoreUpdated -= HandleHighScoreUpdated;
        }

        isHookedToGameManager = false;
    }

    static bool appCheckSet;

    // App Check: 정품 앱에서 온 요청이라는 토큰을 Firebase 요청에 붙인다. 다른 Firebase 기능보다 먼저 설정해야 한다.
    // 아직 서버에서 차단하지는 않는다(콘솔에서 요청 비율을 본 뒤 켬, docs/ai-ops/16_APP_CHECK.md).
    static void SetUpAppCheck()
    {
        if (appCheckSet) return;
        appCheckSet = true;
#if UNITY_EDITOR
        FirebaseAppCheck.SetAppCheckProviderFactory(DebugAppCheckProviderFactory.Instance);
#elif UNITY_ANDROID
        FirebaseAppCheck.SetAppCheckProviderFactory(PlayIntegrityProviderFactory.Instance);
#elif UNITY_IOS
        FirebaseAppCheck.SetAppCheckProviderFactory(DeviceCheckProviderFactory.Instance); // 별도 권한 설정이 필요 없는 방식
#endif
    }

    public IEnumerator InitializeAndLogin()
    {
        Log($"{LogTag} InitializeAndLogin begin.");
        SetUpAppCheck();
        var dependencyTask = FirebaseApp.CheckAndFixDependenciesAsync();
        yield return new WaitUntil(() => dependencyTask.IsCompleted);

        if (dependencyTask.Result != DependencyStatus.Available)
        {
            Debug.LogError("Firebase dependencies not available: " + dependencyTask.Result);
            IsInitialized = false;
            Log($"{LogTag} InitializeAndLogin end. IsInitialized={IsInitialized}, IsLoggedIn={IsLoggedIn}");
            yield break;
        }

        try
        {
            Auth = FirebaseAuth.DefaultInstance;
            Firestore = FirebaseFirestore.DefaultInstance;
            Functions = FirebaseFunctions.DefaultInstance;
        }
        catch (Exception ex)
        {
            Auth = null;
            Firestore = null;
            Functions = null;
            IsInitialized = false;
            Debug.LogError("Firebase initialization failed. Ensure google-services json files exist in Assets/StreamingAssets. " + ex.Message);
            Log($"{LogTag} InitializeAndLogin end. IsInitialized={IsInitialized}, IsLoggedIn={IsLoggedIn}");
            yield break;
        }

        IsInitialized = true;
        Log($"{LogTag} Firebase initialized. IsInitialized={IsInitialized}");
        if (Firestore != null)
        {
            var enableNetworkTask = Firestore.EnableNetworkAsync();
            yield return new WaitUntil(() => enableNetworkTask.IsCompleted);
            if (enableNetworkTask.Exception != null)
                Debug.LogWarning($"{LogTag} Firestore network enable failed: {enableNetworkTask.Exception.GetBaseException().Message}");
            else
                Log($"{LogTag} Firestore network enabled.");
        }

        yield return AutoLogin();
        Log($"{LogTag} InitializeAndLogin end. IsInitialized={IsInitialized}, IsLoggedIn={IsLoggedIn}, UserId={Mask(UserId)}, HasNickname={HasNickname}");
    }

    bool HasStoredCredentials()
    {
        return !string.IsNullOrEmpty(PlayerPrefs.GetString(idPrefKey, string.Empty))
               && !string.IsNullOrEmpty(PlayerPrefs.GetString(pwPrefKey, string.Empty));
    }

    IEnumerator AutoLogin()
    {
        bool loggedIn = false;
        string loginError = string.Empty;

        // 기존 게스트(이메일/비밀번호 저장됨)는 계정이 바뀌지 않도록 기존 방식 그대로 로그인한다.
        // 신규 유저만 익명 로그인을 시도하고, 콘솔에서 꺼져 있어 실패하면 기존 방식으로 대체한다.
        if (!HasStoredCredentials())
        {
            bool createdAnonymous = false;
            yield return BackendLogin.Instance.AnonymousLogin((success, created) =>
            {
                loggedIn = success;
                createdAnonymous = created;
            });

            if (loggedIn && createdAnonymous)
                pendingRequireNickname = true;
            Log($"{LogTag} AnonymousLogin result. success={loggedIn}, created={createdAnonymous}");
        }

        if (!loggedIn)
            yield return GuestCredentialLogin((success, message) =>
            {
                loggedIn = success;
                loginError = message;
            });

        if (!loggedIn)
        {
            IsLoggedIn = false;
            Debug.LogError("Auto login failed: " + loginError);
            yield break;
        }

        yield return CompleteLogin();
    }

    IEnumerator GuestCredentialLogin(Action<bool, string> onComplete)
    {
        bool createdNew = EnsureCredentials(out string id, out string pw);
        Log($"{LogTag} AutoLogin begin. createdNewCredentials={createdNew}, id={Mask(id)}");
        if (createdNew)
        {
            bool signedUp = false;
            for (int i = 0; i < Mathf.Max(1, signupRetryCount); i++)
            {
                Log($"{LogTag} CustomSignUp attempt {i + 1}/{Mathf.Max(1, signupRetryCount)} for id={Mask(id)}");
                bool ok = false;
                string error = string.Empty;
                yield return BackendLogin.Instance.CustomSignUp(id, pw, (success, message) =>
                {
                    ok = success;
                    error = message;
                });

                if (ok)
                {
                    signedUp = true;
                    Log($"{LogTag} CustomSignUp success.");
                    break;
                }

                Debug.LogWarning("Custom sign up failed: " + error);

                id = GenerateId();
                pw = GeneratePassword();
                SaveCredentials(id, pw);
                Log($"{LogTag} Regenerated credentials after sign-up failure. newId={Mask(id)}");

                if (signupRetryDelay > 0f)
                    yield return new WaitForSeconds(signupRetryDelay);
            }

            if (!signedUp)
                Debug.LogWarning("Custom sign up did not succeed after retries.");
        }

        Log($"{LogTag} CustomLogin attempt for id={Mask(id)}");
        yield return BackendLogin.Instance.CustomLogin(id, pw, onComplete);
    }

    IEnumerator CompleteLogin()
    {
        IsLoggedIn = true;
        UserId = BackendLogin.Instance.CurrentUserId;
        Log($"{LogTag} CustomLogin success. userId={Mask(UserId)}");

        string backendNickname = string.Empty;
        bool hasBackendNickname = false;
        yield return BackendLogin.Instance.TryGetNickname((success, nickname) =>
        {
            hasBackendNickname = success;
            backendNickname = nickname;
        });
        Log($"{LogTag} TryGetNickname result. success={hasBackendNickname}, nickname='{backendNickname}'");

        if (!hasBackendNickname)
        {
            backendNickname = PlayerPrefs.GetString(nicknamePrefKey, string.Empty);
            Log($"{LogTag} Fallback nickname from PlayerPrefs. nickname='{backendNickname}'");
        }

        if (!string.IsNullOrEmpty(backendNickname))
        {
            Nickname = backendNickname;
            PlayerPrefs.SetString(nicknamePrefKey, backendNickname);
            PlayerPrefs.Save();
        }
        else
        {
            Nickname = string.Empty;
        }

        Log($"{LogTag} Login state set. IsLoggedIn={IsLoggedIn}, HasNickname={HasNickname}");
        Log($"{LogTag} EnsureUserDocument begin.");
        yield return BackendGameData.Instance.EnsureUserDocument();
        Log($"{LogTag} EnsureUserDocument end.");

        if (HasNickname)
        {
            Log($"{LogTag} Sync rank entry on login.");
            StartCoroutine(BackendRank.Instance.RankInsert(BackendRank.Instance.GetLocalWeekBest()));
        }

        RequireNicknameIfMissing();
        LoginCompleted?.Invoke();
        Log($"{LogTag} LoginCompleted invoked.");
    }

    // 구글 계정으로 바꿔 로그인한 뒤: 예전 게스트 비밀번호로 다시 들어가지 않게 지운다(다음 실행은 저장된 세션 그대로).
    public void ForgetGuestCredentials()
    {
        PlayerPrefs.DeleteKey(idPrefKey);
        PlayerPrefs.DeleteKey(pwPrefKey);
        PlayerPrefs.Save();
    }

    // 로그인한 계정이 바뀐 뒤 uid·닉네임·랭킹을 새 계정 기준으로 다시 맞춘다.
    public IEnumerator RefreshAfterAccountSwitch()
    {
        PlayerPrefs.DeleteKey(nicknamePrefKey); // 예전 계정 닉네임이 새 계정에 옮겨 붙지 않게
        yield return CompleteLogin();
        if (HasNickname) NicknameChanged?.Invoke(Nickname); // 처음 닉네임 창이 떠 있으면 닫힌다
    }

    bool EnsureCredentials(out string id, out string pw)
    {
        Log($"{LogTag} EnsureCredentials begin.");
        Log($"{LogTag} Pref snapshot @EnsureCredentials -> {PrefState(idPrefKey)} | {PrefState(pwPrefKey)}");

        id = PlayerPrefs.GetString(idPrefKey, string.Empty);
        pw = PlayerPrefs.GetString(pwPrefKey, string.Empty);

        if (!string.IsNullOrEmpty(id) && !string.IsNullOrEmpty(pw))
        {
            Log($"{LogTag} Existing credentials found. id={Mask(id)}");
            return false;
        }

        if (string.IsNullOrEmpty(id))
            Debug.LogWarning($"{LogTag} Missing id in PlayerPrefs. key={idPrefKey}");
        if (string.IsNullOrEmpty(pw))
            Debug.LogWarning($"{LogTag} Missing password in PlayerPrefs. key={pwPrefKey}");

        id = GenerateId();
        pw = GeneratePassword();
        Log($"{LogTag} Generated credentials in-memory. id={Mask(id)}, pw={Mask(pw)}");
        SaveCredentials(id, pw);
        pendingRequireNickname = true;
        Log($"{LogTag} New credentials generated. id={Mask(id)}");
        return true;
    }

    void SaveCredentials(string id, string pw)
    {
        Log($"{LogTag} SaveCredentials begin. id={Mask(id)}, pw={Mask(pw)}");
        PlayerPrefs.SetString(idPrefKey, id);
        PlayerPrefs.SetString(pwPrefKey, pw);
        PlayerPrefs.Save();
        Log($"{LogTag} SaveCredentials end. {PrefState(idPrefKey)} | {PrefState(pwPrefKey)}");
    }

    string GenerateId()
    {
        return "guest_" + Guid.NewGuid().ToString("N");
    }

    string GeneratePassword()
    {
        return "pw_" + Guid.NewGuid().ToString("N");
    }

    void HandleHighScoreUpdated(int score)
    {
        if (!IsLoggedIn)
            return;

        RequestRankingAutoOpen();
    }

    void HandleRunScoreRecorded(int score)
    {
        if (IsLoggedIn) StartCoroutine(BackendRank.Instance.RankInsert(score));
    }

    public void RequestNicknameUpdate(string nickname, Action<bool, string> onComplete)
    {
        StartCoroutine(RequestNicknameUpdateRoutine(nickname, onComplete));
    }

    IEnumerator RequestNicknameUpdateRoutine(string nickname, Action<bool, string> onComplete)
    {
        Log($"{LogTag} RequestNicknameUpdate begin. nickname='{nickname}'");
        if (!IsLoggedIn)
        {
            Debug.LogWarning($"{LogTag} RequestNicknameUpdate rejected: NotLoggedIn");
            onComplete?.Invoke(false, "NotLoggedIn");
            yield break;
        }

        if (string.IsNullOrEmpty(nickname) || nickname == Nickname)
        {
            Debug.LogWarning($"{LogTag} RequestNicknameUpdate rejected: InvalidNickname");
            onComplete?.Invoke(false, "InvalidNickname");
            yield break;
        }

        bool isAvailable = false;
        string checkError = string.Empty;
        yield return BackendLogin.Instance.CheckNickname(nickname, (success, message) =>
        {
            isAvailable = success;
            checkError = message;
        });

        if (!isAvailable)
        {
            Debug.LogWarning($"{LogTag} RequestNicknameUpdate check failed: {checkError}");
            onComplete?.Invoke(false, string.IsNullOrEmpty(checkError) ? "DuplicateNickname" : checkError);
            yield break;
        }

        bool updated = false;
        string updateError = string.Empty;
        yield return BackendLogin.Instance.UpdateNickname(nickname, (success, message) =>
        {
            updated = success;
            updateError = message;
        });

        if (!updated)
        {
            Debug.LogWarning($"{LogTag} RequestNicknameUpdate update failed: {updateError}");
            onComplete?.Invoke(false, string.IsNullOrEmpty(updateError) ? "UpdateFailed" : updateError);
            yield break;
        }

        Nickname = nickname;
        PlayerPrefs.SetString(nicknamePrefKey, nickname);
        PlayerPrefs.Save();

        RankingPanelUI.NotifyLocalNicknameUpdated(UserId, nickname);
        NicknameChanged?.Invoke(nickname);
        Log($"{LogTag} RequestNicknameUpdate success.");
        onComplete?.Invoke(true, string.Empty);

        // Close nickname UI immediately after core nickname update, then sync secondary data in background.
        StartCoroutine(SyncNicknameSideEffectsRoutine(nickname));
    }

    IEnumerator SyncNicknameSideEffectsRoutine(string nickname)
    {
        Log($"{LogTag} Nickname side-effect sync begin.");
        // 사용자 문서의 닉네임은 UpdateNickname에서 이미 기록됨. 랭킹 항목만 새 닉네임으로 다시 쓴다.
        yield return BackendRank.Instance.RankInsert(BackendRank.Instance.GetLocalWeekBest(), force: true);
        RankingPanelUI.NotifyLocalNicknameUpdated(UserId, nickname);
        NicknameChanged?.Invoke(nickname);
        Log($"{LogTag} Nickname side-effect sync end.");
    }

    int GetLocalHighScore()
    {
        if (GameManager.Instance != null)
            return GameManager.Instance.GetHighScore();

        return PlayerPrefs.GetInt("HighScore", 0);
    }

    void RequireNicknameIfMissing()
    {
        if (HasNickname)
        {
            Log($"{LogTag} Nickname already present. No setup popup needed.");
            pendingRequireNickname = false;
            return;
        }

        bool opened = TryOpenNicknamePanel();
        Log($"{LogTag} Nickname missing. Open setup panel result={opened}");
        if (!opened)
            pendingRequireNickname = true;
        else
            pendingRequireNickname = false;
    }

    bool TryOpenNicknamePanel()
    {
        var panel = FindAnyObjectByType<NicknamePanelUI>(FindObjectsInactive.Include);
        if (panel == null)
            return false;

        panel.OpenForFirstSetup();
        return true;
    }

    public void RequestRankingAutoOpen()
    {
        if (RankingPanelUI.TryOpenAndRefresh())
        {
            pendingAutoOpenRanking = false;
            return;
        }

        pendingAutoOpenRanking = true;
    }

    public static bool ConsumeAutoOpenRanking()
    {
        if (!pendingAutoOpenRanking)
            return false;

        pendingAutoOpenRanking = false;
        return true;
    }

    public static bool ConsumeRequireNickname()
    {
        if (!pendingRequireNickname)
            return false;

        pendingRequireNickname = false;
        return true;
    }
}
