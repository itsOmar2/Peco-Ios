using Godot;

/// <summary>Another online player: smoothed position + the same blocky avatar + a name tag.</summary>
public partial class RemotePlayer : Node3D
{
    public long PeerId;
    public string UserName = "";

    private readonly AvatarRig _rig = new AvatarRig { Name = "Visual" };
    private readonly Label3D _tag = new Label3D
    {
        Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
        NoDepthTest = true, FontSize = 56, PixelSize = 0.012f, OutlineSize = 14
    };
    private Vector3 _targetPos;
    private float _targetYaw, _speed, _vy;
    private bool _air, _first = true;

    public RemotePlayer()
    {
        AddChild(_rig);
        AddChild(_tag);
    }

    public void Setup(long id, string name, AvatarData a)
    {
        PeerId = id;
        UserName = name;
        Name = "Remote_" + name;
        _rig.Build(a);
        _tag.Text = name;
        _tag.Position = new Vector3(0, _rig.TotalHeight / 2f + 1.4f, 0);
    }

    public void SetState(Vector3 pos, float yaw, float speed, bool air, float vy)
    {
        _targetPos = pos; _targetYaw = yaw; _speed = speed; _air = air; _vy = vy;
        if (_first) { GlobalPosition = pos; _first = false; }
    }

    public override void _Process(double delta)
    {
        float dt = (float)delta;
        GlobalPosition = GlobalPosition.Lerp(_targetPos, 1f - Mathf.Exp(-14f * dt));
        _rig.Rotation = new Vector3(0, Mathf.LerpAngle(_rig.Rotation.Y, _targetYaw, 1f - Mathf.Exp(-14f * dt)), 0);
        _rig.Animate(dt, _speed, _air, _vy);
    }
}
