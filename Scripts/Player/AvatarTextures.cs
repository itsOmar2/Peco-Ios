using Godot;
using System;
using System.Collections.Generic;

/// <summary>Procedural face texture + clothing atlas composition (cached).</summary>
public static class AvatarTextures
{
    private static readonly Dictionary<string, ImageTexture> Cache = new Dictionary<string, ImageTexture>();

    public const int ShirtW = 1024, ShirtH = 384;   // 8 cells x 3 cells (torso block | arm block)
    public const int PantsW = 512, PantsH = 384;    // 4 cells x 3 cells (leg block, used by both legs)

    // ------------------------------------------------------------ head / face

    public static ImageTexture Head(string skinHex, string face)
    {
        string key = "head|" + skinHex + "|" + face;
        if (Cache.TryGetValue(key, out var cached)) return cached;
        Color skin = Color.FromString(skinHex, new Color(0.95f, 0.78f, 0.63f));
        var img = Image.CreateEmpty(512, 384, false, Image.Format.Rgba8);
        img.Fill(skin);
        DrawFace(img, 128, 128, 128, face);
        var tex = ImageTexture.CreateFromImage(img);
        Cache[key] = tex;
        return tex;
    }

    private static void Dot(Image img, float cx, float cy, float r, Color c)
    {
        int x0 = Mathf.Max(0, (int)(cx - r)), x1 = Mathf.Min(img.GetWidth() - 1, (int)(cx + r));
        int y0 = Mathf.Max(0, (int)(cy - r)), y1 = Mathf.Min(img.GetHeight() - 1, (int)(cy + r));
        for (int y = y0; y <= y1; y++)
            for (int x = x0; x <= x1; x++)
                if ((x - cx) * (x - cx) + (y - cy) * (y - cy) <= r * r) img.SetPixel(x, y, c);
    }

    private static void Ellipse(Image img, float cx, float cy, float rx, float ry, Color c)
    {
        int x0 = Mathf.Max(0, (int)(cx - rx)), x1 = Mathf.Min(img.GetWidth() - 1, (int)(cx + rx));
        int y0 = Mathf.Max(0, (int)(cy - ry)), y1 = Mathf.Min(img.GetHeight() - 1, (int)(cy + ry));
        for (int y = y0; y <= y1; y++)
            for (int x = x0; x <= x1; x++)
            {
                float dx = (x - cx) / rx, dy = (y - cy) / ry;
                if (dx * dx + dy * dy <= 1f) img.SetPixel(x, y, c);
            }
    }

    private static void Line(Image img, Vector2 a, Vector2 b, float thick, Color c)
    {
        int steps = (int)Mathf.Max(1f, a.DistanceTo(b));
        for (int i = 0; i <= steps; i++)
        {
            Vector2 p = a.Lerp(b, (float)i / steps);
            Dot(img, p.X, p.Y, thick / 2f, c);
        }
    }

    private static void Curve(Image img, float cx, float cy, float halfW, float depth, float thick, Color c)
    {
        Vector2 prev = Vector2.Zero;
        for (int i = 0; i <= 24; i++)
        {
            float t = -1f + 2f * i / 24f;
            var p = new Vector2(cx + t * halfW, cy + depth * (1f - t * t)); // depth>0: smile (middle lower), <0: frown
            if (i > 0) Line(img, prev, p, thick, c);
            prev = p;
        }
    }

