using System;
using System.Collections.Generic;
using Godot;
using MoonSharp.Interpreter;
using LuaVM = MoonSharp.Interpreter.Script;

public static class LuaLog
{
    public static event Action<string, bool> Message;
    public static void Print(string text, bool isError = false)
    {
        if (isError) GD.PrintErr(text); else GD.Print(text);
        Message?.Invoke(text, isError);
    }
}

/// <summary>
/// Sandboxed MoonSharp host. One Lua VM per play session; each Script instance runs in its own
/// environment table inside a coroutine so wait() / events work. Godot nodes are exposed as
/// Lua tables with metatables (Instance proxies), so no os/io/file access is ever reachable.
/// </summary>
public partial class LuaRuntime : Node
{
    private sealed class LuaThread { public DynValue Co; public double Wake; }

    private LuaVM _vm;
    private DataModel _dm;
    private Node3D _character;
    private double _time;
    private Table _instMeta, _vecMeta, _colMeta, _sigMeta, _playerTable;

    private readonly List<LuaThread> _threads = new List<LuaThread>();
    private readonly Dictionary<Table, GodotObject> _toObj = new Dictionary<Table, GodotObject>();
    private readonly Dictionary<GodotObject, Table> _toTable = new Dictionary<GodotObject, Table>();
    private readonly Dictionary<Part, Table> _signals = new Dictionary<Part, Table>();
    private readonly Dictionary<Table, Part> _signalOwner = new Dictionary<Table, Part>();
    private readonly Dictionary<Part, List<DynValue>> _handlers = new Dictionary<Part, List<DynValue>>();
    private readonly List<(Part part, Action<Node3D> handler)> _hooks = new List<(Part, Action<Node3D>)>();
    private readonly Queue<(Part part, Node3D hit)> _touchQueue = new Queue<(Part, Node3D)>();

    private static DynValue Cb(Func<ScriptExecutionContext, CallbackArguments, DynValue> f) => DynValue.NewCallback(f);

    // ------------------------------------------------------------------ lifecycle

    public void Start(DataModel model, Node3D characterNode)
    {
        _dm = model;
        _character = characterNode;

        // Sandbox: NO os, io, load/dofile/require, debug, package. Only pure-language modules.
        _vm = new LuaVM(CoreModules.Preset_HardSandbox | CoreModules.Metatables | CoreModules.ErrorHandling | CoreModules.Coroutine);
        _vm.Options.DebugPrint = s => LuaLog.Print(s);
        foreach (string banned in new[] { "os", "io", "debug", "package", "load", "loadfile", "loadstring", "dofile", "require" })
            _vm.Globals.Set(banned, DynValue.Nil);

        BuildMetatables();
        BuildGlobals();

        foreach (Node n in Inst.Descendants(_dm.Workspace))
            if (n is LuaScript ls && !ls.Disabled) RunScript(ls);

        SetProcess(true);
    }

    public void Shutdown()
    {
        foreach (var h in _hooks)
            if (IsInstanceValid(h.part)) h.part.Touched -= h.handler;
        _hooks.Clear();
        _threads.Clear();
        _touchQueue.Clear();
        _toObj.Clear();
        _toTable.Clear();
        _signals.Clear();
        _signalOwner.Clear();
        _handlers.Clear();
        _vm = null;
        SetProcess(false);
    }

    private void RunScript(LuaScript ls)
    {
        var env = new Table(_vm);
        var meta = new Table(_vm);
        meta.Set("__index", DynValue.NewTable(_vm.Globals));
        env.MetaTable = meta;
        env.Set("script", Wrap(ls));
        try
        {
            DynValue fn = _vm.LoadString(ls.Source, env, ls.Name.ToString());
            Spawn(fn);
        }
        catch (InterpreterException ex)
        {
            LuaLog.Print($"[{ls.Name}] {ex.DecoratedMessage ?? ex.Message}", true);
        }
    }

    // ------------------------------------------------------------------ scheduler

    private void Spawn(DynValue fn, params DynValue[] args)
    {
        if (fn == null || (fn.Type != DataType.Function && fn.Type != DataType.ClrFunction)) return;
        DynValue co = _vm.CreateCoroutine(fn);
        co.Coroutine.AutoYieldCounter = 20000; // stops `while true do end` from freezing the game
        Step(new LuaThread { Co = co }, args);
    }

