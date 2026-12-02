using Godot;

public static class StudioTheme
{
    public static readonly Color Bg = new Color("#17181b");
    public static readonly Color Panel = new Color("#232427");
    public static readonly Color PanelLight = new Color("#2f3135");
    public static readonly Color Border = new Color("#3a3c41");
    public static readonly Color Accent = new Color("#0e86e8");
    public static readonly Color TextColor = new Color("#e8e9ea");


    public static StyleBoxFlat FocusBox()
    {
        var sb = new StyleBoxFlat { DrawCenter = false, BorderColor = Accent };
        sb.SetBorderWidthAll(3);
        sb.SetCornerRadiusAll(8);
        return sb;
    }

    public static StyleBoxFlat Box(Color bg, int radius = 4, int pad = 6, bool border = false)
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
        var t = new Theme { DefaultFontSize = 14 };
        t.SetStylebox("panel", "PanelContainer", Box(Panel, 0, 6, true));
        t.SetStylebox("panel", "Panel", Box(Panel, 0, 0));

        t.SetStylebox("normal", "Button", Box(PanelLight, 4, 8));
        t.SetStylebox("hover", "Button", Box(new Color("#3d4045"), 4, 8));
        t.SetStylebox("pressed", "Button", Box(Accent, 4, 8));
        t.SetStylebox("hover_pressed", "Button", Box(Accent.Lightened(0.1f), 4, 8));
        t.SetStylebox("disabled", "Button", Box(new Color("#26272a"), 4, 8));
        t.SetStylebox("focus", "Button", FocusBox());
        t.SetColor("font_color", "Button", TextColor);
        t.SetColor("font_hover_color", "Button", Colors.White);
        t.SetColor("font_pressed_color", "Button", Colors.White);
        t.SetColor("font_hover_pressed_color", "Button", Colors.White);
        t.SetColor("font_disabled_color", "Button", new Color(0.5f, 0.5f, 0.5f));

        t.SetStylebox("panel", "Tree", Box(new Color("#1c1d20"), 0, 2, true));
        t.SetStylebox("selected", "Tree", Box(new Color(Accent, 0.55f), 0, 2));
        t.SetStylebox("selected_focus", "Tree", Box(new Color(Accent, 0.75f), 0, 2));

        t.SetStylebox("normal", "LineEdit", Box(new Color("#141517"), 3, 6, true));
        t.SetStylebox("normal", "CodeEdit", Box(new Color("#1a1b1e"), 3, 6, true));
        t.SetStylebox("focus", "CodeEdit", Box(new Color("#1a1b1e"), 3, 6, true));
        t.SetStylebox("panel", "ItemList", Box(new Color("#1c1d20"), 0, 4, true));
        t.SetStylebox("selected", "ItemList", Box(new Color(Accent, 0.6f), 0, 4));
        t.SetStylebox("selected_focus", "ItemList", Box(new Color(Accent, 0.8f), 0, 4));
        t.SetStylebox("normal", "RichTextLabel", Box(new Color("#141517"), 0, 4));
        return t;
    }
}
