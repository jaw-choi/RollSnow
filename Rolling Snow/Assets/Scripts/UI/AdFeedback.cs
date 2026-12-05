using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class AdFeedback : MonoBehaviour
{
    static AdFeedback instance;
    TextMeshProUGUI label;
    GameObject board;
    float expires;
    static bool Korean => LocalizationUtility.GetCurrentLanguage() == GameLanguage.Korean;
    public static void ShowStatus(RewardedAdStatus status)
    {
        switch (status)
        {
            case RewardedAdStatus.Loading: Show(Korean ? "광고를 준비하고 있어요.\n잠시 후 다시 눌러 주세요." : "Preparing an ad.\nPlease try again shortly."); break;
            case RewardedAdStatus.Unavailable:
            case RewardedAdStatus.Failed: Show(Korean ? "지금은 광고를 볼 수 없어요.\n연결을 확인하고 다시 시도해 주세요." : "An ad is unavailable right now.\nCheck your connection and try again."); break;
            case RewardedAdStatus.Busy: Show(Korean ? "광고가 이미 진행 중이에요." : "An ad is already in progress."); break;
            case RewardedAdStatus.Incomplete: Show(Korean ? "시청을 완료하지 않아 보상이 없어요.\n준비되면 다시 도전해 주세요." : "The ad ended without a reward.\nComplete an ad to receive the gift."); break;
            case RewardedAdStatus.Rewarded: Show(Korean ? "광고 보상을 받았어요!" : "Your ad reward was received!"); break;
        }
    }
    public static void ShowCooldown(double seconds)
    {
        int remaining = Mathf.CeilToInt((float)seconds);
        Show(Korean ? $"다음 광고 보상까지 {remaining}초 남았어요." : $"Next ad reward in {remaining} seconds.");
    }
    public static void Show(string text)
    {
        if (instance == null)
        {
            var root = new GameObject("AdFeedback", typeof(RectTransform));
            instance = root.AddComponent<AdFeedback>();
            DontDestroyOnLoad(root); instance.Build();
        }
        instance.label.text = text; instance.board.SetActive(true);
        instance.expires = Time.realtimeSinceStartup + 5;
    }
    void Build()
    {
        var canvas = gameObject.AddComponent<Canvas>();canvas.renderMode = RenderMode.ScreenSpaceOverlay;canvas.sortingOrder = 1500;
        var scaler = gameObject.AddComponent<CanvasScaler>();scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;scaler.referenceResolution = new Vector2(1080,1920);scaler.matchWidthOrHeight = .5f;
        board = new GameObject("Notice",typeof(RectTransform),typeof(Image));board.transform.SetParent(transform,false);
        var r=(RectTransform)board.transform;r.anchorMin=r.anchorMax=new Vector2(.5f,0);r.anchoredPosition=new Vector2(0,440);r.sizeDelta=new Vector2(940,190);
        var image=board.GetComponent<Image>();UIRoundedStyle.Apply(image);image.color=new Color32(89,50,26,255);image.raycastTarget=false;
        var text=new GameObject("Message",typeof(RectTransform),typeof(TextMeshProUGUI));text.transform.SetParent(board.transform,false);
        var rect=(RectTransform)text.transform;rect.anchorMin=Vector2.zero;rect.anchorMax=Vector2.one;rect.offsetMin=new Vector2(36,24);rect.offsetMax=new Vector2(-36,-24);
        label=text.GetComponent<TextMeshProUGUI>();var config=Resources.Load<TutorialConfig>("Tutorial/TutorialConfig");if(config!=null)label.font=config.font;
        label.fontSharedMaterial=Resources.Load<Material>("UI/ReadableBody");
        label.fontSize=42;label.alignment=TextAlignmentOptions.Center;label.color=new Color32(255,248,234,255);label.raycastTarget=false;label.richText=false;
    }
    void Update(){if(board.activeSelf&&Time.realtimeSinceStartup>=expires)board.SetActive(false);}
    void OnDestroy(){if(instance==this)instance=null;}
}
