using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

// 기기별 UI 배치 확인용: 각 씬의 UI를 여러 해상도로 PNG 저장한다.
// 실행: Unity -batchmode -projectPath . -executeMethod UIScreenshotTool.CaptureAll -uiShotsOut <폴더> -quit
// 런타임(Start 이후)에 채워지는 내용은 보이지 않고, 씬에 배치된 그대로의 레이아웃만 확인한다.
public static class UIScreenshotTool
{
    // 기기 이름, 해상도, 안전 영역(위·아래로 가려지는 픽셀: 노치·펀치홀·홈 바)
    static readonly (string name, int w, int h, int top, int bottom)[] Devices =
    {
        ("iPhoneSE_16x9", 750, 1334, 0, 0),
        ("iPhone15_19.5x9", 1179, 2556, 177, 102),
        ("GalaxyA_20x9", 1080, 2400, 90, 0),
        ("Fold_inner", 1812, 2176, 60, 0),
        ("iPad_3x4", 1620, 2160, 0, 40),
    };

    public static void CaptureAll()
    {
        string outDir = GetArg("-uiShotsOut") ?? "Temp/UIShots";
        Directory.CreateDirectory(outDir);
        foreach (var s in EditorBuildSettings.scenes)
        {
            if (!s.enabled) continue;
            EditorSceneManager.OpenScene(s.path, OpenSceneMode.Single);
            string sceneName = Path.GetFileNameWithoutExtension(s.path);
            foreach (var d in Devices)
                Capture(Path.Combine(outDir, $"{sceneName}__{d.name}.png"), d.w, d.h, d.top, d.bottom);
        }
        Debug.Log($"UIScreenshotTool: done -> {outDir}");
    }

    static void Capture(string path, int w, int h, int top, int bottom)
    {
        var safeArea = new Rect(0, bottom, w, h - top - bottom);
        var camGo = new GameObject("UIShotCamera");
        var cam = camGo.AddComponent<Camera>();
        var sceneCam = Camera.main;
        if (sceneCam != null) cam.CopyFrom(sceneCam);
        else { cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = Color.gray; }
        var rt = new RenderTexture(w, h, 24);
        cam.targetTexture = rt;

        var canvases = Object.FindObjectsByType<Canvas>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        var modes = new RenderMode[canvases.Length];
        var cams = new Camera[canvases.Length];
        var dists = new float[canvases.Length];
        for (int i = 0; i < canvases.Length; i++)
        {
            var c = canvases[i];
            modes[i] = c.renderMode; cams[i] = c.worldCamera; dists[i] = c.planeDistance;
            if (!c.isRootCanvas || c.renderMode == RenderMode.WorldSpace) continue;
            c.renderMode = RenderMode.ScreenSpaceCamera;
            c.worldCamera = cam;
            c.planeDistance = 1f + (100 - Mathf.Clamp(c.sortingOrder, -99, 99)) * 0.01f;
        }

        // CanvasScaler는 Screen 크기가 아니라 카메라 출력 크기를 기준으로 다시 계산되도록 강제 갱신
        // 실제 기기에서 런타임에 적용되는 것과 같은 화면 맞춤을 매 단계 적용(노치 영역은 빨간 띠로 표시)
        for (int pass = 0; pass < 3; pass++)
        {
            ScreenFit.ApplyAll(w, h, safeArea);
            cam.Render();
            foreach (var scaler in Object.FindObjectsByType<CanvasScaler>(FindObjectsSortMode.None))
                scaler.SendMessage("Handle", SendMessageOptions.DontRequireReceiver);
            Canvas.ForceUpdateCanvases();
            foreach (var c in canvases)
                LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)c.transform);
        }
        cam.Render();

        RenderTexture.active = rt;
        var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
        var red = new Color(1f, 0f, 0f, 1f);
        for (int y = h - top; y < h; y += 2) for (int x = 0; x < w; x += 2) tex.SetPixel(x, y, red);
        for (int y = 0; y < bottom; y += 2) for (int x = 0; x < w; x += 2) tex.SetPixel(x, y, red);
        tex.Apply();
        File.WriteAllBytes(path, tex.EncodeToPNG());
        RenderTexture.active = null;

        for (int i = 0; i < canvases.Length; i++)
        {
            canvases[i].renderMode = modes[i]; canvases[i].worldCamera = cams[i]; canvases[i].planeDistance = dists[i];
        }
        cam.targetTexture = null;
        Object.DestroyImmediate(tex);
        Object.DestroyImmediate(rt);
        Object.DestroyImmediate(camGo);
    }

    static string GetArg(string name)
    {
        var args = System.Environment.GetCommandLineArgs();
        int i = System.Array.IndexOf(args, name);
        return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
    }
}
