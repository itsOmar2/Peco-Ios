using Godot;
using System;
using System.Collections.Generic;

/// <summary>Explorer: Tree synced with the DataModel (select / rename / delete / insert Part, Script, Folder).</summary>
public partial class ExplorerPanel : PanelContainer
{
    public event Action<Node> SelectionChanged;
    public event Action<Node> DeleteRequested;
    public event Action<Node> DuplicateRequested;
    public event Action<LuaScript> OpenScriptRequested;
    public event Action<Node, string> InsertRequested;

    private readonly Tree _tree = new Tree();
    private readonly PopupMenu _menu = new PopupMenu();
    private readonly HashSet<ulong> _collapsed = new HashSet<ulong>();
    private Node _root, _selected;
    private bool _dirty, _rebuilding;
    private TreeItem _selItem;

    private static ImageTexture _iPart, _iFolder, _iScript, _iService;

    public ExplorerPanel()
    {
        _iPart ??= Icon(new Color(0.3f, 0.6f, 1f));
        _iFolder ??= Icon(new Color(0.95f, 0.8f, 0.3f));
        _iScript ??= Icon(new Color(0.4f, 0.9f, 0.5f));
        _iService ??= Icon(new Color(0.7f, 0.7f, 0.75f));

        var v = new VBoxContainer();
        AddChild(v);
        v.AddChild(new Label { Text = "Explorer" });

        var bar = new HFlowContainer();
        bar.AddChild(MakeBtn("+ Part", () => InsertRequested?.Invoke(_selected, "Part")));
        bar.AddChild(MakeBtn("+ Script", () => InsertRequested?.Invoke(_selected, "Script")));
        bar.AddChild(MakeBtn("+ Folder", () => InsertRequested?.Invoke(_selected, "Folder")));
        bar.AddChild(MakeBtn("Rename", BeginRename));
        bar.AddChild(MakeBtn("Delete", () => DeleteRequested?.Invoke(_selected)));
        v.AddChild(bar);

        _tree.SizeFlagsVertical = SizeFlags.ExpandFill;
        _tree.HideRoot = false;
        _tree.AllowRmbSelect = true;
        _tree.Columns = 1;
        _tree.SelectMode = Tree.SelectModeEnum.Single;
        v.AddChild(_tree);

        _tree.ItemSelected += OnItemSelected;
        _tree.ItemActivated += OnItemActivated;
        _tree.ItemMouseSelected += OnItemMouseSelected;
        _tree.ItemEdited += OnItemEdited;
        _tree.ItemCollapsed += OnItemCollapsed;

        _menu.AddItem("Insert Part", 1);
        _menu.AddItem("Insert Script", 2);
        _menu.AddItem("Insert Folder", 3);
        _menu.AddSeparator();
        _menu.AddItem("Rename (F2)", 4);
        _menu.AddItem("Duplicate (Ctrl+D)", 5);
        _menu.AddItem("Delete (Del)", 6);
        _menu.IdPressed += OnMenuId;
        AddChild(_menu);
    }

    private static ImageTexture Icon(Color c)
    {
        var img = Image.CreateEmpty(14, 14, false, Image.Format.Rgba8);
        img.Fill(c);
        return ImageTexture.CreateFromImage(img);
    }

    private static Button MakeBtn(string text, Action a)
    {
        var b = new Button { Text = text, FocusMode = FocusModeEnum.None };
        b.Pressed += a;
        return b;
    }

    // ---------------------------------------------------------------- public API

    public void SetRoot(Node root) { _root = root; _dirty = true; }
    public void MarkDirty() => _dirty = true;

    public void RebuildIfDirty()
    {
        if (!_dirty) return;
        _dirty = false;
        Rebuild();
    }

    public void SelectNode(Node n)
    {
        _selected = n;
        _rebuilding = true;
        if (n == null) _tree.DeselectAll();
        else
        {
            var it = _tree.GetRoot() != null ? Find(_tree.GetRoot(), n) : null;
            if (it != null) { it.Select(0); _tree.ScrollToItem(it); }
            else _dirty = true;
        }
        _rebuilding = false;
    }

