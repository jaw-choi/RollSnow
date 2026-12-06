using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

// 실제 씬을 띄워 확인하는 테스트. 게임 코드(Assembly-CSharp)를 참조할 수 없어 이름·PlayerPrefs 키로 확인한다.
public class ScrollAndTutorialTests
{
    const string TutorialKey = "Tutorial.TapToTurn.Done";
    string savedTutorial;

    [SetUp]
    public void SetUp()
    {
        LogAssert.ignoreFailingMessages = true; // 오프라인 Firebase·광고 초기화 경고는 이 테스트 대상이 아님
        savedTutorial = PlayerPrefs.HasKey(TutorialKey) ? PlayerPrefs.GetInt(TutorialKey).ToString() : null;
    }

    [TearDown]
    public void TearDown()
    {
        if (savedTutorial == null) PlayerPrefs.DeleteKey(TutorialKey);
        else PlayerPrefs.SetInt(TutorialKey, int.Parse(savedTutorial));
        Time.timeScale = 1f;
    }

    [UnityTest]
    [TestCase("02_Achievement", ExpectedResult = null)]
    [TestCase("03_Shop", ExpectedResult = null)]
    public IEnumerator ScrollViews_ScrollToEnd(string sceneName)
    {
        SceneManager.LoadScene(sceneName);
        yield return null;
        yield return null;
        yield return new WaitForSecondsRealtime(0.5f); // 런타임에 목록이 채워질 시간

        var scrolls = Object.FindObjectsByType<ScrollRect>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        Assert.IsNotEmpty(scrolls, $"{sceneName}: ScrollRect 없음");
        foreach (var s in scrolls)
        {
            if (!s.vertical) continue;
            Canvas.ForceUpdateCanvases();
            var viewport = s.viewport != null ? s.viewport : (RectTransform)s.transform;
            float viewH = viewport.rect.height, contentH = s.content.rect.height;
            Debug.Log($"[ScrollCheck] {sceneName}/{s.name}: viewport={viewport.rect.size} content={s.content.rect.size}");
            Assert.Greater(viewH, 10f, $"{s.name}: 보이는 영역 높이가 0에 가까움");
            if (contentH <= viewH + 1f) continue; // 내용이 한 화면에 다 들어가면 스크롤할 필요 없음

            s.verticalNormalizedPosition = 1f;
            yield return null;
            float top = s.content.anchoredPosition.y;
            s.verticalNormalizedPosition = 0f;
            yield return null;
            float bottom = s.content.anchoredPosition.y;
            Assert.AreEqual(contentH - viewH, bottom - top, 2f, $"{s.name}: 끝까지 스크롤되지 않음");
        }
    }

    // 스크롤하면 내용이 눈 지붕(제목) 밑으로 들어가야 하고, 안내 문구는 목록과 함께 움직여야 한다(2026-12-06)
    [UnityTest]
    [TestCase("02_Achievement", "AchievementTitle", "AchievementHint", ExpectedResult = null)]
    [TestCase("03_Shop", "ShopTitle", "GiftContentsHint", ExpectedResult = null)]
    public IEnumerator ScrollViews_ContentGoesUnderTitle_AndHintScrolls(string sceneName, string titleName, string hintName)
    {
        SceneManager.LoadScene(sceneName);
        yield return null;
        yield return new WaitForSecondsRealtime(0.5f);

        var scroll = GameObject.Find("Canvas/Scroll View").GetComponent<ScrollRect>();
        var title = GameObject.Find("Canvas/" + titleName);
        Assert.IsNotNull(title, $"{sceneName}: 제목이 Canvas 바로 아래에 없음");
        Assert.Greater(title.transform.GetSiblingIndex(), scroll.transform.GetSiblingIndex(), "제목이 스크롤 내용보다 먼저 그려짐(내용이 제목을 덮음)");

        var hint = GameObject.Find(hintName);
        Assert.IsNotNull(hint, $"{sceneName}: 안내 문구 없음");
        Assert.IsTrue(hint.transform.IsChildOf(scroll.content), "안내 문구가 스크롤 내용 밖에 고정돼 목록을 가림");

        // 스크롤 영역 위쪽이 제목 그림 아래쪽(고드름)보다 위에 있어야 직선으로 잘려 보이지 않는다
        var corners = new Vector3[4];
        ((RectTransform)scroll.transform).GetWorldCorners(corners);
        float scrollTop = corners[1].y;
        ((RectTransform)title.transform).GetWorldCorners(corners);
        float titleBottom = corners[0].y;
        Assert.Greater(scrollTop, titleBottom, "스크롤 영역이 눈 지붕 아래에서 시작함");
    }