    private static void DrawFace(Image img, int ox, int oy, int s, string face)
    {
        Color ink = new Color(0.1f, 0.09f, 0.11f);
        float cx = ox + s / 2f, cy = oy + s / 2f;
        float ex = 0.2f * s, ey = cy - 0.02f * s;
        switch (face)
        {
            case "Cool":
                Ellipse(img, cx - ex, ey, 0.13f * s, 0.09f * s, ink);
                Ellipse(img, cx + ex, ey, 0.13f * s, 0.09f * s, ink);
                Line(img, new Vector2(cx - 0.08f * s, ey), new Vector2(cx + 0.08f * s, ey), 0.03f * s, ink);
                Curve(img, cx, cy + 0.2f * s, 0.12f * s, 0.03f * s, 0.035f * s, ink);
                break;
            case "Angry":
                Ellipse(img, cx - ex, ey + 0.02f * s, 0.045f * s, 0.06f * s, ink);
                Ellipse(img, cx + ex, ey + 0.02f * s, 0.045f * s, 0.06f * s, ink);
                Line(img, new Vector2(cx - ex - 0.09f * s, ey - 0.1f * s), new Vector2(cx - ex + 0.08f * s, ey - 0.05f * s), 0.04f * s, ink);
                Line(img, new Vector2(cx + ex + 0.09f * s, ey - 0.1f * s), new Vector2(cx + ex - 0.08f * s, ey - 0.05f * s), 0.04f * s, ink);
                Curve(img, cx, cy + 0.27f * s, 0.14f * s, -0.07f * s, 0.04f * s, ink);
                break;
            case "Surprised":
                Ellipse(img, cx - ex, ey, 0.06f * s, 0.085f * s, ink);
                Ellipse(img, cx + ex, ey, 0.06f * s, 0.085f * s, ink);
                Dot(img, cx - ex - 0.015f * s, ey - 0.03f * s, 0.018f * s, Colors.White);
                Dot(img, cx + ex - 0.015f * s, ey - 0.03f * s, 0.018f * s, Colors.White);
                Ellipse(img, cx, cy + 0.22f * s, 0.06f * s, 0.08f * s, ink);
                break;
            default: // Smile
                Ellipse(img, cx - ex, ey, 0.05f * s, 0.075f * s, ink);
                Ellipse(img, cx + ex, ey, 0.05f * s, 0.075f * s, ink);
                Dot(img, cx - ex - 0.012f * s, ey - 0.025f * s, 0.016f * s, Colors.White);
                Dot(img, cx + ex - 0.012f * s, ey - 0.025f * s, 0.016f * s, Colors.White);
                Curve(img, cx, cy + 0.17f * s, 0.15f * s, 0.07f * s, 0.035f * s, ink);
                break;
        }
    }

    // ------------------------------------------------------------ clothing

    public static Image Decode(string b64)
    {
        if (string.IsNullOrEmpty(b64)) return null;
        try
        {
            var img = new Image();
            if (img.LoadPngFromBuffer(Convert.FromBase64String(b64)) != Error.Ok) return null;
            img.Convert(Image.Format.Rgba8);
            return img;
        }
        catch { return null; }
    }

    private static string KeyOf(string tag, string b64, Color a, Color b) =>
        tag + "|" + b64.Length + "|" + b64.GetHashCode() + "|" + a.ToHtml() + "|" + b.ToHtml();

    /// <summary>Shirt atlas: left half = torso, right half = arms. Transparent parts show base colours.</summary>
    public static ImageTexture Shirt(string b64, Color torsoBase, Color armBase)
    {
        string key = KeyOf("shirt", b64, torsoBase, armBase);
        if (Cache.TryGetValue(key, out var cached)) return cached;
        var img = Image.CreateEmpty(ShirtW, ShirtH, false, Image.Format.Rgba8);
        img.FillRect(new Rect2I(0, 0, ShirtW / 2, ShirtH), torsoBase);
        img.FillRect(new Rect2I(ShirtW / 2, 0, ShirtW / 2, ShirtH), armBase);
        var src = Decode(b64);
        if (src != null)
        {
            if (src.GetWidth() != ShirtW || src.GetHeight() != ShirtH) src.Resize(ShirtW, ShirtH, Image.Interpolation.Bilinear);
            img.BlendRect(src, new Rect2I(0, 0, ShirtW, ShirtH), Vector2I.Zero);
        }
        var tex = ImageTexture.CreateFromImage(img);
        Cache[key] = tex;
        return tex;
    }

    public static ImageTexture Pants(string b64, Color baseCol)
    {
        string key = KeyOf("pants", b64, baseCol, baseCol);
        if (Cache.TryGetValue(key, out var cached)) return cached;
        var img = Image.CreateEmpty(PantsW, PantsH, false, Image.Format.Rgba8);
        img.Fill(baseCol);
        var src = Decode(b64);
        if (src != null)
        {
            if (src.GetWidth() != PantsW || src.GetHeight() != PantsH) src.Resize(PantsW, PantsH, Image.Interpolation.Bilinear);
            img.BlendRect(src, new Rect2I(0, 0, PantsW, PantsH), Vector2I.Zero);
        }
        var tex = ImageTexture.CreateFromImage(img);
        Cache[key] = tex;
        return tex;
    }
}
