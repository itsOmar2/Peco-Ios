using Godot;
using System;

/// <summary>Character creator: style, body, head, face, hair, hat, colours, size - live 3D preview.</summary>
public partial class AvatarPage : HBoxContainer
{
    private Launcher _l;
    private AvatarPreview _preview;
    private AvatarData _a;
    private bool _loading;

    private OptionButton _style, _body, _head, _face, _hair, _hat;
    private ColorPickerButton _skin, _shirt, _pants, _hairC, _shoes, _hatC;
    private HSlider _h, _w;
    private Label _equipped;

    public AvatarPage Init(Launcher l)
    {
        _l = l;
        SizeFlagsVertical = SizeFlags.ExpandFill;
        AddThemeConstantOverride("separation", 20);

        var previewPanel = new PanelContainer { CustomMinimumSize = new Vector2(340, 0) };
        previewPanel.AddThemeStyleboxOverride("panel", LauncherTheme.Box(new Color("#DCE1EA"), 14, 0, true));
        _preview = new AvatarPreview();
        previewPanel.AddChild(_preview);
        AddChild(previewPanel);

        var scroll = new ScrollContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ExpandFill, HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        var v = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        v.AddThemeConstantOverride("separation", 8);
        scroll.AddChild(v);
        AddChild(scroll);

        v.AddChild(UiKit.Heading("Avatar", 38));
        v.AddChild(UiKit.Muted("Design your character. Make shirts, pants and hats in Create > Avatar."));

        _style = Option(v, "Style", AvatarData.Styles, i => { _a.Style = AvatarData.Styles[i]; Changed(); });
        _body = Option(v, "Body", AvatarData.Bodies, i => { _a.Body = AvatarData.Bodies[i]; Changed(); });
        _head = Option(v, "Head", AvatarData.Heads, i => { _a.Head = AvatarData.Heads[i]; Changed(); });
        _face = Option(v, "Face", AvatarData.Faces, i => { _a.Face = AvatarData.Faces[i]; Changed(); });
        _hair = Option(v, "Hair", AvatarData.Hairs, i => { _a.Hair = AvatarData.Hairs[i]; Changed(); });
        _hat = Option(v, "Hat", AvatarData.Hats, i => { _a.Hat = AvatarData.Hats[i]; if (_a.Hat != "None") { _a.CustomHat = null; _a.HatItem = ""; } Changed(); });

        _skin = Colour(v, "Skin", c => { _a.Skin = Hex(c); Changed(); });
        _shirt = Colour(v, "Shirt colour", c => { _a.Shirt = Hex(c); Changed(); });
        _pants = Colour(v, "Pants colour", c => { _a.Pants = Hex(c); Changed(); });
        _hairC = Colour(v, "Hair colour", c => { _a.HairColor = Hex(c); Changed(); });
        _shoes = Colour(v, "Shoes", c => { _a.ShoeColor = Hex(c); Changed(); });
        _hatC = Colour(v, "Hat colour", c => { _a.HatColor = Hex(c); Changed(); });

        _h = Slider(v, "Height", f => { _a.Height = f; Changed(); });
        _w = Slider(v, "Width", f => { _a.Width = f; Changed(); });

        _equipped = UiKit.Muted("");
        v.AddChild(_equipped);
        var eq = new HBoxContainer();
        eq.AddThemeConstantOverride("separation", 8);
        eq.AddChild(UiKit.Plain("Remove shirt", () => ItemStore.Unequip("Shirt")));
        eq.AddChild(UiKit.Plain("Remove pants", () => ItemStore.Unequip("Pants")));
        eq.AddChild(UiKit.Plain("Remove custom hat", () => ItemStore.Unequip("Hat")));
        v.AddChild(eq);

        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 10);
        row.AddChild(UiKit.Primary("Randomize", Randomize));
        row.AddChild(UiKit.Plain("Reset", () => { _a = new AvatarData(); Sync(); Changed(); }));
        v.AddChild(row);

