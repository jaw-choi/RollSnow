using UnityEngine;

/// <summary>
/// Always keeps the camera aligned with the player.
/// Optional offsets allow adjusting the camera's relative position.
/// </summary>
[RequireComponent(typeof(Camera))]
public class ScoreBasedCameraFollow : MonoBehaviour
{
    [SerializeField] private Player player;
    [SerializeField] private Vector3 followOffset = new Vector3(0f, 1f, -10f);
    Camera targetCamera;
    float shakeLeft, shakeDuration, shakeAmount;

    void Awake()
    {
        targetCamera = GetComponent<Camera>();
        if (player == null)
            player = FindAnyObjectByType<Player>();

    }

    void LateUpdate()
    {
        if (player == null || targetCamera == null) return;

        Vector3 desiredPosition = player.transform.position + followOffset;
        if (shakeLeft > 0f)
        {
            shakeLeft = Mathf.Max(0f, shakeLeft - Time.unscaledDeltaTime); // 게임이 멈춘 뒤에도 흔들린다
            desiredPosition += (Vector3)(Random.insideUnitCircle * shakeAmount * (shakeLeft / shakeDuration));
        }
        targetCamera.transform.position = desiredPosition;
    }

    public void Shake(float duration, float amount)
    {
        shakeDuration = Mathf.Max(0.01f, duration);
        shakeLeft = shakeDuration;
        shakeAmount = amount;
    }

    public void SnapToPlayerImmediately()
    {
        if (player == null)
            player = FindAnyObjectByType<Player>();
        if (player == null || targetCamera == null) return;

        targetCamera.transform.position = player.transform.position + followOffset;
    }
}
