using System.Collections;
using UnityEngine;

// 눈덩이 손맛 효과(그림 추가 없음). 스킨과 상관없이 공통으로 동작한다.
// - 굴러가는 느낌: 움직인 거리에 맞춰 바닥을 누르듯 위아래로 살짝 통통 튄다.
//   (그림에 바닥 그림자·명암이 같이 그려져 있어 회전은 하지 않는다. 바닥을 고정하고 늘였다 줄여 그림자는 제자리)
// - 꺾을 때 눌림: 방향을 바꾸는 순간 살짝 눌렸다가 돌아온다.
// - 충돌 연출: 화면 흔들림 + 눈 조각이 튄다(게임은 충돌 순간 이미 멈춤).
// 판정·눈 흩날림 위치에 영향이 없도록, 본체 그림은 그리지 않고(forceRenderingOff) 복사본만 움직인다.
public class SnowballJuice : MonoBehaviour
{
    [SerializeField] float bounceAmount = 0.035f;  // 튀는 정도(그림 높이 대비)
    [SerializeField] float squashTime = 0.12f;
    [SerializeField] Vector2 squashScale = new Vector2(0.85f, 1.12f);
    [SerializeField] float shakeTime = 0.25f;
    [SerializeField] float shakeAmount = 0.18f;    // 화면 흔들림 크기(월드 단위)
    [SerializeField] int crashChunks = 18;

    SpriteRenderer source, copy;
    Transform squashTf, bounceTf;
    float rollPhase;
    Vector3 lastPos;
    float squashLeft;
    ScoreBasedCameraFollow cameraFollow;
    static Sprite chunkSprite;

    void Start()
    {
        source = GetComponent<SpriteRenderer>();
        if (source == null) { enabled = false; return; }

        squashTf = new GameObject("JuiceSquash").transform;
        squashTf.SetParent(transform, false);
        bounceTf = new GameObject("JuiceBounce").transform;
        bounceTf.SetParent(squashTf, false);
        copy = bounceTf.gameObject.AddComponent<SpriteRenderer>();
        copy.sharedMaterial = source.sharedMaterial;
        source.forceRenderingOff = true;

        var shadow = transform.Find("ContrastShadow"); // PlayerReadability의 외곽선도 같이 움직이게
        if (shadow != null) shadow.SetParent(bounceTf, false);

        lastPos = transform.position;
        cameraFollow = FindAnyObjectByType<ScoreBasedCameraFollow>();
        var controller = GetComponent<PlayerController>();
        if (controller != null) controller.Turned += OnTurned;
    }

    void OnDestroy()
    {
        var controller = GetComponent<PlayerController>();
        if (controller != null) controller.Turned -= OnTurned;
    }

    void OnTurned() => squashLeft = squashTime;

    void LateUpdate()
    {
        if (copy == null) return;
        copy.sprite = source.sprite;
        copy.color = source.color;
        copy.flipX = source.flipX;
        copy.flipY = source.flipY;
        copy.enabled = source.enabled;
        copy.sortingLayerID = source.sortingLayerID;
        copy.sortingOrder = source.sortingOrder;

        // 굴러가는 느낌: 한 바퀴 구를 때 두 번 바닥을 누른다(움직인 거리 / 반지름)
        Vector3 delta = transform.position - lastPos;
        lastPos = transform.position;
        float radius = source.sprite != null ? source.sprite.bounds.extents.x * transform.lossyScale.x : 0f;
        if (radius > 0.0001f && delta.sqrMagnitude < 4f) // 순간 이동(재시작 등)은 무시
            rollPhase += delta.magnitude / radius;
        float sy = 1f + bounceAmount * (Mathf.Abs(Mathf.Sin(rollPhase)) * 2f - 1f);
        float bottom = source.sprite != null ? source.sprite.bounds.min.y : 0f;
        bounceTf.localScale = new Vector3(1f / Mathf.Sqrt(sy), sy, 1f); // 부피는 비슷하게
        bounceTf.localPosition = new Vector3(0f, bottom * (1f - sy), 0f); // 바닥(그림자)은 제자리

        // 꺾을 때 눌림
        if (squashLeft > 0f) squashLeft = Mathf.Max(0f, squashLeft - Time.deltaTime);
        float t = squashTime > 0f ? squashLeft / squashTime : 0f;
        squashTf.localScale = new Vector3(Mathf.Lerp(1f, squashScale.x, t), Mathf.Lerp(1f, squashScale.y, t), 1f);
    }

    // 장애물에 부딪혔을 때(Player.StartGameOver에서 호출)
    public void PlayCrash()
    {
        var settings = SettingsManager.Instance;
        if (cameraFollow != null && (settings == null || settings.ScreenShake))
            cameraFollow.Shake(shakeTime, shakeAmount);
        StartCoroutine(Chunks());
    }

    IEnumerator Chunks()
    {
        if (chunkSprite == null) chunkSprite = MakeCircleSprite();
        float radius = source != null && source.sprite != null ? source.sprite.bounds.extents.x * transform.lossyScale.x : 0.3f;
        var parts = new Transform[crashChunks];
        var velocity = new Vector2[crashChunks];
        var renderers = new SpriteRenderer[crashChunks];
        for (int i = 0; i < crashChunks; i++)
        {
            var go = new GameObject("CrashChunk");
            go.transform.position = transform.position;
            go.transform.localScale = Vector3.one * radius * Random.Range(0.12f, 0.3f) / chunkSprite.bounds.extents.x;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = chunkSprite;
            sr.color = new Color(0.72f, 0.84f, 0.94f, 1f); // 흰 눈밭 위에서도 보이게 푸른빛
            if (source != null) { sr.sortingLayerID = source.sortingLayerID; sr.sortingOrder = source.sortingOrder + 2; }
            parts[i] = go.transform;
            renderers[i] = sr;
            velocity[i] = Random.insideUnitCircle.normalized * radius * Random.Range(5f, 11f);
        }

        const float life = 0.45f;
        for (float age = 0f; age < life; age += Time.unscaledDeltaTime) // 게임이 멈춘 상태에서도 움직인다
        {
            float k = age / life;
            for (int i = 0; i < crashChunks; i++)
            {
                parts[i].position += (Vector3)(velocity[i] * Time.unscaledDeltaTime * (1f - k));
                var c = renderers[i].color;
                c.a = 1f - k * k;
                renderers[i].color = c;
            }
            yield return null;
        }
        for (int i = 0; i < crashChunks; i++) Destroy(parts[i].gameObject);
    }

    static Sprite MakeCircleSprite()
    {
        const int size = 32;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        var pixels = new Color32[size * size];
        float r = size / 2f;
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(r, r)) / r;
            byte a = (byte)(Mathf.Clamp01((1f - d) * 4f) * 255f); // 가장자리만 살짝 부드럽게
            pixels[y * size + x] = new Color32(255, 255, 255, a);
        }
        tex.SetPixels32(pixels);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
    }
}
