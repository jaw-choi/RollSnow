using UnityEngine;

// Assets/Resources/AnalyticsConfig.asset 으로 만들어 두고, AWS 배포 후 terraform output 값을 넣는다.
// endpoint가 비어 있으면 수집이 꺼진다. apiKey는 앱에 들어가므로 비밀이 아니다(무작위 쓰레기 요청을 거르는 용도).
[CreateAssetMenu(fileName = "AnalyticsConfig", menuName = "RollingSnow/Analytics Config")]
public class AnalyticsConfig : ScriptableObject
{
    [Tooltip("terraform output api_endpoint (예: https://xxxx.execute-api.ap-northeast-2.amazonaws.com/events)")]
    public string endpoint = string.Empty;

    [Tooltip("terraform output -raw client_api_key")]
    public string apiKey = string.Empty;
}
