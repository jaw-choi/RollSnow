using UnityEngine;

/// <summary>Shared sliced shape for the game's added UI panels and buttons.</summary>
public static class UIRoundedStyle
{
    static Sprite panel;

    public static void Apply(UnityEngine.UI.Image image)
    {
        if (image == null) return;
        if (panel == null) panel = Resources.Load<Sprite>("UI/RoundedPanel");
        if (panel == null) return;
        image.sprite = panel;
        image.type = UnityEngine.UI.Image.Type.Sliced;
    }
}
