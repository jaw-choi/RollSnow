using UnityEngine;
using UnityEngine.SceneManagement;

// 넓은 화면(폴드·태블릿)에서 게임 배경 그림의 가장자리가 보이지 않게 한다.
// 배경 그림 양쪽 끝의 색을 위에서 아래까지 뽑아, 바깥쪽을 그 색으로 채우고
// 경계는 그러데이션(부드럽게 흐림)으로 이어 붙인다. 카메라 배경색도 끝 색의 평균으로 맞춘다.
public class BackgroundEdgeFill : MonoBehaviour
{
    const string GameSceneName = "04_GameScene";
    const int SampleColumns = 16;
    const int SampleRows = 32;
    const int FillTexWidth = 128;
    const float InnerOverlap = 0.10f;    // 그림 너비 대비: 이만큼 안쪽부터 덮기 시작(테두리선이 끝에서 약 4% 안쪽에 있음)
    const float RampFraction = 0.04f;    // 그중 처음 이만큼은 투명→불투명으로 서서히(부드러운 경계), 나머지는 완전히 덮음
    const float OutwardFraction = 0.6f;  // 그림 바깥으로 채우는 폭

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Bootstrap()
    {
        SceneManager.sceneLoaded += (scene, _) => Apply(scene);
        Apply(SceneManager.GetActiveScene());
    }

    static void Apply(Scene scene)
    {
        if (scene.name != GameSceneName) return;
        Color average = Color.clear;
        int count = 0;
        foreach (var sr in FindObjectsByType<SpriteRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (sr.sprite == null || !IsBackground(sr)) continue;
            if (sr.GetComponent<BackgroundEdgeFill>() != null) continue;
            var fill = sr.gameObject.AddComponent<BackgroundEdgeFill>();
            if (fill.Build(sr, out var edgeAverage))
            {
                average += edgeAverage;
                count++;
            }
        }

        var cam = Camera.main;
        if (cam != null && count > 0)
        {
            var c = average / count;
            c.a = 1f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = c;
        }
    }

    // 배경 그림만(맵 양쪽 경계 "background obstacle_left/right"는 제외)
    static bool IsBackground(SpriteRenderer sr)
    {
        string n = sr.name.ToLowerInvariant();
        return n.Contains("background") && !n.Contains("obstacle");
    }

    bool Build(SpriteRenderer sr, out Color edgeAverage)
    {
        edgeAverage = Color.clear;
        if (!SampleEdges(sr.sprite, out var left, out var right)) return false;
        if (sr.flipX) (left, right) = (right, left); // 좌우 반전된 배경은 보이는 쪽 기준으로

        int minOtherOrder = int.MaxValue;
        foreach (var other in FindObjectsByType<SpriteRenderer>(FindObjectsSortMode.None))
            if (other.sortingLayerID == sr.sortingLayerID && !IsBackground(other))
                minOtherOrder = Mathf.Min(minOtherOrder, other.sortingOrder);
        int order = sr.sortingOrder + 1 < minOtherOrder ? sr.sortingOrder + 1 : sr.sortingOrder;

        CreateSide(sr, left, true, order);
        CreateSide(sr, right, false, order);

        foreach (var c in left) edgeAverage += c;
        foreach (var c in right) edgeAverage += c;
        edgeAverage /= left.Length + right.Length;
        return true;
    }

    // 텍스처가 읽기 불가여도 되도록 GPU로 작게 줄여 그린 뒤 읽는다.
    static bool SampleEdges(Sprite sprite, out Color[] left, out Color[] right)
    {
        left = right = null;
        var tex = sprite.texture;
        if (tex == null) return false;
        var rect = sprite.textureRect;
        var rt = RenderTexture.GetTemporary(SampleColumns, SampleRows, 0, RenderTextureFormat.ARGB32);
        var prev = RenderTexture.active;
        Graphics.Blit(tex, rt, new Vector2(rect.width / tex.width, rect.height / tex.height),
                      new Vector2(rect.x / tex.width, rect.y / tex.height));
        RenderTexture.active = rt;
        var read = new Texture2D(SampleColumns, SampleRows, TextureFormat.RGBA32, false);
        read.ReadPixels(new Rect(0, 0, SampleColumns, SampleRows), 0, 0);
        read.Apply();
        RenderTexture.active = prev;
        RenderTexture.ReleaseTemporary(rt);

        left = new Color[SampleRows];
        right = new Color[SampleRows];
        for (int y = 0; y < SampleRows; y++)
        {
            // 맨 끝 열(외곽선)은 피하고 한 칸 안쪽 색을 쓴다
            left[y] = Opaque(read.GetPixel(1, y));
            right[y] = Opaque(read.GetPixel(SampleColumns - 2, y));
        }
        Destroy(read);
        return true;
    }

    static Color Opaque(Color c)
    {
        c.a = 1f;
        return c;
    }

    void CreateSide(SpriteRenderer bg, Color[] rowColors, bool isLeft, int order)
    {
        var spriteSize = bg.sprite.bounds.size;
        float overlapLocal = spriteSize.x * InnerOverlap;
        float widthLocal = overlapLocal + spriteSize.x * OutwardFraction;
        float rampPixels = Mathf.Max(1f, spriteSize.x * RampFraction / widthLocal * FillTexWidth);

        var tex = new Texture2D(FillTexWidth, SampleRows, TextureFormat.RGBA32, false)
        {
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear
        };
        for (int y = 0; y < SampleRows; y++)
        for (int x = 0; x < FillTexWidth; x++)
        {
            // 그림 쪽(안쪽) 끝에서 RampPixels 동안 0→1로 서서히 진해짐(부드러운 경계)
            int fromInner = isLeft ? FillTexWidth - 1 - x : x;
            float a = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(fromInner / rampPixels));
            var c = rowColors[y];
            c.a = a;
            tex.SetPixel(x, y, c);
        }
        tex.Apply();

        float ppu = FillTexWidth / widthLocal;
        var pivot = isLeft ? new Vector2(1f, 0.5f) : new Vector2(0f, 0.5f);
        var sprite = Sprite.Create(tex, new Rect(0, 0, FillTexWidth, SampleRows), pivot, ppu);

        var go = new GameObject(isLeft ? "EdgeFillLeft" : "EdgeFillRight");
        go.transform.SetParent(bg.transform, false);
        var center = bg.sprite.bounds.center;
        float edgeX = isLeft ? center.x - spriteSize.x * 0.5f + overlapLocal : center.x + spriteSize.x * 0.5f - overlapLocal;
        // 그리기 순서가 같을 때도 배경보다 앞에 그려지도록 카메라 쪽으로 살짝 당긴다
        float z = -0.01f / Mathf.Max(0.0001f, Mathf.Abs(bg.transform.lossyScale.z));
        go.transform.localPosition = new Vector3(edgeX, center.y, z);
        go.transform.localScale = new Vector3(1f, spriteSize.y / (SampleRows / ppu), 1f);

        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.sortingLayerID = bg.sortingLayerID;
        sr.sortingOrder = order;
    }
}