    private void Step(LuaThread th, DynValue[] args)
    {
        try
        {
            DynValue r = th.Co.Coroutine.Resume(args);
            var st = th.Co.Coroutine.State;
            if (st == CoroutineState.Suspended || st == CoroutineState.ForceSuspended)
            {
                if (r.Type == DataType.Tuple && r.Tuple.Length > 0) r = r.Tuple[0];
                double w = r.Type == DataType.Number ? Math.Max(0, r.Number) : 0;
                th.Wake = _time + w;
                _threads.Add(th);
            }
        }
        catch (InterpreterException ex)
        {
            LuaLog.Print("[Lua Error] " + (ex.DecoratedMessage ?? ex.Message), true);
        }
    }

    public override void _Process(double delta)
    {
        if (_vm == null) return;
        _time += delta;

        while (_touchQueue.Count > 0)
        {
            var (part, hit) = _touchQueue.Dequeue();
            if (!IsInstanceValid(part) || !IsInstanceValid(hit)) continue;
            if (_handlers.TryGetValue(part, out var list))
                foreach (var fn in list.ToArray()) Spawn(fn, Wrap(hit));
        }

        var snapshot = _threads.ToArray();
        _threads.Clear();
        foreach (var th in snapshot)
        {
            if (th.Wake <= _time) Step(th, Array.Empty<DynValue>());
            else _threads.Add(th);
        }
    }

    // ------------------------------------------------------------------ value helpers

    private DynValue Vec(Vector3 v)
    {
        var t = new Table(_vm);
        t.Set("X", DynValue.NewNumber(v.X));
        t.Set("Y", DynValue.NewNumber(v.Y));
        t.Set("Z", DynValue.NewNumber(v.Z));
        t.MetaTable = _vecMeta;
        return DynValue.NewTable(t);
    }

    private static double N(Table t, string k) { var v = t.Get(k); return v.Type == DataType.Number ? v.Number : 0; }

    private static Vector3 ToVec(DynValue d) =>
        d.Type == DataType.Table ? new Vector3((float)N(d.Table, "X"), (float)N(d.Table, "Y"), (float)N(d.Table, "Z")) : Vector3.Zero;

    private DynValue Col(Color c)
    {
        var t = new Table(_vm);
        t.Set("R", DynValue.NewNumber(c.R));
        t.Set("G", DynValue.NewNumber(c.G));
        t.Set("B", DynValue.NewNumber(c.B));
        t.MetaTable = _colMeta;
        return DynValue.NewTable(t);
    }

    private static Color ToColor(DynValue d) =>
        d.Type == DataType.Table ? new Color((float)N(d.Table, "R"), (float)N(d.Table, "G"), (float)N(d.Table, "B")) : Colors.White;

    private static double Num(CallbackArguments a, int i) => a[i].Type == DataType.Number ? a[i].Number : 0;

    private DynValue Wrap(GodotObject o)
    {
        if (o == null || !IsInstanceValid(o)) return DynValue.Nil;
        if (!_toTable.TryGetValue(o, out var t))
        {
            t = new Table(_vm) { MetaTable = _instMeta };
            _toTable[o] = t;
            _toObj[t] = o;
        }
        return DynValue.NewTable(t);
    }

    private GodotObject ToObj(DynValue v)
    {
        if (v.Type == DataType.Table && _toObj.TryGetValue(v.Table, out var o) && IsInstanceValid(o)) return o;
        return null;
    }

    // ------------------------------------------------------------------ metatables

