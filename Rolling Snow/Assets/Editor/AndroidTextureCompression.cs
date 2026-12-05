using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

// Android 그림을 ASTC 4x4로 압축하는 일회성 도구.
// 기본 형식(ETC2)은 가로·세로가 4의 배수가 아니면 압축되지 않아(예: 1638x2048) 그림 130장이 RGBA32로 들어가
// 그림 메모리가 약 355MB였다. ASTC는 크기와 상관없이 압축된다. 4x4는 화질을 우선한 선택(약 4배 감소).
// ASTC를 지원하지 않는 아주 오래된 기기에서는 Unity가 실행 시 압축을 풀어 쓰므로 실행은 된다.
// 실행: Unity -batchmode -projectPath . -executeMethod AndroidTextureCompression.Apply -quit
public static class AndroidTextureCompression
{
    public const TextureImporterFormat Format = TextureImporterFormat.ASTC_4x4;
    // 외부 SDK·패키지 그림은 건드리지 않는다
    public static readonly string[] Folders = { "Assets/Materials", "Assets/Figma", "Assets/Prefabs", "Assets/Resources", "Assets/Fonts", "Assets/Data", "Assets/Scenes" };

    public static void Apply()
    {
        // 프로젝트 기본 형식은 그대로(ETC2)이므로, 새 그림을 넣으면 이 도구를 다시 실행한다.
        var log = new StringBuilder();
        int changed = 0;
        var paths = AssetDatabase.FindAssets("t:Texture2D", Folders.Where(AssetDatabase.IsValidFolder).ToArray())
            .Select(AssetDatabase.GUIDToAssetPath).Distinct();
        AssetDatabase.StartAssetEditing();
        try
        {
            foreach (var path in paths)
            {
                if (!(AssetImporter.GetAtPath(path) is TextureImporter importer)) continue;
                var s = importer.GetPlatformTextureSettings("Android");
                if (s.overridden && s.format == Format) continue;
                s.overridden = true;
                s.format = Format;
                s.maxTextureSize = importer.maxTextureSize;
                importer.SetPlatformTextureSettings(s);
                importer.SaveAndReimport();
                changed++;
                log.AppendLine(path);
            }
        }
        finally
        {
            AssetDatabase.StopAssetEditing();
        }
        AssetDatabase.SaveAssets();
        Debug.Log($"AndroidTextureCompression: {changed} textures -> {Format}\n{log}");
    }
}