    public void BeginRename()
    {
        var it = _tree.GetSelected();
        var n = NodeOf(it);
        if (n == null || !Inst.IsUserInstance(n)) return;
        it.SetEditable(0, true);
        _tree.EditSelected(true);
    }

    // ---------------------------------------------------------------- tree

    private TreeItem Find(TreeItem it, Node n)
    {
        if (NodeOf(it) == n) return it;
        for (var c = it.GetFirstChild(); c != null; c = c.GetNext())
        {
            var r = Find(c, n);
            if (r != null) return r;
        }
        return null;
    }

    private Node NodeOf(TreeItem it)
    {
        if (it == null) return null;
        var o = it.GetMetadata(0).AsGodotObject();
        return o != null && IsInstanceValid(o) ? o as Node : null;
    }

    private void Rebuild()
    {
        _rebuilding = true;
        _selItem = null;
        _tree.Clear();
        if (_root != null && IsInstanceValid(_root))
            Fill(_tree.CreateItem(), _root);
        _rebuilding = false;
        if (_selItem != null) _tree.ScrollToItem(_selItem);
    }

    private void Fill(TreeItem it, Node n)
    {
        it.SetText(0, n is DataModel ? "Game" : n.Name.ToString());
        it.SetMetadata(0, n);
        it.SetIcon(0, n is Part ? _iPart : n is Folder ? _iFolder : n is LuaScript ? _iScript : _iService);
        it.SetEditable(0, false);
        foreach (Node c in Inst.Children(n))
            Fill(_tree.CreateItem(it), c);
        if (n == _selected) { it.Select(0); _selItem = it; }
        if (it.GetChildCount() > 0 && _collapsed.Contains(n.GetInstanceId())) it.Collapsed = true;
    }

    private void OnItemSelected()
    {
        if (_rebuilding) return;
        _selected = NodeOf(_tree.GetSelected());
        SelectionChanged?.Invoke(_selected);
    }

    private void OnItemActivated()
    {
        if (NodeOf(_tree.GetSelected()) is LuaScript s) OpenScriptRequested?.Invoke(s);
    }

    private void OnItemCollapsed(TreeItem it)
    {
        if (_rebuilding) return;
        var n = NodeOf(it);
        if (n == null) return;
        if (it.Collapsed) _collapsed.Add(n.GetInstanceId()); else _collapsed.Remove(n.GetInstanceId());
    }

    private void OnItemEdited()
    {
        var it = _tree.GetEdited();
        var n = NodeOf(it);
        if (n != null && Inst.IsUserInstance(n))
        {
            string nm = it.GetText(0).Trim();
            if (nm.Length > 0) n.Name = nm;
            it.SetText(0, n.Name.ToString());
        }
        it.SetEditable(0, false);
    }

    private void OnItemMouseSelected(Vector2 pos, long button)
    {
        if (button != (long)MouseButton.Right) return;
        var n = NodeOf(_tree.GetSelected());
        bool user = n != null && Inst.IsUserInstance(n);
        foreach (int id in new[] { 4, 5, 6 })
            _menu.SetItemDisabled(_menu.GetItemIndex(id), !user);
        _menu.Popup(new Rect2I((Vector2I)GetGlobalMousePosition(), Vector2I.Zero));
    }

    private void OnMenuId(long id)
    {
        switch (id)
        {
            case 1: InsertRequested?.Invoke(_selected, "Part"); break;
            case 2: InsertRequested?.Invoke(_selected, "Script"); break;
            case 3: InsertRequested?.Invoke(_selected, "Folder"); break;
            case 4: BeginRename(); break;
            case 5: DuplicateRequested?.Invoke(_selected); break;
            case 6: DeleteRequested?.Invoke(_selected); break;
        }
    }
}
