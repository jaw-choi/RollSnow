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
        panel.SendMessage("OnMainMenu");
        yield return null;
        Assert.AreEqual("01_MainMenu", SceneManager.GetActiveScene().name);
        Assert.AreEqual(1f, Time.timeScale);
    }
}
