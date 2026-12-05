using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

public class GameFlowRegressionTests
{
    readonly Dictionary<string, string> saved = new Dictionary<string, string>();
    bool previousIgnore;

    [SetUp]
    public void SaveProgress()
    {
        previousIgnore = LogAssert.ignoreFailingMessages;
        LogAssert.ignoreFailingMessages = false;
        saved.Clear();
        foreach (string key in new[] { "Tutorial.TapToTurn.Done", "HighScore", "GoldSystem.Gold" })
            saved[key] = PlayerPrefs.HasKey(key) ? PlayerPrefs.GetInt(key).ToString() : null;
        saved["Rank.WeekBest."] = PlayerPrefs.HasKey("Rank.WeekBest.") ? PlayerPrefs.GetString("Rank.WeekBest.") : null;
        saved["Rank.WeekBest.guest"] = PlayerPrefs.HasKey("Rank.WeekBest.guest") ? PlayerPrefs.GetString("Rank.WeekBest.guest") : null;
    }

    [TearDown]
    public void RestoreProgress()
    {
        var gold = Find("GoldSystem");
        if (gold != null && saved["GoldSystem.Gold"] != null)
            gold.SendMessage("SetGold", int.Parse(saved["GoldSystem.Gold"]));
        foreach (var entry in saved)
            if (entry.Value == null) PlayerPrefs.DeleteKey(entry.Key);
            else if (entry.Key.StartsWith("Rank.WeekBest.")) PlayerPrefs.SetString(entry.Key, entry.Value);
            else PlayerPrefs.SetInt(entry.Key, int.Parse(entry.Value));
        PlayerPrefs.Save();
        Time.timeScale = 1;
        LogAssert.ignoreFailingMessages = previousIgnore;
    }

