using Godot;

/// <summary>Settings: account, server, logo + background, touch controls.</summary>
public partial class SettingsPage : ScrollContainer
{
    private Launcher _l;
    private LineEdit _display, _server;
    private Label _account, _status;
    private Button _connectBtn, _signBtn;

    public SettingsPage Init(Launcher l)
    {
        _l = l;
        HorizontalScrollMode = ScrollMode.Disabled;
        SizeFlagsVertical = SizeFlags.ExpandFill;
        var v = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        v.AddThemeConstantOverride("separation", 12);
        AddChild(v);

        v.AddChild(UiKit.Heading("Settings", 38));

        // ---- account ----
        v.AddChild(UiKit.Heading("Account", 20));
        _account = new Label { Text = "" };
        v.AddChild(_account);
        var dr = new HBoxContainer();
        dr.AddThemeConstantOverride("separation", 8);
        dr.AddChild(new Label { Text = "Display name", CustomMinimumSize = new Vector2(120, 0) });
        _display = new LineEdit { CustomMinimumSize = new Vector2(0, 42), SizeFlagsHorizontal = SizeFlags.ExpandFill, MaxLength = 24 };
        dr.AddChild(_display);
        dr.AddChild(UiKit.Plain("Change", ChangeDisplay));
        v.AddChild(dr);
        _signBtn = UiKit.Primary("Sign in", SignInOrOut);
        v.AddChild(_signBtn);

        // ---- server ----
        v.AddChild(UiKit.Heading("Online server", 20));
        _server = new LineEdit { Text = AppSettings.Data.ServerUrl, CustomMinimumSize = new Vector2(0, 42), PlaceholderText = "wss://your-server.example.com   or   192.168.1.5:7777" };
        _server.TextSubmitted += _ => SaveServer();
        _server.FocusExited += SaveServer;
        v.AddChild(Row("Address", _server));
        var auto = new CheckBox { Text = "Connect automatically on start", ButtonPressed = AppSettings.Data.AutoConnect, FocusMode = FocusModeEnum.None };
        auto.Toggled += on => { AppSettings.Data.AutoConnect = on; AppSettings.Save(); };
        v.AddChild(auto);
        _connectBtn = UiKit.Plain("Connect", ToggleConnection);
        v.AddChild(_connectBtn);
        _status = UiKit.Muted("");
        v.AddChild(_status);

        // ---- branding ----
        v.AddChild(UiKit.Heading("Look & feel", 20));
        var logoRow = new HBoxContainer();
        logoRow.AddThemeConstantOverride("separation", 10);
        logoRow.AddChild(new Label { Text = "Game logo", CustomMinimumSize = new Vector2(120, 0) });
        logoRow.AddChild(UiKit.Primary("Choose image...", () => PickImage("logo")));
        logoRow.AddChild(UiKit.Plain("Reset", () => AppSettings.ClearImage("logo")));
        v.AddChild(logoRow);

        var bgRow = new HBoxContainer();
        bgRow.AddThemeConstantOverride("separation", 10);
        bgRow.AddChild(new Label { Text = "Background", CustomMinimumSize = new Vector2(120, 0) });
        bgRow.AddChild(UiKit.Primary("Choose image...", () => PickImage("background")));
        var cp = new ColorPickerButton { Color = Color.FromString(AppSettings.Data.BackgroundColor, Colors.White), CustomMinimumSize = new Vector2(90, 40), EditAlpha = false };
        cp.PopupClosed += () => AppSettings.SetBackgroundColor(cp.Color);
        bgRow.AddChild(cp);
        bgRow.AddChild(UiKit.Plain("Reset", () => { AppSettings.ClearImage("background"); AppSettings.SetBackgroundColor(new Color("#E9ECF1")); cp.Color = new Color("#E9ECF1"); }));
        v.AddChild(bgRow);

        var touch = new CheckBox { Text = "Always show touch controls in game", ButtonPressed = AppSettings.Data.TouchControls, FocusMode = FocusModeEnum.None };
        touch.Toggled += on => { AppSettings.Data.TouchControls = on; AppSettings.Save(); };
        v.AddChild(touch);

        RefreshStatus();
        return this;
    }

    private static HBoxContainer Row(string label, Control c)
    {
        var h = new HBoxContainer();
        h.AddChild(new Label { Text = label, CustomMinimumSize = new Vector2(120, 0) });
        c.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        h.AddChild(c);
        return h;
    }

    private void SaveServer()
    {
        string u = _server.Text.Trim();
        if (u.Length > 0 && u != AppSettings.Data.ServerUrl) { AppSettings.Data.ServerUrl = u; AppSettings.Save(); }
    }

    private void ChangeDisplay()
    {
        var n = NetManager.I;
        if (n == null || !n.LoggedIn) { _l.ShowMessage("Sign in first."); return; }
        n.ChangeDisplayName(_display.Text.Trim());
    }

    private void SignInOrOut()
    {
        var n = NetManager.I;
        if (n == null) return;
        if (!string.IsNullOrEmpty(AppSettings.Data.AccountName)) { n.Logout(); _l.ShowAuth(""); }
        else _l.ShowAuth("");
        RefreshStatus();
    }

    private void PickImage(string kind)
    {
        var fd = new FileDialog
        {
            FileMode = FileDialog.FileModeEnum.OpenFile,
            Access = FileDialog.AccessEnum.Filesystem,
            UseNativeDialog = true,
            Title = kind == "logo" ? "Choose a logo image" : "Choose a background image",
            Filters = new[] { "*.png, *.jpg, *.jpeg, *.webp ; Images" }
        };
        fd.FileSelected += path =>
        {
            if (!AppSettings.SetImage(kind, path)) _l.ShowMessage("Could not load that image.");
            fd.QueueFree();
        };
        fd.Canceled += () => fd.QueueFree();
        AddChild(fd);
        fd.PopupCentered(new Vector2I(800, 500));
    }

    private void ToggleConnection()
    {
        var n = NetManager.I;
        if (n == null) return;
        SaveServer();
        if (n.LoggedIn || n.Connecting) n.Disconnect();
        else _l.ConnectNow();
        RefreshStatus();
    }

    public void RefreshStatus()
    {
        var n = NetManager.I;
        if (n == null || _status == null) return;
        var d = AppSettings.Data;
        bool has = !string.IsNullOrEmpty(d.AccountName);
        _account.Text = has ? $"Signed in as {d.DisplayName}  (@{d.AccountName})" : "Not signed in.";
        _signBtn.Text = has ? "Log out" : "Sign in / Create account";
        _status.Text = "Status: " + n.Status;
        _connectBtn.Text = n.LoggedIn || n.Connecting ? "Disconnect" : "Connect";
        if (!_display.HasFocus()) _display.Text = d.DisplayName;
        if (!_server.HasFocus()) _server.Text = d.ServerUrl;
    }
}
