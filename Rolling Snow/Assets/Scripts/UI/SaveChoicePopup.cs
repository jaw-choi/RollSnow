using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// 구글 계정에 이미 클라우드 기록이 있을 때 "이 기기 기록"과 "클라우드 기록" 중 하나를 고르게 하는 창.
// 두 기록을 골드·스킨·업적으로 나란히 보여 주고, 고른 쪽이 남는다는 것을 알려 준다.
// 최고 점수는 고르지 않고 높은 쪽이 자동으로 남는다(아래 안내 문구).
public sealed class SaveChoicePopup : MonoBehaviour
{
    static readonly Color32 Cream = new Color32(245, 227, 204, 255);
    static readonly Color32 Brown = new Color32(89, 50, 26, 255);
    static readonly Color32 Orange = new Color32(246, 183, 115, 255);

    Action<bool> onChosen;

    public static SaveChoicePopup Show(SaveSnapshot local, SaveSnapshot cloud, Action<bool> onChosen)
    {
        var root = new GameObject("SaveChoicePopup", typeof(RectTransform));
        DontDestroyOnLoad(root);
        var popup = root.AddComponent<SaveChoicePopup>();
        popup.onChosen = onChosen;
        popup.Build(local, cloud);
        return popup;
    }

    static bool Korean => LocalizationUtility.GetCurrentLanguage() == GameLanguage.Korean;

    void Build(SaveSnapshot local, SaveSnapshot cloud)
    {
        var canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 1400; // 안내 문구(1500)보다는 아래
        var scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1080, 1920);
        scaler.matchWidthOrHeight = 0f;
        gameObject.AddComponent<GraphicRaycaster>();

        var dim = Box("Dim", transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Color(0, 0, 0, 0.6f), rounded: false);
        dim.raycastTarget = true; // 뒤 화면을 누르지 못하게

        var panel = Box("Panel", transform, new Vector2(.5f, .5f), new Vector2(.5f, .5f), Vector2.zero, new Vector2(960, 1080), Cream);

        Label(panel.transform, Korean ? "어떤 기록을 쓸까요?" : "Which progress to keep?", 58, Brown, new Vector2(0, 430), new Vector2(880, 90));
        Label(panel.transform,
            Korean ? "이 구글 계정에 저장된 기록이 있어요.\n고른 기록만 남고, 다른 쪽은 사라져요."
                   : "This Google account already has saved progress.\nOnly the one you pick is kept.",
            36, Brown, new Vector2(0, 320), new Vector2(880, 120));

        Option(panel.transform, new Vector2(-225, -40), Korean ? "이 기기" : "This device", local, false);
        Option(panel.transform, new Vector2(225, -40), Korean ? "클라우드" : "Cloud", cloud, true);

        int best = Mathf.Max(local.HighScore, cloud.HighScore); // 최고 점수는 고르지 않고 높은 쪽이 자동으로 남는다
        Label(panel.transform, Korean ? $"최고 점수는 더 높은 {best}점으로 맞춰요." : $"Best score keeps the higher one: {best}.",
            32, new Color32(120, 80, 50, 255), new Vector2(0, -440), new Vector2(880, 60));
    }

    void Option(Transform parent, Vector2 pos, string title, SaveSnapshot snap, bool pickCloud)
    {
        var card = Box(pickCloud ? "UseCloud" : "UseDevice", parent, new Vector2(.5f, .5f), new Vector2(.5f, .5f), pos, new Vector2(420, 600), Orange);
        card.raycastTarget = true;
        var button = card.gameObject.AddComponent<Button>();
        button.targetGraphic = card;
        button.onClick.AddListener(() => Choose(pickCloud));

        Label(card.transform, title, 50, Brown, new Vector2(0, 220), new Vector2(380, 80));
        string lines = Korean
            ? $"골드  {snap.Gold}\n스킨  {snap.UnlockedSkins}개\n업적  {snap.CompletedAchievements}개"
            : $"Gold  {snap.Gold}\nSkins  {snap.UnlockedSkins}\nAchievements  {snap.CompletedAchievements}";
        var body = Label(card.transform, lines, 40, Brown, new Vector2(0, 10), new Vector2(380, 300));
        body.lineSpacing = 20;

        var pick = Box("Pick", card.transform, new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(0, -225), new Vector2(340, 100), Brown);
        Label(pick.transform, Korean ? "이걸로 하기" : "Use this", 40, Cream, Vector2.zero, new Vector2(320, 90));
    }

    void Choose(bool pickCloud)
    {
        var callback = onChosen;
        onChosen = null;
        Destroy(gameObject);
        callback?.Invoke(pickCloud);
    }

    static Image Box(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 pos, Vector2 size, Color color, bool rounded = true)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        var rt = (RectTransform)go.transform;
        rt.anchorMin = anchorMin;
        rt.anchorMax = anchorMax;
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
        var image = go.GetComponent<Image>();
        if (rounded) UIRoundedStyle.Apply(image);
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    static TextMeshProUGUI Label(Transform parent, string text, float size, Color color, Vector2 pos, Vector2 box)
    {
        var go = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
        go.transform.SetParent(parent, false);
        var rt = (RectTransform)go.transform;
        rt.anchoredPosition = pos;
        rt.sizeDelta = box;
        var label = go.GetComponent<TextMeshProUGUI>();
        var config = Resources.Load<TutorialConfig>("Tutorial/TutorialConfig");
        if (config != null) label.font = config.font;
        var plain = Resources.Load<Material>("UI/ReadableBody"); // 기본 재질의 굵은 외곽선이 어두운 글자를 뭉개 보이게 해서 외곽선 없는 재질 사용
        if (plain != null) label.fontSharedMaterial = plain;
        label.text = text;
        label.fontSize = size;
        label.enableAutoSizing = true;
        label.fontSizeMin = size * 0.6f;
        label.fontSizeMax = size;
        label.alignment = TextAlignmentOptions.Center;
        label.color = color;
        label.raycastTarget = false;
        label.richText = false;
        return label;
    }
}
