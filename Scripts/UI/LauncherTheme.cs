using Godot;

/// <summary>Light, web-app style theme for the launcher (Home / Avatar / Friends / Create / Settings).</summary>
public static class LauncherTheme
{
    public static readonly Color Text = new Color("#191919");
    public static readonly Color Muted = new Color("#6B6D72");
    public static readonly Color Border = new Color("#DADDE1");
    public static readonly Color Soft = new Color("#EEF0F2");
    public static readonly Color SoftHover = new Color("#E1E4E8");
    public static readonly Color Accent = new Color("#335FFF");
    public static readonly Color Green = new Color("#2BB24C");


    public static StyleBoxFlat FocusBox()
    {
        var sb = new StyleBoxFlat { DrawCenter = false, BorderColor = Accent };
        sb.SetBorderWidthAll(3);
        sb.SetCornerRadiusAll(8);
        return sb;
    }

    public static StyleBoxFlat Box(Color bg, int radius = 8, int pad = 8, bool border = false)
    {
        var sb = new StyleBoxFlat { BgColor = bg };
        sb.SetCornerRadiusAll(radius);
        sb.ContentMarginLeft = pad; sb.ContentMarginRight = pad;
        sb.ContentMarginTop = pad; sb.ContentMarginBottom = pad;
        if (border) { sb.BorderColor = Border; sb.SetBorderWidthAll(1); }
        return sb;
    }

    public static Theme Create()
    {
        var t = new Theme { DefaultFontSize = 15 };
        t.SetColor("font_color", "Label", Text);
        t.SetColor("default_color", "RichTextLabel", Text);

        t.SetStylebox("panel", "PanelContainer", Box(Colors.White, 10, 10, true));

        t.SetStylebox("normal", "Button", Box(Soft, 8, 10));
        t.SetStylebox("hover", "Button", Box(SoftHover, 8, 10));
        t.SetStylebox("pressed", "Button", Box(Accent, 8, 10));
        t.SetStylebox("hover_pressed", "Button", Box(Accent, 8, 10));
        t.SetStylebox("disabled", "Button", Box(new Color("#F5F6F7"), 8, 10));
        t.SetStylebox("focus", "Button", FocusBox());
        foreach (var n in new[] { "Button", "OptionButton", "CheckBox", "ColorPickerButton" })
        {
            t.SetColor("font_color", n, Text);
            t.SetColor("font_hover_color", n, Text);
            t.SetColor("font_pressed_color", n, Colors.White);
            t.SetColor("font_hover_pressed_color", n, Colors.White);
            t.SetColor("font_disabled_color", n, Muted);
        }
        foreach (var n in new[] { "OptionButton", "ColorPickerButton" })
        {
            t.SetStylebox("normal", n, Box(Soft, 8, 10));
            t.SetStylebox("hover", n, Box(SoftHover, 8, 10));
            t.SetStylebox("pressed", n, Box(SoftHover, 8, 10));
            t.SetStylebox("focus", n, FocusBox());
        }
        t.SetColor("font_pressed_color", "OptionButton", Text);
        t.SetColor("font_hover_pressed_color", "OptionButton", Text);

        t.SetStylebox("normal", "LineEdit", Box(Colors.White, 8, 10, true));
        t.SetStylebox("focus", "LineEdit", Box(Colors.White, 8, 10, true));
        t.SetColor("font_color", "LineEdit", Text);
        t.SetColor("caret_color", "LineEdit", Text);
        t.SetColor("font_placeholder_color", "LineEdit", Muted);

        t.SetStylebox("panel", "ItemList", Box(Colors.White, 8, 6, true));
        t.SetStylebox("selected", "ItemList", Box(new Color(Accent, 0.18f), 6, 6));
        t.SetStylebox("selected_focus", "ItemList", Box(new Color(Accent, 0.25f), 6, 6));
        t.SetColor("font_color", "ItemList", Text);
        t.SetColor("font_selected_color", "ItemList", Text);
        return t;
    }
}
