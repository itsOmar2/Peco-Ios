using Godot;

/// <summary>Root of everything ("game"): Workspace, Players, ReplicatedStorage.</summary>
public partial class DataModel : Node
{
    public Workspace Workspace { get; private set; }
    public Players Players { get; private set; }
    public ReplicatedStorage ReplicatedStorage { get; private set; }
    public string WorldName = "Untitled";

    public DataModel()
    {
        Name = "Game";
        Workspace = new Workspace();
        Players = new Players();
        ReplicatedStorage = new ReplicatedStorage();
        AddChild(Workspace);
        AddChild(Players);
        AddChild(ReplicatedStorage);
    }
}
