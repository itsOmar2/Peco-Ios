using Godot;
using System;
using System.Collections.Generic;

/// <summary>
/// One Play session (Studio "Play", full-screen Player, or an online game):
/// snapshots Workspace, unfreezes physics, spawns the character, runs Lua, HUD / pause menu,
/// touch controls on mobile, and remote players when online.
/// </summary>
public partial class PlaySession : Node
{
    public event Action Ended;

    public DataModel Model { get; private set; }
    public bool Embedded { get; private set; }
    public bool Running { get; private set; }

    private NodeData _snapshot;
    private RobloxCharacter _character;
    private PlayerCamera _cam;
    private LuaRuntime _lua;
    private CanvasLayer _hud;
    private Control _pauseOverlay;
    private bool _paused;
    private Button _resumeBtn;
    private RichTextLabel _chatLog;
    private LineEdit _chatInput;
    private bool _chatting;
    private PanelContainer _playerList;
    private Label _playerListText;

    private bool _online;
    private float _sendTimer;
    private readonly Dictionary<long, RemotePlayer> _remotes = new Dictionary<long, RemotePlayer>();

    public void Begin(DataModel dm, bool embeddedInStudio, bool online = false, List<PlayerInfo> players = null)
    {
        Model = dm;
        Embedded = embeddedInStudio;
        _online = online && NetManager.I != null;

        _snapshot = WorldSerializer.Serialize(dm.Workspace);

        foreach (Node n in Inst.Descendants(dm.Workspace))
            if (n is Part p) p.PhysicsActive = true;

        _character = new RobloxCharacter();
        _character.ApplyAvatar(AppSettings.Data.Avatar);
        _character.SetNameTag(AppSettings.Data.DisplayName);
        dm.Workspace.AddChild(_character);
        Vector3 spawn = FindSpawn(dm) + Vector3.Up * (_character.Height / 2f + 0.6f);
        _character.SpawnPoint = spawn;
        _character.GlobalPosition = spawn;

        _cam = new PlayerCamera { Target = _character };
        AddChild(_cam);
        _cam.Exclude(_character);
        _cam.Activate();
        _character.Cam = _cam;

        _lua = new LuaRuntime();
        AddChild(_lua);
        _lua.Start(dm, _character);

        BuildHud();

        if (_online)
        {
            var n = NetManager.I;
            n.PlayerJoined += OnPlayerJoined;
            n.PlayerLeft += OnPlayerLeft;
            n.PlayerState += OnPlayerState;
            n.ConnectionChanged += OnConnectionChanged;
            n.Chat += OnChat;
            if (players != null) foreach (var p in players) AddRemote(p);
        }
        Running = true;
    }

    private static Vector3 FindSpawn(DataModel dm)
    {
        foreach (Node n in Inst.Descendants(dm.Workspace))
            if (n is Part p && p.Name.ToString() == "SpawnLocation")
                return p.Position + Vector3.Up * (p.Size.Y / 2f);
        return new Vector3(0, 2, 0);
    }

    public void End()
    {
        if (!Running) return;
        Running = false;
        Input.MouseMode = Input.MouseModeEnum.Visible;
        PlayerInput.TouchMove = Vector2.Zero;
        PlayerInput.TouchJump = false;

        if (_online && NetManager.I != null)
        {
            var n = NetManager.I;
            n.PlayerJoined -= OnPlayerJoined;
            n.PlayerLeft -= OnPlayerLeft;
            n.PlayerState -= OnPlayerState;
            n.ConnectionChanged -= OnConnectionChanged;
            n.Chat -= OnChat;
            n.LeaveGame();
        }
        foreach (var r in _remotes.Values) if (IsInstanceValid(r)) r.QueueFree();
        _remotes.Clear();

        _lua.Shutdown();
        _lua.QueueFree();
        _cam.QueueFree();
        _character.GetParent()?.RemoveChild(_character);
        _character.QueueFree();
        _hud.QueueFree();

        if (Embedded) WorldSerializer.RestoreChildren(Model.Workspace, _snapshot); // exact pre-play state

        Ended?.Invoke();
        QueueFree();
    }

    // ---------------------------------------------------------------- online

    private void AddRemote(PlayerInfo p)
    {
        if (_remotes.ContainsKey(p.Id)) return;
        var r = new RemotePlayer();
        AddChild(r);
        r.Setup(p.Id, p.Name, AvatarData.FromJson(p.Avatar));
        _remotes[p.Id] = r;
    }

    private void OnPlayerJoined(PlayerInfo p) => AddRemote(p);

    private void OnPlayerLeft(long id)
    {
        if (_remotes.Remove(id, out var r) && IsInstanceValid(r)) r.QueueFree();
    }

