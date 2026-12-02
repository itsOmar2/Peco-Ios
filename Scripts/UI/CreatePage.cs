using Godot;

/// <summary>Create: two big tiles - Avatar (shirts, pants, hats) and Game (Studio / publish).</summary>
public partial class CreatePage : VBoxContainer
{
    private Launcher _l;
    private Control _tiles, _gameBox, _backRow;
    private ItemsPage _items;
    private ItemList _list;

    public CreatePage Init(Launcher l)
    {
        _l = l;
        SizeFlagsVertical = SizeFlags.ExpandFill;
        AddThemeConstantOverride("separation", 14);
        AddChild(UiKit.Heading("Create", 38));

        // ---- back row (hidden on the tile screen) ----
        var back = new HBoxContainer();
        back.AddChild(UiKit.Plain("< Back", () => ShowMode(0)));
        _backRow = back;
        AddChild(back);

        // ---- tiles ----
        var tiles = new HBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        tiles.AddThemeConstantOverride("separation", 24);
        tiles.AddChild(Tile("Avatar", "Make shirts, pants and hats\nfrom your own pictures", new Color("#7C5CFF"), () => ShowMode(1)));
        bool mobile = OS.HasFeature("mobile");
        tiles.AddChild(Tile("Game", mobile ? "Peco Studio is available on PC" : "Build a map or game in Peco Studio\nand publish it online", new Color("#1FB6A6"), () => { if (!mobile) ShowMode(2); else _l.ShowMessage("Peco Studio is available on PC."); }));
        _tiles = tiles;
        AddChild(tiles);

        // ---- avatar items ----
        _items = new ItemsPage().Init(l);
        AddChild(_items);

        // ---- game (studio) ----
        var g = new VBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        g.AddThemeConstantOverride("separation", 12);
        var open = UiKit.Primary("Open Studio (New Baseplate)", () => _l.NewStudio());
        open.CustomMinimumSize = new Vector2(0, 56);
        g.AddChild(open);
        g.AddChild(new HSeparator());
        g.AddChild(new Label { Text = "Your saved worlds" });
        _list = new ItemList { SizeFlagsVertical = SizeFlags.ExpandFill };
        _list.ItemActivated += idx => _l.EditLocal(_list.GetItemText((int)idx));
        g.AddChild(_list);
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 10);
        row.AddChild(UiKit.Primary("Open in Studio", () => { var n = Selected(); if (n != null) _l.EditLocal(n); }));
        row.AddChild(UiKit.Plain("Publish Online", () =>
        {
            var n = Selected();
            if (n == null) return;
            string json = WorldSerializer.ReadWorldJson(n);
            if (json != null) NetManager.I?.Publish(n, json);
        }));
        row.AddChild(UiKit.Plain("Play Offline", () => { var n = Selected(); if (n != null) _l.PlayLocal(n); }));
        g.AddChild(row);
        _gameBox = g;
        AddChild(g);

        ShowMode(0);
        return this;
    }

    private static Button Tile(string title, string subtitle, Color color, System.Action onClick)
    {
        var b = new Button { CustomMinimumSize = new Vector2(300, 260), SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, SizeFlagsVertical = Control.SizeFlags.ExpandFill, FocusMode = Control.FocusModeEnum.None };
        b.AddThemeStyleboxOverride("normal", LauncherTheme.Box(color, 18, 0));
        b.AddThemeStyleboxOverride("hover", LauncherTheme.Box(color.Lightened(0.12f), 18, 0));
        b.AddThemeStyleboxOverride("pressed", LauncherTheme.Box(color.Darkened(0.12f), 18, 0));
        b.Pressed += () => onClick();

        var box = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore, Alignment = BoxContainer.AlignmentMode.Center };
        box.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        var t = new Label { Text = title, HorizontalAlignment = HorizontalAlignment.Center, MouseFilter = Control.MouseFilterEnum.Ignore };
        t.AddThemeFontSizeOverride("font_size", 52);
        t.AddThemeColorOverride("font_color", Colors.White);
        var s = new Label { Text = subtitle, HorizontalAlignment = HorizontalAlignment.Center, MouseFilter = Control.MouseFilterEnum.Ignore };
        s.AddThemeFontSizeOverride("font_size", 17);
        s.AddThemeColorOverride("font_color", new Color(1, 1, 1, 0.9f));
        box.AddChild(t);
        box.AddChild(s);
        b.AddChild(box);
        return b;
    }

    /// <summary>0 = tiles, 1 = avatar items, 2 = game</summary>
    public void ShowMode(int mode)
    {
        _tiles.Visible = mode == 0;
        _backRow.Visible = mode != 0;
        _items.Visible = mode == 1;
        _gameBox.Visible = mode == 2;
        if (mode == 1) _items.Reload();
        if (mode == 2) Refresh();
    }

    public void ResetView() => ShowMode(0);

    private string Selected()
    {
        var sel = _list.GetSelectedItems();
        if (sel.Length == 0) { _l.ShowMessage("Select a world first."); return null; }
        return _list.GetItemText(sel[0]);
    }

    public void Refresh()
    {
        if (_list == null) return;
        _list.Clear();
        foreach (var w in WorldSerializer.ListWorlds()) _list.AddItem(w);
    }
}
