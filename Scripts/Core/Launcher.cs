using Godot;
using System;
using System.Collections.Generic;

/// <summary>
/// Peco launcher (web-app style): top bar (logo, search, profile), left navigation,
/// pages Home / Avatar / Friends / Create / Settings. Logo and background are user-changeable.
/// </summary>
public partial class Launcher : Control
{
    public event Action<string> PlayLocalRequested;
    public event Action<string> EditRequested;
    public event Action NewStudioRequested;
    public event Action<string> PlayOnlineRequested;
    public event Action<string> JoinFriendRequested;

    private ColorRect _bgColor;
    private TextureRect _bgTex, _logoTex;
    private Label _logoText, _statusLabel, _userLabel, _toast;
    private ColorRect _statusDot;
    private AvatarBadge _topBadge;
    private Control _pages;
    private readonly Dictionary<string, Control> _pageMap = new Dictionary<string, Control>();
    private readonly Dictionary<string, Button> _nav = new Dictionary<string, Button>();
    private HomePage _home;
    private AvatarPage _avatar;
    private FriendsPage _friends;
    private CreatePage _create;
    private SettingsPage _settings;
    private AuthScreen _auth;
    private bool _padMode;
    private string _currentPage = "Home";
    private static readonly string[] PageOrder = { "Home", "Avatar", "Friends", "Create", "Settings" };

    // ------------------------------------------------------------------ build

    public override void _Ready()
    {
        Theme = LauncherTheme.Create();
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

        var root = new VBoxContainer();
        root.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        root.AddThemeConstantOverride("separation", 0);
        AddChild(root);

        root.AddChild(BuildTopBar());

        var body = new HBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        body.AddThemeConstantOverride("separation", 0);
        root.AddChild(body);
        body.AddChild(BuildSidebar());

        // content area = background layers + translucent card holding the pages
        var content = new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill, ClipContents = true };
        body.AddChild(content);

        _bgColor = new ColorRect { MouseFilter = MouseFilterEnum.Ignore };
        _bgColor.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        content.AddChild(_bgColor);
        _bgTex = new TextureRect { MouseFilter = MouseFilterEnum.Ignore, ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered };
        _bgTex.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        content.AddChild(_bgTex);

        var margin = new MarginContainer();
        margin.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        foreach (var s in new[] { "margin_left", "margin_right", "margin_top", "margin_bottom" }) margin.AddThemeConstantOverride(s, 14);
        content.AddChild(margin);
        var card = new PanelContainer();
        card.AddThemeStyleboxOverride("panel", LauncherTheme.Box(new Color(1, 1, 1, 0.9f), 14, 20, true));
        margin.AddChild(card);
        _pages = new Control();
        card.AddChild(_pages);

        _home = new HomePage().Init(this);
        _avatar = new AvatarPage().Init(this);
        _friends = new FriendsPage().Init(this);
        _create = new CreatePage().Init(this);
        _settings = new SettingsPage().Init(this);
        AddPage("Home", _home);
        AddPage("Avatar", _avatar);
        AddPage("Friends", _friends);
        AddPage("Create", _create);
        AddPage("Settings", _settings);

        _auth = new AuthScreen().Build();
        _auth.Finished += () => { RefreshProfile(); Refresh(); ShowPage("Home"); };
        _auth.OfflineChosen += () => { NetManager.I?.Disconnect(); Refresh(); };
        AddChild(_auth);

        _toast = new Label { Text = "", HorizontalAlignment = HorizontalAlignment.Center };
        _toast.AddThemeStyleboxOverride("normal", LauncherTheme.Box(new Color(0.1f, 0.1f, 0.12f, 0.92f), 10, 10));
        _toast.AddThemeColorOverride("font_color", Colors.White);
        _toast.SetAnchorsPreset(LayoutPreset.CenterBottom);
        _toast.Visible = false;
        _toast.MouseFilter = MouseFilterEnum.Ignore;
        AddChild(_toast);

