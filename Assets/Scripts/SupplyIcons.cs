using UnityEngine;

/// <summary>Small illustrated icons for the supplies menu.</summary>
public static class SupplyIcons
{
    private static Texture2D[] icons;

    public static void Draw(Rect rect, int type)
    {
        if (icons == null)
        {
            icons = new Texture2D[3];
            for (int i = 0; i < icons.Length; i++) icons[i] = Create(i);
        }
        GUI.DrawTexture(rect, icons[type], ScaleMode.ScaleToFit, true);
    }

    private static Texture2D Create(int type)
    {
        const int size = 48;
        Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        texture.name = "Supply icon " + type;
        texture.hideFlags = HideFlags.HideAndDontSave;
        texture.filterMode = FilterMode.Bilinear;
        Color[] pixels = new Color[size * size];
        Color outline = new Color(0.13f, 0.12f, 0.10f);
        Color leather = new Color(0.53f, 0.31f, 0.15f);
        Color light = new Color(0.76f, 0.49f, 0.25f);
        Color metal = new Color(0.77f, 0.70f, 0.48f);
        Color armor = new Color(0.32f, 0.43f, 0.45f);
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            int v = size - 1 - y;
            Color c = Color.clear;
            if (type == 0)
            {
                if (Box(x,v,15,5,33,15)) c = outline;
                if (Box(x,v,18,8,30,13)) c = Color.clear;
                if (Box(x,v,8,13,40,43)) c = outline;
                if (Box(x,v,10,15,38,40)) c = leather;
                if (Box(x,v,11,16,37,25)) c = light;
                if (Box(x,v,20,23,28,31)) c = outline;
                if (Box(x,v,22,25,26,29)) c = metal;
            }
            else if (type == 1)
            {
                if (Box(x,v,12,6,29,32) || Box(x,v,12,25,40,38)) c = outline;
                if (Box(x,v,14,8,27,31) || Box(x,v,15,27,37,35)) c = leather;
                if (Box(x,v,12,6,29,11)) c = light;
                if (Box(x,v,11,35,41,40)) c = outline;
                if (Box(x,v,15,36,38,37)) c = light;
                if (x >= 19 && x <= 27 && v >= 14 && v <= 25 && (v % 4 == 0)) c = metal;
            }
            else
            {
                int inset = v > 29 ? (v - 29) / 2 : 0;
                if (v >= 7 && v <= 41 && x >= 8 + inset && x <= 39 - inset) c = outline;
                if (v >= 10 && v <= 38 && x >= 11 + inset && x <= 36 - inset) c = armor;
                if (Box(x,v,17,10,30,18)) c = outline;
                if (Box(x,v,19,11,28,16)) c = Color.clear;
                if (Box(x,v,13,21,34,25)) c = new Color(0.48f,0.59f,0.59f);
                if (Box(x,v,22,22,26,34)) c = metal;
            }
            pixels[y * size + x] = c;
        }
        texture.SetPixels(pixels);
        texture.Apply();
        return texture;
    }

    private static bool Box(int x, int y, int left, int top, int right, int bottom) =>
        x >= left && x <= right && y >= top && y <= bottom;
}
