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

    static string GetArg(string name)
    {
        var args = Environment.GetCommandLineArgs();
        int i = Array.IndexOf(args, name);
        return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
    }
}