    // 아래로 내려도 하단 메뉴 위에서 직선으로 잘리지 않고 메뉴 뒤로 미끄러져 들어가야 하고,
    // 끝까지 내리면 마지막 항목은 메뉴에 가리지 않아야 한다(2026-12-06)
    [UnityTest]
    [TestCase("02_Achievement", ExpectedResult = null)]
    [TestCase("03_Shop", ExpectedResult = null)]
    public IEnumerator ScrollViews_SlideBehindBottomMenu_AndLastItemClearsIt(string sceneName)
    {
        SceneManager.LoadScene(sceneName);
        yield return null;
        yield return new WaitForSecondsRealtime(0.5f);

        // 하단 메뉴는 홈에서 넘어올 때만 생기므로, 씬만 띄운 테스트에서는 메뉴 높이(캔버스 기준 300, 선택된 버튼 포함)로 잰다
        const float MenuHeight = 300f;
        var scroll = GameObject.Find("Canvas/Scroll View").GetComponent<ScrollRect>();
        var canvas = (RectTransform)GameObject.Find("Canvas").transform;
        var corners = new Vector3[4];
        canvas.GetWorldCorners(corners);
        float screenBottom = corners[0].y;
        float menuTop = screenBottom + MenuHeight * canvas.lossyScale.y;
        ((RectTransform)scroll.transform).GetWorldCorners(corners);
        Assert.LessOrEqual(corners[0].y, screenBottom + 1f, "스크롤 영역이 하단 메뉴 위에서 끝나 목록이 직선으로 잘림");

        scroll.verticalNormalizedPosition = 0f;
        yield return null;
        Canvas.ForceUpdateCanvases();
        float lowest = float.MaxValue;
        foreach (var g in scroll.content.GetComponentsInChildren<Graphic>())
        {
            if (g.color.a < 0.01f) continue;
            ((RectTransform)g.transform).GetWorldCorners(corners);
            lowest = Mathf.Min(lowest, corners[0].y);
        }
        Assert.Greater(lowest, menuTop, "끝까지 내려도 마지막 항목이 하단 메뉴에 가림");
    }

    // Play 게임즈 앱 ID를 넣기 전 빌드에서는 누르면 실패만 하는 "구글 계정 연결" 버튼을 보이지 않게 한다(2026-12-06)
    [UnityTest]
    public IEnumerator GoogleAccountButton_HiddenUntilPlayGamesConfigured()
    {
        SceneManager.LoadScene("06_Settings");
        yield return null;
        yield return null;
        var button = GameObject.Find("GoogleAccountButton");
        Assert.IsNotNull(button, "설정 화면에 구글 계정 버튼 없음");
        foreach (var g in button.GetComponentsInChildren<Graphic>(true))
            Assert.IsFalse(g.enabled, "설정 전인데 구글 버튼이 보임: " + g.name);
    }

    [UnityTest]
    public IEnumerator Tutorial_FreezesThenResumesOnTap()
    {
        PlayerPrefs.DeleteKey(TutorialKey);
        SceneManager.LoadScene("04_GameScene");
        float until = Time.realtimeSinceStartup + 3f;
        GameObject tut = null;
        while (tut == null && Time.realtimeSinceStartup < until)
        {
            yield return null;
            tut = GameObject.Find("FirstRunTutorial");
        }
        Assert.IsNotNull(tut, "첫 실행인데 튜토리얼이 안 나옴");
        yield return null;
        yield return null;
        Assert.AreEqual(0f, Time.timeScale, "튜토리얼 중에는 시간이 멈춰야 함");

        yield return new WaitForSecondsRealtime(0.8f); // 나타나는 연출이 끝난 뒤
        CaptureOverlay(tut, "tutorial_phone.png", 1080, 2400);

        tut.SendMessage("Finish"); // 탭을 뗀 것과 같은 처리
        Assert.AreEqual(1f, Time.timeScale, "탭하면 바로 이어져야 함");
        Assert.AreEqual(1, PlayerPrefs.GetInt(TutorialKey, 0));
        yield return new WaitForSecondsRealtime(0.5f);
        Assert.IsTrue(tut == null, "안내가 사라져야 함");
    }