    static MonoBehaviour Find(string type)
    {
        foreach (var mb in Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (mb != null && mb.GetType().Name == type) return mb;
        return null;
    }

    [UnityTest]
    public IEnumerator DirectGameScene_TutorialPausesAndReleaseResumes()
    {
        PlayerPrefs.DeleteKey("Tutorial.TapToTurn.Done");
        SceneManager.LoadScene("04_GameScene");
        yield return null;
        yield return null;
        yield return null;
        Assert.IsNotNull(Find("GameManager"), "Direct scene launch must create its game manager");
        var tutorial = Find("FirstRunTutorial");
        Assert.IsNotNull(tutorial);
        Assert.AreEqual(0f, Time.timeScale);
        var player = Find("Player");
        Vector3 start = player.transform.position;
        yield return new WaitForSecondsRealtime(0.2f);
        Assert.That(Vector3.Distance(start, player.transform.position), Is.LessThan(0.001f));
        tutorial.SendMessage("Finish");
        Assert.AreEqual(1f, Time.timeScale);
        yield return new WaitForSecondsRealtime(0.3f);
        Assert.IsTrue(tutorial == null);
    }

    [UnityTest]
    public IEnumerator Collision_StopsImmediately_AnimationAdvances_ResultOpens_AndMenuWorks()
    {
        PlayerPrefs.SetInt("Tutorial.TapToTurn.Done", 1);
        SceneManager.LoadScene("04_GameScene");
        yield return null;
        yield return null;
        var player = Find("Player");
        var manager = Find("GameManager");
        Assert.IsNotNull(player);
        Assert.IsNotNull(manager);
        player.SendMessage("TriggerGameOver");
        Vector3 hitPosition = player.transform.position;
        Assert.AreEqual(0f, Time.timeScale, "The world must stop on impact");
        var animator = player.GetType().GetField("activeDeathAnimator", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(player) as Animator;
        if (animator != null)
        {
            Assert.AreEqual(AnimatorUpdateMode.UnscaledTime, animator.updateMode);
            float before = animator.GetCurrentAnimatorStateInfo(0).normalizedTime;
            yield return new WaitForSecondsRealtime(0.15f);
            Assert.Greater(animator.GetCurrentAnimatorStateInfo(0).normalizedTime, before, "Death animation must advance while the world is paused");
        }
        Assert.That(Vector3.Distance(hitPosition, player.transform.position), Is.LessThan(0.001f));
        float deadline = Time.realtimeSinceStartup + 5;
        while (!(bool)manager.GetType().GetProperty("IsGameOver").GetValue(manager) && Time.realtimeSinceStartup < deadline)
            yield return null;
        Assert.IsTrue((bool)manager.GetType().GetProperty("IsGameOver").GetValue(manager));
        var panel = Find("ResultPanelUI");
        Assert.IsNotNull(panel);
        Assert.IsTrue(panel.gameObject.activeInHierarchy, "The first activation must not hide the result panel in Awake");
        Assert.AreEqual(0f, Time.timeScale);
        yield return new WaitForSecondsRealtime(1.7f);
        Assert.IsTrue(panel.gameObject.activeInHierarchy);

        // 결과창 정돈(2026-12-06): 위 점수 표시는 숨기고, 하트·실패 안내는 나무판 아래 한 판에, 버튼 밖으로 삐져나온 이름표 없음
        Assert.IsNull(GameObject.Find("ScoreUI"), "Score HUD must hide while the result panel is shown");
        var panelRect = (RectTransform)panel.transform;
        var status = (RectTransform)panelRect.Find("RetryStatusBacking");
        Assert.IsNotNull(status);
        var corners = new Vector3[4];
        panelRect.GetWorldCorners(corners);
        float panelBottom = corners[0].y;
        status.GetWorldCorners(corners);
        Assert.LessOrEqual(corners[1].y, panelBottom + 0.5f, "Heart status must sit below the wooden panel, not across it");
        Assert.IsNull(panelRect.Find("Horizontal Layout/RestartButton/ActionLabel"), "Button labels hanging out of the panel were removed");

        panel.SendMessage("OnMainMenu");
        yield return null;
        Assert.AreEqual("01_MainMenu", SceneManager.GetActiveScene().name);
        Assert.AreEqual(1f, Time.timeScale);
    }

    // 눈덩이 손맛 효과: 통통 튀어도 바닥(그려진 그림자)은 제자리, 충돌하면 눈 조각이 튀었다가 사라진다
    [UnityTest]
    public IEnumerator SnowballJuice_BounceKeepsBottom_AndCrashScattersSnow()
    {
        PlayerPrefs.SetInt("Tutorial.TapToTurn.Done", 1);
        SceneManager.LoadScene("04_GameScene");
        yield return null;
        yield return null;
        var player = Find("Player");
        var bounce = player.transform.Find("JuiceSquash/JuiceBounce");
        Assert.IsNotNull(bounce, "Effect copy of the snowball sprite is missing");
        var source = player.GetComponent<SpriteRenderer>();
        var copy = bounce.GetComponent<SpriteRenderer>();
        Assert.IsTrue(source.forceRenderingOff, "Original sprite must not draw on top of the effect copy");
        for (int i = 0; i < 30; i++)
        {
            yield return null;
            Assert.AreEqual(source.bounds.min.y, copy.bounds.min.y, 0.001f, "Bottom of the snowball must stay put while bouncing");
        }

        player.SendMessage("TriggerGameOver");
        yield return null;
        Assert.Greater(CountCrashChunks(), 0, "Crash must scatter snow chunks");
        yield return new WaitForSecondsRealtime(0.7f);
        Assert.AreEqual(0, CountCrashChunks(), "Snow chunks must be cleaned up");
    }

    static int CountCrashChunks()
    {
        int count = 0;
        foreach (var sr in Object.FindObjectsByType<SpriteRenderer>(FindObjectsSortMode.None))
            if (sr.name == "CrashChunk") count++;
        return count;
    }
}
