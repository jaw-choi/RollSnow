using UnityEngine;

/// <summary>A small visual shadow separates the snowball from the snow.</summary>
public class PlayerReadability : MonoBehaviour
{
    [SerializeField] SpriteRenderer source;
    SpriteRenderer shadow;
    void Awake()
    {
        if (source == null) return;
        var go = new GameObject("ContrastShadow");go.transform.SetParent(source.transform,false);
        go.transform.localPosition = new Vector3(0,-.035f,0);go.transform.localScale = Vector3.one * 1.12f;
        shadow = go.AddComponent<SpriteRenderer>();shadow.color = new Color(.30f,.20f,.13f,.38f);
    }
    void LateUpdate()
    {
        if (shadow == null || source == null) return;
        shadow.sprite = source.sprite;shadow.flipX = source.flipX;shadow.flipY = source.flipY;
        shadow.sortingLayerID = source.sortingLayerID;shadow.sortingOrder = source.sortingOrder - 1;
        shadow.enabled = source.enabled;
    }
}
