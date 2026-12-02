using Godot;
using System;
using System.Collections.Generic;

public enum StudioTool { Select, Move, Scale, Rotate }

/// <summary>Studio: owns the DataModel, 3D viewport (camera/gizmo/outline), ribbon, Explorer, Properties, Output.</summary>
public partial class StudioEditor : Node
{
    public event Action ExitRequested;
    public DataModel Model { get; private set; }

    private string _worldName = "Untitled";
    private StudioCamera _cam;
    private Gizmo _gizmo;
    private SelectionOutline _outline;
    private ExplorerPanel _explorer;
    private PropertiesPanel _props;
    private ScriptEditorOverlay _scriptEditor;
    private RichTextLabel _output;
    private Label _worldLabel;
    private Button _btnPlay, _btnStop, _btnSave, _btnLoad, _btnAnchor;
    private readonly Button[] _toolButtons = new Button[4];
    private ConfirmationDialog _saveDlg, _loadDlg;
    private LineEdit _saveName;
    private ItemList _loadList;

    private StudioTool _tool = StudioTool.Select;
    private Node _selected;
    private PlaySession _session;
    private bool _draggingGizmo;
    private readonly List<NodeData> _undo = new List<NodeData>();
    private readonly List<NodeData> _redo = new List<NodeData>();

    public bool Playing => _session != null;

    // ================================================================= setup

    public override void _Ready()
    {
        _cam = new StudioCamera();
        AddChild(_cam);
        _cam.SetView(new Vector3(18, 14, 24), new Vector3(0, 2, 0));
        _cam.MakeCurrent();

        _gizmo = new Gizmo { Cam = _cam };
        AddChild(_gizmo);
        _outline = new SelectionOutline();
        AddChild(_outline);

        BuildUi();

        LuaLog.Message += OnLuaLog;
        if (NetManager.I != null) NetManager.I.Notice += OnNetNotice;
        GetTree().NodeAdded += OnTreeChanged;
        GetTree().NodeRemoved += OnTreeChanged;
        GetTree().NodeRenamed += OnTreeChanged;

        SetTool(StudioTool.Select);
        Log("Studio ready. Fly: WASD / arrows (Q/E down/up, Shift fast), hold right mouse to look. Ctrl+Z undo.");
    }

    public override void _ExitTree()
    {
        LuaLog.Message -= OnLuaLog;
        if (NetManager.I != null) NetManager.I.Notice -= OnNetNotice;
        var t = GetTree();
        if (t != null)
        {
            t.NodeAdded -= OnTreeChanged;
            t.NodeRemoved -= OnTreeChanged;
            t.NodeRenamed -= OnTreeChanged;
        }
        Input.MouseMode = Input.MouseModeEnum.Visible;
    }

    public void Open(DataModel dm, string worldName)
    {
        Model = dm;
        _worldName = worldName;
        AddChild(dm);
        _explorer.SetRoot(dm);
        _worldLabel.Text = "World: " + worldName;
    }

    private void OnTreeChanged(Node n)
    {
        if (Inst.IsUserInstance(n)) _explorer?.MarkDirty();
    }

    private void OnLuaLog(string msg, bool err) => Log(msg, err);
    // ---- undo / redo (whole-workspace snapshots) ----
    private void PushUndo()
    {
        if (Model == null) return;
        _undo.Add(WorldSerializer.Serialize(Model.Workspace));
        if (_undo.Count > 30) _undo.RemoveAt(0);
        _redo.Clear();
    }

    private void ApplySnapshot(NodeData snap)
    {
        Select(null);
        WorldSerializer.RestoreChildren(Model.Workspace, snap);
        _explorer.MarkDirty();
    }

    private void Undo()
    {
        if (Playing || _undo.Count == 0) return;
        _redo.Add(WorldSerializer.Serialize(Model.Workspace));
        var snap = _undo[_undo.Count - 1];
        _undo.RemoveAt(_undo.Count - 1);
        ApplySnapshot(snap);
    }

    private void Redo()
    {
        if (Playing || _redo.Count == 0) return;
        _undo.Add(WorldSerializer.Serialize(Model.Workspace));
        var snap = _redo[_redo.Count - 1];
        _redo.RemoveAt(_redo.Count - 1);
        ApplySnapshot(snap);
    }

    private void OnNetNotice(string msg) => Log("[server] " + msg);

    private void PublishWorld()
    {
        if (Playing || Model == null) return;
        if (NetManager.I == null || !NetManager.I.LoggedIn) { Log("Not connected to a Peco server. Connect in Settings first.", true); return; }
        _scriptEditor.CommitIfOpen();
        string name = string.IsNullOrWhiteSpace(_worldName) ? "Untitled" : _worldName;
        NetManager.I.Publish(name, WorldSerializer.ToJson(Model, name));
        Log($"Publishing '{name}'...");
    }

