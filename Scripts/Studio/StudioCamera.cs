using Godot;

/// <summary>Free-look Studio camera: RMB-drag look, WASD move, Q/E down/up, Shift fast, wheel dolly, F focus.</summary>
public partial class StudioCamera : Camera3D
{
    private bool _enabled = true;
    private bool _looking;
    private float _yaw, _pitch;

    public bool Enabled
    {
        get => _enabled;
        set
        {
            _enabled = value;
            if (!value && _looking) { _looking = false; Input.MouseMode = Input.MouseModeEnum.Visible; }
        }
    }

    public Vector3 Forward => -GlobalTransform.Basis.Z;

    public StudioCamera()
    {
        Name = "StudioCamera";
        Far = 4000f;
        Near = 0.1f;
        Fov = 70f;
    }

    public void SetView(Vector3 pos, Vector3 target)
    {
        GlobalPosition = pos;
        LookAt(target, Vector3.Up);
        _yaw = Rotation.Y;
        _pitch = Rotation.X;
    }

    public void FocusOn(Part p)
    {
        float dist = Mathf.Max(p.Size.Length() * 1.2f, 6f);
        GlobalPosition = p.GlobalPosition - Forward * dist;
    }

    public override void _UnhandledInput(InputEvent e)
    {
        if (!_enabled) return;
        if (e is InputEventMouseButton mb && mb.Pressed)
        {
            if (mb.ButtonIndex == MouseButton.Right)
            {
                _looking = true;
                Input.MouseMode = Input.MouseModeEnum.Captured;
            }
            else if (mb.ButtonIndex == MouseButton.WheelUp) GlobalPosition += Forward * (Input.IsKeyPressed(Key.Shift) ? 12f : 4f);
            else if (mb.ButtonIndex == MouseButton.WheelDown) GlobalPosition -= Forward * (Input.IsKeyPressed(Key.Shift) ? 12f : 4f);
        }
    }

    public override void _Input(InputEvent e)
    {
        if (!_looking) return;
        if (e is InputEventMouseMotion mm)
        {
            _yaw -= mm.Relative.X * 0.003f;
            _pitch = Mathf.Clamp(_pitch - mm.Relative.Y * 0.003f, -1.55f, 1.55f);
            Rotation = new Vector3(_pitch, _yaw, 0);
        }
        else if (e is InputEventMouseButton mb && mb.ButtonIndex == MouseButton.Right && !mb.Pressed)
        {
            _looking = false;
            Input.MouseMode = Input.MouseModeEnum.Visible;
        }
    }

    private bool TypingInTextField()
    {
        var f = GetViewport().GuiGetFocusOwner();
        return f is LineEdit || f is TextEdit;
    }

    public override void _Process(double delta)
    {
        if (!_enabled) return;
        // Fly with WASD / arrows any time (no need to hold right-click), unless you are typing in a text box
        // or using a Ctrl shortcut. Physical keys => works with ANY keyboard layout (Arabic, AZERTY, ...).
        if (!_looking && TypingInTextField()) return;
        if (Input.IsKeyPressed(Key.Ctrl) || Input.IsKeyPressed(Key.Meta)) return;

        Basis b = GlobalTransform.Basis;
        Vector3 dir = Vector3.Zero;
        if (Input.IsPhysicalKeyPressed(Key.W) || Input.IsPhysicalKeyPressed(Key.Up)) dir += -b.Z;
        if (Input.IsPhysicalKeyPressed(Key.S) || Input.IsPhysicalKeyPressed(Key.Down)) dir += b.Z;
        if (Input.IsPhysicalKeyPressed(Key.D) || Input.IsPhysicalKeyPressed(Key.Right)) dir += b.X;
        if (Input.IsPhysicalKeyPressed(Key.A) || Input.IsPhysicalKeyPressed(Key.Left)) dir += -b.X;
        if (Input.IsPhysicalKeyPressed(Key.E)) dir += Vector3.Up;
        if (Input.IsPhysicalKeyPressed(Key.Q)) dir += Vector3.Down;
        if (dir == Vector3.Zero) return;
        float speed = 24f * (Input.IsKeyPressed(Key.Shift) ? 3f : 1f);
        GlobalPosition += dir.Normalized() * speed * (float)delta;
    }
}