    private void OnPlayerState(long id, Vector3 pos, float yaw, float speed, bool air, float vy)
    {
        if (_remotes.TryGetValue(id, out var r)) r.SetState(pos, yaw, speed, air, vy);
    }

    private void OnConnectionChanged(bool connected)
    {
        if (!connected) End(); // lost the server
    }

    public override void _PhysicsProcess(double delta)
    {
        if (!Running || !_online) return;
        _sendTimer += (float)delta;
        if (_sendTimer >= 0.066f)
        {
            _sendTimer = 0f;
            NetManager.I.SendState(_character.GlobalPosition, _character.FacingYaw, _character.HSpeed, _character.Airborne, _character.Velocity.Y);
        }
    }

    // ---------------------------------------------------------------- input

    public override void _UnhandledInput(InputEvent e)
    {
        if (!Running) return;
        if (e is InputEventJoypadButton jb && jb.Pressed)
        {
            if (jb.ButtonIndex == JoyButton.Start) { SetPaused(!_paused); GetViewport().SetInputAsHandled(); }
            else if (jb.ButtonIndex == JoyButton.B && _paused) { SetPaused(false); GetViewport().SetInputAsHandled(); }
            else if (jb.ButtonIndex == JoyButton.LeftStick && !_paused) ToggleShiftLock();
            return;
        }
        if (e is InputEventKey k && k.Pressed && !k.Echo)
        {
            if (_online && !_paused && !_chatting && (k.PhysicalKeycode == Key.Enter || k.PhysicalKeycode == Key.KpEnter || k.PhysicalKeycode == Key.Slash))
            {
                StartChat();
                GetViewport().SetInputAsHandled();
            }
            else if (k.Keycode == Key.Escape)
            {
                if (_chatting) EndChat(); else SetPaused(!_paused);
                GetViewport().SetInputAsHandled();
            }
            else if (k.Keycode == Key.Shift && !_paused && !_chatting)
            {
                ToggleShiftLock();
            }
        }
    }

    private void ToggleShiftLock()
    {
        _cam.ShiftLock = !_cam.ShiftLock;
        _character.ShiftLock = _cam.ShiftLock;
        _cam.RefreshMouse();
    }

    // ---------------------------------------------------------------- chat + player list

    private void OnChat(string display, string text)
    {
        if (_chatLog == null) return;
        string safeText = text.Replace("[", "[lb]");
        string safeName = display.Replace("[", "[lb]");
        _chatLog.AppendText(display == ""
            ? $"[color=#cfcfcf][i]{safeText}[/i][/color]\n"
            : $"[b]{safeName}[/b]: {safeText}\n");
    }

    private void StartChat()
    {
        if (_chatInput == null) return;
        _chatting = true;
        _chatInput.Visible = true;
        _chatInput.GrabFocus();
        _character.ControlEnabled = false;
    }

    private void EndChat()
    {
        if (_chatInput == null) return;
        _chatting = false;
        _chatInput.Text = "";
        _chatInput.Visible = false;
        _chatInput.ReleaseFocus();
        GetViewport().GuiReleaseFocus();
        if (!_paused) _character.ControlEnabled = true;
    }

    private void SubmitChat(string text)
    {
        if (!string.IsNullOrWhiteSpace(text)) NetManager.I?.SendChat(text);
        EndChat();
    }

    public override void _Process(double delta)
    {
        if (!Running || _playerList == null) return;
        bool show = Input.IsPhysicalKeyPressed(Key.Tab) && !_paused && !_chatting;
        _playerList.Visible = show;
        if (!show) return;
        var sb = new System.Text.StringBuilder("Players\n");
        sb.AppendLine(AppSettings.Data.DisplayName + " (you)");
        foreach (var r in _remotes.Values) sb.AppendLine(r.UserName);
        _playerListText.Text = sb.ToString();
    }

    private void SetPaused(bool paused)
    {
        if (paused && _chatting) EndChat();
        _paused = paused;
        _pauseOverlay.Visible = paused;
        _character.ControlEnabled = !paused && !_chatting;
        _cam.SetInputEnabled(!paused);
        if (paused) _resumeBtn?.GrabFocus(); else GetViewport().GuiReleaseFocus();
    }

    // ---------------------------------------------------------------- HUD

