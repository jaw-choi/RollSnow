using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

public class FeedbackUIRegressionTests
{
    readonly Dictionary<string, string> saved = new Dictionary<string, string>();
    string equipped;
    bool hadEquipped;

    [SetUp]
    public void RememberProgress()
    {
        saved.Clear();
        foreach (var key in new[] { "GoldSystem.Gold", "Skin.Unlocked.honey" })
            saved[key] = PlayerPrefs.HasKey(key) ? PlayerPrefs.GetInt(key).ToString() : null;
        hadEquipped = PlayerPrefs.HasKey("Skin.Equipped");
        equipped = PlayerPrefs.GetString("Skin.Equipped");
    }

    [TearDown]
    public void RestoreProgress()
    {
        var gold = Find("GoldSystem");
        if (gold != null)
            gold.SendMessage("SetGold", saved["GoldSystem.Gold"] == null ? 0 : int.Parse(saved["GoldSystem.Gold"]));
        foreach (var entry in saved)
            if (entry.Value == null) PlayerPrefs.DeleteKey(entry.Key);
            else PlayerPrefs.SetInt(entry.Key, int.Parse(entry.Value));
        if (hadEquipped) PlayerPrefs.SetString("Skin.Equipped", equipped);
        else PlayerPrefs.DeleteKey("Skin.Equipped");
        PlayerPrefs.Save();
        Time.timeScale = 1;
    }

    static MonoBehaviour Find(string type) => UnityEngine.Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None)
        .FirstOrDefault(c => c != null && c.GetType().Name == type);
    static Button Button(string name) => UnityEngine.Object.FindObjectsByType<Button>(FindObjectsSortMode.None).First(b => b.name == name);
    static string Text(Component component) => (string)component.GetType().GetProperty("text").GetValue(component);

    [UnityTest]
    public IEnumerator Shop_ScrollEndRevealsHeartPurchaseAboveNavigation()
    {
        SceneManager.LoadScene("03_Shop");
        yield return null;
        yield return null;
        yield return new WaitForSecondsRealtime(0.5f);
        Canvas.ForceUpdateCanvases();
        var scroll = UnityEngine.Object.FindObjectsByType<ScrollRect>(FindObjectsSortMode.None)
            .First(s => s.transform.parent.GetComponent<Canvas>() != null);
        Assert.Greater(scroll.viewport.rect.height, 200);
        Assert.Less(scroll.viewport.rect.height, ((RectTransform)scroll.GetComponentInParent<Canvas>().transform).rect.height,
            "Scrolling must reserve space for the header and navigation");
        scroll.verticalNormalizedPosition = 0;
        yield return null;
        Canvas.ForceUpdateCanvases();
        scroll.StopMovement();
        scroll.verticalNormalizedPosition = 0;
        yield return null;
        var center = RectTransformUtility.WorldToScreenPoint(null, Button("coin button").transform.position);
        Assert.IsTrue(RectTransformUtility.RectangleContainsScreenPoint(scroll.viewport, center));
        Assert.Greater(center.y, Screen.height * 0.18f);
        var corners = new Vector3[4];
        ((RectTransform)Button("coin button").transform).GetWorldCorners(corners);
        foreach (var corner in corners)
            Assert.IsTrue(RectTransformUtility.RectangleContainsScreenPoint(scroll.viewport,
                RectTransformUtility.WorldToScreenPoint(null, corner)), "The whole purchase button must be visible");
    }

    [UnityTest]
    public IEnumerator Shop_InsufficientGoldPreservesPriceAndShowsDeficit()
    {
        SceneManager.LoadScene("03_Shop");
        yield return null;
        yield return null;
        Find("GoldSystem").SendMessage("SetGold", 19);
        Button("GetButton").onClick.Invoke();
        yield return null;
        var price = UnityEngine.Object.FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None)
            .First(t => t.name == "100G" && t.GetType().Name == "TextMeshProUGUI");
        Assert.AreEqual("100G", Text(price));
        var reward = Find("RandomRewardButton");
        var label = reward.GetType().GetField("noGoldLabel", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(reward) as Component;
        Assert.IsNotNull(label);
        Assert.AreNotSame(price, label);
        StringAssert.Contains("81G", Text(label));
        yield return new WaitForSecondsRealtime(1.8f);
        Assert.AreEqual("100G", Text(price));
    }

#if UNITY_EDITOR
    [UnityTest]
    public IEnumerator Inventory_EquipCenterIsReachableWithNavigationPresent()
    {
        PlayerPrefs.SetString("Skin.Equipped", "defaultSkinId");
        PlayerPrefs.SetInt("Skin.Unlocked.honey", 1);
        SceneManager.LoadScene("05_Inventory");
        yield return null;
        yield return null;
        var canvas = UnityEngine.Object.FindAnyObjectByType<Canvas>();
        var prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/2InventoryMenu.prefab");
        var navigation = UnityEngine.Object.Instantiate(prefab, canvas.transform, false);
        Find("SkinInventoryUI").SendMessage("OnRightClicked");
        yield return null;
        Canvas.ForceUpdateCanvases();
        var apply = Button("ApplyButton");
        Assert.IsTrue(apply.interactable);
        var hits = new List<RaycastResult>();
        var point = RectTransformUtility.WorldToScreenPoint(null, apply.transform.position);
        EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current) { position = point }, hits);
        var firstButton = hits.Select(h => h.gameObject.GetComponentInParent<Button>()).FirstOrDefault(b => b != null);
        Assert.AreSame(apply, firstButton, "The navigation must not intercept the equip center");
        apply.onClick.Invoke();
        Assert.AreEqual("honey", PlayerPrefs.GetString("Skin.Equipped"));
        UnityEngine.Object.Destroy(navigation);
    }
#endif

    [UnityTest]
    public IEnumerator Settings_HelpOpensAndClosesWhileTimeIsPaused()
    {
        SceneManager.LoadScene("06_Settings");
        yield return null;
        yield return null;
        Time.timeScale = 0;
        Button("ControlsHelpButton").onClick.Invoke();
        yield return null;
        var panel = GameObject.Find("ControlsHelpPanel");
        Assert.IsNotNull(panel);
        Assert.IsTrue(panel.GetComponent<Canvas>().overrideSorting);
        Assert.Greater(panel.GetComponent<Canvas>().sortingOrder, 0);
        var hits = new List<RaycastResult>();
        EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current) { position = new Vector2(Screen.width / 2f, 30) }, hits);
        Assert.IsTrue(hits.Any(h => h.gameObject == panel), "Help must block input outside its board too");
        Button("CloseHelpButton").onClick.Invoke();
        yield return null;
        Assert.IsNull(GameObject.Find("ControlsHelpPanel"));
    }
}
