using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class HeartRewardSample : MonoBehaviour
{
    [Header("Ad Reward")]
    [SerializeField] private int adRewardHearts = 1;
    [SerializeField] private RewardedAdManager rewardedAdManager;

    [Header("Ad Confirmation")]
    [SerializeField] private bool skipAdConfirm = true;
    [SerializeField] private GameObject adConfirmPanel;
    [SerializeField] private GameObject adConfirmPanelPrefab;
    [SerializeField] private Transform adConfirmParent;
    [SerializeField] private TMP_Text adConfirmMessageLabel;
    [SerializeField] private string adConfirmMessage = "광고를 보시겠습니까";
    [SerializeField] private LocalizedString adConfirmMessageLocalized = new LocalizedString { korean = "광고를 보시겠습니까?", english = "Watch an ad?" };
    [SerializeField] private Button adConfirmYesButton;
    [SerializeField] private Button adConfirmNoButton;
    [SerializeField] private string adConfirmYesButtonName = "Yes";
    [SerializeField] private string adConfirmNoButtonName = "No";
    [SerializeField] private Image adConfirmBlocker;
    [SerializeField] private bool createBlockerIfMissing = true;
    [SerializeField] private Color adConfirmBlockerColor = new Color(0f, 0f, 0f, 0.35f);

    [Header("Gold Reward")]
    [SerializeField] private int adRewardGold = 20;

    [Header("Ad Cooldown")]
    [SerializeField] private float adCooldownSeconds = 60f;
    [SerializeField] private Button heartAdButton;
    [SerializeField] private Button goldAdButton;
    [SerializeField] private TextMeshProUGUI heartCooldownLabel;
    [SerializeField] private TextMeshProUGUI goldCooldownLabel;
    [SerializeField] private string cooldownFormat = "{0}s";
    [SerializeField] private LocalizedString cooldownFormatLocalized = new LocalizedString { korean = "{0}초", english = "{0}s" };
    [SerializeField] private float cooldownTickSeconds = 1f;
    [SerializeField] private bool hideCooldownLabelWhenReady = true;

    [Header("Gem Reward (Sample Storage)")]
    [SerializeField] private int gemCost = 10;
    [SerializeField] private string gemKey = "Sample.Gems";

    [Header("Gold Spend Reward")]
    [SerializeField] private int goldCost = 50;
    [SerializeField] private int goldRewardHearts = 1;

    Action pendingAdAction;
    GameObject adConfirmInstance;
    bool confirmBindingsReady;
    Coroutine heartCooldownRoutine;
    Coroutine goldCooldownRoutine;

    void Awake()
    {
        if (adConfirmPanel != null && IsSceneObject(adConfirmPanel))
        {
            EnsureConfirmBindings(adConfirmPanel);
            EnsureConfirmBlocker(adConfirmPanel);
            SetConfirmVisible(false);
        }
    }

    void OnEnable()
    {
        EnsureCooldownLabel(heartAdButton, ref heartCooldownLabel);
        EnsureCooldownLabel(goldAdButton, ref goldCooldownLabel);
        heartCooldownRoutine = StartCoroutine(MonitorCooldown(AdRewardPlacement.Heart, heartAdButton, heartCooldownLabel));
        goldCooldownRoutine = StartCoroutine(MonitorCooldown(AdRewardPlacement.Gold, goldAdButton, goldCooldownLabel));
    }

    void OnDisable()
    {
        if (heartCooldownRoutine != null) StopCoroutine(heartCooldownRoutine);
        if (goldCooldownRoutine != null) StopCoroutine(goldCooldownRoutine);
        heartCooldownRoutine = goldCooldownRoutine = null;
    }

    public void OnAdRewardButtonClicked()
    {
        if (IsCoolingDown(AdRewardPlacement.Heart)) return;
        int amount = Mathf.Max(1, adRewardHearts);
        float cooldown = adCooldownSeconds;
        AudioManager.instance?.PlaySfx(AudioManager.Sfx.Select);
        ShowAdConfirm(() =>
        {
            if (IsCoolingDown(AdRewardPlacement.Heart)) return;
            var manager = rewardedAdManager;
            if (manager == null)
                manager = RewardedAdManager.Instance ?? FindAnyObjectByType<RewardedAdManager>();

            if (manager == null)
            {
                AdFeedback.ShowStatus(RewardedAdStatus.Unavailable);
                return;
            }

            if (!manager.IsReady())
                AudioManager.instance?.PlaySfx(AudioManager.Sfx.No); // 광고가 아직 안 불러와짐: 소리로 알리고 다시 불러오기 시작

            manager.ShowRewardedAd(() =>
            {
                var system = HeartSystem.GetOrCreate();
                if (system == null)
                    return;

                system.GrantHearts(amount);
                AdRewardCooldown.Start(AdRewardPlacement.Heart, cooldown);
            }, AdFeedback.ShowStatus);
        });
    }

    public void OnGemUseButtonClicked()
    {
        AudioManager.instance?.PlaySfx(AudioManager.Sfx.Select);
        var system = HeartSystem.GetOrCreate();
        if (system == null)
            return;

        int currentGems = PlayerPrefs.GetInt(gemKey, 0);
        if (currentGems < gemCost)
            return;

        PlayerPrefs.SetInt(gemKey, currentGems - gemCost);
        PlayerPrefs.Save();

        system.GrantHearts(1);
    }

    public void OnAdRewardGoldButtonClicked()
    {
        if (IsCoolingDown(AdRewardPlacement.Gold)) return;
        int amount = Mathf.Max(1, adRewardGold);
        float cooldown = adCooldownSeconds;
        AudioManager.instance?.PlaySfx(AudioManager.Sfx.Select);
        ShowAdConfirm(() =>
        {
            if (IsCoolingDown(AdRewardPlacement.Gold)) return;
            var manager = rewardedAdManager;
            if (manager == null)
                manager = RewardedAdManager.Instance ?? FindAnyObjectByType<RewardedAdManager>();

            if (manager == null)
            {
                AdFeedback.ShowStatus(RewardedAdStatus.Unavailable);
                return;
            }

            if (!manager.IsReady())
                AudioManager.instance?.PlaySfx(AudioManager.Sfx.No); // 광고가 아직 안 불러와짐: 소리로 알리고 다시 불러오기 시작

            manager.ShowRewardedAd(() =>
            {
                var gold = GoldSystem.GetOrCreate();
                if (gold == null)
                    return;

                gold.AddGold(amount);
                AdRewardCooldown.Start(AdRewardPlacement.Gold, cooldown);
            }, AdFeedback.ShowStatus);
        });
    }

    public void OnSpendGoldForHeartClicked()
    {
        AudioManager.instance?.PlaySfx(AudioManager.Sfx.Select);
        var heartSystem = HeartSystem.GetOrCreate();
        var goldSystem = GoldSystem.GetOrCreate();
        if (heartSystem == null || goldSystem == null)
            return;

        int cost = Mathf.Max(1, goldCost);
        if (!goldSystem.TrySpendGold(cost))
            return;

        heartSystem.GrantHearts(Mathf.Max(1, goldRewardHearts));
    }

    void ShowAdConfirm(Action onConfirm)
    {
        if (skipAdConfirm)
        {
            onConfirm?.Invoke();
            return;
        }

        var panel = GetOrCreateConfirmPanel();
        if (panel == null)
        {
            onConfirm?.Invoke();
            return;
        }

        pendingAdAction = onConfirm;
        EnsureConfirmBindings(panel);
        if (adConfirmMessageLabel != null)
            adConfirmMessageLabel.text = LocalizationUtility.Resolve(adConfirmMessageLocalized, adConfirmMessage);
        EnsureConfirmBlocker(panel);
        SetConfirmVisible(true);
    }

    public void OnAdConfirmYes()
    {
        AudioManager.instance?.PlaySfx(AudioManager.Sfx.Select);
        SetConfirmVisible(false);
        var action = pendingAdAction;
        pendingAdAction = null;
        action?.Invoke();
    }

    public void OnAdConfirmNo()
    {
        AudioManager.instance?.PlaySfx(AudioManager.Sfx.No);
        pendingAdAction = null;
        SetConfirmVisible(false);
    }

    GameObject GetOrCreateConfirmPanel()
    {
        if (adConfirmPanel != null && IsSceneObject(adConfirmPanel))
            return adConfirmPanel;

        GameObject prefab = adConfirmPanelPrefab;
        if (prefab == null && adConfirmPanel != null && !IsSceneObject(adConfirmPanel))
            prefab = adConfirmPanel;

        if (prefab == null)
            return null;

        if (adConfirmInstance == null)
        {
            Transform parent = adConfirmParent != null ? adConfirmParent : transform;
            adConfirmInstance = Instantiate(prefab, parent);
            adConfirmPanel = adConfirmInstance;
        }

        return adConfirmPanel;
    }

    void EnsureConfirmBindings(GameObject panel)
    {
        if (panel == null)
            return;

        if (adConfirmMessageLabel == null || !adConfirmMessageLabel.transform.IsChildOf(panel.transform))
            adConfirmMessageLabel = panel.GetComponentInChildren<TMP_Text>(true);

        if (adConfirmYesButton == null || !adConfirmYesButton.transform.IsChildOf(panel.transform))
            adConfirmYesButton = FindButton(panel.transform, adConfirmYesButtonName);

        if (adConfirmNoButton == null || !adConfirmNoButton.transform.IsChildOf(panel.transform))
            adConfirmNoButton = FindButton(panel.transform, adConfirmNoButtonName);

        if ((adConfirmYesButton == null || adConfirmNoButton == null) && !confirmBindingsReady)
        {
            var buttons = panel.GetComponentsInChildren<Button>(true);
            if (adConfirmYesButton == null && buttons.Length > 0)
                adConfirmYesButton = buttons[0];
            if (adConfirmNoButton == null && buttons.Length > 1)
                adConfirmNoButton = buttons[1];
        }

        if (adConfirmYesButton != null)
        {
            adConfirmYesButton.onClick.RemoveListener(OnAdConfirmYes);
            adConfirmYesButton.onClick.AddListener(OnAdConfirmYes);
        }

        if (adConfirmNoButton != null)
        {
            adConfirmNoButton.onClick.RemoveListener(OnAdConfirmNo);
            adConfirmNoButton.onClick.AddListener(OnAdConfirmNo);
        }

        confirmBindingsReady = adConfirmYesButton != null && adConfirmNoButton != null;
    }

    void EnsureConfirmBlocker(GameObject panel)
    {
        if (adConfirmBlocker != null || !createBlockerIfMissing || panel == null)
            return;

        Transform parent = panel.transform.parent != null ? panel.transform.parent : panel.transform;
        var blockerObject = new GameObject("AdConfirmBlocker", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        blockerObject.transform.SetParent(parent, false);

        var rect = blockerObject.GetComponent<RectTransform>();
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;

        var image = blockerObject.GetComponent<Image>();
        image.color = adConfirmBlockerColor;
        image.raycastTarget = true;

        int panelIndex = panel.transform.GetSiblingIndex();
        blockerObject.transform.SetSiblingIndex(panelIndex);
        adConfirmBlocker = image;
        blockerObject.SetActive(false);
    }

    void SetConfirmVisible(bool visible)
    {
        if (adConfirmPanel != null)
            adConfirmPanel.SetActive(visible);
        if (adConfirmBlocker != null)
            adConfirmBlocker.gameObject.SetActive(visible);
    }

    Button FindButton(Transform root, string nameHint)
    {
        if (root == null || string.IsNullOrEmpty(nameHint))
            return null;

        var buttons = root.GetComponentsInChildren<Button>(true);
        for (int i = 0; i < buttons.Length; i++)
        {
            var button = buttons[i];
            if (button != null && button.name.IndexOf(nameHint, StringComparison.OrdinalIgnoreCase) >= 0)
                return button;
        }

        return null;
    }

    bool IsSceneObject(GameObject obj)
    {
        return obj != null && obj.scene.IsValid();
    }

    static bool IsCoolingDown(AdRewardPlacement placement)
    {
        double remaining = AdRewardCooldown.Remaining(placement);
        if (remaining <= 0) return false;
        AdFeedback.ShowCooldown(remaining); return true;
    }

    static void EnsureCooldownLabel(Button button, ref TextMeshProUGUI label)
    {
        if (button == null || label != null) return;
        var panel = new GameObject("AdCooldownBacking", typeof(RectTransform), typeof(Image));panel.transform.SetParent(button.transform,false);
        var rect=(RectTransform)panel.transform;rect.anchorMin=Vector2.zero;rect.anchorMax=Vector2.one;rect.offsetMin=new Vector2(12,12);rect.offsetMax=new Vector2(-12,-12);
        var image=panel.GetComponent<Image>();UIRoundedStyle.Apply(image);image.color=new Color32(244,228,203,248);image.raycastTarget=false;
        var text=new GameObject("AdCooldownLabel",typeof(RectTransform),typeof(TextMeshProUGUI));text.transform.SetParent(panel.transform,false);
        var r=(RectTransform)text.transform;r.anchorMin=Vector2.zero;r.anchorMax=Vector2.one;r.offsetMin=new Vector2(16,16);r.offsetMax=new Vector2(-16,-16);
        label=text.GetComponent<TextMeshProUGUI>();var config=Resources.Load<TutorialConfig>("Tutorial/TutorialConfig");if(config!=null)label.font=config.font;
        label.fontSharedMaterial=Resources.Load<Material>("UI/ReadableBody");label.fontSize=40;label.alignment=TextAlignmentOptions.Center;label.color=new Color32(72,39,20,255);label.raycastTarget=false;
    }

    IEnumerator MonitorCooldown(AdRewardPlacement placement, Button target, TextMeshProUGUI label)
    {
        while (true)
        {
            float remaining=(float)AdRewardCooldown.Remaining(placement);
            if(target!=null)target.interactable=remaining<=0;
            UpdateCooldownLabel(label,remaining,remaining>0);
            yield return new WaitForSecondsRealtime(Mathf.Max(.1f,cooldownTickSeconds));
        }
    }

    void UpdateCooldownLabel(TextMeshProUGUI label, float remaining, bool active)
    {
        if (label == null)
            return;

        bool ownBacking=label.transform.parent!=null&&label.transform.parent.name=="AdCooldownBacking";
        if(ownBacking)label.transform.parent.gameObject.SetActive(active);

        if (active)
        {
            int seconds = Mathf.CeilToInt(Mathf.Max(0f, remaining));
            bool korean=LocalizationUtility.GetCurrentLanguage()==GameLanguage.Korean;
            label.text = ownBacking ? (korean ? $"{seconds}초 후\n다시 받기" : $"Ready in\n{seconds}s") : string.Format(LocalizationUtility.Resolve(cooldownFormatLocalized, cooldownFormat), seconds);
            label.gameObject.SetActive(true);
            return;
        }

        if (hideCooldownLabelWhenReady)
        {
            label.gameObject.SetActive(false);
        }
        else
        {
            label.text = string.Empty;
        }
    }
}
