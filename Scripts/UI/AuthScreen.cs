using Godot;
using System;

/// <summary>Full-screen account screen: create account (username, display name, birthday, password) or log in.</summary>
public partial class AuthScreen : Control
{
    public event Action Finished;          // signed in
    public event Action OfflineChosen;     // "Play offline"

    private bool _register = true;
    private LineEdit _user, _display, _pass, _pass2, _server;
    private OptionButton _month, _day, _year;
    private VBoxContainer _registerOnly;
    private Button _tabReg, _tabLog, _go;
    private Label _msg;

    private static readonly string[] Months = { "January", "February", "March", "April", "May", "June", "July", "August", "September", "October", "November", "December" };

    public AuthScreen()
    {
        Visible = false;
        MouseFilter = MouseFilterEnum.Stop;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
    }

    public AuthScreen Build()
    {
        var bg = new ColorRect { Color = new Color("#EEF1F6") };
        bg.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(bg);

        var scroll = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        scroll.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(scroll);
        var center = new CenterContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ExpandFill };
        scroll.AddChild(center);

        var panel = new PanelContainer { CustomMinimumSize = new Vector2(470, 0) };
        panel.AddThemeStyleboxOverride("panel", LauncherTheme.Box(Colors.White, 18, 26, true));
        center.AddChild(panel);
        var v = new VBoxContainer();
        v.AddThemeConstantOverride("separation", 10);
        panel.AddChild(v);

        var logo = new Label { Text = "PECO", HorizontalAlignment = HorizontalAlignment.Center };
        logo.AddThemeFontSizeOverride("font_size", 46);
        logo.AddThemeColorOverride("font_color", LauncherTheme.Accent);
        v.AddChild(logo);
        var sub = UiKit.Muted("Create your account to play online, make friends and save your avatar.");
        sub.HorizontalAlignment = HorizontalAlignment.Center;
        v.AddChild(sub);

        var tabs = new HBoxContainer();
        tabs.AddThemeConstantOverride("separation", 8);
        var group = new ButtonGroup();
        _tabReg = Tab("Create account", group, () => SetMode(true));
        _tabLog = Tab("Log in", group, () => SetMode(false));
        tabs.AddChild(_tabReg);
        tabs.AddChild(_tabLog);
        v.AddChild(tabs);

        _user = Field(v, "Username", "3-16 letters, numbers or _", 16);

        _registerOnly = new VBoxContainer();
        _registerOnly.AddThemeConstantOverride("separation", 10);
        _display = Field(_registerOnly, "Display name", "What other players see", 24);

        _registerOnly.AddChild(new Label { Text = "Birthday" });
        var bh = new HBoxContainer();
        bh.AddThemeConstantOverride("separation", 8);
        _month = new OptionButton { SizeFlagsHorizontal = SizeFlags.ExpandFill, CustomMinimumSize = new Vector2(0, 40) };
        foreach (var m in Months) _month.AddItem(m);
        _day = new OptionButton { SizeFlagsHorizontal = SizeFlags.ExpandFill, CustomMinimumSize = new Vector2(0, 40) };
        for (int d = 1; d <= 31; d++) _day.AddItem(d.ToString());
        _year = new OptionButton { SizeFlagsHorizontal = SizeFlags.ExpandFill, CustomMinimumSize = new Vector2(0, 40) };
        int cy = DateTime.UtcNow.Year;
        for (int y = cy; y >= 1920; y--) _year.AddItem(y.ToString());
        _month.Select(0); _day.Select(0); _year.Select(Math.Min(15, cy - 1920));
        bh.AddChild(_month); bh.AddChild(_day); bh.AddChild(_year);
        _registerOnly.AddChild(bh);
        v.AddChild(_registerOnly);

        _pass = Field(v, "Password", "At least 6 characters", 64);
        _pass.Secret = true;
        var confirmBox = new VBoxContainer();
        _pass2 = Field(confirmBox, "Confirm password", "", 64);
        _pass2.Secret = true;
        _registerOnly.AddChild(confirmBox);

