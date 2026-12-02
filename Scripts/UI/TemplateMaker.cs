using Godot;
using System.Collections.Generic;

/// <summary>
/// Generates the paint-over templates for shirts and pants.
/// Each body part uses a 4x3 "cross" of cells:        U
///                                                 R  F  L  B
///                                                    D
/// (U=top, D=bottom, F=front, B=back, R/L = the wearer's right/left side).
/// Shirt template: left block = torso, right block = arm (used for both arms).  Pants: one leg block (both legs).
/// </summary>
public static class TemplateMaker
{
    private static readonly Dictionary<char, string[]> Font = new Dictionary<char, string[]>
    {
        ['F'] = new[] { "#####", "#....", "####.", "#....", "#....", "#....", "#...." },
        ['B'] = new[] { "####.", "#...#", "####.", "#...#", "#...#", "#...#", "####." },
        ['L'] = new[] { "#....", "#....", "#....", "#....", "#....", "#....", "#####" },
        ['R'] = new[] { "####.", "#...#", "#...#", "####.", "#.#..", "#..#.", "#...#" },
        ['U'] = new[] { "#...#", "#...#", "#...#", "#...#", "#...#", "#...#", ".###." },
        ['D'] = new[] { "####.", "#...#", "#...#", "#...#", "#...#", "#...#", "####." },
    };

    // cell (col,row) -> letter & colour
    private static readonly (int c, int r, char ch, string color)[] Cells =
    {
        (1, 0, 'U', "#F6D365"), (0, 1, 'R', "#7BD88F"), (1, 1, 'F', "#F28B82"),
        (2, 1, 'L', "#8AB4F8"), (3, 1, 'B', "#FDBA74"), (1, 2, 'D', "#B8C0CC"),
    };

    public static Image Make(string kind)
    {
        var (w, h) = ItemStore.TemplateSize(kind);
        var img = Image.CreateEmpty(w, h, false, Image.Format.Rgba8);
        img.Fill(new Color(1, 1, 1, 0.0f)); // transparent background: unpainted areas show the base colour
        int cell = w / (kind == "Shirt" ? 8 : 4);
        int blocks = kind == "Shirt" ? 2 : 1;
        for (int b = 0; b < blocks; b++)
        {
            float tint = b == 0 ? 1f : 0.88f; // arm block slightly darker so you can tell them apart
            foreach (var (c, r, ch, color) in Cells)
            {
                Color col = Color.FromString(color, Colors.White) * tint;
                col.A = 0.85f;
                var rect = new Rect2I((b * 4 + c) * cell, r * cell, cell, cell);
                img.FillRect(rect, col);
                Border(img, rect, new Color(0.2f, 0.2f, 0.25f, 1f));
                DrawLetter(img, ch, rect);
            }
        }
        return img;
    }

    private static void Border(Image img, Rect2I r, Color c)
    {
        for (int i = 0; i < r.Size.X; i++)
        {
            img.SetPixel(r.Position.X + i, r.Position.Y, c);
            img.SetPixel(r.Position.X + i, r.Position.Y + r.Size.Y - 1, c);
        }
        for (int j = 0; j < r.Size.Y; j++)
        {
            img.SetPixel(r.Position.X, r.Position.Y + j, c);
            img.SetPixel(r.Position.X + r.Size.X - 1, r.Position.Y + j, c);
        }
    }

    private static void DrawLetter(Image img, char ch, Rect2I cell)
    {
        var glyph = Font[ch];
        int px = Mathf.Max(2, cell.Size.X / 14);
        int gw = 5 * px, gh = 7 * px;
        int ox = cell.Position.X + (cell.Size.X - gw) / 2;
        int oy = cell.Position.Y + (cell.Size.Y - gh) / 2;
        var ink = new Color(1, 1, 1, 0.95f);
        for (int y = 0; y < 7; y++)
            for (int x = 0; x < 5; x++)
                if (glyph[y][x] == '#')
                    img.FillRect(new Rect2I(ox + x * px, oy + y * px, px, px), ink);
    }

    /// <summary>Writes the template PNG to user://templates and returns its path.</summary>
    public static string Save(string kind)
    {
        DirAccess.MakeDirRecursiveAbsolute("user://templates");
        string path = $"user://templates/{kind.ToLower()}_template.png";
        Make(kind).SavePng(path);
        return path;
    }
}
