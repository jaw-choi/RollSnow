using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

// 랭킹 창 배치 확인용 캡처(ROLLSNOW_SHOT_DIR 있을 때만 파일 저장). Firebase 없이 열리므로 목록은 비어 있다.
public class RankingPanelCaptureTests
{
    [UnityTest]
    public IEnumerator Capture_RankingPanel()
    {
        LogAssert.ignoreFailingMessages = true;
        SceneManager.LoadScene("01_MainMenu");
        yield return null;
        yield return null;

        MonoBehaviour panel = null;
        foreach (var mb in Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (mb.GetType().Name == "RankingPanelUI") panel = mb;
        Assert.IsNotNull(panel, "RankingPanelUI 없음");
        panel.gameObject.SetActive(true);
        panel.SendMessage("OpenAndRefresh");
        yield return new WaitForSecondsRealtime(1.5f);

        string dir = System.Environment.GetEnvironmentVariable("ROLLSNOW_SHOT_DIR");
        if (string.IsNullOrEmpty(dir)) yield break;
        var sb = new System.Text.StringBuilder();
        Dump(panel.transform, 0, sb);
        System.IO.File.WriteAllText(System.IO.Path.Combine(dir, "ranking_tree.txt"), sb.ToString());
        Capture(System.IO.Path.Combine(dir, "ranking_phone.png"), 1080, 2400);
        Capture(System.IO.Path.Combine(dir, "ranking_ipad.png"), 1620, 2160);
    }

    static void Dump(Transform t, int depth, System.Text.StringBuilder sb)
    {
        var rt = t as RectTransform;
        string text = "";
        foreach (var c in t.GetComponents<Component>())
        {
            var p = c != null ? c.GetType().GetProperty("text") : null;
            if (p != null && p.PropertyType == typeof(string)) text = " text='" + (p.GetValue(c) as string)?.Replace("\n", "\\n") + "'";
        }
        sb.AppendLine($"{new string(' ', depth * 2)}{t.name} active={t.gameObject.activeSelf}"
                      + (rt != null ? $" amin={rt.anchorMin} amax={rt.anchorMax} pos={rt.anchoredPosition} size={rt.sizeDelta} scale={rt.localScale.x:0.##}" : "") + text);
        for (int i = 0; i < t.childCount; i++)
            if (t.GetChild(i).name.IndexOf("Clone") < 0) Dump(t.GetChild(i), depth + 1, sb);
    }

    // Overlay 캔버스는 카메라 출력에 안 찍히므로 잠깐 카메라 캔버스로 바꿔 찍는다.
    static void Capture(string path, int w, int h)
    {
        var camGo = new GameObject("ShotCam");
        var cam = camGo.AddComponent<Camera>();
        if (Camera.main != null) cam.CopyFrom(Camera.main);
        var rt = new RenderTexture(w, h, 24);
        cam.targetTexture = rt;
        var canvases = Object.FindObjectsByType<Canvas>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        var modes = new RenderMode[canvases.Length];
        for (int i = 0; i < canvases.Length; i++)
        {
            modes[i] = canvases[i].renderMode;
            if (!canvases[i].isRootCanvas || modes[i] == RenderMode.WorldSpace) continue;
            canvases[i].renderMode = RenderMode.ScreenSpaceCamera;
            canvases[i].worldCamera = cam;
            canvases[i].planeDistance = 1f + (100 - Mathf.Clamp(canvases[i].sortingOrder, -99, 99)) * 0.01f;
        }
        for (int pass = 0; pass < 3; pass++)
        {
            cam.Render();
            Canvas.ForceUpdateCanvases();
        }
        cam.Render();
        RenderTexture.active = rt;
        var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
        tex.Apply();
        System.IO.File.WriteAllBytes(path, tex.EncodeToPNG());
        RenderTexture.active = null;
        for (int i = 0; i < canvases.Length; i++) canvases[i].renderMode = modes[i];
        cam.targetTexture = null;
        Object.Destroy(tex);
        Object.Destroy(rt);
        Object.Destroy(camGo);
    }
}