    private void Log(string msg, bool err = false)
    {
        if (_output == null) return;
        string safe = msg.Replace("[", "[lb]");
        _output.AppendText(err ? $"[color=#ff7777]{safe}[/color]\n" : safe + "\n");
    }

    // ================================================================= UI

    private static Button Btn(string text, string tip, Action onPress)
    {
        var b = new Button { Text = text, TooltipText = tip, FocusMode = Control.FocusModeEnum.None };
        if (onPress != null) b.Pressed += onPress;
        return b;
    }

    private void BuildUi()
    {
        var layer = new CanvasLayer { Layer = 1 };
        AddChild(layer);
        var root = new Control { MouseFilter = Control.MouseFilterEnum.Ignore, Theme = StudioTheme.Create() };
        root.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        layer.AddChild(root);

        var vbox = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        vbox.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        vbox.AddThemeConstantOverride("separation", 0);
        root.AddChild(vbox);

        vbox.AddChild(BuildToolbar());

        var mid = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore, SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        mid.AddThemeConstantOverride("separation", 0);
        vbox.AddChild(mid);

        // left: transparent 3D viewport area + output
        var left = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        left.AddThemeConstantOverride("separation", 0);
        mid.AddChild(left);
        left.AddChild(new Control { MouseFilter = Control.MouseFilterEnum.Ignore, SizeFlagsVertical = Control.SizeFlags.ExpandFill });

        var outPanel = new PanelContainer { CustomMinimumSize = new Vector2(0, 120) };
        _output = new RichTextLabel { BbcodeEnabled = true, ScrollFollowing = true, SelectionEnabled = true };
        outPanel.AddChild(_output);
        left.AddChild(outPanel);

        // right: Explorer (top) + Properties (bottom)
        var right = new VBoxContainer { CustomMinimumSize = new Vector2(330, 0) };
        right.AddThemeConstantOverride("separation", 0);
        mid.AddChild(right);

        _explorer = new ExplorerPanel { SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        _props = new PropertiesPanel { SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        right.AddChild(_explorer);
        right.AddChild(_props);

        _explorer.SelectionChanged += n => Select(n, false);
        _explorer.OpenScriptRequested += s => { if (!Playing) _scriptEditor.Open(s); };
        _explorer.InsertRequested += OnInsert;
        _explorer.DeleteRequested += DeleteNode;
        _explorer.DuplicateRequested += Duplicate;
        _props.OpenScriptRequested += s => _scriptEditor.Open(s);

        _scriptEditor = new ScriptEditorOverlay();
        root.AddChild(_scriptEditor);

        // dialogs
        _saveDlg = new ConfirmationDialog { Title = "Save World", OkButtonText = "Save" };
        _saveName = new LineEdit { CustomMinimumSize = new Vector2(320, 0), PlaceholderText = "World name" };
        _saveDlg.AddChild(_saveName);
        _saveDlg.Confirmed += DoSave;
        _saveName.TextSubmitted += _ => { _saveDlg.Hide(); DoSave(); };
        root.AddChild(_saveDlg);

        _loadDlg = new ConfirmationDialog { Title = "Load World", OkButtonText = "Load" };
        _loadList = new ItemList { CustomMinimumSize = new Vector2(320, 240) };
        _loadDlg.AddChild(_loadList);
        _loadDlg.Confirmed += DoLoad;
        _loadList.ItemActivated += _ => { _loadDlg.Hide(); DoLoad(); };
        root.AddChild(_loadDlg);
    }

    private Control BuildToolbar()
    {
        var bar = new PanelContainer();
        var margin = new MarginContainer();
        margin.AddThemeConstantOverride("margin_left", 6);
        margin.AddThemeConstantOverride("margin_right", 6);
        bar.AddChild(margin);
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 6);
        margin.AddChild(row);

        var group = new ButtonGroup();
        string[] names = { "Select", "Move", "Scale", "Rotate" };
        string[] tips = { "Select (Ctrl+1)", "Move (Ctrl+2)", "Scale (Ctrl+3)", "Rotate (Ctrl+4)" };
        for (int i = 0; i < 4; i++)
        {
            int idx = i;
            var b = Btn(names[i], tips[i], () => SetTool((StudioTool)idx));
            b.ToggleMode = true;
            b.ButtonGroup = group;
            _toolButtons[i] = b;
            row.AddChild(b);
        }
        _toolButtons[0].ButtonPressed = true;

        row.AddChild(new VSeparator());
        row.AddChild(Btn("Part", "Insert a Part in front of the camera", () => OnInsert(_selected is Folder ? _selected : null, "Part")));
        _btnAnchor = Btn("Anchor", "Toggle Anchored on the selected Part", () =>
        {
            if (!Playing && _selected is Part p) p.Anchored = _btnAnchor.ButtonPressed;
        });
        _btnAnchor.ToggleMode = true;
        row.AddChild(_btnAnchor);
        row.AddChild(Btn("Undo", "Ctrl+Z", Undo));
        row.AddChild(Btn("Redo", "Ctrl+Y", Redo));

        row.AddChild(new VSeparator());
        _btnPlay = Btn("Play", "Run the game in Studio", OnPlay);
        _btnStop = Btn("Stop", "Stop and restore the pre-play world", OnStop);
        _btnStop.Disabled = true;
        row.AddChild(_btnPlay);
        row.AddChild(_btnStop);

        row.AddChild(new VSeparator());
        _btnSave = Btn("Save World", "Ctrl+S", ShowSave);
        _btnLoad = Btn("Load World", "Load a saved world", ShowLoad);
        row.AddChild(_btnSave);
        row.AddChild(_btnLoad);
        row.AddChild(Btn("Publish", "Upload this world to the Peco server so everyone can play it online", PublishWorld));

        row.AddChild(new Control { MouseFilter = Control.MouseFilterEnum.Ignore, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill });
        _worldLabel = new Label { Text = "World: " + _worldName };
        row.AddChild(_worldLabel);
        row.AddChild(Btn("Exit", "Back to the launcher", () => { if (Playing) _session.End(); ExitRequested?.Invoke(); }));
        return bar;
    }

    // ================================================================= tools / selection

    private void SetTool(StudioTool t)
    {
        _tool = t;
        _gizmo.SetTool(t);
        if (!_toolButtons[(int)t].ButtonPressed) _toolButtons[(int)t].ButtonPressed = true;
        UpdateGizmo();
    }

    private void Select(Node n, bool syncExplorer = true)
    {
        if (Playing) return;
        if (n != null && !IsInstanceValid(n)) n = null;
        _selected = n;
        if (syncExplorer) _explorer.SelectNode(n);
        _props.SetTarget(n);
        UpdateGizmo();
    }

    private void UpdateGizmo()
    {
        var part = _selected as Part;
        if (part != null && !IsInstanceValid(part)) part = null;
        _gizmo.Target = Playing ? null : part;
        _gizmo.Active = !Playing && part != null && _tool != StudioTool.Select;
        _outline.Target = Playing ? null : part;
    }

    // ================================================================= input

    private void RayFromMouse(out Vector3 origin, out Vector3 dir)
    {
        Vector2 mp = GetViewport().GetMousePosition();
        origin = _cam.ProjectRayOrigin(mp);
        dir = _cam.ProjectRayNormal(mp);
    }

    private Part PickPart()
    {
        RayFromMouse(out var o, out var d);
        var q = PhysicsRayQueryParameters3D.Create(o, o + d * 5000f);
        q.CollideWithAreas = false;
        q.CollisionMask = uint.MaxValue;
        var hit = _cam.GetWorld3D().DirectSpaceState.IntersectRay(q);
        if (hit.Count == 0) return null;
        return hit["collider"].AsGodotObject() as Part;
    }

    public override void _Input(InputEvent e)
    {
        if (!_draggingGizmo) return;
        if (e is InputEventMouseMotion)
        {
            RayFromMouse(out var o, out var d);
            _gizmo.Drag(o, d);
            GetViewport().SetInputAsHandled();
        }
        else if (e is InputEventMouseButton mb && mb.ButtonIndex == MouseButton.Left && !mb.Pressed)
        {
            _gizmo.EndDrag();
            _draggingGizmo = false;
            GetViewport().SetInputAsHandled();
        }
    }

    public override void _UnhandledInput(InputEvent e)
    {
        if (Playing || _scriptEditor.IsOpen) return;

        if (e is InputEventMouseButton mb && mb.ButtonIndex == MouseButton.Left && mb.Pressed)
        {
            GetViewport().GuiReleaseFocus(); // so WASD works again after typing in a panel
            if (_tool != StudioTool.Select && _gizmo.Active)
            {
                RayFromMouse(out var o, out var d);
                if (_gizmo.TryBeginDrag(o, d)) { PushUndo(); _draggingGizmo = true; return; }
            }
            var picked = PickPart();
            Select(picked);
        }
        else if (e is InputEventKey k && k.Pressed && !k.Echo)
        {
            bool ctrl = k.CtrlPressed || k.MetaPressed;
            switch (k.PhysicalKeycode)
            {
                case Key.F: if (!ctrl && _selected is Part p) _cam.FocusOn(p); break;
                case Key.Delete: DeleteNode(_selected); break;
                case Key.F2: _explorer.BeginRename(); break;
                case Key.D when ctrl: Duplicate(_selected); break;
                case Key.S when ctrl: ShowSave(); break;
                case Key.Z when ctrl: if (k.ShiftPressed) Redo(); else Undo(); break;
                case Key.Y when ctrl: Redo(); break;
                case Key.Key1 when ctrl: SetTool(StudioTool.Select); break;
                case Key.Key2 when ctrl: SetTool(StudioTool.Move); break;
                case Key.Key3 when ctrl: SetTool(StudioTool.Scale); break;
                case Key.Key4 when ctrl: SetTool(StudioTool.Rotate); break;
            }
        }
    }

    public override void _Process(double delta)
    {
        _explorer.RebuildIfDirty();
        _btnPlay.Disabled = Playing;
        _btnStop.Disabled = !Playing;
        _btnSave.Disabled = Playing;
        _btnLoad.Disabled = Playing;
        var part = _selected as Part;
        if (part != null && IsInstanceValid(part)) _btnAnchor.SetPressedNoSignal(part.Anchored);
        _btnAnchor.Disabled = Playing || part == null;
    }

    // ================================================================= edit operations

    private Node ResolveParent(Node p)
    {
        if (p == null || p is DataModel || !Inst.IsInstance(p)) return Model.Workspace;
        return p;
    }

    private void OnInsert(Node parent, string cls)
    {
        if (Playing || Model == null) return;
        Node n = Inst.Create(cls);
        if (n == null) return;
        if (n is Part part)
        {
            Vector3 pos = _cam.GlobalPosition + _cam.Forward * 16f;
            pos = new Vector3(Mathf.Round(pos.X * 2f) / 2f, Mathf.Max(Mathf.Round(pos.Y * 2f) / 2f, 0.5f), Mathf.Round(pos.Z * 2f) / 2f);
            part.Position = pos;
        }
        PushUndo();
        ResolveParent(parent).AddChild(n, true);
        Select(n);
    }

    private void DeleteNode(Node n)
    {
        if (Playing || n == null || !IsInstanceValid(n) || !Inst.IsUserInstance(n)) return;
        PushUndo();
        Select(null);
        n.GetParent()?.RemoveChild(n);
        n.QueueFree();
    }

    private void Duplicate(Node n)
    {
        if (Playing || n == null || !IsInstanceValid(n) || !Inst.IsUserInstance(n)) return;
        PushUndo();
        var copy = WorldSerializer.Deserialize(WorldSerializer.Serialize(n));
        if (copy is Part cp && n is Part op) cp.Position = op.Position + new Vector3(1, 0, 1);
        n.GetParent().AddChild(copy, true);
        Select(copy);
    }

    // ================================================================= play / stop

    private void OnPlay()
    {
        if (Playing || Model == null) return;
        _scriptEditor.CommitIfOpen();
        _scriptEditor.Close();
        Select(null);
        _cam.Enabled = false;

        _session = GD.Load<PackedScene>("res://Scenes/Player.tscn").Instantiate<PlaySession>();
        AddChild(_session);
        _session.Ended += OnPlayEnded;
        UpdateGizmo();
        Log("--- Play started ---");
        _session.Begin(Model, true);
    }

    private void OnStop()
    {
        if (Playing) _session.End();
    }

    private void OnPlayEnded()
    {
        _session = null;
        _cam.Enabled = true;
        _cam.MakeCurrent();
        _selected = null;
        _props.SetTarget(null);
        _explorer.SelectNode(null);
        _explorer.MarkDirty();
        UpdateGizmo();
        Log("--- Play stopped: world restored ---");
    }

    // ================================================================= save / load

    private void ShowSave()
    {
        if (Playing || Model == null) return;
        _scriptEditor.CommitIfOpen();
        _saveName.Text = _worldName;
        _saveDlg.PopupCentered(new Vector2I(380, 120));
        _saveName.GrabFocus();
        _saveName.SelectAll();
    }

    private void DoSave()
    {
        string n = _saveName.Text.Trim();
        if (n.Length == 0) n = "Untitled";
        if (WorldSerializer.SaveWorld(Model, n))
        {
            _worldName = n;
            Model.WorldName = n;
            _worldLabel.Text = "World: " + n;
            Log($"Saved world '{n}' to {WorldSerializer.PathFor(n)}");
        }
        else Log("Save failed.", true);
    }

    private void ShowLoad()
    {
        if (Playing) return;
        _loadList.Clear();
        foreach (var w in WorldSerializer.ListWorlds()) _loadList.AddItem(w);
        _loadDlg.PopupCentered(new Vector2I(380, 360));
    }

    private void DoLoad()
    {
        var sel = _loadList.GetSelectedItems();
        if (sel.Length == 0) return;
        string n = _loadList.GetItemText(sel[0]);
        Select(null);
        _undo.Clear(); _redo.Clear();
        if (WorldSerializer.LoadWorld(Model, n))
        {
            _worldName = n;
            _worldLabel.Text = "World: " + n;
            _explorer.MarkDirty();
            Log($"Loaded world '{n}'");
        }
        else Log($"Could not load '{n}'", true);
    }
}