    private void BuildMetatables()
    {
        // ---- Vector3 ----
        _vecMeta = new Table(_vm);
        _vecMeta.Set("__add", Cb((c, a) => Vec(ToVec(a[0]) + ToVec(a[1]))));
        _vecMeta.Set("__sub", Cb((c, a) => Vec(ToVec(a[0]) - ToVec(a[1]))));
        _vecMeta.Set("__mul", Cb((c, a) =>
        {
            if (a[0].Type == DataType.Number) return Vec((float)a[0].Number * ToVec(a[1]));
            if (a[1].Type == DataType.Number) return Vec(ToVec(a[0]) * (float)a[1].Number);
            return Vec(ToVec(a[0]) * ToVec(a[1]));
        }));
        _vecMeta.Set("__div", Cb((c, a) =>
        {
            if (a[1].Type == DataType.Number) return Vec(ToVec(a[0]) / (float)a[1].Number);
            return Vec(ToVec(a[0]) / ToVec(a[1]));
        }));
        _vecMeta.Set("__unm", Cb((c, a) => Vec(-ToVec(a[0]))));
        _vecMeta.Set("__eq", Cb((c, a) => DynValue.NewBoolean(ToVec(a[0]).IsEqualApprox(ToVec(a[1])))));
        _vecMeta.Set("__tostring", Cb((c, a) => { var v = ToVec(a[0]); return DynValue.NewString($"{v.X}, {v.Y}, {v.Z}"); }));
        _vecMeta.Set("__index", Cb((c, a) =>
        {
            var v = ToVec(a[0]);
            switch (a[1].CastToString())
            {
                case "Magnitude": return DynValue.NewNumber(v.Length());
                case "Unit": return Vec(v.Normalized());
            }
            return DynValue.Nil;
        }));

        // ---- Color3 ----
        _colMeta = new Table(_vm);
        _colMeta.Set("__tostring", Cb((c, a) => { var k = ToColor(a[0]); return DynValue.NewString($"{k.R}, {k.G}, {k.B}"); }));
        _colMeta.Set("__eq", Cb((c, a) => DynValue.NewBoolean(ToColor(a[0]).IsEqualApprox(ToColor(a[1])))));

        // ---- Signals (part.Touched:Connect(fn)) ----
        _sigMeta = new Table(_vm);
        _sigMeta.Set("__index", Cb((c, a) =>
        {
            string key = a[1].CastToString();
            if (key == "Connect" || key == "connect")
                return Cb((c2, a2) =>
                {
                    if (!_signalOwner.TryGetValue(a2[0].Table, out var part)) return DynValue.Nil;
                    DynValue fn = a2[1];
                    if (fn.Type != DataType.Function && fn.Type != DataType.ClrFunction)
                        throw new ScriptRuntimeException("Connect expects a function");
                    _handlers[part].Add(fn);
                    var conn = new Table(_vm);
                    conn.Set("Disconnect", Cb((c3, a3) => { _handlers[part].Remove(fn); return DynValue.Nil; }));
                    return DynValue.NewTable(conn);
                });
            return DynValue.Nil;
        }));

        // ---- Instance proxies ----
        _instMeta = new Table(_vm);
        _instMeta.Set("__index", Cb((c, a) =>
        {
            var o = ToObj(a[0]);
            if (o == null) throw new ScriptRuntimeException("attempt to use a destroyed Instance");
            return IndexInstance(o, a[1].CastToString());
        }));
        _instMeta.Set("__newindex", Cb((c, a) =>
        {
            var o = ToObj(a[0]);
            if (o == null) throw new ScriptRuntimeException("attempt to use a destroyed Instance");
            SetProperty(o, a[1].CastToString(), a[2]);
            return DynValue.Nil;
        }));
        _instMeta.Set("__tostring", Cb((c, a) => DynValue.NewString(ToObj(a[0]) is Node n ? n.Name.ToString() : "Instance")));
    }

    private Table GetSignal(Part p)
    {
        if (_signals.TryGetValue(p, out var t)) return t;
        t = new Table(_vm) { MetaTable = _sigMeta };
        _signals[p] = t;
        _signalOwner[t] = p;
        _handlers[p] = new List<DynValue>();
        Action<Node3D> h = hit => _touchQueue.Enqueue((p, hit)); // dispatched later in _Process (safe from physics callbacks)
        p.Touched += h;
        _hooks.Add((p, h));
        return t;
    }

    // ------------------------------------------------------------------ instance get / set

