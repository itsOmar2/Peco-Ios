using Godot;

/// <summary>Roblox "Script" instance. Lua source is executed in Play mode when inside Workspace.</summary>
public partial class LuaScript : Node
{
    public string Source = "print(\"Hello world!\")\n";
    public bool Disabled = false;

    public LuaScript() { Name = "Script"; }
}
