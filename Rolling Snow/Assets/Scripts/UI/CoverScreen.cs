using UnityEngine;

// 배경 이미지가 원래 비율을 유지한 채 화면 전체를 덮게 한다(넓거나 긴 화면에서 빈 띠 방지).
// 가운데 기준(앵커·피벗 0.5)으로 배치돼 있어야 한다. UIAnchorFixer가 붙이고 ScreenFit이 호출한다.
public class CoverScreen : MonoBehaviour
{
    [SerializeField] private Vector2 designSize;

    public void Apply(Vector2 canvasSize)
    {
        var rt = (RectTransform)transform;
        if (designSize.x <= 0f || designSize.y <= 0f)
            designSize = rt.sizeDelta;
        if (designSize.x <= 0f || designSize.y <= 0f || canvasSize.x <= 0f || canvasSize.y <= 0f)
            return;
        var visual = Vector2.Scale(designSize, rt.localScale);
        float k = Mathf.Max(1f, canvasSize.x / visual.x, canvasSize.y / visual.y);
        rt.sizeDelta = designSize * k;
    }
}
