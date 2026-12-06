using TMPro;
using UnityEngine;
using UnityEngine.UI;

// 설정 화면의 "구글 계정 연결" 버튼과 첫 닉네임 창의 "구글로 기록 불러오기" 버튼.
// Play 게임즈 설정이 아직 없는 빌드에서는 버튼을 숨긴다.
[RequireComponent(typeof(Button))]
public class GoogleAccountButton : MonoBehaviour
{
    [SerializeField] LocalizedString connectText = new LocalizedString { korean = "구글 계정 연결", english = "Link Google account" };
    [SerializeField] LocalizedString linkedText = new LocalizedString { korean = "구글 계정 연결됨", english = "Google account linked" };
    [SerializeField] bool hideWhenLinked;

    static readonly LocalizedString BusyText = new LocalizedString { korean = "연결하는 중...", english = "Linking..." };
    static readonly LocalizedString AlreadyLinked = new LocalizedString { korean = "이미 연결돼 있어요. 기록은 자동으로 저장돼요.", english = "Already linked. Progress saves automatically." };

    Button button;
    TMP_Text label;

    void Awake()
    {
        button = GetComponent<Button>();
        label = GetComponentInChildren<TMP_Text>(true);
        button.onClick.AddListener(OnClicked);
    }

    void OnEnable()
    {
        if (BackendManager.Instance != null) BackendManager.Instance.LoginCompleted += Refresh;
        Refresh();
    }

    void OnDisable()
    {
        if (BackendManager.Instance != null) BackendManager.Instance.LoginCompleted -= Refresh;
    }

    void Update()
    {
        // 연결 중 → 완료 같은 상태 변화를 따라간다(가벼운 비교만)
        if (GoogleAccount.Instance != null && GoogleAccount.Instance.IsBusy != wasBusy) Refresh();
    }

    bool wasBusy;

    void Refresh()
    {
        bool configured = GoogleAccount.IsConfigured && GoogleAccount.Instance != null;
        bool linked = configured && GoogleAccount.IsLinked;
        wasBusy = configured && GoogleAccount.Instance.IsBusy;

        var graphic = GetComponent<Graphic>();
        bool visible = configured && !(hideWhenLinked && linked);
        if (graphic != null) graphic.enabled = visible;
        foreach (var child in GetComponentsInChildren<Graphic>(true)) child.enabled = visible;
        button.interactable = visible && !wasBusy;
        if (!visible || label == null) return;

        var localized = label.GetComponent<LocalizedText>();
        var text = wasBusy ? BusyText : linked ? linkedText : connectText;
        if (localized != null) localized.SetText(text);
        else label.text = LocalizationUtility.Resolve(text, text.korean);
    }

    void OnClicked()
    {
        if (GoogleAccount.Instance == null) return;
        if (GoogleAccount.IsLinked)
        {
            AdFeedback.Show(LocalizationUtility.Resolve(AlreadyLinked, AlreadyLinked.korean));
            return;
        }
        GoogleAccount.Instance.Connect();
        Refresh();
    }
}