        AppSettings.BrandingChanged += ApplyBranding;
        AppSettings.AvatarChanged += OnAvatarChanged;
        GetTree().NodeAdded += OnNodeAdded;
        var n = NetManager.I;
        if (n != null)
        {
            n.ConnectionChanged += OnConnection;
            n.AuthResult += OnAuthResult;
            n.FriendsUpdated += OnFriends;
            n.GamesUpdated += OnGames;
            n.Notice += ShowMessage;
        }
        ApplyBranding();
        RefreshProfile();
        UpdateStatus();
        ShowPage("Home");
    }

    public override void _ExitTree()
    {
        AppSettings.BrandingChanged -= ApplyBranding;
        AppSettings.AvatarChanged -= OnAvatarChanged;
        var tr = GetTree();
        if (tr != null) tr.NodeAdded -= OnNodeAdded;
        var n = NetManager.I;
        if (n != null)
        {
            n.ConnectionChanged -= OnConnection;
            n.AuthResult -= OnAuthResult;
            n.FriendsUpdated -= OnFriends;
            n.GamesUpdated -= OnGames;
            n.Notice -= ShowMessage;
        }
    }

    private Control BuildTopBar()
    {
        var bar = new PanelContainer { CustomMinimumSize = new Vector2(0, 60) };
        var sb = LauncherTheme.Box(Colors.White, 0, 8);
        sb.BorderWidthBottom = 1;
        sb.BorderColor = LauncherTheme.Border;
        bar.AddThemeStyleboxOverride("panel", sb);

        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 14);
        bar.AddChild(row);

        var logoBox = new Control { CustomMinimumSize = new Vector2(190, 0) };
        _logoText = new Label { Text = "PECO", VerticalAlignment = VerticalAlignment.Center };
        _logoText.AddThemeFontSizeOverride("font_size", 34);
        _logoText.AddThemeColorOverride("font_color", LauncherTheme.Accent);
        _logoText.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        _logoText.OffsetLeft = 12;
        logoBox.AddChild(_logoText);
        _logoTex = new TextureRect { ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered, Visible = false };
        _logoTex.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        _logoTex.OffsetLeft = 8; _logoTex.OffsetTop = 4; _logoTex.OffsetBottom = -4;
        logoBox.AddChild(_logoTex);
        row.AddChild(logoBox);

        row.AddChild(UiKit.Spacer());
        var search = new LineEdit { PlaceholderText = "Search games", CustomMinimumSize = new Vector2(360, 40), SizeFlagsVertical = SizeFlags.ShrinkCenter };
        search.TextChanged += t => { _home?.SetFilter(t); if (!string.IsNullOrWhiteSpace(t)) ShowPage("Home"); };
        row.AddChild(search);
        row.AddChild(UiKit.Spacer());

        _statusDot = new ColorRect { CustomMinimumSize = new Vector2(12, 12), SizeFlagsVertical = SizeFlags.ShrinkCenter };
        row.AddChild(_statusDot);
        _statusLabel = new Label { Text = "Offline", VerticalAlignment = VerticalAlignment.Center };
        _statusLabel.AddThemeColorOverride("font_color", LauncherTheme.Muted);
        row.AddChild(_statusLabel);

        var profile = new Button { Flat = true, FocusMode = FocusModeEnum.None, CustomMinimumSize = new Vector2(170, 0), TooltipText = "Profile / Settings" };
        var ph = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        ph.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        ph.AddThemeConstantOverride("separation", 8);
        _topBadge = new AvatarBadge { CustomMinimumSize = new Vector2(44, 44), SizeFlagsVertical = SizeFlags.ShrinkCenter };
        ph.AddChild(_topBadge);
        _userLabel = new Label { Text = "Guest", VerticalAlignment = VerticalAlignment.Center, MouseFilter = MouseFilterEnum.Ignore };
        ph.AddChild(_userLabel);
        profile.AddChild(ph);
        profile.Pressed += () => ShowPage("Settings");
        row.AddChild(profile);
        return bar;
    }

    private Control BuildSidebar()
    {
        var side = new PanelContainer { CustomMinimumSize = new Vector2(210, 0) };
        var sb = LauncherTheme.Box(Colors.White, 0, 10);
        sb.BorderWidthRight = 1;
        sb.BorderColor = LauncherTheme.Border;
        side.AddThemeStyleboxOverride("panel", sb);

        var v = new VBoxContainer();
        v.AddThemeConstantOverride("separation", 6);
        side.AddChild(v);

        var group = new ButtonGroup();
        foreach (var name in new[] { "Home", "Avatar", "Friends", "Create", "Settings" })
        {
            string page = name;
            var b = new Button { Text = "  " + name, ToggleMode = true, ButtonGroup = group, FocusMode = FocusModeEnum.None, Alignment = HorizontalAlignment.Left, CustomMinimumSize = new Vector2(0, 50) };
            b.AddThemeFontSizeOverride("font_size", 17);
            b.AddThemeStyleboxOverride("normal", LauncherTheme.Box(Colors.White, 10, 12));
            b.AddThemeStyleboxOverride("hover", LauncherTheme.Box(LauncherTheme.Soft, 10, 12));
            b.AddThemeStyleboxOverride("pressed", LauncherTheme.Box(LauncherTheme.Soft, 10, 12));
            b.AddThemeStyleboxOverride("hover_pressed", LauncherTheme.Box(LauncherTheme.Soft, 10, 12));
            b.AddThemeColorOverride("font_pressed_color", LauncherTheme.Text);
            b.AddThemeColorOverride("font_hover_pressed_color", LauncherTheme.Text);
            b.Pressed += () => ShowPage(page);
            _nav[name] = b;
            v.AddChild(b);
        }
        v.AddChild(new Control { SizeFlagsVertical = SizeFlags.ExpandFill });
        v.AddChild(UiKit.Muted("Peco  -  F11 fullscreen"));
        return side;
    }

    private void AddPage(string name, Control page)
    {
        page.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        page.Visible = false;
        _pages.AddChild(page);
        _pageMap[name] = page;
    }

    // ------------------------------------------------------------------ public API (used by pages / Main)

    // ------------------------------------------------------------------ controller support

    public override void _Input(InputEvent e)
    {
        if (!IsVisibleInTree()) return;
        if (!_padMode && (e is InputEventJoypadButton || (e is InputEventJoypadMotion jm && Mathf.Abs(jm.AxisValue) > 0.6f)))
            EnterPadMode();
        if (e is InputEventJoypadButton b && b.Pressed)
        {
            int i = System.Array.IndexOf(PageOrder, _currentPage);
            if (b.ButtonIndex == JoyButton.LeftShoulder) { ShowPage(PageOrder[(i + PageOrder.Length - 1) % PageOrder.Length]); GetViewport().SetInputAsHandled(); }
            else if (b.ButtonIndex == JoyButton.RightShoulder) { ShowPage(PageOrder[(i + 1) % PageOrder.Length]); GetViewport().SetInputAsHandled(); }
        }
    }

    private void EnterPadMode()
    {
        _padMode = true;
        MakeFocusable(this);
        if (_nav.TryGetValue(_currentPage, out var b)) b.GrabFocus();
    }

    private void MakeFocusable(Node n)
    {
        foreach (Node c in n.GetChildren())
        {
            if (c is BaseButton bb) bb.FocusMode = FocusModeEnum.All;
            MakeFocusable(c);
        }
    }

    private void OnNodeAdded(Node n)
    {
        if (_padMode && n is BaseButton b && IsAncestorOf(b)) b.FocusMode = FocusModeEnum.All;
    }

    private void OnAvatarChanged()
    {
        RefreshProfile();
        _avatar.Load();
    }

    public void ShowPage(string name)
    {
        _currentPage = name;
        foreach (var kv in _pageMap) kv.Value.Visible = kv.Key == name;
        if (_nav.TryGetValue(name, out var b)) b.SetPressedNoSignal(true);
        if (name == "Home") _home.Refresh();
        else if (name == "Friends") _friends.Refresh();
        else if (name == "Create") { _create.ResetView(); }
        else if (name == "Settings") _settings.RefreshStatus();
        else if (name == "Avatar") _avatar.Load();
        NetManager.I?.RequestGames();
    }

    public void Refresh()
    {
        _home.Refresh();
        _create.Refresh();
        _friends.Refresh();
        _settings.RefreshStatus();
        NetManager.I?.RequestGames();
    }

    public void RefreshProfile()
    {
        _userLabel.Text = string.IsNullOrEmpty(AppSettings.Data.DisplayName) ? "Guest" : AppSettings.Data.DisplayName;
        _topBadge.Setup(AppSettings.Data.Avatar, false, false, 44);
    }

    public void ShowMessage(string text)
    {
        _toast.Text = text;
        _toast.Visible = true;
        _toast.ResetSize();
        _toast.Position = new Vector2((Size.X - _toast.Size.X) / 2f, Size.Y - 90f);
        var t = GetTree().CreateTimer(3.5);
        string snap = text;
        t.Timeout += () => { if (_toast != null && _toast.Text == snap) _toast.Visible = false; };
    }

    /// <summary>Called at start: auto-login if we have a saved session, otherwise show the account screen.</summary>
    public void StartSession()
    {
        var d = AppSettings.Data;
        if (string.IsNullOrEmpty(d.AccountName) || string.IsNullOrEmpty(d.SessionToken)) { ShowAuth(""); return; }
        if (d.AutoConnect) NetManager.I?.LoginToken();
    }

    public void ShowAuth(string message) => _auth.Open(message);

    public void ConnectNow()
    {
        var d = AppSettings.Data;
        if (string.IsNullOrEmpty(d.AccountName) || string.IsNullOrEmpty(d.SessionToken)) { ShowAuth(""); return; }
        NetManager.I?.LoginToken();
        _home.Refresh();
        _settings.RefreshStatus();
    }

    private void OnAuthResult(bool ok, string message)
    {
        if (ok) { _auth.OnSignedIn(); return; }
        if (_auth.Visible) _auth.ShowError(message);
        else if (message.Contains("session expired") || message.Contains("log in again")) ShowAuth(message);
        else ShowMessage(message);
    }

    public void PlayLocal(string world) => PlayLocalRequested?.Invoke(world);
    public void EditLocal(string world) => EditRequested?.Invoke(world);
    public void NewStudio() => NewStudioRequested?.Invoke();
    public void PlayOnline(string game) => PlayOnlineRequested?.Invoke(game);
    public void JoinFriend(string friend) => JoinFriendRequested?.Invoke(friend);

    // ------------------------------------------------------------------ events

    private void OnConnection(bool connected)
    {
        UpdateStatus();
        RefreshProfile();
        _home.Refresh();
        _friends.Refresh();
        _settings.RefreshStatus();
        if (connected) NetManager.I?.RequestGames();
    }

    private void OnFriends(FriendsPayload p) { _home.RefreshFriends(); _friends.Refresh(); }
    private void OnGames(List<GameInfo> g) { _home.RefreshGames(); }

    private void UpdateStatus()
    {
        bool on = NetManager.I != null && NetManager.I.LoggedIn;
        _statusDot.Color = on ? LauncherTheme.Green : new Color("#A0A3A8");
        _statusLabel.Text = on ? "Online" : "Offline";
    }

    private void ApplyBranding()
    {
        var d = AppSettings.Data;
        _bgColor.Color = Color.FromString(d.BackgroundColor, new Color("#E9ECF1"));
        var bg = AppSettings.LoadTexture(d.BackgroundPath);
        _bgTex.Texture = bg;
        _bgTex.Visible = bg != null;
        var logo = AppSettings.LoadTexture(d.LogoPath);
        _logoTex.Texture = logo;
        _logoTex.Visible = logo != null;
        _logoText.Visible = logo == null;
    }
}
