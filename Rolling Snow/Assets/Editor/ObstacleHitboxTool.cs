using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// 장애물 판정을 "보이는 곳"에 맞추는 일회성 도구.
// - 나무: 나뭇잎 아래 줄기 밑동에 작은 타원 판정. 바위: 몸통보다 20% 작은 타원 판정.
// - 판정과 같은 크기의 부드러운 그림자를 장애물 위에 깔아 "여기에 닿으면 실패"를 보여 준다.
// - 나무 2도 장애물로 만든다(나무 1과 생김새가 같은데 판정이 없어 헷갈렸음).
// 실행: Unity -batchmode -projectPath . -executeMethod ObstacleHitboxTool.Apply -quit
// 위치 값은 그림(스프라이트 경계) 대비 비율. reports/hitbox-20261205 에서 그림을 재서 정했다.
public static class ObstacleHitboxTool
{
    public const string ScenePath = "Assets/Scenes/04_GameScene.unity";
    public const string ShadowName = "HitShadow";
    const string ShadowSpritePath = "Assets/Materials/InGameAsset/hit_shadow.png";
    static readonly Color ShadowColor = new Color(0.10f, 0.16f, 0.26f, 0.50f);
    const float ShadowScale = 1.25f; // 그림자는 판정보다 살짝 크게(가장자리가 흐려서 실제 진한 부분이 판정과 비슷)

    // 스프라이트 이름 → 판정 타원 (x=중심 x, y=중심 y, z=너비, w=높이) — 그림 경계 대비 비율, (0,0)=왼쪽 아래
    public static readonly Dictionary<string, Vector4> Shapes = new Dictionary<string, Vector4>
    {
        { "tree 1Sprite", new Vector4(0.50f, 0.285f, 0.22f, 0.07f) },
        { "tree 2Sprite", new Vector4(0.55f, 0.305f, 0.22f, 0.07f) },
        { "tree 3Sprite", new Vector4(0.52f, 0.345f, 0.24f, 0.07f) },
        { "tree 4Sprite", new Vector4(0.52f, 0.34f, 0.34f, 0.12f) },
        { "rock 1Sprite", new Vector4(0.545f, 0.51f, 0.58f, 0.26f) },
        { "rock 2Sprite", new Vector4(0.54f, 0.45f, 0.59f, 0.22f) },
    };

    public static void Apply()
    {
        var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var shadowSprite = EnsureShadowSprite();
        var log = new StringBuilder();
        int count = 0;
        foreach (var sr in Object.FindObjectsByType<SpriteRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (sr.sprite == null || !Shapes.TryGetValue(sr.sprite.name, out var s)) continue;
            var go = sr.gameObject;
            var b = sr.sprite.bounds;
            var center = new Vector2(b.min.x + s.x * b.size.x, b.min.y + s.y * b.size.y);
            var size = new Vector2(s.z * b.size.x, s.w * b.size.y);

            foreach (var old in go.GetComponents<Collider2D>()) Object.DestroyImmediate(old);
            var cap = Undo.AddComponent<CapsuleCollider2D>(go);
            cap.isTrigger = true;
            cap.direction = CapsuleDirection2D.Horizontal;
            cap.offset = center;
            cap.size = size;
            go.tag = "Obstacle";

            var shadowTf = go.transform.Find(ShadowName);
            var shadow = shadowTf != null ? shadowTf.gameObject : new GameObject(ShadowName);
            shadow.transform.SetParent(go.transform, false);
            shadow.layer = go.layer;
            shadow.transform.localPosition = new Vector3(center.x, center.y, 0f);
            var spriteSize = shadowSprite.bounds.size;
            shadow.transform.localScale = new Vector3(size.x * ShadowScale / spriteSize.x, size.y * ShadowScale / spriteSize.y, 1f);
            var ssr = shadow.GetComponent<SpriteRenderer>(); // Unity 객체는 ?? 로 null 판단이 안 됨
            if (ssr == null) ssr = shadow.AddComponent<SpriteRenderer>();
            ssr.sprite = shadowSprite;
            ssr.color = ShadowColor;
            ssr.sortingLayerID = sr.sortingLayerID;
            ssr.sortingOrder = sr.sortingOrder + 1; // 나뭇잎 위에 옅게 깔아야 보인다
            count++;
            log.AppendLine($"{go.name}: offset={center} size={size}");
        }
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log($"ObstacleHitboxTool: {count} obstacles\n{log}");
    }

    static Sprite EnsureShadowSprite()
    {
        var importer = (TextureImporter)AssetImporter.GetAtPath(ShadowSpritePath);
        if (importer.textureType != TextureImporterType.Sprite || importer.spritePixelsPerUnit != 128f)
        {
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = 128f;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Sprite>(ShadowSpritePath);
    }
}