    private DynValue IndexInstance(GodotObject o, string key)
    {
        var node = o as Node;
        if (node == null) return DynValue.Nil;

        switch (key)
        {
            case "Name": return DynValue.NewString(node.Name.ToString());
            case "ClassName": return DynValue.NewString(Inst.ClassName(node));
            case "Parent":
            {
                var p = node.GetParent();
                return p != null && Inst.IsInstance(p) ? Wrap(p) : DynValue.Nil;
            }
            case "Destroy":
                return Cb((c, a) => { DestroyNode(node); return DynValue.Nil; });
            case "Clone":
                return Cb((c, a) =>
                {
                    if (!Inst.IsUserInstance(node)) return DynValue.Nil;
                    return Wrap(WorldSerializer.Deserialize(WorldSerializer.Serialize(node)));
                });
            case "GetChildren":
                return Cb((c, a) =>
                {
                    var t = new Table(_vm);
                    int i = 1;
                    foreach (var ch in Inst.Children(node)) t.Set(DynValue.NewNumber(i++), Wrap(ch));
                    return DynValue.NewTable(t);
                });
            case "GetDescendants":
                return Cb((c, a) =>
                {
                    var t = new Table(_vm);
                    int i = 1;
                    foreach (var ch in Inst.Descendants(node)) t.Set(DynValue.NewNumber(i++), Wrap(ch));
                    return DynValue.NewTable(t);
                });
            case "FindFirstChild":
            case "WaitForChild":
                return Cb((c, a) => Wrap(Inst.FindByName(node, a[1].CastToString() ?? "", a[2].CastToBool())));
            case "IsA":
                return Cb((c, a) =>
                {
                    string cls = a[1].CastToString();
                    bool ok = cls == Inst.ClassName(node) || cls == "Instance" || (node is Part && cls == "BasePart");
                    return DynValue.NewBoolean(ok);
                });
            case "GetService":
                return Cb((c, a) =>
                {
                    switch (a[1].CastToString())
                    {
                        case "Workspace": return Wrap(_dm.Workspace);
                        case "Players": return Wrap(_dm.Players);
                        case "ReplicatedStorage": return Wrap(_dm.ReplicatedStorage);
                    }
                    return DynValue.Nil;
                });
        }

        if (node is DataModel)
        {
            if (key == "Workspace") return Wrap(_dm.Workspace);
            if (key == "Players") return Wrap(_dm.Players);
            if (key == "ReplicatedStorage") return Wrap(_dm.ReplicatedStorage);
        }

        if (node is Players && key == "LocalPlayer")
        {
            if (_playerTable == null)
            {
                _playerTable = new Table(_vm);
                _playerTable.Set("Name", DynValue.NewString("Player"));
                _playerTable.Set("Character", Wrap(_character));
            }
            return DynValue.NewTable(_playerTable);
        }

        if (node is Node3D n3)
        {
            if (key == "Position") return Vec(n3.GlobalPosition);
        }

        if (node is Part part)
        {
            switch (key)
            {
                case "Size": return Vec(part.Size);
                case "Rotation":
                case "Orientation": return Vec(part.Rotation);
                case "Color": return Col(part.Color);
                case "Anchored": return DynValue.NewBoolean(part.Anchored);
                case "CanCollide": return DynValue.NewBoolean(part.CanCollide);
                case "Transparency": return DynValue.NewNumber(part.Transparency);
                case "Touched": return DynValue.NewTable(GetSignal(part));
            }
        }

        if (node is LuaScript ls && key == "Disabled") return DynValue.NewBoolean(ls.Disabled);

        // fallback: child by name (workspace.Baseplate)
        return Wrap(Inst.FindByName(node, key ?? "", false));
    }

    private void SetProperty(GodotObject o, string key, DynValue val)
    {
        var node = o as Node;
        if (node == null) return;

        switch (key)
        {
            case "Name":
                if (Inst.IsUserInstance(node)) node.Name = val.CastToString() ?? node.Name.ToString();
                return;
            case "Parent":
                Reparent(node, val);
                return;
        }

        if (key == "Position" && node is Node3D n3)
        {
            n3.GlobalPosition = ToVec(val);
            if (node is RigidBody3D rb) rb.LinearVelocity = Vector3.Zero;
            if (node is CharacterBody3D cb) cb.Velocity = Vector3.Zero;
            return;
        }

        if (node is Part part)
        {
            switch (key)
            {
                case "Size": part.Size = ToVec(val); return;
                case "Rotation":
                case "Orientation": part.Rotation = ToVec(val); return;
                case "Color": part.Color = ToColor(val); return;
                case "Anchored": part.Anchored = val.CastToBool(); return;
                case "CanCollide": part.CanCollide = val.CastToBool(); return;
                case "Transparency": part.Transparency = (float)(val.CastToNumber() ?? 0); return;
            }
        }

        if (node is LuaScript ls && key == "Disabled") { ls.Disabled = val.CastToBool(); return; }

        throw new ScriptRuntimeException($"'{key}' is not a settable property of {Inst.ClassName(node)}");
    }

