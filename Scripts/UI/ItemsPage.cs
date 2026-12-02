using Godot;
using System;
using System.Collections.Generic;

/// <summary>Create > Avatar: make shirts / pants from your own pictures and design hats.</summary>
public partial class ItemsPage : HBoxContainer
{
    private Launcher _l;
    private AvatarPreview _preview;
    private OptionButton _type;
    private LineEdit _name;
    private VBoxContainer _texBox, _hatBox;
    private Label _pathLabel, _help;
    private string _imgPath = "";
    private string _draftTex = "";
    private OptionButton _shape;
    private ColorPickerButton _hatColor;
    private HSlider _sx, _sy, _sz, _oy, _oz;
    private ItemList _list;
    private readonly List<ItemDef> _shown = new List<ItemDef>();
    private bool _loading;

    private string Kind => new[] { "Shirt", "Pants", "Hat" }[Math.Max(0, _type.Selected)];

    public ItemsPage Init(Launcher l)
    {
        _l = l;
        SizeFlagsVertical = SizeFlags.ExpandFill;
        AddThemeConstantOverride("separation", 20);

        var pp = new PanelContainer { CustomMinimumSize = new Vector2(320, 0) };
        pp.AddThemeStyleboxOverride("panel", LauncherTheme.Box(new Color("#DCE1EA"), 14, 0, true));
        _preview = new AvatarPreview();
        pp.AddChild(_preview);
        AddChild(pp);

        var scroll = new ScrollContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ExpandFill, HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        var v = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        v.AddThemeConstantOverride("separation", 8);
        scroll.AddChild(v);
        AddChild(scroll);

        v.AddChild(UiKit.Heading("Avatar Items", 30));

        var th = new HBoxContainer();
        th.AddChild(new Label { Text = "Item type", CustomMinimumSize = new Vector2(110, 0) });
        _type = new OptionButton { SizeFlagsHorizontal = SizeFlags.ExpandFill, CustomMinimumSize = new Vector2(0, 40) };
        foreach (var k in new[] { "Shirt", "Pants", "Hat" }) _type.AddItem(k);
        _type.ItemSelected += _ => { _imgPath = ""; _draftTex = ""; UpdateSections(); UpdateDraft(); };
        th.AddChild(_type);
        v.AddChild(th);

        var nh = new HBoxContainer();
        nh.AddChild(new Label { Text = "Name", CustomMinimumSize = new Vector2(110, 0) });
        _name = new LineEdit { PlaceholderText = "My item", SizeFlagsHorizontal = SizeFlags.ExpandFill, CustomMinimumSize = new Vector2(0, 40), MaxLength = 24 };
        nh.AddChild(_name);
        v.AddChild(nh);

        // ---- picture based (shirt / pants) ----
        _texBox = new VBoxContainer();
        _texBox.AddThemeConstantOverride("separation", 8);
        _help = UiKit.Muted("");
        _texBox.AddChild(_help);
        var tr = new HBoxContainer();
        tr.AddThemeConstantOverride("separation", 8);
        tr.AddChild(UiKit.Plain("Save template", SaveTemplate));
        tr.AddChild(UiKit.Primary("Choose picture...", PickPicture));
        _texBox.AddChild(tr);
        _pathLabel = UiKit.Muted("No picture chosen.");
        _texBox.AddChild(_pathLabel);
        v.AddChild(_texBox);

        // ---- hat designer ----
        _hatBox = new VBoxContainer();
        _hatBox.AddThemeConstantOverride("separation", 8);
        var sh = new HBoxContainer();
        sh.AddChild(new Label { Text = "Shape", CustomMinimumSize = new Vector2(110, 0) });
        _shape = new OptionButton { SizeFlagsHorizontal = SizeFlags.ExpandFill, CustomMinimumSize = new Vector2(0, 40) };
        foreach (var s in HatDef.Shapes) _shape.AddItem(s);
        _shape.ItemSelected += _ => { if (!_loading) UpdateDraft(); };
        sh.AddChild(_shape);
        _hatBox.AddChild(sh);
        var ch = new HBoxContainer();
        ch.AddChild(new Label { Text = "Colour", CustomMinimumSize = new Vector2(110, 0) });
        _hatColor = new ColorPickerButton { Color = new Color("#D94040"), SizeFlagsHorizontal = SizeFlags.ExpandFill, CustomMinimumSize = new Vector2(0, 40), EditAlpha = false };
        _hatColor.ColorChanged += _ => { if (!_loading) UpdateDraft(); };
        ch.AddChild(_hatColor);
        _hatBox.AddChild(ch);
        _sx = HatSlider(_hatBox, "Width", 0.3, 2.5, 1);
        _sy = HatSlider(_hatBox, "Height", 0.2, 2.5, 1);
        _sz = HatSlider(_hatBox, "Depth", 0.3, 2.5, 1);
        _oy = HatSlider(_hatBox, "Up / down", -0.6, 0.6, 0);
        _oz = HatSlider(_hatBox, "Forward / back", -0.6, 0.6, 0);
        v.AddChild(_hatBox);

        v.AddChild(UiKit.Primary("Create & Equip", CreateItem));

        v.AddChild(new HSeparator());
        v.AddChild(new Label { Text = "My items" });
        _list = new ItemList { CustomMinimumSize = new Vector2(0, 150) };
        v.AddChild(_list);
        var br = new HBoxContainer();
        br.AddThemeConstantOverride("separation", 8);
        br.AddChild(UiKit.Primary("Equip", () => { var it = Selected(); if (it != null) { ItemStore.Equip(it); _l.ShowMessage($"Equipped {it.Name}."); } }));
        br.AddChild(UiKit.Plain("Unequip", () => { var it = Selected(); if (it != null) ItemStore.Unequip(it.Kind); }));
        br.AddChild(UiKit.Plain("Delete", () => { var it = Selected(); if (it != null) ItemStore.Delete(it); RefreshList(); }));
        v.AddChild(br);

        ItemStore.Changed += RefreshList;
        UpdateSections();
        RefreshList();
        UpdateDraft();
        return this;
    }

