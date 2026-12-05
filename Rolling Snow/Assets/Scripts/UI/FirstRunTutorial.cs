using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TMPro;
using System.Collections;

// 첫 판에만 나오는 "탭하면 방향 전환" 안내.
// 게임 화면이 뜨면 시간을 멈추고, 그림 두 장을 번갈아 보여 주며 탭을 유도한다.
// 손을 떼는 순간 안내가 사라지며 바로 게임이 이어진다(그 탭으로 방향이 바뀌지는 않음).
public class FirstRunTutorial : MonoBehaviour
{
    public const string DoneKey = "Tutorial.TapToTurn.Done";
    const string GameSceneName = "04_GameScene";
    const float FadeSeconds = 0.25f;

    static FirstRunTutorial instance;

    TutorialConfig config;
    CanvasGroup group;
    Image frameImage;
    RectTransform frameRect;
    int frameIndex;
    float frameTimer;
    bool ready;
    bool pressed;
    bool finishing;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Bootstrap()
    {
        SceneManager.sceneLoaded -= HandleSceneLoaded;
        SceneManager.sceneLoaded += HandleSceneLoaded;
        TryShow(SceneManager.GetActiveScene());
    }

    static void HandleSceneLoaded(Scene scene, LoadSceneMode mode) => TryShow(scene);

    public static void ResetForTesting()
    {
        PlayerPrefs.DeleteKey(DoneKey);
    }

    static void TryShow(Scene scene)
    {
        if (scene.name != GameSceneName || instance != null || PlayerPrefs.GetInt(DoneKey, 0) == 1)
            return;
        var config = Resources.Load<TutorialConfig>("Tutorial/TutorialConfig");
        if (config == null || config.frames == null || config.frames.Length == 0)
            return;
        instance = new GameObject("FirstRunTutorial").AddComponent<FirstRunTutorial>();
        instance.config = config;
    }

    IEnumerator Start()
    {
        yield return null; // GameManager가 판을 준비한 다음 프레임에 멈춘다
        Build();
        Time.timeScale = 0f;
        ready = true;
    }

    void Build()
    {
        var canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 500;
        var scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1080f, 1920f);
        group = gameObject.AddComponent<CanvasGroup>();
        group.alpha = 0f;

        var dim = NewChild<Image>("Dim");
        dim.color = new Color(0.05f, 0.1f, 0.18f, 0.72f);
        var dimRect = dim.rectTransform;
        dimRect.anchorMin = Vector2.zero;
        dimRect.anchorMax = Vector2.one;
        dimRect.offsetMin = dimRect.offsetMax = Vector2.zero;

        frameImage = NewChild<Image>("Frame");
        frameImage.sprite = config.frames[0];
        frameImage.preserveAspect = true;
        frameImage.raycastTarget = false;
        frameRect = frameImage.rectTransform;
        frameRect.sizeDelta = new Vector2(620f, 620f);
        frameRect.anchoredPosition = new Vector2(0f, 120f);

        var messageBacking = NewChild<Image>("MessageBacking");
        UIRoundedStyle.Apply(messageBacking);
        messageBacking.color = new Color32(89, 50, 26, 255);
        messageBacking.raycastTarget = false;
        messageBacking.rectTransform.sizeDelta = new Vector2(980f, 300f);
        messageBacking.rectTransform.anchoredPosition = new Vector2(0f, -330f);

        var label = NewChild<TextMeshProUGUI>("Message");
        if (config.font != null) label.font = config.font;
        label.text = LocalizationUtility.GetCurrentLanguage() == GameLanguage.Korean
            ? "화면 어디든 탭하면 좌우 방향이 바뀌어요!\n나무 · 바위 · 가장자리를 피하세요\n탭해서 시작하세요"
            : "Tap anywhere to switch direction!\nAvoid trees, rocks and the edges\nTap to start";
        label.alignment = TextAlignmentOptions.Center;
        label.fontSize = 48f;
        label.color = Color.white;
        label.outlineWidth = 0.08f;
        label.outlineColor = new Color32(107, 62, 30, 255);
        label.raycastTarget = false;
        label.rectTransform.sizeDelta = new Vector2(900f, 250f);
        label.rectTransform.anchoredPosition = new Vector2(0f, -330f);

        ScreenFit.ApplyAll(Screen.width, Screen.height, Screen.safeArea);
    }

    T NewChild<T>(string name) where T : Component
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(transform, false);
        return go.AddComponent<T>();
    }

    void Update()
    {
        if (!ready) return;
        float dt = Time.unscaledDeltaTime;

        if (finishing)
        {
            group.alpha = Mathf.MoveTowards(group.alpha, 0f, dt / FadeSeconds);
            if (group.alpha <= 0f) Destroy(gameObject);
            return;
        }

        group.alpha = Mathf.MoveTowards(group.alpha, 1f, dt / FadeSeconds);

        // 그림 두 장 번갈아 보여 주기 + 살짝 숨 쉬는 크기 변화로 자연스럽게
        frameTimer += dt;
        if (frameTimer >= config.frameSeconds)
        {
            frameTimer -= config.frameSeconds;
            frameIndex = (frameIndex + 1) % config.frames.Length;
            frameImage.sprite = config.frames[frameIndex];
        }
        float pulse = 1f + 0.03f * Mathf.Sin(Time.unscaledTime * Mathf.PI * 2f / (config.frameSeconds * 2f));
        frameRect.localScale = new Vector3(pulse, pulse, 1f);

        var pointer = Pointer.current;
        if (pointer == null) return;
        if (pointer.press.wasPressedThisFrame) pressed = true;
        if (pressed && pointer.press.wasReleasedThisFrame) Finish();
    }

    void Finish()
    {
        finishing = true;
        PlayerPrefs.SetInt(DoneKey, 1);
        PlayerPrefs.Save();
        Time.timeScale = 1f;
        AudioManager.instance?.PlaySfx(AudioManager.Sfx.Select);
    }

    void OnDestroy()
    {
        if (instance == this) instance = null;
        if (!finishing && Time.timeScale == 0f && ready)
            Time.timeScale = 1f; // 씬이 바뀌며 사라질 때 멈춘 채로 남지 않게
    }
}