    private void Reparent(Node node, DynValue val)
    {
        if (Inst.IsService(node)) throw new ScriptRuntimeException("cannot reparent a service");
        Node newParent = ToObj(val) as Node;
        if (newParent != null && (newParent == node || node.IsAncestorOf(newParent)))
            throw new ScriptRuntimeException("cannot parent an Instance to itself or its descendant");

        node.GetParent()?.RemoveChild(node);
        if (newParent == null) return;
        newParent.AddChild(node, true);
        foreach (Node d in Inst.Descendants(node, true))
            if (d is Part p) p.PhysicsActive = true; // we are in play mode
    }

    private void DestroyNode(Node n)
    {
        if (Inst.IsService(n)) throw new ScriptRuntimeException("cannot Destroy a service");
        n.GetParent()?.RemoveChild(n);
        n.QueueFree();
    }

    // ------------------------------------------------------------------ globals

    private void BuildGlobals()
    {
        var G = _vm.Globals;

        // wait() is plain Lua: it yields to the scheduler above.
        _vm.DoString("function wait(t) t = t or 0.03; coroutine.yield(t); return t end");

        G.Set("spawn", Cb((c, a) => { Spawn(a[0]); return DynValue.Nil; }));
        G.Set("delay", Cb((c, a) =>
        {
            DynValue fn = a[1];
            if (fn.Type == DataType.Function)
            {
                DynValue co = _vm.CreateCoroutine(fn);
                co.Coroutine.AutoYieldCounter = 20000;
                _threads.Add(new LuaThread { Co = co, Wake = _time + Math.Max(0, Num(a, 0)) });
            }
            return DynValue.Nil;
        }));
        G.Set("tick", Cb((c, a) => DynValue.NewNumber(Time.GetUnixTimeFromSystem())));
        G.Set("time", Cb((c, a) => DynValue.NewNumber(_time)));
        G.Set("warn", Cb((c, a) =>
        {
            var parts = new List<string>();
            for (int i = 0; i < a.Count; i++) parts.Add(a[i].ToPrintString());
            LuaLog.Print("[warn] " + string.Join("\t", parts), true);
            return DynValue.Nil;
        }));

        G.Set("workspace", Wrap(_dm.Workspace));
        G.Set("game", Wrap(_dm));

        // Instance.new("Part")
        var inst = new Table(_vm);
        inst.Set("new", Cb((c, a) =>
        {
            string cls = a[0].CastToString();
            Node n = cls == null ? null : Inst.Create(cls);
            if (n == null) throw new ScriptRuntimeException($"Unable to create an Instance of type '{cls}'");
            if (n is Part p) p.Anchored = false; // Roblox default for scripted parts
            DynValue w = Wrap(n);
            if (a[1].Type == DataType.Table) Reparent(n, a[1]);
            return w;
        }));
        G.Set("Instance", DynValue.NewTable(inst));

        // Vector3
        var v3 = new Table(_vm);
        v3.Set("new", Cb((c, a) => Vec(new Vector3((float)Num(a, 0), (float)Num(a, 1), (float)Num(a, 2)))));
        v3.Set("zero", Vec(Vector3.Zero));
        v3.Set("one", Vec(Vector3.One));
        G.Set("Vector3", DynValue.NewTable(v3));

        // Color3
        var c3 = new Table(_vm);
        c3.Set("new", Cb((c, a) => Col(new Color((float)Num(a, 0), (float)Num(a, 1), (float)Num(a, 2)))));
        c3.Set("fromRGB", Cb((c, a) => Col(new Color((float)Num(a, 0) / 255f, (float)Num(a, 1) / 255f, (float)Num(a, 2) / 255f))));
        G.Set("Color3", DynValue.NewTable(c3));
    }
}