        var adv = new VBoxContainer();
        adv.AddChild(new Label { Text = "Server" });
        _server = new LineEdit { Text = AppSettings.Data.ServerUrl, CustomMinimumSize = new Vector2(0, 40), PlaceholderText = "wss://your-server.example.com" };
        adv.AddChild(_server);
        v.AddChild(adv);

        _msg = new Label { Text = "", AutowrapMode = TextServer.AutowrapMode.WordSmart };
        _msg.AddThemeColorOverride("font_color", new Color("#C62828"));
        v.AddChild(_msg);

        _go = UiKit.Primary("Create account", Submit);
        _go.CustomMinimumSize = new Vector2(0, 48);
        v.AddChild(_go);
        var off = UiKit.Plain("Play offline (no account)", () => { Hide(); OfflineChosen?.Invoke(); });
        v.AddChild(off);

        _pass.TextSubmitted += _ => Submit();
        SetMode(true);
        return this;
    }

    private static Button Tab(string text, ButtonGroup g, Action a)
    {
        var b = new Button { Text = text, ToggleMode = true, ButtonGroup = g, FocusMode = FocusModeEnum.None, SizeFlagsHorizontal = SizeFlags.ExpandFill, CustomMinimumSize = new Vector2(0, 42) };
        b.Pressed += a;
        return b;
    }

    private static LineEdit Field(VBoxContainer parent, string label, string placeholder, int max)
    {
        var box = new VBoxContainer();
        box.AddThemeConstantOverride("separation", 4);
        box.AddChild(new Label { Text = label });
        var le = new LineEdit { PlaceholderText = placeholder, MaxLength = max, CustomMinimumSize = new Vector2(0, 42) };
        box.AddChild(le);
        parent.AddChild(box);
        return le;
    }

    private void SetMode(bool register)
    {
        _register = register;
        _registerOnly.Visible = register;
        _tabReg.SetPressedNoSignal(register);
        _tabLog.SetPressedNoSignal(!register);
        _go.Text = register ? "Create account" : "Log in";
        _msg.Text = "";
    }

    public void Open(string message = "")
    {
        _server.Text = AppSettings.Data.ServerUrl;
        _user.Text = AppSettings.Data.AccountName;
        _pass.Text = "";
        _pass2.Text = "";
        _msg.Text = message;
        _go.Disabled = false;
        Visible = true;
        MoveToFront();
    }

    public void ShowError(string message)
    {
        _msg.Text = message;
        _go.Disabled = false;
    }

    private void Submit()
    {
        _msg.Text = "";
        string user = _user.Text.Trim();
        string url = _server.Text.Trim();
        if (url.Length > 0 && url != AppSettings.Data.ServerUrl) { AppSettings.Data.ServerUrl = url; AppSettings.Save(); }

        if (user.Length < 3) { _msg.Text = "Enter your username (at least 3 characters)."; return; }
        if (_pass.Text.Length < 6) { _msg.Text = "Password must be at least 6 characters."; return; }
        var net = NetManager.I;
        if (net == null) return;

        if (_register)
        {
            if (_display.Text.Trim().Length < 1) { _msg.Text = "Choose a display name."; return; }
            if (_pass.Text != _pass2.Text) { _msg.Text = "Passwords do not match."; return; }
            int month = _month.Selected + 1, day = _day.Selected + 1, year = int.Parse(_year.GetItemText(_year.Selected));
            try { _ = new DateTime(year, month, day); }
            catch { _msg.Text = "That birthday is not a real date."; return; }
            if (new DateTime(year, month, day) > DateTime.UtcNow.Date) { _msg.Text = "Birthday can't be in the future."; return; }
            _go.Disabled = true;
            _msg.Text = "Creating account...";
            net.Register(AppSettings.Data.ServerUrl, user, _display.Text.Trim(), year, month, day, _pass.Text);
        }
        else
        {
            _go.Disabled = true;
            _msg.Text = "Logging in...";
            net.LoginPassword(AppSettings.Data.ServerUrl, user, _pass.Text);
        }
    }

    public void OnSignedIn()
    {
        Hide();
        _pass.Text = "";
        _pass2.Text = "";
        Finished?.Invoke();
    }
}
