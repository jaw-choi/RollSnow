using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class RankingPanelUI : MonoBehaviour
{
    public static RankingPanelUI Instance { get; private set; }
    static string pendingNicknameUserId;
    static string pendingNicknameValue;

    [Header("UI")]
    [SerializeField] private GameObject panelRoot;
    [SerializeField] private TextMeshProUGUI myRankLabel;
    [SerializeField] private TextMeshProUGUI topRankLabel;
    [SerializeField] private TextMeshProUGUI dailyRewardLabel;
    [SerializeField] private TextMeshProUGUI yesterdayWinnerLabel;
    [SerializeField] private ScrollRect scrollRect;
    [SerializeField] private Transform listContent;
    [SerializeField] private RankingEntryUI entryPrefab;
    [SerializeField] private TextMeshProUGUI emptyStateLabel;
    [SerializeField] private bool hideOnStart = true;

    [Header("Reward Images")]
    [SerializeField] private Sprite rewardImageRank1;
    [SerializeField] private Sprite rewardImageRank2;
    [SerializeField] private Sprite rewardImageRank3;
    [SerializeField] private GameObject alarmDot;
    [SerializeField] private CanvasGroup rewardImageCanvasGroup;

    [Header("Text")]
    [SerializeField] private string myRankFormat = "My Rank: {0}";
    [SerializeField] private LocalizedString myRankFormatLocalized = new LocalizedString { korean = "내 순위: {0}", english = "My Rank: {0}" };
    [SerializeField] private string topRankFormat = "Top 1: {0} ({1})";
    [SerializeField] private LocalizedString topRankFormatLocalized = new LocalizedString { korean = "1위: {0} ({1})", english = "Top 1: {0} ({1})" };
    [SerializeField] private string dailyRewardNotice = "Ranking reset in: {0}";
    [SerializeField] private LocalizedString dailyRewardNoticeLocalized = new LocalizedString { korean = "랭킹 초기화까지: {0}", english = "Ranking reset in: {0}" };
    [SerializeField] private string yesterdayWinnerFormat = "Yesterday reward: {0}";
    [SerializeField] private LocalizedString yesterdayWinnerFormatLocalized = new LocalizedString { korean = "어제 1위 보상: {0}", english = "Yesterday reward: {0}" };

    [Header("Daily Reward Claim")]
    [SerializeField] private bool enableDailyRankReward = true;
    [SerializeField] private string rewardFunctionName = "DailyRankReward";
    [SerializeField] private Button claimRewardButton;
    [SerializeField] private TextMeshProUGUI claimRewardButtonLabel;
    [SerializeField] private bool autoCreateClaimButton = true;
    [SerializeField] private Vector2 claimButtonSize = new Vector2(170f, 34f);
    [SerializeField] private Vector2 claimButtonOffset = new Vector2(0f, -28f);
    [SerializeField] private string claimAvailableText = "Claim reward";
    [SerializeField] private LocalizedString claimAvailableTextLocalized = new LocalizedString { korean = "보상 받기", english = "Claim reward" };
    [SerializeField] private string claimClaimedText = "Claimed";
    [SerializeField] private LocalizedString claimClaimedTextLocalized = new LocalizedString { korean = "받음", english = "Claimed" };
    [SerializeField] private string claimUnavailableText = "Not eligible";
    [SerializeField] private LocalizedString claimUnavailableTextLocalized = new LocalizedString { korean = "대상 아님", english = "Not eligible" };
    [SerializeField] private string claimCheckingText = "Checking...";
    [SerializeField] private LocalizedString claimCheckingTextLocalized = new LocalizedString { korean = "확인 중...", english = "Checking..." };
    [SerializeField] private string claimWorkingText = "Claiming...";
    [SerializeField] private LocalizedString claimWorkingTextLocalized = new LocalizedString { korean = "받는 중...", english = "Claiming..." };
    [SerializeField] private string claimFailedText = "Claim failed";
    [SerializeField] private LocalizedString claimFailedTextLocalized = new LocalizedString { korean = "받기 실패", english = "Claim failed" };
    [SerializeField] private string claimSuccessText = "Claimed +{0} gold";

    [Header("Countdown Timer")]
    [SerializeField] private float countdownUpdateInterval = 1f;
    [SerializeField] private float rewardStatusCheckInterval = 5f;

    readonly List<RankingEntryUI> spawnedEntries = new List<RankingEntryUI>();
    readonly List<BackendRank.RankEntry> visibleEntries = new List<BackendRank.RankEntry>();
    BackendRankReward rewardService;
    Coroutine claimFeedbackRoutine;
    Coroutine countdownTimerRoutine;
    Coroutine refreshRankingsRoutine;
    Coroutine refreshRewardRoutine;
    bool claimInProgress;
    int currentPlayerRank = -1;
    BackendRankReward.RewardStatus latestRewardStatus;
    DateTime nextRankRefreshUtc;
    bool hasRewardStatus;
    bool Korean => LocalizationUtility.GetCurrentLanguage() == GameLanguage.Korean;

    void Awake()
    {
        if (Instance == null)
            Instance = this;

        if (panelRoot == null)
            panelRoot = gameObject;

        if (hideOnStart)
            SetVisible(false);

        EnsureWeeklyLabels();
        EnsureClaimButton();
        HookClaimButton(true);
    }

    void OnEnable()
    {
        if (BackendManager.ConsumeAutoOpenRanking())
            OpenAndRefresh();

        if (BackendManager.Instance != null)
            BackendManager.Instance.NicknameChanged += HandleNicknameChanged;

        EnsureWeeklyLabels();
        EnsureClaimButton();
        HookClaimButton(true);
    }

    void OnDisable()
    {
        if (BackendManager.Instance != null)
            BackendManager.Instance.NicknameChanged -= HandleNicknameChanged;

        HookClaimButton(false);
        StopClaimFeedbackRoutine();
        StopCountdownTimer();
        if (refreshRankingsRoutine != null) StopCoroutine(refreshRankingsRoutine);
        if (refreshRewardRoutine != null) StopCoroutine(refreshRewardRoutine);
        refreshRankingsRoutine = null;
        refreshRewardRoutine = null;
        claimInProgress = false;
    }

    void HandleNicknameChanged(string nickname)
    {
        NotifyLocalNicknameUpdated(GetCurrentUserId(), nickname);
    }

    public void OpenAndRefresh()
    {
        SetVisible(true);
        RefreshRankings();
    }

    public void Close()
    {
        SetVisible(false);
    }

    public bool IsVisible()
    {
        return panelRoot != null && panelRoot.activeSelf;
    }

    void SetVisible(bool visible)
    {
        if (panelRoot != null)
            panelRoot.SetActive(visible);
    }

    public void RefreshRankings()
    {
        if (refreshRankingsRoutine != null)
            StopCoroutine(refreshRankingsRoutine);

        refreshRankingsRoutine = StartCoroutine(RefreshRankingsRoutine());
    }

    IEnumerator RefreshRankingsRoutine()
    {
        yield return null;
        SetListMessage(Korean ? "주간 기록을 불러오는 중이에요…" : "Loading weekly scores…");
        EnsureWeeklyLabels();
        nextRankRefreshUtc = DateTime.UtcNow.AddSeconds(RankSubmitPolicy.RankListCacheSeconds);
        StartCountdownTimer();
        bool success = false;
        List<BackendRank.RankEntry> entries = null;
        yield return BackendRank.Instance.FetchRankList((ok, list) =>
        {
            success = ok;
            entries = list;
        });

        if (!success || entries == null)
        {
            SetListMessage(Korean
                ? "기록을 불러오지 못했어요.\n연결을 확인한 뒤 다시 열어 주세요."
                : "Scores could not be loaded.\nCheck your connection and reopen the ranking.");
            ApplyEmptyLabels();
            ClearEntries();
            currentPlayerRank = -1;
            RefreshRewardStatus();
            refreshRankingsRoutine = null;
            yield break;
        }

        ApplyPendingNicknameOverride(entries);
        SetListMessage(entries.Count == 0
            ? (Korean ? "아직 이번 주 기록이 없어요.\n한 판 플레이하고 첫 기록에 도전해 보세요!" : "No weekly scores yet.\nPlay a run and set the first score!")
            : string.Empty);

        var myEntry = BackendRank.Instance.FindMyEntry(entries,
            GetCurrentUserId(),
            BackendManager.Instance != null ? BackendManager.Instance.Nickname : string.Empty);

        currentPlayerRank = myEntry.Rank;

        if (entries.Count > 0)
        {
            var top = entries[0];
            if (topRankLabel != null)
                topRankLabel.text = string.Format(LocalizationUtility.Resolve(topRankFormatLocalized, topRankFormat), top.Nickname, top.Score);
        }
        else
        {
            if (topRankLabel != null)
                topRankLabel.text = string.Format(LocalizationUtility.Resolve(topRankFormatLocalized, topRankFormat), "-", "0");
        }

        if (myRankLabel != null)
        {
            string rankText = myEntry.Rank > 0 ? myEntry.Rank.ToString() : "-";
            string myNickname = BackendManager.Instance != null ? BackendManager.Instance.Nickname : myEntry.Nickname;
            myRankLabel.text = FormatMyRankLabel(rankText, myNickname);
        }

        PopulateEntries(entries, myEntry);
        StartCountdownTimer();
        RefreshRewardStatus();
        refreshRankingsRoutine = null;
    }

    void ApplyEmptyLabels()
    {
        if (topRankLabel != null)
            topRankLabel.text = string.Format(LocalizationUtility.Resolve(topRankFormatLocalized, topRankFormat), "-", "0");
        if (myRankLabel != null)
        {
            string myNickname = BackendManager.Instance != null ? BackendManager.Instance.Nickname : string.Empty;
            myRankLabel.text = FormatMyRankLabel("-", myNickname);
        }
    }

    void SetListMessage(string message)
    {
        if (emptyStateLabel == null) return;
        emptyStateLabel.text = message;
        emptyStateLabel.gameObject.SetActive(!string.IsNullOrEmpty(message));
    }

    void PopulateEntries(List<BackendRank.RankEntry> entries, BackendRank.RankEntry myEntry)
    {
        ClearEntries();
        if (entryPrefab == null || listContent == null)
            return;

        string myNickname = BackendManager.Instance != null ? BackendManager.Instance.Nickname : myEntry.Nickname;
        string myUserId = GetCurrentUserId();
        for (int i = 0; i < entries.Count; i++)
        {
            var entry = entries[i];
            var item = Instantiate(entryPrefab, listContent);
            bool isMe = !string.IsNullOrEmpty(myUserId) && entry.UserId == myUserId;
            string displayNickname = isMe && !string.IsNullOrEmpty(myNickname) ? myNickname : entry.Nickname;
            bool highlight = isMe || (!string.IsNullOrEmpty(myNickname) && entry.Nickname == myNickname);
            item.SetEntry(entry.Rank, displayNickname, entry.Score, highlight);
            visibleEntries.Add(new BackendRank.RankEntry
            {
                Rank = entry.Rank,
                Nickname = displayNickname,
                Score = entry.Score,
                GamerInDate = entry.GamerInDate,
                Index = entry.Index,
                UserId = entry.UserId
            });
            spawnedEntries.Add(item);
        }

        if (scrollRect != null)
            scrollRect.verticalNormalizedPosition = 1f;
    }

    string FormatMyRankLabel(string rankText, string nickname)
    {
        string safeNickname = string.IsNullOrEmpty(nickname) ? "-" : nickname;
        if (string.IsNullOrEmpty(LocalizationUtility.Resolve(myRankFormatLocalized, myRankFormat)))
            return $"My Rank: {rankText} ({safeNickname})";

        if (LocalizationUtility.Resolve(myRankFormatLocalized, myRankFormat).Contains("{1}"))
            return string.Format(LocalizationUtility.Resolve(myRankFormatLocalized, myRankFormat), rankText, safeNickname);

        return string.Format(LocalizationUtility.Resolve(myRankFormatLocalized, myRankFormat), rankText) + $" ({safeNickname})";
    }

    string GetCurrentUserId()
    {
        string managerUserId = BackendManager.Instance != null ? BackendManager.Instance.UserId : string.Empty;
        if (!string.IsNullOrEmpty(managerUserId))
            return managerUserId;

        return BackendLogin.Instance.CurrentUserId;
    }

    void ApplyPendingNicknameOverride(List<BackendRank.RankEntry> entries)
    {
        if (entries == null || string.IsNullOrEmpty(pendingNicknameUserId) || string.IsNullOrEmpty(pendingNicknameValue))
            return;

        for (int i = 0; i < entries.Count; i++)
        {
            var entry = entries[i];
            if (entry.UserId != pendingNicknameUserId)
                continue;

            entry.Nickname = pendingNicknameValue;
            entries[i] = entry;
        }
    }

    void ApplyNicknameToVisibleEntries(string userId, string nickname)
    {
        if (string.IsNullOrEmpty(userId) || string.IsNullOrEmpty(nickname))
            return;

        bool patched = false;
        for (int i = 0; i < spawnedEntries.Count && i < visibleEntries.Count; i++)
        {
            if (visibleEntries[i].UserId != userId)
                continue;

            var entry = visibleEntries[i];
            entry.Nickname = nickname;
            visibleEntries[i] = entry;
            spawnedEntries[i].SetEntry(entry.Rank, nickname, entry.Score, true);
            patched = true;
        }

        if (myRankLabel != null)
        {
            string rankText = currentPlayerRank > 0 ? currentPlayerRank.ToString() : "-";
            myRankLabel.text = FormatMyRankLabel(rankText, nickname);
        }

        if (!patched && IsVisible())
            RefreshRankings();
    }

    public static void NotifyLocalNicknameUpdated(string userId, string nickname)
    {
        if (string.IsNullOrEmpty(userId) || string.IsNullOrEmpty(nickname))
            return;

        pendingNicknameUserId = userId;
        pendingNicknameValue = nickname;

        if (Instance != null)
            Instance.ApplyNicknameToVisibleEntries(userId, nickname);
    }

    void ClearEntries()
    {
        for (int i = 0; i < spawnedEntries.Count; i++)
        {
            if (spawnedEntries[i] != null)
                Destroy(spawnedEntries[i].gameObject);
        }

        spawnedEntries.Clear();
        visibleEntries.Clear();
    }

    BackendRankReward GetRewardService()
    {
        if (rewardService == null) rewardService = new BackendRankReward();
        return rewardService;
    }

    TextMeshProUGUI CreateLabel(string name, Transform parent, Vector2 position, Vector2 size, float fontSize)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
        go.layer = gameObject.layer;
        go.transform.SetParent(parent, false);
        var label = go.GetComponent<TextMeshProUGUI>();
        if (dailyRewardLabel != null) label.font = dailyRewardLabel.font;
        label.fontSize = fontSize;
        label.color = Color.white;
        label.alignment = TextAlignmentOptions.Center;
        label.raycastTarget = false;
        label.richText = false;
        var rect = label.rectTransform;
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        return label;
    }

    void EnsureWeeklyLabels()
    {
        if (panelRoot == null) return;
        if (dailyRewardLabel == null)
            dailyRewardLabel = CreateLabel("WeeklySchedule", panelRoot.transform, new Vector2(0, 295), new Vector2(840, 240), 40);
        dailyRewardLabel.rectTransform.anchoredPosition = new Vector2(0, 295);
        dailyRewardLabel.rectTransform.sizeDelta = new Vector2(840, 240);
        dailyRewardLabel.fontSize = 40;
        dailyRewardLabel.enableAutoSizing = false;
        dailyRewardLabel.raycastTarget = false;
        dailyRewardLabel.richText = false;
        if (scrollRect != null)
        {
            var rect = (RectTransform)scrollRect.transform;
            rect.anchorMin = new Vector2(0.07f, 0.40f);
            rect.anchorMax = new Vector2(0.93f, 0.63f);
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            if (scrollRect.content != null)
            {
                scrollRect.content.anchorMin = new Vector2(0, 1);
                scrollRect.content.anchorMax = Vector2.one;
                scrollRect.content.pivot = new Vector2(0.5f, 1);
                scrollRect.content.anchoredPosition = Vector2.zero;
                scrollRect.content.sizeDelta = new Vector2(0, scrollRect.content.sizeDelta.y);
            }
        }
        if (yesterdayWinnerLabel == null)
            yesterdayWinnerLabel = CreateLabel("WeeklyPrizeHistory", panelRoot.transform, new Vector2(0, -270), new Vector2(800, 240), 38);
        yesterdayWinnerLabel.fontSize = 38;
        if (!hasRewardStatus)
            yesterdayWinnerLabel.text = Korean ? "지난 보상 내역: 확인 중" : "Previous prizes: checking";
        // These images have a title and an empty body; live text keeps the rules consistent with the clock.
        foreach (var image in panelRoot.transform.root.GetComponentsInChildren<UnityEngine.UI.Image>(true))
        {
            if (image.sprite == null || !image.sprite.texture.name.StartsWith("rankSystemInfo")) continue;
            var child = image.transform.Find("WeeklyRulesScroll/Viewport/WeeklyRules");
            if (child == null) child = image.transform.Find("WeeklyRules");
            var text = child != null ? child.GetComponent<TextMeshProUGUI>() :
                CreateLabel("WeeklyRules", image.transform, Vector2.zero, Vector2.zero, 34);
            text.fontSize = 40;
            var rect = text.rectTransform;
            if (text.transform.parent == image.transform)
            {
                rect.anchorMin = new Vector2(0.1f, 0.13f); rect.anchorMax = new Vector2(0.9f, 0.73f);
                rect.offsetMin = rect.offsetMax = Vector2.zero;
            }
            text.text = Korean
                ? "매주 월요일 00:00 정산 (한국 시간)\n\n이번 주에 플레이한 최고 점수로 경쟁해요.\n같은 점수는 계정 ID 순서로 결정돼요.\n\n주간 1위에게 이번 주 스킨 지급!\n이미 보유한 스킨이면 500 골드로 지급해요.\n정산 후 랭킹판에서 보상을 받아 주세요.\n최근 4주 보상을 받을 수 있어요."
                : "Resets Monday 00:00 (KST)\n\nYour best run this week counts.\nScore ties use account ID order.\n\nWeekly #1 wins this week's skin!\nOwned skins are replaced with 500 gold.\nClaim your prize here after settlement.\nPrizes stay available for 4 weeks.";
        }
    }

    void EnsureClaimButton()
    {
        if (claimRewardButton == null)
        {
            var go = new GameObject("RankRewardClaimButton", typeof(RectTransform), typeof(UnityEngine.UI.Image), typeof(UnityEngine.UI.Button));
            go.layer = gameObject.layer; go.transform.SetParent(panelRoot.transform, false);
            var rect = go.GetComponent<RectTransform>();
            rect.anchoredPosition = new Vector2(0, -435); rect.sizeDelta = new Vector2(400, 100);
            go.GetComponent<UnityEngine.UI.Image>().color = new Color(0.3f, 0.16f, 0.07f, 1);
            claimRewardButton = go.GetComponent<UnityEngine.UI.Button>();
        }
        if (claimRewardButtonLabel == null)
            claimRewardButtonLabel = CreateLabel("WeeklyClaimLabel", claimRewardButton.transform, Vector2.zero, new Vector2(370, 80), 40);
        claimRewardButtonLabel.fontSize = 48;
        claimRewardButtonLabel.rectTransform.sizeDelta = new Vector2(620, 92);
        var localized = claimRewardButton.GetComponent<LocalizedImage>();
        if (localized != null) localized.enabled = false;
        var background = claimRewardButton.GetComponent<UnityEngine.UI.Image>();
        if (background != null) { UIRoundedStyle.Apply(background); background.color = new Color(0.98f, 0.71f, 0.42f); }
        claimRewardButtonLabel.color = new Color(0.15f, 0.08f, 0.03f);
        var buttonRect = (RectTransform)claimRewardButton.transform;
        buttonRect.anchoredPosition = new Vector2(0, -455);
        buttonRect.sizeDelta = new Vector2(650, 105);
        var infoPanel = panelRoot.transform.Find("InfoRankingSystem");
        if (infoPanel != null) infoPanel.SetAsLastSibling();
        claimRewardButton.gameObject.SetActive(enableDailyRankReward && hasRewardStatus && latestRewardStatus.IsClaimable);
    }

    void HookClaimButton(bool on)
    {
        if (claimRewardButton == null) return;
        claimRewardButton.onClick.RemoveListener(OnClaimRewardClicked);
        if (on) claimRewardButton.onClick.AddListener(OnClaimRewardClicked);
    }

    void RefreshRewardStatus()
    {
        if (!enableDailyRankReward || claimInProgress || refreshRewardRoutine != null) return;
        refreshRewardRoutine = StartCoroutine(RefreshRewardStatusRoutine());
    }

    IEnumerator RefreshRewardStatusRoutine()
    {
        yield return null;
        bool success = false;
        BackendRankReward.RewardStatus status = default;
        yield return GetRewardService().TryGetStatus((ok, value) => { success = ok; status = value; });
        refreshRewardRoutine = null;
        hasRewardStatus = success;
        if (!success)
        {
            if (yesterdayWinnerLabel != null)
                yesterdayWinnerLabel.text = Korean ? "보상 내역을 불러오지 못했어요. 잠시 후 다시 열어 주세요." : "Prize history unavailable. Please reopen later.";
            claimRewardButton.gameObject.SetActive(false);
            HideAlarmDot();
            yield break;
        }
        latestRewardStatus = status;
        // Recover receipts when a successful claim response was lost or the panel was closed.
        if (status.Winners != null)
            foreach (var winner in status.Winners)
                if (winner.claimed && winner.uid == GetCurrentUserId())
                    GoldSystem.GetOrCreate().ApplyRankPrizeOnce(ReceiptKey(winner.weekKey), winner.rewardGold, winner.rewardSkin);
        RenderHistory(status.Winners);
        EnsureClaimButton();
        SetClaimLabel(Korean ? "주간 보상 받기" : "Claim weekly prize");
        claimRewardButton.interactable = status.IsClaimable;
        if (alarmDot != null) alarmDot.SetActive(status.IsClaimable);
    }

    string ReceiptKey(string week) => "Rank.PrizeApplied." + BackendRank.Instance.RankUuid + "." + GetCurrentUserId() + "." + week;

    void RenderHistory(List<BackendRank.WeekWinner> winners)
    {
        var rows = new List<string> { Korean ? "지난 주간 보상" : "Previous weekly prizes" };
        if (winners != null)
            foreach (var winner in winners)
            {
                string prize = winner.claimed
                    ? (!string.IsNullOrEmpty(winner.rewardSkin) ? WeeklyRankPolicy.GetSkinName(winner.rewardSkin, Korean) : winner.rewardGold + (Korean ? " 골드" : " gold"))
                    : WeeklyRankPolicy.GetSkinName(winner.prizeSkin, Korean);
                rows.Add(WeeklyRankPolicy.FormatWeekRange(winner.weekKey) + "  " + winner.nickname + " · " + prize
                    + (winner.claimed ? (Korean ? " 수령" : " received") : (Korean ? " (수령 대기)" : " (unclaimed)")));
            }
        if (rows.Count == 1) rows.Add(Korean ? "아직 정산된 기록이 없어요." : "No settled results yet.");
        yesterdayWinnerLabel.text = string.Join("\n", rows);
    }

    void SetClaimLabel(string text) { if (claimRewardButtonLabel != null) claimRewardButtonLabel.text = text; }
    void HideAlarmDot() { if (alarmDot != null) alarmDot.SetActive(false); }
    void StopClaimFeedbackRoutine() { if (claimFeedbackRoutine != null) StopCoroutine(claimFeedbackRoutine); claimFeedbackRoutine = null; }
    void OnClaimRewardClicked() { if (!claimInProgress && hasRewardStatus && latestRewardStatus.IsClaimable) StartCoroutine(ClaimWeeklyPrize()); }

    IEnumerator ClaimWeeklyPrize()
    {
        claimInProgress = true;
        claimRewardButton.interactable = false;
        SetClaimLabel(Korean ? "받는 중…" : "Claiming…");
        bool success = false;
        BackendRankReward.ClaimResult receipt = default;
        yield return GetRewardService().TryClaim((ok, value) => { success = ok; receipt = value; });
        if (success)
        {
            GoldSystem.GetOrCreate().ApplyRankPrizeOnce(ReceiptKey(receipt.RewardDate), receipt.RewardGold, receipt.RewardSkin);
            SetClaimLabel(Korean ? "수령 완료" : "Claimed");
        }
        else SetClaimLabel(Korean ? "재시도" : "Retry");
        claimInProgress = false;
        claimRewardButton.interactable = !success;
        RefreshRewardStatus();
    }

    void StartCountdownTimer()
    {
        StopCountdownTimer();
        countdownTimerRoutine = StartCoroutine(CountdownTimerRoutine());
    }
    void StopCountdownTimer()
    {
        if (countdownTimerRoutine != null) StopCoroutine(countdownTimerRoutine);
        countdownTimerRoutine = null;
    }
    IEnumerator CountdownTimerRoutine()
    {
        string shownWeek = WeeklyRankPolicy.GetWeekKey(DateTime.UtcNow);
        while (true)
        {
            DateTime now = DateTime.UtcNow;
            string week = WeeklyRankPolicy.GetWeekKey(now);
            int seconds = Math.Max(0, (int)Math.Ceiling((nextRankRefreshUtc - now).TotalSeconds));
            string refreshTime = $"{seconds / 60:D2}:{seconds % 60:D2}";
            string skin = WeeklyRankPolicy.GetSkinName(WeeklyRankPolicy.GetPrizeSkinId(week), Korean);
            dailyRewardLabel.text = Korean
                ? $"목록 업데이트: {refreshTime}\n정산: {WeeklyRankPolicy.FormatSettleTime(now, true)} · 한국 시간\n이번 주 1위: {skin}\n이미 보유한 스킨은 500 골드로 지급"
                : $"List update: {refreshTime}\nSettlement: {WeeklyRankPolicy.FormatSettleTime(now, false)} (KST)\nWeekly #1: {skin}\nOwned skins give 500 gold";
            if (week != shownWeek || (now >= nextRankRefreshUtc && refreshRankingsRoutine == null))
            {
                BackendRank.Instance.InvalidateRankListCache();
                RefreshRankings();
                yield break;
            }
            yield return new WaitForSecondsRealtime(1);
        }
    }

    public static bool TryOpenAndRefresh()
    {
        if (Instance == null)
        {
            Instance = FindAnyObjectByType<RankingPanelUI>(FindObjectsInactive.Include);
            if (Instance == null)
                return false;
        }

        Instance.OpenAndRefresh();
        return true;
    }
}
