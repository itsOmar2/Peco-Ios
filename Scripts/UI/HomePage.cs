using Godot;
using System;

/// <summary>Home: friends row + "Recommended For You" grid (online games first, then local worlds).</summary>
public partial class HomePage : ScrollContainer
{
    private Launcher _l;
    private VBoxContainer _v;
    private PanelContainer _banner;
    private Label _bannerText;
    private Label _title;
    private HBoxContainer _friendsRow;
    private Label _friendsTitle;
    private GridContainer _grid;
    private string _filter = "";

    public HomePage Init(Launcher l)
    {
        _l = l;
        HorizontalScrollMode = ScrollMode.Disabled;
        SizeFlagsVertical = SizeFlags.ExpandFill;

        _v = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _v.AddThemeConstantOverride("separation", 16);
        AddChild(_v);

        _title = UiKit.Heading("Home", 38);
        _v.AddChild(_title);

        _banner = new PanelContainer();
        _banner.AddThemeStyleboxOverride("panel", LauncherTheme.Box(new Color("#FFF4D6"), 10, 12, true));
        var bh = new HBoxContainer();
        _bannerText = new Label { Text = "", SizeFlagsHorizontal = SizeFlags.ExpandFill, AutowrapMode = TextServer.AutowrapMode.WordSmart };
        bh.AddChild(_bannerText);
        bh.AddChild(UiKit.Primary("Sign in / Connect", () => _l.ConnectNow()));
        bh.AddChild(UiKit.Plain("Settings", () => _l.ShowPage("Settings")));
        _banner.AddChild(bh);
        _v.AddChild(_banner);

        var fh = new HBoxContainer();
        _friendsTitle = UiKit.Heading("Friends", 24);
        _friendsTitle.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        fh.AddChild(_friendsTitle);
        fh.AddChild(UiKit.Plain("See All", () => _l.ShowPage("Friends")));
        _v.AddChild(fh);

        var fs = new ScrollContainer { CustomMinimumSize = new Vector2(0, 140), VerticalScrollMode = ScrollMode.Disabled };
        _friendsRow = new HBoxContainer();
        _friendsRow.AddThemeConstantOverride("separation", 18);
        fs.AddChild(_friendsRow);
        _v.AddChild(fs);

        _v.AddChild(UiKit.Heading("Recommended For You", 24));
        _grid = new GridContainer { Columns = 4 };
        _grid.AddThemeConstantOverride("h_separation", 16);
        _grid.AddThemeConstantOverride("v_separation", 16);
        _v.AddChild(_grid);

        Resized += UpdateColumns;
        Refresh();
        return this;
    }

    public void SetFilter(string f) { _filter = (f ?? "").Trim().ToLowerInvariant(); RefreshGames(); }

    private void UpdateColumns()
    {
        if (_grid != null) _grid.Columns = Math.Max(1, (int)((Size.X - 24f) / 228f));
    }

    public void Refresh()
    {
        var n = NetManager.I;
        bool online = n != null && n.LoggedIn;
        _banner.Visible = !online;
        _title.Text = online && !string.IsNullOrEmpty(AppSettings.Data.DisplayName) ? "Welcome, " + AppSettings.Data.DisplayName : "Home";
        _bannerText.Text = n != null && n.Connecting
            ? n.Status
            : "You're offline. Sign in to play online with friends. (" + (n?.Status ?? "Offline") + ")";
        RefreshFriends();
        RefreshGames();
    }

    public void RefreshFriends()
    {
        UiKit.ClearChildren(_friendsRow);
        var n = NetManager.I;
        bool online = n != null && n.LoggedIn;
        int count = online ? n.Friends.Friends.Count : 0;
        _friendsTitle.Text = $"Friends ({count})";

        var add = new Button { CustomMinimumSize = new Vector2(88, 120), FocusMode = Control.FocusModeEnum.None, Flat = true, TooltipText = "Add friends" };
        var box = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        box.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var plus = new Label { Text = "+", HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, CustomMinimumSize = new Vector2(64, 64), MouseFilter = MouseFilterEnum.Ignore };
        plus.AddThemeFontSizeOverride("font_size", 40);
        plus.AddThemeStyleboxOverride("normal", LauncherTheme.Box(LauncherTheme.Soft, 32, 0));
        var cap = new Label { Text = "Add Friends", HorizontalAlignment = HorizontalAlignment.Center, MouseFilter = MouseFilterEnum.Ignore };
        cap.AddThemeFontSizeOverride("font_size", 13);
        var center = new CenterContainer { MouseFilter = MouseFilterEnum.Ignore };
        center.AddChild(plus);
        box.AddChild(center);
        box.AddChild(cap);
        add.AddChild(box);
        add.Pressed += () => _l.ShowPage("Friends");
        _friendsRow.AddChild(add);

        if (!online) return;
        foreach (var f in n.Friends.Friends)
        {
            var col = new VBoxContainer { CustomMinimumSize = new Vector2(96, 0) };
            var badge = new AvatarBadge().Setup(AvatarData.FromJson(f.Avatar), true, f.Online, 72);
            var c = new CenterContainer();
            c.AddChild(badge);
            col.AddChild(c);
            var name = new Label { Text = string.IsNullOrEmpty(f.Display) ? f.Name : f.Display, HorizontalAlignment = HorizontalAlignment.Center, ClipText = true };
            name.AddThemeFontSizeOverride("font_size", 13);
            col.AddChild(name);
            string st = !f.Online ? "Offline" : string.IsNullOrEmpty(f.Place) ? "Online" : f.Place;
            var sl = UiKit.Muted(st);
            sl.HorizontalAlignment = HorizontalAlignment.Center;
            sl.AddThemeFontSizeOverride("font_size", 12);
            sl.ClipText = true;
            col.AddChild(sl);
            _friendsRow.AddChild(col);
        }
    }

    public void RefreshGames()
    {
        UiKit.ClearChildren(_grid);
        UpdateColumns();
        var n = NetManager.I;

        if (n != null && n.LoggedIn)
            foreach (var g in n.Games)
            {
                if (_filter.Length > 0 && !g.Name.ToLowerInvariant().Contains(_filter)) continue;
                string name = g.Name;
                _grid.AddChild(UiKit.Card(name, $"{g.Players} playing - by {g.Owner}", UiKit.HueOf(name), "ONLINE", () => _l.PlayOnline(name)));
            }

        foreach (var w in WorldSerializer.ListWorlds())
        {
            if (_filter.Length > 0 && !w.ToLowerInvariant().Contains(_filter)) continue;
            string name = w;
            Action edit = OS.HasFeature("mobile") ? null : () => _l.EditLocal(name);
            _grid.AddChild(UiKit.Card(name, "Single player (local)", UiKit.HueOf(name + "x"), null, () => _l.PlayLocal(name), edit));
        }
    }
}
