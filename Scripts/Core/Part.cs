using Godot;
using System;

/// <summary>Roblox-style brick: RigidBody3D with BoxMesh + BoxShape3D.</summary>
public partial class Part : RigidBody3D
{
    /// <summary>Raised (from the physics callback) when another body overlaps this part during Play.</summary>
    public event Action<Node3D> Touched;

    private readonly BoxMesh _boxMesh = new BoxMesh();
    private readonly StandardMaterial3D _material = new StandardMaterial3D();
    private readonly BoxShape3D _boxShape = new BoxShape3D();
    private readonly BoxShape3D _touchShape = new BoxShape3D();
    private readonly Area3D _touchArea = new Area3D();

    private Vector3 _size = new Vector3(4, 1, 2);
    private Color _color = new Color(0.639f, 0.635f, 0.647f);
    private float _transparency = 0f;
    private bool _anchored = true;
    private bool _canCollide = true;
    private bool _physicsActive = false;

    public Part()
    {
        Name = "Part";
        TopLevel = true; // parts ignore parent transforms, so nesting never moves them
        _material.Roughness = 0.85f;
        _boxMesh.Material = _material;

        AddChild(new MeshInstance3D { Name = "Mesh", Mesh = _boxMesh });
        AddChild(new CollisionShape3D { Name = "Collision", Shape = _boxShape });

        _touchArea.Name = "TouchSensor";
        _touchArea.CollisionLayer = 0;
        _touchArea.CollisionMask = 3;
        _touchArea.Monitorable = false;
        _touchArea.Monitoring = false;
        _touchArea.AddChild(new CollisionShape3D { Shape = _touchShape });
        AddChild(_touchArea);
        _touchArea.BodyEntered += OnBodyEntered;

        FreezeMode = FreezeModeEnum.Kinematic;
        Size = _size;
        UpdateMaterial();
        UpdateFreeze();
        ApplyCollision();
    }

    // ---------------- Roblox properties ----------------

    public Vector3 Size
    {
        get => _size;
        set
        {
            _size = new Vector3(Mathf.Max(value.X, 0.05f), Mathf.Max(value.Y, 0.05f), Mathf.Max(value.Z, 0.05f));
            _boxMesh.Size = _size;
            _boxShape.Size = _size;
            _touchShape.Size = _size + Vector3.One * 0.2f;
            Mass = Mathf.Max(0.05f, _size.X * _size.Y * _size.Z * 0.1f);
        }
    }

    public Color Color
    {
        get => _color;
        set { _color = value; UpdateMaterial(); }
    }

    public float Transparency
    {
        get => _transparency;
        set { _transparency = Mathf.Clamp(value, 0f, 1f); UpdateMaterial(); }
    }

    public bool Anchored
    {
        get => _anchored;
        set { _anchored = value; UpdateFreeze(); }
    }

    public bool CanCollide
    {
        get => _canCollide;
        set { _canCollide = value; ApplyCollision(); }
    }

    /// <summary>Euler rotation in degrees (Roblox "Rotation"/"Orientation").</summary>
    public new Vector3 Rotation
    {
        get => RotationDegrees;
        set => RotationDegrees = value;
    }

    /// <summary>False in Studio edit mode (everything frozen). True while playing.</summary>
    public bool PhysicsActive
    {
        get => _physicsActive;
        set { _physicsActive = value; UpdateFreeze(); ApplyCollision(); }
    }

    // ---------------- internals ----------------

    public override void _EnterTree()
    {
        ApplyCollision();
        Visible = Inst.IsInWorkspace(this); // parts in ReplicatedStorage etc. are hidden
    }

    private void UpdateMaterial()
    {
        _material.AlbedoColor = new Color(_color.R, _color.G, _color.B, 1f - _transparency);
        _material.Transparency = _transparency > 0.001f
            ? BaseMaterial3D.TransparencyEnum.Alpha
            : BaseMaterial3D.TransparencyEnum.Disabled;
    }

    private void UpdateFreeze()
    {
        bool freeze = _anchored || !_physicsActive;
        if (freeze)
        {
            LinearVelocity = Vector3.Zero;
            AngularVelocity = Vector3.Zero;
        }
        Freeze = freeze;
    }

    private void ApplyCollision()
    {
        if (!Inst.IsInWorkspace(this))
        {
            CollisionLayer = 0;
            CollisionMask = 0;
            _touchArea.Monitoring = false;
            return;
        }
        CollisionLayer = _canCollide ? 1u : 2u;
        CollisionMask = _canCollide ? 1u : 0u;
        _touchArea.Monitoring = _physicsActive;
    }

    private void OnBodyEntered(Node3D body)
    {
        if (body == this || !_physicsActive) return;
        Touched?.Invoke(body);
    }
}