    private void BuildHud()
    {
        _hud = new CanvasLayer { Layer = 20 };
        AddChild(_hud);

        var root = new Control { MouseFilter = Control.MouseFilterEnum.Ignore, Theme = StudioTheme.Create() };
        root.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _hud.AddChild(root);

        bool touch = !Embedded && (OS.HasFeature("mobile") || AppSettings.Data.TouchControls);
        if (touch) root.AddChild(new TouchControls { Cam = _cam });

        var menuBtn = new Button { CustomMinimumSize = new Vector2(48, 48), FocusMode = Control.FocusModeEnum.None, Position = new Vector2(10, Embedded ? 58 : 10) };
        menuBtn.AddThemeStyleboxOverride("normal", StudioTheme.Box(new Color(0.08f, 0.08f, 0.09f, 0.65f), 24, 0));
        menuBtn.AddThemeStyleboxOverride("hover", StudioTheme.Box(new Color(0.2f, 0.2f, 0.22f, 0.8f), 24, 0));
        menuBtn.AddThemeStyleboxOverride("pressed", StudioTheme.Box(StudioTheme.Accent, 24, 0));
        for (int i = 0; i < 3; i++)
            menuBtn.AddChild(new ColorRect { Color = Colors.White, MouseFilter = Control.MouseFilterEnum.Ignore, Position = new Vector2(14, 15 + i * 8), Size = new Vector2(20, 3) });
        menuBtn.Pressed += () => SetPaused(true);
        root.AddChild(menuBtn);

        if (touch)
        {
            var lockBtn = new Button { Text = "Lock", CustomMinimumSize = new Vector2(72, 44), FocusMode = Control.FocusModeEnum.None, Position = new Vector2(66, 12), TooltipText = "Shift-lock camera" };
            lockBtn.Pressed += ToggleShiftLock;
            root.AddChild(lockBtn);
        }

        // ---- chat (online) ----
        if (_online)
        {
            float cy = (Embedded ? 58f : 10f) + 58f;
            _chatLog = new RichTextLabel { BbcodeEnabled = true, ScrollFollowing = true, MouseFilter = Control.MouseFilterEnum.Ignore, Position = new Vector2(10, cy), Size = new Vector2(380, 150), CustomMinimumSize = new Vector2(380, 150) };
            _chatLog.AddThemeStyleboxOverride("normal", StudioTheme.Box(new Color(0, 0, 0, 0.35f), 8, 6));
            root.AddChild(_chatLog);
            _chatInput = new LineEdit { PlaceholderText = "Type a message, press Enter", MaxLength = 140, Visible = false, Position = new Vector2(10, cy + 156), Size = new Vector2(380, 38), CustomMinimumSize = new Vector2(380, 38) };
            _chatInput.TextSubmitted += SubmitChat;
            root.AddChild(_chatInput);
            if (touch)
            {
                var chatBtn = new Button { Text = "Chat", CustomMinimumSize = new Vector2(72, 44), FocusMode = Control.FocusModeEnum.None, Position = new Vector2(146, 12) };
                chatBtn.Pressed += StartChat;
                root.AddChild(chatBtn);
            }
        }

        // ---- player list (hold Tab) ----
        _playerList = new PanelContainer { Visible = false };
        _playerList.SetAnchorsPreset(Control.LayoutPreset.TopRight);
        _playerList.OffsetLeft = -240; _playerList.OffsetRight = -10; _playerList.OffsetTop = 10;
        _playerListText = new Label();
        _playerList.AddChild(_playerListText);
        root.AddChild(_playerList);

        var overlay = new ColorRect { Color = new Color(0, 0, 0, 0.55f), Visible = false, MouseFilter = Control.MouseFilterEnum.Stop };
        overlay.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        root.AddChild(overlay);
        _pauseOverlay = overlay;

        var center = new CenterContainer();
        center.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        overlay.AddChild(center);
        var panel = new PanelContainer();
        center.AddChild(panel);
        var margin = new MarginContainer();
        foreach (var s in new[] { "margin_left", "margin_right", "margin_top", "margin_bottom" })
            margin.AddThemeConstantOverride(s, 18);
        panel.AddChild(margin);
        var v = new VBoxContainer { CustomMinimumSize = new Vector2(280, 0) };
        v.AddThemeConstantOverride("separation", 10);
        margin.AddChild(v);

        var title = new Label { Text = _online ? "Peco - Online" : "Peco", HorizontalAlignment = HorizontalAlignment.Center };
        title.AddThemeFontSizeOverride("font_size", 22);
        v.AddChild(title);

        var resume = new Button { Text = "Resume", CustomMinimumSize = new Vector2(0, 46), FocusMode = Control.FocusModeEnum.All };
        _resumeBtn = resume;
        resume.Pressed += () => SetPaused(false);
        v.AddChild(resume);

        var respawn = new Button { Text = "Respawn character", CustomMinimumSize = new Vector2(0, 46), FocusMode = Control.FocusModeEnum.All };
        respawn.Pressed += () => { _character.Respawn(); SetPaused(false); };
        v.AddChild(respawn);

        var leave = new Button { Text = Embedded ? "Stop" : "Leave", CustomMinimumSize = new Vector2(0, 46), FocusMode = Control.FocusModeEnum.All };
        leave.Pressed += End;
        v.AddChild(leave);
    }
}
