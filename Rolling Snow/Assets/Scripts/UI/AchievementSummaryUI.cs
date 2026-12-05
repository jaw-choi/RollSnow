using UnityEngine;
using TMPro;

public class AchievementSummaryUI : MonoBehaviour
{
    [SerializeField] AchievementCatalog catalog;
    [SerializeField] TextMeshProUGUI label;
    float nextRefresh;
    void OnEnable() { nextRefresh = 0; }
    void Update()
    {
        if (Time.unscaledTime < nextRefresh || catalog == null || label == null) return;
        nextRefresh = Time.unscaledTime + .5f;
        int claimed = 0, ready = 0, total = 0; AchievementDefinition next = null;
        foreach (var entry in catalog.achievements)
        {
            if (entry == null) continue; total++;
            if (AchievementStorage.IsClaimed(entry.id,catalog)) claimed++;
            else if (AchievementStorage.IsCompleted(entry.id,catalog)) ready++;
            else if (next == null) next = entry;
        }
        bool ko = LocalizationUtility.GetCurrentLanguage() == GameLanguage.Korean;
        string state = ko ? $"업적 보상 {claimed}/{total}개 수령" : $"Rewards claimed: {claimed}/{total}";
        string action = ready > 0 ? (ko ? $"수령 가능 {ready}개 · 달성한 업적을 눌러보세요!" : $"{ready} ready · Tap a completed goal!")
            : next != null ? (ko ? "다음 목표 · " : "Next goal · ") + LocalizationUtility.Resolve(next.displayNameLocalized,next.displayName)
            : (ko ? "모든 업적 보상을 받았어요!" : "All achievement rewards claimed!");
        label.text = state + "\n" + action;
    }
}
