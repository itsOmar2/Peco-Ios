using Godot;
using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization;

public class NodeData
{
    public string ClassName { get; set; }
    public string Name { get; set; }
    public float[] Position { get; set; }
    public float[] Rotation { get; set; }
    public float[] Size { get; set; }
    public float[] Color { get; set; }
    public bool Anchored { get; set; } = true;
    public bool CanCollide { get; set; } = true;
    public float Transparency { get; set; }
    public string Source { get; set; }
    public List<NodeData> Children { get; set; } = new List<NodeData>();
}

public class WorldFile
{
    public int Version { get; set; } = 1;
    public string Name { get; set; }
    public NodeData DataModel { get; set; }
}

/// <summary>JSON save/load of the whole DataModel tree + in-memory snapshots used by Play/Stop.</summary>
public static class WorldSerializer
{
    public const string WorldsDir = "user://worlds";

    private static readonly JsonSerializerOptions Opts = new JsonSerializerOptions
    {
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        PropertyNameCaseInsensitive = true
    };

    // ---------- node <-> data ----------

    private static float[] V(Vector3 v) => new[] { v.X, v.Y, v.Z };
    private static Vector3 V3(float[] a) => a != null && a.Length >= 3 ? new Vector3(a[0], a[1], a[2]) : Vector3.Zero;

    public static NodeData Serialize(Node n)
    {
        var d = new NodeData { ClassName = Inst.ClassName(n), Name = n.Name.ToString() };
        if (n is Part p)
        {
            d.Position = V(p.Position);
            d.Rotation = V(p.Rotation);
            d.Size = V(p.Size);
            d.Color = new[] { p.Color.R, p.Color.G, p.Color.B, p.Color.A };
            d.Anchored = p.Anchored;
            d.CanCollide = p.CanCollide;
            d.Transparency = p.Transparency;
        }
        else if (n is LuaScript s)
        {
            d.Source = s.Source;
        }
        foreach (Node c in Inst.Children(n))
            d.Children.Add(Serialize(c));
        return d;
    }

    public static Node Deserialize(NodeData d)
    {
        Node node = Inst.Create(d.ClassName) ?? new Folder();
        if (!string.IsNullOrEmpty(d.Name)) node.Name = d.Name;

        if (node is Part p)
        {
            if (d.Size != null) p.Size = V3(d.Size);
            if (d.Position != null) p.Position = V3(d.Position);
            if (d.Rotation != null) p.Rotation = V3(d.Rotation);
            if (d.Color != null && d.Color.Length >= 3)
                p.Color = new Color(d.Color[0], d.Color[1], d.Color[2], d.Color.Length > 3 ? d.Color[3] : 1f);
            p.Anchored = d.Anchored;
            p.CanCollide = d.CanCollide;
            p.Transparency = d.Transparency;
        }
        else if (node is LuaScript s)
        {
            s.Source = d.Source ?? "";
        }

        if (d.Children != null)
            foreach (var c in d.Children)
                node.AddChild(Deserialize(c), true);
        return node;
    }

    public static void ClearInstances(Node parent)
    {
        foreach (Node c in parent.GetChildren())
        {
            if (!Inst.IsInstance(c)) continue;
            parent.RemoveChild(c);
            c.QueueFree();
        }
    }

    public static void LoadChildren(Node parent, List<NodeData> kids)
    {
        if (kids == null) return;
        foreach (var k in kids) parent.AddChild(Deserialize(k), true);
    }

    /// <summary>Replace all user instances under parent with those in the snapshot.</summary>
    public static void RestoreChildren(Node parent, NodeData snapshot)
    {
        ClearInstances(parent);
        LoadChildren(parent, snapshot.Children);
    }

    public static void ApplyDataModel(DataModel dm, NodeData root)
    {
        foreach (var c in root.Children)
        {
            Node target = null;
            if (c.ClassName == "Workspace") target = dm.Workspace;
            else if (c.ClassName == "Players") target = dm.Players;
            else if (c.ClassName == "ReplicatedStorage") target = dm.ReplicatedStorage;
            if (target == null) continue;
            ClearInstances(target);
            LoadChildren(target, c.Children);
        }
    }

    // ---------- files ----------

    private static string Sanitize(string name)
    {
        if (string.IsNullOrWhiteSpace(name)) return "Untitled";
        foreach (char ch in "\\/:*?\"<>|") name = name.Replace(ch, '_');
        return name.Trim();
    }

    public static string PathFor(string name) => $"{WorldsDir}/{Sanitize(name)}.json";

