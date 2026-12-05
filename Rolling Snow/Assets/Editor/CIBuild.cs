using System;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

// 자동화 검증용 빌드 진입점 (unity build --execute-method CIBuild.ExportAndroidProject).
// Gradle 프로젝트로 내보내기만 하므로 서명 키스토어 비밀번호가 필요 없다.
// C# Android 컴파일, 씬 포함, Firebase(EDM4U) Gradle 설정이 깨지지 않았는지 확인하는 용도.
public static class CIBuild
{
    public static void ExportAndroidProject()
    {
        string output = GetArg("-buildOutput") ?? "Builds/AndroidExport";
        bool previousExport = EditorUserBuildSettings.exportAsGoogleAndroidProject;
        EditorUserBuildSettings.exportAsGoogleAndroidProject = true;
        try
        {
            var options = new BuildPlayerOptions
            {
                scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray(),
                locationPathName = output,
                target = BuildTarget.Android,
                targetGroup = BuildTargetGroup.Android,
                options = BuildOptions.None
            };
            BuildReport report = BuildPipeline.BuildPlayer(options);
            Debug.Log($"CIBuild: {report.summary.result}, errors={report.summary.totalErrors}, " +
                      $"warnings={report.summary.totalWarnings}, output={output}");
            if (report.summary.result != BuildResult.Succeeded)
                EditorApplication.Exit(1);
        }
        finally
        {
            EditorUserBuildSettings.exportAsGoogleAndroidProject = previousExport;
        }
    }

    // 스토어 출시용 서명된 AAB 빌드 (Unity.exe -batchmode -executeMethod CIBuild.BuildReleaseAab -quit).
    // 비밀번호는 환경 변수 RS_KEYSTORE_PASS, RS_KEY_PASS로만 받는다(저장소·프로젝트 설정에 남기지 않음).
    // 개발 빌드가 아니므로 실제 광고 단위 ID를 쓴다.
    public static void BuildReleaseAab()
    {
        string storePass = Environment.GetEnvironmentVariable("RS_KEYSTORE_PASS");
        string keyPass = Environment.GetEnvironmentVariable("RS_KEY_PASS");
        if (string.IsNullOrEmpty(keyPass)) keyPass = storePass;
        if (string.IsNullOrEmpty(storePass))
        {
            Debug.LogError("CIBuild: RS_KEYSTORE_PASS 환경 변수가 없습니다.");
            EditorApplication.Exit(1);
            return;
        }

        string output = GetArg("-buildOutput") ??
            $"Builds/RollingSnow-{PlayerSettings.bundleVersion}-{PlayerSettings.Android.bundleVersionCode}.aab";
        bool previousExport = EditorUserBuildSettings.exportAsGoogleAndroidProject;
        bool previousAab = EditorUserBuildSettings.buildAppBundle;
        EditorUserBuildSettings.exportAsGoogleAndroidProject = false;
        EditorUserBuildSettings.buildAppBundle = true;
        PlayerSettings.Android.useCustomKeystore = true;
        PlayerSettings.Android.keystorePass = storePass;
        PlayerSettings.Android.keyaliasPass = keyPass;
        try
        {
            var options = new BuildPlayerOptions
            {
                scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray(),
                locationPathName = output,
                target = BuildTarget.Android,
                targetGroup = BuildTargetGroup.Android,
                options = BuildOptions.None
            };
            BuildReport report = BuildPipeline.BuildPlayer(options);
            Debug.Log($"CIBuild: {report.summary.result}, errors={report.summary.totalErrors}, " +
                      $"size={report.summary.totalSize / (1024 * 1024)}MB, output={output}");
            if (report.summary.result != BuildResult.Succeeded)
                EditorApplication.Exit(1);
        }
        finally
        {
            PlayerSettings.Android.keystorePass = "";
            PlayerSettings.Android.keyaliasPass = "";
            EditorUserBuildSettings.exportAsGoogleAndroidProject = previousExport;
            EditorUserBuildSettings.buildAppBundle = previousAab;
        }
    }

    static string GetArg(string name)
    {
        var args = Environment.GetCommandLineArgs();
        int i = Array.IndexOf(args, name);
        return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
    }
}
