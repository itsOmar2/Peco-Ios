using Godot;
using System.Collections.Generic;

/// <summary>
/// Peco boot + mode switching:  Launcher -> Player (full screen) / Studio / Online game.
/// Run with `-- --server [--port=7777]` (use --headless) to start a dedicated Peco server.
/// </summary>
public partial class Main : Node
{
    private NetManager _net;
    private Launcher _launcher;
    private StudioEditor _studio;
    private PlaySession _player;
    private DisplayServer.WindowMode _prevMode = DisplayServer.WindowMode.Windowed;

    public override void _EnterTree()
    {
        AppSettings.Load();
        ItemStore.Load();
        _net = new NetManager(); // node name "Net" must match on server and clients (RPC path)
        AddChild(_net);
    }

    public override void _Ready()
    {
        bool server = false;
        int port = 7777;
        foreach (string a in OS.GetCmdlineUserArgs())
        {
            if (a == "--server") server = true;
            else if (a.StartsWith("--port=") && int.TryParse(a.Substring(7), out int p)) port = p;
        }
        string envPort = OS.GetEnvironment("PORT"); // hosting providers (Render, Railway, Fly...) pass the port this way
        if (server && !string.IsNullOrEmpty(envPort) && int.TryParse(envPort, out int ep)) port = ep;

        _launcher = GetNode<Launcher>("Launcher");

        if (server)
        {
            _launcher.Visible = false;
            _net.StartServer(port);
            return;
        }

        WorldSerializer.EnsureSampleWorld();
        _launcher.PlayLocalRequested += LaunchLocal;
        _launcher.EditRequested += OpenStudioWithWorld;
        _launcher.NewStudioRequested += OpenStudioNew;
        _launcher.PlayOnlineRequested += g => _net.JoinGame(g);
        _launcher.JoinFriendRequested += f => _net.JoinFriend(f);
        _net.GameJoined += OnGameJoined;

        _launcher.Refresh();
        _launcher.StartSession();
    }

    public override void _UnhandledInput(InputEvent e)
    {
        if (e is InputEventKey k && k.Pressed && !k.Echo && k.Keycode == Key.F11)
        {
            var m = DisplayServer.WindowGetMode();
            DisplayServer.WindowSetMode(m == DisplayServer.WindowMode.Fullscreen
                ? DisplayServer.WindowMode.Windowed : DisplayServer.WindowMode.Fullscreen);
        }
    }

    // ---------------- Player mode ----------------

    private void LaunchLocal(string world)
    {
        if (_player != null || _studio != null) return;
        var dm = new DataModel { WorldName = world };
        if (!WorldSerializer.LoadWorld(dm, world))
        {
            dm.Free();
            _launcher.ShowMessage($"Could not load '{world}'.");
            return;
        }
        StartPlayer(dm, false, null);
    }

    private void OnGameJoined(string game, string json, List<PlayerInfo> players)
    {
        if (_player != null || _studio != null) { _net.LeaveGame(); return; }
        var dm = new DataModel { WorldName = game };
        if (!WorldSerializer.LoadJson(dm, json))
        {
            dm.Free();
            _net.LeaveGame();
            _launcher.ShowMessage("Could not load the online game.");
            return;
        }
        StartPlayer(dm, true, players);
    }

    private void StartPlayer(DataModel dm, bool online, List<PlayerInfo> players)
    {
        _launcher.Visible = false;
        AddChild(dm);

        _prevMode = DisplayServer.WindowGetMode();
        if (!OS.HasFeature("mobile")) DisplayServer.WindowSetMode(DisplayServer.WindowMode.Fullscreen);

        _player = GD.Load<PackedScene>("res://Scenes/Player.tscn").Instantiate<PlaySession>();
        AddChild(_player);
        _player.Ended += () =>
        {
            if (!OS.HasFeature("mobile")) DisplayServer.WindowSetMode(_prevMode);
            if (IsInstanceValid(dm)) dm.QueueFree();
            _player = null;
            _launcher.Visible = true;
            _launcher.Refresh();
        };
        _player.Begin(dm, false, online, players);
    }

    // ---------------- Studio mode ----------------

    private void OpenStudioNew()
    {
        var dm = new DataModel { WorldName = "Untitled" };
        WorldSerializer.PopulateBaseplate(dm);
        OpenStudio(dm);
    }

    private void OpenStudioWithWorld(string world)
    {
        var dm = new DataModel { WorldName = world };
        if (!WorldSerializer.LoadWorld(dm, world))
        {
            dm.Free();
            _launcher.ShowMessage($"Could not load '{world}'.");
            return;
        }
        OpenStudio(dm);
    }

    private void OpenStudio(DataModel dm)
    {
        if (_studio != null || _player != null) { dm.Free(); return; }
        _launcher.Visible = false;
        _studio = GD.Load<PackedScene>("res://Scenes/Studio.tscn").Instantiate<StudioEditor>();
        AddChild(_studio);
        _studio.ExitRequested += CloseStudio;
        _studio.Open(dm, dm.WorldName);
    }

    private void CloseStudio()
    {
        if (_studio == null) return;
        _studio.QueueFree();
        _studio = null;
        _launcher.Visible = true;
        _launcher.Refresh();
    }
}
