using UnityEngine;
using System;
using System.Collections;
using UnityEngine.Serialization;

public enum RewardedAdStatus { Loading, Unavailable, Busy, Showing, Rewarded, Incomplete, Failed }
public class RewardedAdManager : MonoBehaviour
{
    public static RewardedAdManager Instance { get; private set; }
    [FormerlySerializedAs("adUnitId")]
    [SerializeField] private string androidAdUnitId = "ca-app-pub-8502618733998421/2441408968";
    [SerializeField] private string iosAdUnitId = "ca-app-pub-8502618733998421/2766319319";
    [SerializeField] private bool persistBetweenScenes = true;
    IRewardedAdProvider provider;
    IRewardedAdHandle loadedAd, showingAd;
    bool initialized, loading;
    int loadVersion;
    float loadingSince, loadedAt, retryDelay = 2;
    Coroutine retry;
    public bool IsShowing => showingAd != null;
    public void Configure(IRewardedAdProvider value)
    {
        if (provider != null || initialized) throw new InvalidOperationException("Ad provider is already initialized.");
        provider = value ?? throw new ArgumentNullException(nameof(value));
    }
    void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        if (persistBetweenScenes) DontDestroyOnLoad(gameObject);
    }
    void Start()
    {
        if (provider == null) provider = new AdMobRewardedProvider();
        provider.Initialize(() => { if (this == null) return; initialized = true; EnsureLoaded(); });
    }
    void OnDestroy()
    {
        loadVersion++; loadedAd?.Dispose(); showingAd?.Dispose(); loadedAd = showingAd = null;
        if (Instance == this) Instance = null;
    }
    void Update()
    {
        if (loading && Time.realtimeSinceStartup - loadingSince > 30)
        { loading = false; loadVersion++; ScheduleRetry(); }
        if (loadedAd != null && Time.realtimeSinceStartup - loadedAt > 3300)
        { loadedAd.Dispose(); loadedAd = null; EnsureLoaded(); }
    }
    public bool IsReady() => !IsShowing && loadedAd != null && loadedAd.CanShow;
    public void EnsureLoaded()
    {
        if (!initialized || loading || IsShowing || IsReady() || retry != null) return;
        loadedAd?.Dispose(); loadedAd = null; loading = true; loadingSince = Time.realtimeSinceStartup;
        int version = ++loadVersion; string id = GetRewardedAdUnitId();
        if (string.IsNullOrEmpty(id)) { loading = false; return; }
        provider.Load(id, ad =>
        {
            if (this == null || version != loadVersion) { ad?.Dispose(); return; }
            loading = false;
            if (ad == null) { ScheduleRetry(); return; }
            loadedAd = ad; loadedAt = Time.realtimeSinceStartup; retryDelay = 2;
        });
    }
    void ScheduleRetry() { if (retry == null && isActiveAndEnabled) retry = StartCoroutine(Retry()); }
    IEnumerator Retry()
    {
        yield return new WaitForSecondsRealtime(retryDelay);
        retryDelay = Mathf.Min(retryDelay * 2, 60); retry = null; EnsureLoaded();
    }
    string GetRewardedAdUnitId()
    {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
#if UNITY_IOS
        return "ca-app-pub-3940256099942544/1712485313";
#else
        return "ca-app-pub-3940256099942544/5224354917";
#endif
#elif UNITY_IOS
        return iosAdUnitId;
#else
        return androidAdUnitId;
#endif
    }
    public bool ShowRewardedAd(Action onReward, Action<RewardedAdStatus> onStatus = null)
    {
        if (IsShowing) { onStatus?.Invoke(RewardedAdStatus.Busy); return false; }
        if (!IsReady()) { EnsureLoaded(); onStatus?.Invoke(loading ? RewardedAdStatus.Loading : RewardedAdStatus.Unavailable); return false; }
        var ad = loadedAd; loadedAd = null; showingAd = ad;
        bool granted = false, finished = false, failed = false;
        Action<bool> finish = error =>
        {
            if (finished) return;
            finished = true; failed = error;
            if (this != null && showingAd == ad) showingAd = null;
            ad.Dispose();
            onStatus?.Invoke(error ? RewardedAdStatus.Failed : granted ? RewardedAdStatus.Rewarded : RewardedAdStatus.Incomplete);
            if (this != null) EnsureLoaded();
        };
        ad.Closed += () => finish(false); ad.Failed += () => finish(true);
        onStatus?.Invoke(RewardedAdStatus.Showing);
        try { ad.Show(() => { if (granted || failed || this == null) return; granted = true; onReward?.Invoke(); }); }
        catch (Exception) { finish(true); }
        return true;
    }
}
