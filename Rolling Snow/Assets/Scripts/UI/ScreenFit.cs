using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// 기기마다 다른 화면 비율·노치에 맞춰 모든 씬의 UI를 자동으로 맞춘다(씬 수정 없이 런타임에 적용).
// 1) 비율: 기준(1080x1920, 9:16)보다 넓은 화면(폴드·태블릿)은 높이에 맞추고, 길쭉한 화면은 너비에 맞춘다.
//    → 어떤 기기에서도 UI가 화면 밖으로 잘리지 않는다.
// 2) 안전 영역: 위쪽에 붙은 UI는 노치·펀치홀만큼 내리고, 아래쪽에 붙은 UI는 홈 바만큼 올린다.
//    화면 전체로 늘어나는 빈 컨테이너(그림 없는 틀) 안쪽까지 따라 들어가 적용한다.
// 3) 배경: CoverScreen이 붙은 배경은 비율을 유지한 채 화면을 덮는다.
public class ScreenFit : MonoBehaviour
{
    public const float ReferenceAspect = 1080f / 1920f;

    static ScreenFit instance;
    Vector2Int lastSize;
    Rect lastSafeArea;

    // 원래 위치를 기억해 두고 매번 그 위치에서 다시 계산한다(여러 번 적용해도 밀리지 않게).
    static readonly Dictionary<RectTransform, Vector2> OriginalPositions = new Dictionary<RectTransform, Vector2>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Bootstrap()
    {
        if (instance != null) return;
        var go = new GameObject("ScreenFit");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<ScreenFit>();
        SceneManager.sceneLoaded += (_, __) => instance.ApplyNow();
        instance.ApplyNow();
    }

    void Update()
    {
        // 폴드 접기·펴기, 화면 회전 대응
        if (lastSize.x != Screen.width || lastSize.y != Screen.height || lastSafeArea != Screen.safeArea)
            ApplyNow();
    }

    void ApplyNow()
    {
        lastSize = new Vector2Int(Screen.width, Screen.height);
        lastSafeArea = Screen.safeArea;
        ApplyAll(Screen.width, Screen.height, Screen.safeArea);
    }

    public static void ApplyAll(int width, int height, Rect safeArea)
    {
        var destroyed = new List<RectTransform>();
        foreach (var key in OriginalPositions.Keys) if (key == null) destroyed.Add(key);
        foreach (var key in destroyed) OriginalPositions.Remove(key);

        var canvases = FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        foreach (var canvas in canvases)
        {
            if (!canvas.isRootCanvas || canvas.renderMode == RenderMode.WorldSpace) continue;
            var scaler = canvas.GetComponent<CanvasScaler>();
            if (scaler == null || scaler.uiScaleMode != CanvasScaler.ScaleMode.ScaleWithScreenSize) continue;

            float scale = ApplyMatch(scaler, width, height);
            var root = (RectTransform)canvas.transform;
            ApplySafeAreaToChildren(root, width, height, safeArea, scale);
            foreach (var cover in root.GetComponentsInChildren<CoverScreen>(true))
                cover.Apply(((RectTransform)root).rect.size);
        }
    }

    // 기준보다 넓으면 높이 기준(1), 길쭉하면 너비 기준(0). 반환값: 화면 픽셀 / UI 단위
    public static float ApplyMatch(CanvasScaler scaler, int width, int height)
    {
        float aspect = height > 0 ? (float)width / height : ReferenceAspect;
        scaler.matchWidthOrHeight = MatchFor(aspect);
        var r = scaler.referenceResolution;
        return scaler.matchWidthOrHeight >= 0.5f ? height / r.y : width / r.x;
    }

    public static float MatchFor(float aspect)
    {
        return aspect > ReferenceAspect + 0.001f ? 1f : 0f;
    }

    static void ApplySafeAreaToChildren(RectTransform parent, int width, int height, Rect safeArea, float scale)
    {
        for (int i = 0; i < parent.childCount; i++)
        {
            if (!(parent.GetChild(i) is RectTransform child)) continue;
            if (IsFullScreenContainer(child))
                ApplySafeAreaToChildren(child, width, height, safeArea, scale);
            else
                ApplySafeArea(child, width, height, safeArea, scale);
        }
    }

    // 화면 전체로 늘어나고 그림이 없는 틀: 안쪽 요소의 위·아래 앵커가 곧 화면 위·아래다.
    // (팝업 뒤 반투명 배경처럼 그림이 있는 전체 화면 요소는 안쪽을 건드리지 않는다)
    public static bool IsFullScreenContainer(RectTransform rt)
    {
        if (rt.anchorMin != Vector2.zero || rt.anchorMax != Vector2.one) return false;
        if (rt.offsetMin.sqrMagnitude > 1f || rt.offsetMax.sqrMagnitude > 1f) return false;
        var image = rt.GetComponent<Image>();
        return image == null || image.sprite == null;
    }

    static void ApplySafeArea(RectTransform rt, int width, int height, Rect safeArea, float scale)
    {
        if (scale <= 0f) return;
        bool top = Mathf.Approximately(rt.anchorMin.y, 1f) && Mathf.Approximately(rt.anchorMax.y, 1f);
        bool bottom = Mathf.Approximately(rt.anchorMin.y, 0f) && Mathf.Approximately(rt.anchorMax.y, 0f);
        if (!top && !bottom) return;

        if (!OriginalPositions.TryGetValue(rt, out var original))
        {
            original = rt.anchoredPosition;
            OriginalPositions[rt] = original;
        }
        float topInset = Mathf.Max(0f, height - safeArea.yMax) / scale;
        float bottomInset = Mathf.Max(0f, safeArea.yMin) / scale;
        rt.anchoredPosition = original + new Vector2(0f, top ? -topInset : bottomInset);
    }
}
