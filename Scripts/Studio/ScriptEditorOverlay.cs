using Godot;
using System;

/// <summary>Built-in Lua code editor overlay (double-click a Script in the Explorer).</summary>
public partial class ScriptEditorOverlay : Control
{
    private readonly CodeEdit _code = new CodeEdit();
    private readonly Label _title = new Label { SizeFlagsHorizontal = SizeFlags.ExpandFill };
    private readonly Label _status = new Label();
    private LuaScript _current;

    public ScriptEditorOverlay()
    {
        Visible = false;
        MouseFilter = MouseFilterEnum.Stop;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

        var dim = new ColorRect { Color = new Color(0, 0, 0, 0.6f), MouseFilter = MouseFilterEnum.Ignore };
        dim.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(dim);

        var margin = new MarginContainer();
        margin.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        foreach (var s in new[] { "margin_left", "margin_right" }) margin.AddThemeConstantOverride(s, 120);
        foreach (var s in new[] { "margin_top", "margin_bottom" }) margin.AddThemeConstantOverride(s, 70);
        AddChild(margin);

        var panel = new PanelContainer();
        margin.AddChild(panel);
        var v = new VBoxContainer();
        panel.AddChild(v);

        var head = new HBoxContainer();
        head.AddChild(_title);
        var save = new Button { Text = "Save Script", FocusMode = FocusModeEnum.None, TooltipText = "Ctrl+S" };
        var sc = new Shortcut();
        sc.Events = new Godot.Collections.Array { new InputEventKey { PhysicalKeycode = Key.S, CtrlPressed = true } };
        save.Shortcut = sc;
        save.Pressed += Save;
        head.AddChild(save);
        var close = new Button { Text = "Close", FocusMode = FocusModeEnum.None, TooltipText = "Esc" };
        close.Pressed += Close;
        head.AddChild(close);
        v.AddChild(head);

        _code.SizeFlagsVertical = SizeFlags.ExpandFill;
        _code.GuttersDrawLineNumbers = true;
        _code.IndentUseSpaces = true;
        _code.IndentSize = 2;
        _code.AutoBraceCompletionEnabled = true;
        _code.SyntaxHighlighter = MakeHighlighter();
        v.AddChild(_code);
        v.AddChild(_status);
    }

    private static CodeHighlighter MakeHighlighter()
    {
        var h = new CodeHighlighter
        {
            NumberColor = new Color("#d19a66"),
            SymbolColor = new Color("#abb2bf"),
            FunctionColor = new Color("#61afef"),
            MemberVariableColor = new Color("#e5c07b")
        };
        foreach (var k in new[] { "and", "break", "do", "else", "elseif", "end", "false", "for", "function", "if", "in", "local", "nil", "not", "or", "repeat", "return", "then", "true", "until", "while" })
            h.AddKeywordColor(k, new Color("#c678dd"));
        foreach (var k in new[] { "game", "workspace", "Instance", "Vector3", "Color3", "wait", "spawn", "delay", "print", "script", "math", "string", "table" })
            h.AddKeywordColor(k, new Color("#56b6c2"));
        h.AddColorRegion("--", "", new Color("#7f848e"), true);
        h.AddColorRegion("\"", "\"", new Color("#98c379"));
        h.AddColorRegion("'", "'", new Color("#98c379"));
        return h;
    }

    public bool IsOpen => Visible;

    public void Open(LuaScript s)
    {
        if (s == null) return;
        _current = s;
        _title.Text = "Script: " + s.Name;
        _code.Text = s.Source;
        _status.Text = "";
        Visible = true;
        _code.GrabFocus();
    }

    public void Save()
    {
        if (_current == null || !IsInstanceValid(_current)) return;
        _current.Source = _code.Text;
        _status.Text = "Saved.";
    }

    public void CommitIfOpen() { if (Visible) Save(); }

    public void Close()
    {
        Visible = false;
        _current = null;
    }

    public override void _Input(InputEvent e)
    {
        if (Visible && e is InputEventKey k && k.Pressed && k.Keycode == Key.Escape)
        {
            Close();
            GetViewport().SetInputAsHandled();
        }
    }
}
