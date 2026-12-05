using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class SkinInventoryUI : MonoBehaviour
{
    [Header("Skins")]
    [SerializeField] private SkinCatalog catalog;
    [SerializeField] private bool wrapNavigation = true;

    [Header("Preview")]
    [SerializeField] private Image previewImage;
    [SerializeField] private Sprite[] previewSprites;
    [SerializeField] private Sprite[] previewSpritesKorean;
    [SerializeField] private Sprite[] previewSpritesEnglish;
    [SerializeField] private TextMeshProUGUI statusLabel;
    [SerializeField] private Image statusImage;
    [SerializeField] private Sprite lockedSprite;
    [SerializeField] private Sprite ownedSprite;
    [SerializeField] private Sprite equippedSprite;
    [SerializeField] private bool hideStatusTextWhenSprite = true;
    [SerializeField] private bool useLockedRoot = false;
    [SerializeField] private bool tintPreviewWhenLocked = true;
    [SerializeField] private Color32 lockedPreviewTint = new Color32(75, 75, 75, 255);
    [SerializeField] private GameObject lockedRoot;

    [Header("Readable description")]
    [SerializeField] private TextMeshProUGUI descriptionTitle;
    [SerializeField] private TextMeshProUGUI descriptionBody;

    [Header("Apply")]
    [SerializeField] private Button applyButton;
    [SerializeField] private TextMeshProUGUI applyButtonLabel;
    [SerializeField] private Image applyButtonImage;
    [SerializeField] private Sprite applySprite;
    [SerializeField] private Sprite applySpriteKorean;
    [SerializeField] private Sprite applySpriteEnglish;
    [SerializeField] private Sprite applyEquippedSprite;
    [SerializeField] private Sprite applyEquippedSpriteKorean;
    [SerializeField] private Sprite applyEquippedSpriteEnglish;
    [SerializeField] private Sprite applyLockedSprite;
    [SerializeField] private Sprite applyLockedSpriteKorean;
    [SerializeField] private Sprite applyLockedSpriteEnglish;
    [SerializeField] private bool hideApplyTextWhenSprite = true;
    [SerializeField] private bool useTextApplyButton = true;
    [SerializeField] private string applyText = "Apply";
    [SerializeField] private string equippedText = "Equipped";
    [SerializeField] private string lockedText = "Locked";
    [SerializeField] private string ownedText = "Owned";
    [SerializeField] private LocalizedString applyTextLocalized;
    [SerializeField] private LocalizedString equippedTextLocalized;
    [SerializeField] private LocalizedString lockedTextLocalized;
    [SerializeField] private LocalizedString ownedTextLocalized;

    [Header("Navigation")]
    [SerializeField] private Button leftButton;
    [SerializeField] private Button rightButton;

    int currentIndex;

    void OnEnable()
    {
        HookButtons(true);
        HookLanguage(true);
        HookScene(true);
        SelectEquippedOrDefault();
    }

    void OnDisable()
    {
        HookButtons(false);
        HookLanguage(false);
        HookScene(false);
    }

    void HookButtons(bool on)
    {
        if (leftButton != null)
        {
            if (on) leftButton.onClick.AddListener(OnLeftClicked);
            else leftButton.onClick.RemoveListener(OnLeftClicked);
        }

        if (rightButton != null)
        {
            if (on) rightButton.onClick.AddListener(OnRightClicked);
            else rightButton.onClick.RemoveListener(OnRightClicked);
        }

        if (applyButton != null)
        {
            if (on) applyButton.onClick.AddListener(OnApplyClicked);
            else applyButton.onClick.RemoveListener(OnApplyClicked);
        }
    }

    void HookLanguage(bool on)
    {
        var settings = SettingsManager.Instance;
        if (settings == null)
            return;

        if (on)
            settings.LanguageChanged += HandleLanguageChanged;
        else
            settings.LanguageChanged -= HandleLanguageChanged;
    }

    void HookScene(bool on)
    {
        if (on)
            SceneManager.sceneLoaded += HandleSceneLoaded;
        else
            SceneManager.sceneLoaded -= HandleSceneLoaded;
    }

    void HandleLanguageChanged(GameLanguage language)
    {
        RefreshUI();
    }

    void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        SelectEquippedOrDefault();
    }

    public void OnLeftClicked()
    {
        Step(-1);
    }

    public void OnRightClicked()
    {
        Step(1);
    }

    void Step(int delta)
    {
        if (catalog == null || catalog.skins == null || catalog.skins.Length == 0)
            return;

        int next = currentIndex + delta;
        if (wrapNavigation)
        {
            int count = catalog.skins.Length;
            next = (next % count + count) % count;
        }
        else
        {
            next = Mathf.Clamp(next, 0, catalog.skins.Length - 1);
        }

        currentIndex = next;
        RefreshUI();
    }

    public void OnApplyClicked()
    {
        if (catalog == null || catalog.skins == null || catalog.skins.Length == 0)
            return;

        var entry = catalog.skins[currentIndex];
        string skinId = SkinStorage.GetSkinId(entry, currentIndex);
        string defaultId = catalog.GetDefaultSkinId();
        bool owned = SkinStorage.IsUnlocked(skinId, defaultId, catalog.unlockPrefix);
        if (!owned)
        {
            RefreshUI();
            return;
        }

        SkinStorage.SetEquippedSkinId(skinId, catalog.equippedKey);
        AudioManager.instance?.PlaySfx(AudioManager.Sfx.Select);
        RefreshUI();
    }

    void SelectEquippedOrDefault()
    {
        if (catalog == null || catalog.skins == null || catalog.skins.Length == 0)
        {
            RefreshUI();
            return;
        }

        string defaultId = catalog.GetDefaultSkinId();
        string equippedId = SkinStorage.GetEquippedSkinId(defaultId, catalog.equippedKey);
        if (!SkinStorage.IsUnlocked(equippedId, defaultId, catalog.unlockPrefix))
            equippedId = defaultId;

        int index = catalog.FindSkinIndex(equippedId);
        if (index < 0)
            index = Mathf.Clamp(catalog.defaultSkinIndex, 0, catalog.skins.Length - 1);

        currentIndex = index;
        RefreshUI();
    }

    void UpdateStatusVisual(bool owned, bool isEquipped)
    {
        if (statusLabel != null)
        {
            if (!owned)
                statusLabel.text = LocalizationUtility.Resolve(lockedTextLocalized, lockedText);
            else if (isEquipped)
                statusLabel.text = LocalizationUtility.Resolve(equippedTextLocalized, equippedText);
            else
                statusLabel.text = LocalizationUtility.Resolve(ownedTextLocalized, ownedText);
            int ownedCount = 0;
            int totalCount = catalog != null && catalog.skins != null ? catalog.skins.Length : 0;
            if (catalog != null && catalog.skins != null)
                for (int i = 0; i < catalog.skins.Length; i++)
                    if (SkinStorage.IsUnlocked(SkinStorage.GetSkinId(catalog.skins[i], i), catalog.GetDefaultSkinId(), catalog.unlockPrefix))
                        ownedCount++;
            bool korean = LocalizationUtility.GetCurrentLanguage() == GameLanguage.Korean;
            bool attendanceSkin = catalog != null && catalog.skins != null && currentIndex < catalog.skins.Length
                && SkinStorage.GetSkinId(catalog.skins[currentIndex], currentIndex) == AttendanceService.DefaultDay7SkinId;
            statusLabel.text = owned
                ? (korean ? $"보유 스킨 {ownedCount}/{totalCount}" : $"Collected {ownedCount}/{totalCount}")
                : attendanceSkin
                    ? (korean ? "획득처 · 상점 또는 30일 출석" : "Winter Gifts or a 30-day streak")
                    : (korean ? "획득처 · 상점의 겨울 선물" : "Available in Winter Gifts");
        }

        if (statusImage != null)
        {
            Sprite sprite = null;
            if (!owned)
                sprite = lockedSprite;
            else if (isEquipped)
                sprite = equippedSprite;
            else
                sprite = ownedSprite;

            statusImage.enabled = sprite != null;
            if (sprite != null)
                statusImage.sprite = sprite;
        }

        if (statusLabel != null)
        {
            bool hideText = hideStatusTextWhenSprite && statusImage != null && statusImage.enabled;
            statusLabel.gameObject.SetActive(!hideText);
        }
    }

    void UpdateApplyVisual(bool owned, bool isEquipped)
    {
        if (applyButtonLabel != null)
            applyButtonLabel.text = !owned
                ? LocalizationUtility.Resolve(lockedTextLocalized, lockedText)
                : isEquipped ? LocalizationUtility.Resolve(equippedTextLocalized, equippedText)
                : LocalizationUtility.Resolve(applyTextLocalized, applyText);

        if (useTextApplyButton && applyButtonImage != null && applyButtonLabel != null)
        {
            applyButtonImage.enabled = true;
            UIRoundedStyle.Apply(applyButtonImage);
            applyButtonImage.color = owned && !isEquipped
                ? new Color32(249, 184, 115, 255) : new Color32(244, 228, 203, 255);
            applyButtonLabel.gameObject.SetActive(true);
            return;
        }

        if (applyButtonImage != null)
        {
            Sprite sprite = null;
            if (!owned)
                sprite = ResolveLocalizedApplySprite(applyLockedSprite, applyLockedSpriteKorean, applyLockedSpriteEnglish);
            else if (isEquipped)
                sprite = ResolveLocalizedApplySprite(applyEquippedSprite, applyEquippedSpriteKorean, applyEquippedSpriteEnglish);
            else
                sprite = ResolveLocalizedApplySprite(applySprite, applySpriteKorean, applySpriteEnglish);

            applyButtonImage.enabled = sprite != null;
            if (sprite != null)
                applyButtonImage.sprite = sprite;
        }

        if (applyButtonLabel != null)
        {
            bool hideText = hideApplyTextWhenSprite && applyButtonImage != null && applyButtonImage.enabled;
            applyButtonLabel.gameObject.SetActive(!hideText);
        }
    }

    void RefreshUI()
    {
        if (catalog == null || catalog.skins == null || catalog.skins.Length == 0)
        {
            if (previewImage != null)
                previewImage.enabled = false;
            UpdateStatusVisual(false, false);
            if (lockedRoot != null)
                lockedRoot.SetActive(useLockedRoot);
            if (applyButton != null)
                applyButton.interactable = false;
            UpdateApplyVisual(false, false);
            return;
        }

        var entry = catalog.skins[currentIndex];
        string skinId = SkinStorage.GetSkinId(entry, currentIndex);
        string defaultId = catalog.GetDefaultSkinId();
        string equippedId = SkinStorage.GetEquippedSkinId(defaultId, catalog.equippedKey);
        bool owned = SkinStorage.IsUnlocked(skinId, defaultId, catalog.unlockPrefix);
        bool isEquipped = skinId == equippedId;

        if (descriptionTitle != null)
            descriptionTitle.text = entry != null
                ? LocalizationUtility.Resolve(entry.previewName, SkinStorage.GetSkinDisplayName(entry)) : string.Empty;
        if (descriptionBody != null)
            descriptionBody.text = entry != null
                ? LocalizationUtility.Resolve(entry.description, string.Empty) : string.Empty;

        if (previewImage != null)
        {
            Sprite preview = null;
            var localizedPreviews = GetLocalizedPreviewSprites();
            if (localizedPreviews != null && currentIndex >= 0 && currentIndex < localizedPreviews.Length)
                preview = localizedPreviews[currentIndex];
            if (preview == null && entry != null)
                preview = entry.sprite;

            previewImage.enabled = preview != null;
            previewImage.sprite = preview;
            if (preview != null)
                previewImage.color = (!owned && tintPreviewWhenLocked) ? lockedPreviewTint : Color.white;
        }

        if (lockedRoot != null)
            lockedRoot.SetActive(useLockedRoot && !owned);

        UpdateStatusVisual(owned, isEquipped);

        if (applyButton != null)
            applyButton.interactable = owned && !isEquipped;

        UpdateApplyVisual(owned, isEquipped);
    }

    Sprite[] GetLocalizedPreviewSprites()
    {
        var language = LocalizationUtility.GetCurrentLanguage();
        if (language == GameLanguage.English && previewSpritesEnglish != null && previewSpritesEnglish.Length > 0)
            return previewSpritesEnglish;
        if (language == GameLanguage.Korean && previewSpritesKorean != null && previewSpritesKorean.Length > 0)
            return previewSpritesKorean;
        return previewSprites;
    }

    Sprite ResolveLocalizedApplySprite(Sprite fallback, Sprite korean, Sprite english)
    {
        var language = LocalizationUtility.GetCurrentLanguage();
        if (language == GameLanguage.English && english != null)
            return english;
        if (language == GameLanguage.Korean && korean != null)
            return korean;
        return fallback;
    }
}
