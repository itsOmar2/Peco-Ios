using Godot;
using System;

/// <summary>Properties: live-edits Name, Color, Size, Position, Rotation, Transparency, Anchored, CanCollide.</summary>
public partial class PropertiesPanel : PanelContainer
{
    public event Action<LuaScript> OpenScriptRequested;

    private Node _target;
    private bool _updating;

    private readonly Label _class = new Label();
    private readonly LineEdit _name = new LineEdit();
    private readonly ColorPickerButton _color = new ColorPickerButton { CustomMinimumSize = new Vector2(0, 28) };
    private readonly SpinBox[] _pos = new SpinBox[3], _rot = new SpinBox[3], _size = new SpinBox[3];
    private SpinBox _transp;
    private readonly CheckBox _anchored = new CheckBox { Text = "Anchored" };
    private readonly CheckBox _canCollide = new CheckBox { Text = "CanCollide" };
    private readonly VBoxContainer _content = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
    private readonly VBoxContainer _partSection = new VBoxContainer();
    private readonly VBoxContainer _scriptSection = new VBoxContainer();

    private Part P => _target as Part;

    public PropertiesPanel()
    {
        var v = new VBoxContainer();
        AddChild(v);
        v.AddChild(new Label { Text = "Properties" });

        var scroll = new ScrollContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        scroll.HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled;
        v.AddChild(scroll);
        scroll.AddChild(_content);

        _content.AddChild(_class);
        _name.TextSubmitted += _ => CommitName();
        _name.FocusExited += CommitName;
        _content.AddChild(Row("Name", _name));
        _content.AddChild(_partSection);
        _content.AddChild(_scriptSection);

        _color.ColorChanged += c => { if (!_updating && P != null) P.Color = c; };
        _partSection.AddChild(Row("Color", _color));

        VecRow("Position", _pos, -100000, 0.05, (i, f) => { if (P == null) return; var p = P.Position; p[i] = f; P.Position = p; });
        VecRow("Rotation", _rot, -360, 1, (i, f) => { if (P == null) return; var r = P.Rotation; r[i] = f; P.Rotation = r; });
        VecRow("Size", _size, 0.05, 0.05, (i, f) => { if (P == null) return; var s = P.Size; s[i] = f; P.Size = s; });

        _transp = new SpinBox { MinValue = 0, MaxValue = 1, Step = 0.05, UpdateOnTextChanged = true };
        _transp.ValueChanged += d => { if (!_updating && P != null) P.Transparency = (float)d; };
        _partSection.AddChild(Row("Transparency", _transp));

        _anchored.FocusMode = FocusModeEnum.None;
        _canCollide.FocusMode = FocusModeEnum.None;
        _anchored.Toggled += on => { if (!_updating && P != null) P.Anchored = on; };
        _canCollide.Toggled += on => { if (!_updating && P != null) P.CanCollide = on; };
        _partSection.AddChild(_anchored);
        _partSection.AddChild(_canCollide);

        var open = new Button { Text = "Open Script Editor", FocusMode = FocusModeEnum.None };
        open.Pressed += () => { if (_target is LuaScript s) OpenScriptRequested?.Invoke(s); };
        _scriptSection.AddChild(open);

        _content.Visible = false;
    }

    private static HBoxContainer Row(string label, Control c)
    {
        var h = new HBoxContainer();
        h.AddChild(new Label { Text = label, CustomMinimumSize = new Vector2(84, 0) });
        c.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        h.AddChild(c);
        return h;
    }

    private void VecRow(string label, SpinBox[] boxes, double min, double step, Action<int, float> onChange)
    {
        var h = new HBoxContainer();
        h.AddChild(new Label { Text = label, CustomMinimumSize = new Vector2(84, 0) });
        string[] ax = { "X", "Y", "Z" };
        for (int i = 0; i < 3; i++)
        {
            int idx = i;
            var sb = new SpinBox
            {
                MinValue = min, MaxValue = 100000, Step = step, Prefix = ax[i],
                SizeFlagsHorizontal = SizeFlags.ExpandFill, UpdateOnTextChanged = true,
                CustomMinimumSize = new Vector2(56, 0)
            };
            sb.ValueChanged += d => { if (!_updating) onChange(idx, (float)d); };
            boxes[i] = sb;
            h.AddChild(sb);
        }
        _partSection.AddChild(h);
    }

    private void CommitName()
    {
        if (_updating || _target == null || !IsInstanceValid(_target) || !Inst.IsUserInstance(_target)) return;
        string t = _name.Text.Trim();
        if (t.Length > 0 && t != _target.Name.ToString()) _target.Name = t;
    }

    public void SetTarget(Node n) { _target = n; Refresh(); }

    public override void _Process(double delta) => Refresh();

    private static void Put(SpinBox sb, float v)
    {
        if (!sb.GetLineEdit().HasFocus() && Mathf.Abs((float)sb.Value - v) > 0.0001f) sb.SetValueNoSignal(v);
    }

    private void Refresh()
    {
        bool valid = _target != null && IsInstanceValid(_target);
        if (!valid) _target = null;
        _content.Visible = valid;
        if (!valid) return;

        _updating = true;
        _class.Text = "Class: " + Inst.ClassName(_target);
        if (!_name.HasFocus()) _name.Text = _target.Name.ToString();
        _name.Editable = Inst.IsUserInstance(_target);
        _partSection.Visible = _target is Part;
        _scriptSection.Visible = _target is LuaScript;

        if (P != null)
        {
            var p = P;
            for (int i = 0; i < 3; i++)
            {
                Put(_pos[i], p.Position[i]);
                Put(_rot[i], p.Rotation[i]);
                Put(_size[i], p.Size[i]);
            }
            if (!_transp.GetLineEdit().HasFocus()) _transp.SetValueNoSignal(p.Transparency);
            if (!_color.GetPopup().Visible && _color.Color != p.Color) _color.Color = p.Color;
            _anchored.SetPressedNoSignal(p.Anchored);
            _canCollide.SetPressedNoSignal(p.CanCollide);
        }
        _updating = false;
    }
}
