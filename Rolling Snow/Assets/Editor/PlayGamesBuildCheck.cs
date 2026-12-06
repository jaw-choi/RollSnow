using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;

// Play 게임즈 라이브러리는 앱이 켜질 때 스스로 초기화한다(PlayGamesInitProvider).
// 앱 ID가 비어 있으면 켜자마자 꺼질 수 있으므로, 설정 전에는 안드로이드 빌드를 막는다.
// 설정 방법: docs/ai-ops/21_GOOGLE_LOGIN.md
class PlayGamesBuildCheck : IPreprocessBuildWithReport
{
    public int callbackOrder => 0;

    public void OnPreprocessBuild(BuildReport report)
    {
        if (report.summary.platform != BuildTarget.Android) return;
        var settings = GooglePlayGames.PlayGamesSettings.LoadInstance();
        if (settings == null || string.IsNullOrEmpty(settings.AppId) || string.IsNullOrEmpty(settings.WebClientId))
            throw new BuildFailedException(
                "Play 게임즈 앱 ID·웹 클라이언트 ID가 비어 있습니다. Window > Google Play Games > Setup > Android setup에서 넣은 뒤 빌드하세요 (docs/ai-ops/21_GOOGLE_LOGIN.md).");
    }
}
