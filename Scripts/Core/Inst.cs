using Godot;
using System.Collections.Generic;

/// <summary>Helpers for the Roblox-style "Instance" hierarchy (Part / Folder / Script / services).</summary>
public static class Inst
{
    public static bool IsInstance(Node n) =>
        n is Part || n is Folder || n is LuaScript || n is Workspace || n is Players || n is ReplicatedStorage || n is DataModel;

    public static bool IsUserInstance(Node n) => n is Part || n is Folder || n is LuaScript;

    public static bool IsService(Node n) => n is Workspace || n is Players || n is ReplicatedStorage || n is DataModel;

    public static string ClassName(Node n)
    {
        if (n is Part) return "Part";
        if (n is Folder) return "Folder";
        if (n is LuaScript) return "Script";
        if (n is Workspace) return "Workspace";
        if (n is Players) return "Players";
        if (n is ReplicatedStorage) return "ReplicatedStorage";
        if (n is DataModel) return "DataModel";
        return n.GetClass();
    }

    public static Node Create(string className)
    {
        if (className == "Part") return new Part();
        if (className == "Folder") return new Folder();
        if (className == "Script" || className == "LuaScript") return new LuaScript();
        return null;
    }

    public static List<Node> Children(Node parent)
    {
        var list = new List<Node>();
        foreach (Node c in parent.GetChildren())
            if (IsInstance(c)) list.Add(c);
        return list;
    }

    public static List<Node> Descendants(Node root, bool includeSelf = false)
    {
        var list = new List<Node>();
        if (includeSelf) list.Add(root);
        Walk(root, list);
        return list;
    }

    private static void Walk(Node n, List<Node> acc)
    {
        foreach (Node c in n.GetChildren())
        {
            if (!IsInstance(c)) continue;
            acc.Add(c);
            Walk(c, acc);
        }
    }

    public static Node FindByName(Node parent, string name, bool recursive)
    {
        foreach (Node c in Children(parent))
        {
            if (c.Name.ToString() == name) return c;
            if (recursive)
            {
                var r = FindByName(c, name, true);
                if (r != null) return r;
            }
        }
        return null;
    }

    public static bool IsInWorkspace(Node n)
    {
        Node p = n.GetParent();
        while (p != null)
        {
            if (p is Workspace) return true;
            p = p.GetParent();
        }
        return false;
    }
}
