using UnityEngine;

public static class MedicalItems
{
    public const int Count = 3;
    public static readonly string[] Names = { "Bandage", "Small medkit", "Large medkit" };
    public static readonly int[] Prices = { 600, 1200, 1800 };
    public static readonly int[] Weights = { 1, 3, 5 };
    public static readonly float[] HealFraction = { 0.30f, 0.60f, 1f };

    public static void DrawIcon(Rect rect, int type)
    {
        Color previous = GUI.color;
        GUI.color = type == 0 ? new Color(0.78f, 0.70f, 0.53f) : new Color(0.72f, 0.78f, 0.74f);
        GUI.DrawTexture(new Rect(rect.x + rect.width * 0.1f, rect.y + rect.height * 0.2f,
            rect.width * 0.8f, rect.height * 0.6f), Texture2D.whiteTexture);
        GUI.color = new Color(0.75f, 0.12f, 0.12f);
        GUI.DrawTexture(new Rect(rect.x + rect.width * 0.43f, rect.y + rect.height * 0.3f,
            rect.width * 0.14f, rect.height * 0.4f), Texture2D.whiteTexture);
        GUI.DrawTexture(new Rect(rect.x + rect.width * 0.3f, rect.y + rect.height * 0.43f,
            rect.width * 0.4f, rect.height * 0.14f), Texture2D.whiteTexture);
        GUI.color = previous;
    }
}
