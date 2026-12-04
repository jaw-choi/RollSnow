using TMPro;
using UnityEngine;

// 첫 실행 튜토리얼 설정 (Resources/Tutorial/TutorialConfig). 디자이너 그림이 생기면 frames만 바꾸면 된다.
[CreateAssetMenu(fileName = "TutorialConfig", menuName = "RollingSnow/Tutorial Config")]
public class TutorialConfig : ScriptableObject
{
    public Sprite[] frames;
    public float frameSeconds = 0.55f;
    public TMP_FontAsset font;
    public LocalizedString message;
}
