using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

// 기기마다 다른 화면 비율에 맞도록 씬 UI의 앵커를 다시 잡는 일회성 도구(위치는 기준 해상도에서 그대로 유지).
// 실행: Unity -batchmode -projectPath . -executeMethod UIAnchorFixer.FixAllScenes -quit
//
// 규칙 (기준 1080x1920)
// - 화면 전체 크기의 빈 틀(Figma 프레임, 그림 없음): 화면 전체로 늘리고 안쪽도 같은 규칙을 적용한다.
//   이미 화면 전체로 늘어나는 빈 컨테이너도 안쪽으로 따라 들어간다.
//   틀 안의 맨 뒤 배경 이미지는 가운데 기준 + CoverScreen(비율 유지하며 화면 덮기).
// - 틀 안의 나머지 요소와 캔버스 바로 아래 요소: 가로는 가운데(틀 안) 또는 원래대로(캔버스 바로 아래),
//   세로는 중심이 위쪽 1/4이면 위, 아래쪽 1/4이면 아래, 그 사이면 가운데에 붙인다.
//   → 길쭉한 폰에서는 상단 UI가 위로, 하단 버튼이 아래로 붙고, 넓은 기기에서는 9:16 구성이 가운데 유지.
// - 이미 늘어나는 앵커(stretch)를 쓰는 요소, 화면보다 긴 스크롤 틀은 건드리지 않는다.
public static class UIAnchorFixer
{
    static readonly Vector2 Reference = new Vector2(1080f, 1920f);
    const float EdgeZone = 0.25f;

    public static void FixAllScenes()
    {
        var log = new StringBuilder();
        foreach (var s in EditorBuildSettings.scenes)
        {
            if (!s.enabled) continue;
            var scene = EditorSceneManager.OpenScene(s.path, OpenSceneMode.Single);
            int changed = 0;
            foreach (var go in scene.GetRootGameObjects())
            foreach (var canvas in go.GetComponentsInChildren<Canvas>(true))
            {
                if (!canvas.isRootCanvas || canvas.renderMode == RenderMode.WorldSpace) continue;
                var scaler = canvas.GetComponent<CanvasScaler>();
                if (scaler == null || scaler.uiScaleMode != CanvasScaler.ScaleMode.ScaleWithScreenSize) continue;
                changed += FixChildren((RectTransform)canvas.transform, scaler.referenceResolution, false, log);
            }
            if (changed > 0)
            {
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
            }
            log.AppendLine($"{s.path}: {changed} changed");
        }
        Debug.Log("UIAnchorFixer:\n" + log);
    }

    static int FixChildren(RectTransform parent, Vector2 parentSize, bool insideFrame, StringBuilder log)
    {
        int changed = 0;
        var children = new List<RectTransform>();
        for (int i = 0; i < parent.childCount; i++)
            if (parent.GetChild(i) is RectTransform c) children.Add(c);

        for (int i = 0; i < children.Count; i++)
        {
            var rt = children[i];
            if (ScreenFit.IsFullScreenContainer(rt))
            {
                changed += FixChildren(rt, parentSize, insideFrame, log);
                continue;
            }
            if (rt.anchorMin != rt.anchorMax) continue; // 그 밖의 stretch: 이미 화면에 맞춰 늘어남

            if (IsFrame(rt))
            {
                var offset = CenterInParent(rt, parentSize) - parentSize * 0.5f;
                if (offset.magnitude > 10f)
                {
                    log.AppendLine($"  skip   {Path(rt)} (틀이 화면 가운데가 아님: {offset})");
                    continue;
                }
                StretchFrame(rt, parentSize);
                log.AppendLine($"  frame  {Path(rt)}");
                changed++;
                changed += FixChildren(rt, parentSize, true, log);
                continue;
            }

            if (insideFrame && i == 0 && IsBackground(rt))
            {
                Reanchor(rt, parentSize, new Vector2(0.5f, 0.5f), true);
                if (rt.GetComponent<CoverScreen>() == null) rt.gameObject.AddComponent<CoverScreen>();
                log.AppendLine($"  cover  {Path(rt)}");
                changed++;
                continue;
            }

            if (VisualSize(rt).y > parentSize.y * 1.05f) continue; // 화면보다 긴 스크롤 내용은 원래 앵커 유지

            float centerY = CenterInParent(rt, parentSize).y / parentSize.y; // 0(아래)~1(위)
            float ay = centerY > 1f - EdgeZone ? 1f : centerY < EdgeZone ? 0f : 0.5f;
            float ax = insideFrame ? 0.5f : rt.anchorMin.x;
            var target = new Vector2(ax, ay);
            if (rt.anchorMin == target) continue;
            Reanchor(rt, parentSize, target, false);
            log.AppendLine($"  anchor {Path(rt)} -> ({ax:0.#},{ay:0.#})");
            changed++;
        }
        return changed;
    }

