using Godot;

/// <summary>Rotating 3D preview of an avatar in its own little world.</summary>
public partial class AvatarPreview : SubViewportContainer
{
    private readonly AvatarRig _rig = new AvatarRig();
    private readonly Camera3D _cam = new Camera3D { Fov = 35f };
    private readonly SubViewport _vp = new SubViewport
    {
        OwnWorld3D = true, TransparentBg = true,
        RenderTargetUpdateMode = SubViewport.UpdateMode.Always, Msaa3D = Viewport.Msaa.Msaa4X
    };
    public float SpinSpeed = 0.7f;

    public AvatarPreview()
    {
        Stretch = true;
        CustomMinimumSize = new Vector2(320, 360);
        SizeFlagsHorizontal = SizeFlags.ExpandFill;
        SizeFlagsVertical = SizeFlags.ExpandFill;
        AddChild(_vp);
        _vp.AddChild(_rig);
        _vp.AddChild(_cam);
        _vp.AddChild(new DirectionalLight3D { RotationDegrees = new Vector3(-35, 30, 0), LightEnergy = 1.3f });
        _vp.AddChild(new DirectionalLight3D { RotationDegrees = new Vector3(-20, 200, 0), LightEnergy = 0.6f });
        _vp.AddChild(new OmniLight3D { Position = new Vector3(0, 4, 8), OmniRange = 40, LightEnergy = 0.5f });
    }

    public void SetAvatar(AvatarData a)
    {
        _rig.Build(a);
        float h = _rig.TotalHeight;
        _cam.Position = new Vector3(0, 0.08f * h, h * 2.1f + 3f);
        _cam.LookAt(Vector3.Zero, Vector3.Up);
    }

    public override void _Process(double delta)
    {
        if (!IsVisibleInTree()) return;
        _rig.RotateY((float)delta * SpinSpeed);
        _rig.Animate((float)delta, 0f, false, 0f);
    }
}