    public override void _ExitTree() { ItemStore.Changed -= RefreshList; }

    private HSlider HatSlider(VBoxContainer parent, string label, double min, double max, double value)
    {
        var h = new HBoxContainer();
        h.AddChild(new Label { Text = label, CustomMinimumSize = new Vector2(110, 0) });
        var s = new HSlider { MinValue = min, MaxValue = max, Value = value, Step = 0.05, SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ShrinkCenter, CustomMinimumSize = new Vector2(0, 30) };
        s.ValueChanged += _ => { if (!_loading) UpdateDraft(); };
        h.AddChild(s);
        parent.AddChild(h);
        return s;
    }

    private void UpdateSections()
    {
        bool hat = Kind == "Hat";
        _texBox.Visible = !hat;
        _hatBox.Visible = hat;
        _help.Text = Kind == "Shirt"
            ? "1) Save the template and paint over it in any editor (the LEFT half is the torso, the RIGHT half is the arms).\n2) Choose your picture - it is stretched to the template size. Transparent parts show your shirt colour."
            : "1) Save the template and paint over it (one leg block, used for both legs).\n2) Choose your picture. Transparent parts show your pants colour.";
        _pathLabel.Text = _imgPath == "" ? "No picture chosen." : "Picture: " + _imgPath;
    }

    private HatDef MakeHat() => new HatDef
    {
        Shape = HatDef.Shapes[Math.Max(0, _shape.Selected)],
        Color = "#" + _hatColor.Color.ToHtml(false),
        SX = (float)_sx.Value, SY = (float)_sy.Value, SZ = (float)_sz.Value,
        OffY = (float)_oy.Value, OffZ = (float)_oz.Value
    };

    private void UpdateDraft()
    {
        var a = AppSettings.Data.Avatar.Clone();
        if (Kind == "Hat") { a.CustomHat = MakeHat(); a.Hat = "None"; }
        else if (!string.IsNullOrEmpty(_draftTex))
        {
            if (Kind == "Shirt") a.ShirtTex = _draftTex; else a.PantsTex = _draftTex;
        }
        _preview.SetAvatar(a);
    }

    private void SaveTemplate()
    {
        string path = TemplateMaker.Save(Kind);
        string abs = ProjectSettings.GlobalizePath(path);
        _l.ShowMessage("Template saved: " + abs);
        if (!OS.HasFeature("mobile")) OS.ShellShowInFileManager(abs);
    }

    private void PickPicture()
    {
        var fd = new FileDialog
        {
            FileMode = FileDialog.FileModeEnum.OpenFile,
            Access = FileDialog.AccessEnum.Filesystem,
            UseNativeDialog = true,
            Title = "Choose your " + Kind.ToLower() + " picture",
            Filters = new[] { "*.png, *.jpg, *.jpeg, *.webp ; Images" }
        };
        fd.FileSelected += path =>
        {
            var img = ItemStore.LoadNormalized(Kind, path);
            if (img == null) { _l.ShowMessage("Could not load that picture."); fd.QueueFree(); return; }
            _imgPath = path;
            _draftTex = ItemStore.EncodeForNet(img, Kind);
            _pathLabel.Text = "Picture: " + path;
            if (string.IsNullOrWhiteSpace(_name.Text)) _name.Text = System.IO.Path.GetFileNameWithoutExtension(path);
            UpdateDraft();
            fd.QueueFree();
        };
        fd.Canceled += () => fd.QueueFree();
        AddChild(fd);
        fd.PopupCentered(new Vector2I(800, 500));
    }

    private void CreateItem()
    {
        ItemDef it;
        if (Kind == "Hat") it = ItemStore.CreateHat(_name.Text, MakeHat());
        else
        {
            if (_imgPath == "") { _l.ShowMessage("Choose a picture first."); return; }
            it = ItemStore.CreateTexture(Kind, _name.Text, _imgPath);
            if (it == null) { _l.ShowMessage("Could not create the item."); return; }
        }
        ItemStore.Equip(it);
        _l.ShowMessage($"Created and equipped '{it.Name}'.");
        _name.Text = "";
        _imgPath = "";
        _draftTex = "";
        UpdateSections();
        RefreshList();
        UpdateDraft();
    }

    private ItemDef Selected()
    {
        var sel = _list.GetSelectedItems();
        if (sel.Length == 0) { _l.ShowMessage("Select an item first."); return null; }
        return _shown[sel[0]];
    }

    public void RefreshList()
    {
        if (_list == null) return;
        _list.Clear();
        _shown.Clear();
        foreach (var it in ItemStore.Items)
        {
            _shown.Add(it);
            _list.AddItem($"{it.Kind}: {it.Name}" + (ItemStore.IsEquipped(it) ? "   (equipped)" : ""));
        }
    }

    public void Reload()
    {
        RefreshList();
        UpdateDraft();
    }
}