    static bool IsFrame(RectTransform rt)
    {
        var size = VisualSize(rt);
        var image = rt.GetComponent<Image>();
        return rt.childCount > 0 && (image == null || image.sprite == null)
               && Mathf.Abs(size.x - Reference.x) <= Reference.x * 0.05f
               && Mathf.Abs(size.y - Reference.y) <= Reference.y * 0.05f;
    }

    static bool IsBackground(RectTransform rt)
    {
        return rt.GetComponent<Image>() != null
               && VisualSize(rt).x >= Reference.x * 0.95f && VisualSize(rt).y >= Reference.y * 0.95f;
    }

    // 부모 왼쪽 아래 기준 좌표로 요소의 중심(점 앵커 전제)
    static Vector2 CenterInParent(RectTransform rt, Vector2 parentSize)
    {
        var anchorRef = Vector2.Scale(rt.anchorMin, parentSize);
        return anchorRef + rt.anchoredPosition + Vector2.Scale(new Vector2(0.5f, 0.5f) - rt.pivot, VisualSize(rt));
    }

    // 화면에 보이는 크기(크기 배율 포함)
    static Vector2 VisualSize(RectTransform rt)
    {
        return Vector2.Scale(rt.sizeDelta, rt.localScale);
    }

    static void Reanchor(RectTransform rt, Vector2 parentSize, Vector2 anchor, bool centerPivot)
    {
        Undo.RecordObject(rt, "Reanchor");
        var center = CenterInParent(rt, parentSize);
        var size = rt.sizeDelta;
        if (centerPivot) rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchorMin = rt.anchorMax = anchor;
        rt.sizeDelta = size;
        var anchorRef = Vector2.Scale(anchor, parentSize);
        rt.anchoredPosition = center - anchorRef - Vector2.Scale(new Vector2(0.5f, 0.5f) - rt.pivot, VisualSize(rt));
        KeepInsideScreen(rt, parentSize);
    }

    // 아래·위에 붙은 요소가 원래 디자인에서 화면 밖으로 잘려 있었다면 화면 안으로 들인다.
    static void KeepInsideScreen(RectTransform rt, Vector2 parentSize)
    {
        if (rt.anchorMin.y != rt.anchorMax.y || (rt.anchorMin.y != 0f && rt.anchorMin.y != 1f)) return;
        float half = VisualSize(rt).y * 0.5f;
        float centerFromAnchor = rt.anchoredPosition.y + (0.5f - rt.pivot.y) * VisualSize(rt).y;
        const float margin = 16f;
        if (rt.anchorMin.y == 0f && centerFromAnchor - half < margin)
            rt.anchoredPosition += new Vector2(0f, margin - (centerFromAnchor - half));
        if (rt.anchorMin.y == 1f && centerFromAnchor + half > -margin)
            rt.anchoredPosition -= new Vector2(0f, (centerFromAnchor + half) + margin);
    }

    // 틀을 화면 전체로 늘린다. 기준 해상도에서는 원래 위치와 같다(틀이 화면 가운데에 있었다는 전제).
    static void StretchFrame(RectTransform rt, Vector2 parentSize)
    {
        Undo.RecordObject(rt, "Stretch frame");
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
    }

    static string Path(Transform t)
    {
        return t.parent == null ? t.name : Path(t.parent) + "/" + t.name;
    }
}
