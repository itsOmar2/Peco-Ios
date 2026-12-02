using Godot;

/// <summary>Roblox-style 3rd-person orbit camera: RMB-drag to orbit, wheel to zoom, optional shift-lock.</summary>
public partial class PlayerCamera : Node3D
{
    public Node3D Target;
    public float Yaw = 0f;
    public float Pitch = -0.2f;
    public float Distance = 14f;
    public bool ShiftLock = false;
    public bool InputEnabled { get; private set; } = true;

    private readonly SpringArm3D _arm = new SpringArm3D();
    private readonly Camera3D _cam = new Camera3D();
    private bool _rmb;
    private float _shoulder;

    public Basis YawBasis => new Basis(Vector3.Up, Yaw);

    public PlayerCamera()
    {
        Name = "PlayerCamera";
        TopLevel = true;
        _cam.Far = 3000f;
        _cam.Fov = 70f;
        _arm.CollisionMask = 1;
        _arm.Margin = 0.3f;
        _arm.SpringLength = Distance;
        _arm.AddChild(_cam);
        AddChild(_arm);
    }

    public void Activate() => _cam.MakeCurrent();

    /// <summary>Touch / gamepad look.</summary>
    public void AddLook(Vector2 d)
    {
        if (!InputEnabled) return;
        Yaw -= d.X * 0.006f;
        Pitch = Mathf.Clamp(Pitch - d.Y * 0.006f, -1.3f, 1.0f);
    }

    public void Exclude(CollisionObject3D o) => _arm.AddExcludedObject(o.GetRid());

    public void SetInputEnabled(bool enabled)
    {
        InputEnabled = enabled;
        if (!enabled) _rmb = false;
        RefreshMouse();
    }

    public void RefreshMouse()
    {
        Input.MouseMode = (InputEnabled && (_rmb || ShiftLock)) ? Input.MouseModeEnum.Captured : Input.MouseModeEnum.Visible;
    }

    public override void _Input(InputEvent e)
    {
        if (e is InputEventMouseButton mb && mb.ButtonIndex == MouseButton.Right && !mb.Pressed && _rmb)
        {
            _rmb = false;
            RefreshMouse();
        }
    }

    public override void _UnhandledInput(InputEvent e)
    {
        if (!InputEnabled) return;
        if (e is InputEventMouseButton mb)
        {
            if (mb.ButtonIndex == MouseButton.Right && mb.Pressed) { _rmb = true; RefreshMouse(); }
            else if (mb.Pressed && mb.ButtonIndex == MouseButton.WheelUp) Distance = Mathf.Max(0.5f, Distance * 0.9f);
            else if (mb.Pressed && mb.ButtonIndex == MouseButton.WheelDown) Distance = Mathf.Min(80f, Distance * 1.1f);
        }
        else if (e is InputEventMouseMotion mm && (_rmb || ShiftLock))
        {
            Yaw -= mm.Relative.X * 0.0035f;
            Pitch = Mathf.Clamp(Pitch - mm.Relative.Y * 0.0035f, -1.3f, 1.0f);
        }
    }

    public override void _Process(double delta)
    {
        if (Target == null || !IsInstanceValid(Target)) return;
        if (InputEnabled)
        {
            float dt = (float)delta;
            Vector2 r = PlayerInput.PadStick(JoyAxis.RightX, JoyAxis.RightY);
            Yaw -= r.X * 3.0f * dt;
            Pitch = Mathf.Clamp(Pitch - r.Y * 2.2f * dt, -1.3f, 1.0f);
            float zoom = PlayerInput.PadTrigger(JoyAxis.TriggerRight) - PlayerInput.PadTrigger(JoyAxis.TriggerLeft);
            if (zoom != 0f) Distance = Mathf.Clamp(Distance + zoom * 30f * dt, 0.5f, 80f);
        }
        float want = ShiftLock ? 1.75f : 0f;
        _shoulder = Mathf.Lerp(_shoulder, want, 1f - Mathf.Exp(-12f * (float)delta));
        GlobalPosition = Target.GlobalPosition + Vector3.Up * 1.5f + YawBasis.X * _shoulder;
        Rotation = new Vector3(0, Yaw, 0);
        _arm.Rotation = new Vector3(Pitch, 0, 0);
        _arm.SpringLength = Distance;
        if (Target is RobloxCharacter rc) rc.SetBodyVisible(Distance > 1.5f);
    }
}