    // Overlay 캔버스는 렌더 텍스처에 안 그려지므로 잠깐 카메라 캔버스로 바꿔 찍는다(ROLLSNOW_SHOT_DIR 있을 때만).
    static void CaptureOverlay(GameObject root, string file, int w, int h)
    {
        string dir = System.Environment.GetEnvironmentVariable("ROLLSNOW_SHOT_DIR");
        var cam = Camera.main;
        var canvas = root.GetComponent<Canvas>();
        if (string.IsNullOrEmpty(dir) || cam == null || canvas == null) return;
        canvas.renderMode = RenderMode.ScreenSpaceCamera;
        canvas.worldCamera = cam;
        canvas.planeDistance = 1f;
        var rt = new RenderTexture(w, h, 24);
        cam.targetTexture = rt;
        cam.Render();
        Canvas.ForceUpdateCanvases();
        cam.Render();
        RenderTexture.active = rt;
        var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
        tex.Apply();
        System.IO.File.WriteAllBytes(System.IO.Path.Combine(dir, file), tex.EncodeToPNG());
        RenderTexture.active = null;
        cam.targetTexture = null;
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        Object.Destroy(tex);
        Object.Destroy(rt);
    }

    [UnityTest]
    public IEnumerator Tutorial_NotShownAgain()
    {
        PlayerPrefs.SetInt(TutorialKey, 1);
        SceneManager.LoadScene("04_GameScene");
        yield return new WaitForSecondsRealtime(1f);
        Assert.IsNull(GameObject.Find("FirstRunTutorial"));
        Assert.AreEqual(1f, Time.timeScale);
    }
}

public class BackgroundEdgeCapture
{
    bool hadTutorial;
    int savedTutorial;

    [SetUp]
    public void RememberTutorialProgress()
    {
        hadTutorial = PlayerPrefs.HasKey("Tutorial.TapToTurn.Done");
        savedTutorial = PlayerPrefs.GetInt("Tutorial.TapToTurn.Done", 0);
    }

    [TearDown]
    public void RestoreTutorialProgress()
    {
        if (hadTutorial) PlayerPrefs.SetInt("Tutorial.TapToTurn.Done", savedTutorial);
        else PlayerPrefs.DeleteKey("Tutorial.TapToTurn.Done");
        PlayerPrefs.Save();
        Time.timeScale = 1f;
    }

    // 넓은 화면(폴드 내부 1812x2176)으로 게임 카메라를 찍어 배경 가장자리 처리를 눈으로 확인한다.
    [UnityTest]
    public IEnumerator Capture_GameScene_WideScreen()
    {
        LogAssert.ignoreFailingMessages = true;
        PlayerPrefs.SetInt("Tutorial.TapToTurn.Done", 1);
        SceneManager.LoadScene("04_GameScene");
        yield return new WaitForSecondsRealtime(1.5f);
        var cam = Camera.main;
        Assert.IsNotNull(cam);
        string dir = System.Environment.GetEnvironmentVariable("ROLLSNOW_SHOT_DIR");
        if (string.IsNullOrEmpty(dir)) dir = Application.temporaryCachePath;
        foreach (var (name, w, h) in new[] { ("fold", 1812, 2176), ("ipad", 1620, 2160), ("phone", 1080, 2400) })
        {
            var rt = new RenderTexture(w, h, 24);
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply();
            System.IO.File.WriteAllBytes(System.IO.Path.Combine(dir, $"game_edge_{name}.png"), tex.EncodeToPNG());
            RenderTexture.active = null;
            cam.targetTexture = null;
            Object.Destroy(tex);
            Object.Destroy(rt);
        }
        Debug.Log("[EdgeCapture] " + dir);
        Time.timeScale = 1f;
    }
}