    public static bool SaveWorld(DataModel dm, string name)
    {
        try
        {
            DirAccess.MakeDirRecursiveAbsolute(WorldsDir);
            var wf = new WorldFile { Name = name, DataModel = Serialize(dm) };
            string json = JsonSerializer.Serialize(wf, Opts);
            using var f = FileAccess.Open(PathFor(name), FileAccess.ModeFlags.Write);
            if (f == null) return false;
            f.StoreString(json);
            return true;
        }
        catch (Exception e)
        {
            GD.PrintErr("SaveWorld failed: " + e.Message);
            return false;
        }
    }

    public static bool LoadWorld(DataModel dm, string name)
    {
        try
        {
            string path = PathFor(name);
            if (!FileAccess.FileExists(path)) return false;
            var wf = JsonSerializer.Deserialize<WorldFile>(FileAccess.GetFileAsString(path), Opts);
            if (wf?.DataModel == null) return false;
            ApplyDataModel(dm, wf.DataModel);
            dm.WorldName = name;
            return true;
        }
        catch (Exception e)
        {
            GD.PrintErr("LoadWorld failed: " + e.Message);
            return false;
        }
    }

    public static List<string> ListWorlds()
    {
        DirAccess.MakeDirRecursiveAbsolute(WorldsDir);
        var list = new List<string>();
        foreach (string f in DirAccess.GetFilesAt(WorldsDir))
            if (f.EndsWith(".json")) list.Add(f.Substring(0, f.Length - 5));
        list.Sort(StringComparer.OrdinalIgnoreCase);
        return list;
    }

    public static string ToJson(DataModel dm, string name) =>
        JsonSerializer.Serialize(new WorldFile { Name = name, DataModel = Serialize(dm) }, Opts);

    public static bool LoadJson(DataModel dm, string json)
    {
        try
        {
            var wf = JsonSerializer.Deserialize<WorldFile>(json, Opts);
            if (wf?.DataModel == null) return false;
            ApplyDataModel(dm, wf.DataModel);
            if (!string.IsNullOrEmpty(wf.Name)) dm.WorldName = wf.Name;
            return true;
        }
        catch (Exception e) { GD.PrintErr("LoadJson failed: " + e.Message); return false; }
    }

    public static string ReadWorldJson(string name)
    {
        string path = PathFor(name);
        return FileAccess.FileExists(path) ? FileAccess.GetFileAsString(path) : null;
    }

    // ---------- sample content ----------

    public static void PopulateBaseplate(DataModel dm)
    {
        var ws = dm.Workspace;
        ws.AddChild(new Part { Name = "Baseplate", Size = new Vector3(512, 1, 512), Position = new Vector3(0, -0.5f, 0), Color = new Color(0.39f, 0.37f, 0.38f) }, true);
        ws.AddChild(new Part { Name = "SpawnLocation", Size = new Vector3(6, 1, 6), Position = new Vector3(0, 0.5f, 0), Color = new Color(0.2f, 0.55f, 0.9f) }, true);

        // physics demo: stack of unanchored crates
        for (int i = 0; i < 5; i++)
            ws.AddChild(new Part { Name = "Crate", Size = new Vector3(3, 3, 3), Position = new Vector3(-14, 1.5f + 3f * i, -6), Color = new Color(0.85f, 0.55f, 0.15f), Anchored = false }, true);

        var scenery = new Folder { Name = "Stairs" };
        ws.AddChild(scenery, true);
        for (int i = 0; i < 6; i++)
            scenery.AddChild(new Part { Name = "Step" + (i + 1), Size = new Vector3(10, 1, 4), Position = new Vector3(14, 0.5f + i, -4 - i * 4), Color = new Color(0.4f + i * 0.08f, 0.7f, 0.4f) }, true);

        var script = new LuaScript { Name = "DemoScript" };
        script.Source =
@"-- Demo: create a part, react to Touched, loop with wait()
local pad = Instance.new(""Part"")
pad.Name = ""TouchPad""
pad.Size = Vector3.new(6, 1, 6)
pad.Position = Vector3.new(0, 0.5, 14)
pad.Color = Color3.fromRGB(255, 80, 80)
pad.Anchored = true
pad.Parent = workspace

pad.Touched:Connect(function(hit)
    print(""TouchPad touched by"", hit.Name)
    pad.Color = Color3.fromRGB(80, 255, 120)
    wait(1)
    pad.Color = Color3.fromRGB(255, 80, 80)
end)

local t = 0
while true do
    wait(0.1)
    t = t + 0.1
    pad.Transparency = (math.sin(t) + 1) / 4
end
";
        ws.AddChild(script, true);
    }

    public static void EnsureSampleWorld()
    {
        if (ListWorlds().Count > 0) return;
        var dm = new DataModel { WorldName = "Baseplate" };
        PopulateBaseplate(dm);
        SaveWorld(dm, "Baseplate");
        dm.Free();
    }
}