        Load();
        return this;
    }

    private static string Hex(Color c) => "#" + c.ToHtml(false);

    private OptionButton Option(VBoxContainer parent, string label, string[] items, Action<int> onPick)
    {
        var h = new HBoxContainer();
        h.AddChild(new Label { Text = label, CustomMinimumSize = new Vector2(120, 0) });
        var ob = new OptionButton { SizeFlagsHorizontal = SizeFlags.ExpandFill, CustomMinimumSize = new Vector2(0, 40) };
        foreach (var i in items) ob.AddItem(i);
        ob.ItemSelected += idx => { if (!_loading) onPick((int)idx); };
        h.AddChild(ob);
        parent.AddChild(h);
        return ob;
    }

    private ColorPickerButton Colour(VBoxContainer parent, string label, Action<Color> onPick)
    {
        var h = new HBoxContainer();
        h.AddChild(new Label { Text = label, CustomMinimumSize = new Vector2(120, 0) });
        var cp = new ColorPickerButton { SizeFlagsHorizontal = SizeFlags.ExpandFill, CustomMinimumSize = new Vector2(0, 40), EditAlpha = false };
        cp.ColorChanged += c => { if (!_loading) onPick(c); };
        h.AddChild(cp);
        parent.AddChild(h);
        return cp;
    }

    private HSlider Slider(VBoxContainer parent, string label, Action<float> onPick)
    {
        var h = new HBoxContainer();
        h.AddChild(new Label { Text = label, CustomMinimumSize = new Vector2(120, 0) });
        var s = new HSlider { MinValue = 0.6, MaxValue = 1.6, Step = 0.05, SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ShrinkCenter, CustomMinimumSize = new Vector2(0, 30) };
        s.ValueChanged += d => { if (!_loading) onPick((float)d); };
        h.AddChild(s);
        parent.AddChild(h);
        return s;
    }

    public void Load()
    {
        _a = AppSettings.Data.Avatar.Clone();
        Sync();
        _preview.SetAvatar(_a);
    }

    private void Sync()
    {
        _loading = true;
        Select(_style, AvatarData.Styles, _a.Style);
        Select(_body, AvatarData.Bodies, _a.Body);
        Select(_head, AvatarData.Heads, _a.Head);
        Select(_face, AvatarData.Faces, _a.Face);
        Select(_hair, AvatarData.Hairs, _a.Hair);
        Select(_hat, AvatarData.Hats, _a.Hat);
        _skin.Color = Color.FromString(_a.Skin, Colors.White);
        _shirt.Color = Color.FromString(_a.Shirt, Colors.White);
        _pants.Color = Color.FromString(_a.Pants, Colors.White);
        _hairC.Color = Color.FromString(_a.HairColor, Colors.White);
        _shoes.Color = Color.FromString(_a.ShoeColor, Colors.White);
        _hatC.Color = Color.FromString(_a.HatColor, Colors.White);
        _h.SetValueNoSignal(_a.Height);
        _w.SetValueNoSignal(_a.Width);
        _equipped.Text = "Equipped:  shirt " + (string.IsNullOrEmpty(_a.ShirtTex) ? "none" : "custom") +
                         "  |  pants " + (string.IsNullOrEmpty(_a.PantsTex) ? "none" : "custom") +
                         "  |  hat " + (_a.CustomHat != null ? "custom" : _a.Hat);
        _loading = false;
    }

    private static void Select(OptionButton ob, string[] list, string value) =>
        ob.Select(Math.Max(0, Array.IndexOf(list, value)));

    private void Changed()
    {
        _preview.SetAvatar(_a);
        AppSettings.Data.Avatar = _a.Clone();
        AppSettings.Save();
        NetManager.I?.UpdateAvatar();
        _l.RefreshProfile();
        _equipped.Text = _equipped.Text; // text refreshed on next Load()
    }

    private void Randomize()
    {
        var r = new Random();
        string Pick(string[] a) => a[r.Next(a.Length)];
        Color Rc() => Color.FromHsv((float)r.NextDouble(), 0.5f + (float)r.NextDouble() * 0.4f, 0.55f + (float)r.NextDouble() * 0.4f);
        _a.Style = "Soft";
        _a.Body = Pick(AvatarData.Bodies); _a.Head = Pick(AvatarData.Heads);
        _a.Face = Pick(AvatarData.Faces); _a.Hair = Pick(AvatarData.Hairs);
        if (_a.CustomHat == null) _a.Hat = Pick(AvatarData.Hats);
        _a.Skin = Hex(Color.FromHsv((float)r.NextDouble() * 0.12f, 0.15f + (float)r.NextDouble() * 0.45f, 0.5f + (float)r.NextDouble() * 0.5f));
        _a.Shirt = Hex(Rc()); _a.Pants = Hex(Rc()); _a.HairColor = Hex(Rc()); _a.HatColor = Hex(Rc());
        _a.Height = 0.8f + (float)r.NextDouble() * 0.6f;
        _a.Width = 0.8f + (float)r.NextDouble() * 0.6f;
        Sync();
        Changed();
    }
}
