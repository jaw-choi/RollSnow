using System;
using System.Linq;
using GoogleMobileAds.Common;
using GoogleMobileAds.Ump.Api;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// 광고 개인정보 동의(Google UMP). 유럽·영국처럼 동의가 필요한 지역이면 광고 전에 동의 창을 띄운다.
// 동의 창의 문구·디자인은 AdMob 콘솔(개인정보 보호 및 메시지)에서 만들고 게시해야 실제로 뜬다.
// 동의가 필요 없는 지역(한국 등)은 창 없이 바로 광고를 준비한다.
public static class AdConsent
{
    const string SettingsScene = "06_Settings";
    const string HelpButtonName = "ControlsHelpButton";
    const string PrivacyButtonName = "PrivacyOptionsButton";

    static bool started;
    static bool ready;
    static Action onReady;

    // 화면 확인용: 에디터에서 동의가 필요한 지역처럼 버튼을 보여 준다
    public static bool ForcePrivacyButtonForPreview;

    public static bool PrivacyOptionsRequired =>
        ForcePrivacyButtonForPreview ||
        ConsentInformation.PrivacyOptionsRequirementStatus == PrivacyOptionsRequirementStatus.Required;

    // 동의 확인이 끝나 광고를 요청해도 될 때 한 번 호출된다.
    public static void Gather(Action whenAdsAllowed)
    {
        if (ready) { whenAdsAllowed?.Invoke(); return; }
        onReady += whenAdsAllowed;
        if (started) return;
        started = true;

        ConsentInformation.Update(new ConsentRequestParameters(), updateError =>
            MobileAdsEventExecutor.ExecuteInUpdate(() =>
            {
                if (updateError != null)
                {
                    Debug.LogWarning("Consent update failed: " + updateError.Message);
                    TryFinish(); // 이전 실행에서 받은 동의가 있으면 그대로 광고 진행
                    return;
                }
                ConsentForm.LoadAndShowConsentFormIfRequired(formError =>
                    MobileAdsEventExecutor.ExecuteInUpdate(() =>
                    {
                        if (formError != null) Debug.LogWarning("Consent form failed: " + formError.Message);
                        TryFinish();
                    }));
            }));

        // 이전 실행에서 이미 동의를 받았다면 기다리지 않고 바로 광고를 준비한다(Google 권장).
        TryFinish();
    }

    static void TryFinish()
    {
        if (ready || !ConsentInformation.CanRequestAds()) return;
        ready = true;
        var callback = onReady;
        onReady = null;
        callback?.Invoke();
    }

    public static void ShowPrivacyOptions()
    {
        ConsentForm.ShowPrivacyOptionsForm(error =>
        {
            if (error != null) Debug.LogWarning("Privacy options failed: " + error.Message);
        });
    }

    // 설정 화면의 "조작 도움말" 버튼을 복제해 옆에 "개인정보 옵션" 버튼을 만든다(동의가 필요한 지역만).
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Bootstrap()
    {
        SceneManager.sceneLoaded -= HandleSceneLoaded;
        SceneManager.sceneLoaded += HandleSceneLoaded;
    }

    static void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.name == SettingsScene) AddPrivacyButton(scene);
    }

    public static void AddPrivacyButton(Scene scene)
    {
        if (!PrivacyOptionsRequired) return;
        foreach (var root in scene.GetRootGameObjects())
        foreach (var help in root.GetComponentsInChildren<Button>(true))
        {
            if (help.name != HelpButtonName || help.transform.parent.Find(PrivacyButtonName) != null) continue;
            var copy = UnityEngine.Object.Instantiate(help.gameObject, help.transform.parent);
            copy.name = PrivacyButtonName;
            var rt = (RectTransform)copy.transform;
            var helpRt = (RectTransform)help.transform;
            // 위쪽은 언어 버튼, 아래쪽은 판 끝이라 자리가 없다 → 도움말 버튼 줄을 반으로 나눠 나란히 둔다
            float half = (helpRt.rect.width - 20f) / 2f;
            var row = helpRt.anchoredPosition;
            helpRt.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, half);
            rt.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, half);
            helpRt.anchoredPosition = row + new Vector2((half + 20f) / 2f, 0f);
            rt.anchoredPosition = row - new Vector2((half + 20f) / 2f, 0f);
            foreach (var label in help.GetComponentsInChildren<TMP_Text>(true).Concat(copy.GetComponentsInChildren<TMP_Text>(true)))
            {
                if (!label.enableAutoSizing) { label.fontSizeMax = label.fontSize; label.fontSizeMin = 18f; }
                label.enableAutoSizing = true; // 좁아진 버튼에 글자가 한 줄로 들어가게
                label.textWrappingMode = TextWrappingModes.NoWrap;
                var lrt = label.rectTransform; // 글자 칸도 버튼 폭에 맞추고 양옆 여백을 둔다
                lrt.anchorMin = new Vector2(0f, lrt.anchorMin.y);
                lrt.anchorMax = new Vector2(1f, lrt.anchorMax.y);
                lrt.offsetMin = new Vector2(24f, lrt.offsetMin.y);
                lrt.offsetMax = new Vector2(-24f, lrt.offsetMax.y);
            }
            var button = copy.GetComponent<Button>();
            button.onClick = new Button.ButtonClickedEvent();
            button.onClick.AddListener(ShowPrivacyOptions);
            var text = new LocalizedString { korean = "개인정보 옵션", english = "Privacy options" };
            foreach (var label in copy.GetComponentsInChildren<TMP_Text>(true))
            {
                var localized = label.GetComponent<LocalizedText>();
                if (localized == null) localized = label.gameObject.AddComponent<LocalizedText>();
                localized.SetText(text); // 언어를 바꾸면 같이 바뀐다
            }
            return;
        }
    }
}
