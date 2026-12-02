using Godot;

/// <summary>Playable character (CharacterBody3D) using AvatarRig for visuals.</summary>
public partial class RobloxCharacter : CharacterBody3D
{
    public const float WalkSpeed = 16f;
    public const float JumpPower = 55f;

    public PlayerCamera Cam;
    public bool ControlEnabled = true;
    public bool ShiftLock = false;
    public Vector3 SpawnPoint = new Vector3(0, 6, 0);

    public float HSpeed { get; private set; }
    public bool Airborne { get; private set; }
    public float FacingYaw => _rig.Rotation.Y;
    public float Height => _cap.Height;

    private readonly AvatarRig _rig = new AvatarRig { Name = "Visual" };
    private readonly Label3D _tag = new Label3D
    {
        Billboard = BaseMaterial3D.BillboardModeEnum.Enabled, NoDepthTest = true,
        FontSize = 56, PixelSize = 0.012f, OutlineSize = 14, Visible = false
    };
    private readonly CapsuleShape3D _cap = new CapsuleShape3D { Radius = 0.9f, Height = 5f };
    private float _gravity;
    private float _airTime;
    private float _jumpCooldown;

    public RobloxCharacter()
    {
        Name = "Character";
        CollisionLayer = 1;
        CollisionMask = 1;
        FloorSnapLength = 0.6f;
        AddChild(new CollisionShape3D { Shape = _cap });
        AddChild(_rig);
        AddChild(_tag);
        _gravity = ProjectSettings.GetSetting("physics/3d/default_gravity").AsSingle();
        ApplyAvatar(new AvatarData());
    }

    public void ApplyAvatar(AvatarData a)
    {
        _rig.Build(a);
        _tag.Position = new Vector3(0, _rig.TotalHeight / 2f + 1.4f, 0);
        _cap.Height = Mathf.Max(_rig.TotalHeight, 2.4f);
        _cap.Radius = Mathf.Min(Mathf.Clamp(0.9f * a.Width, 0.5f, 1.4f), _cap.Height / 2f - 0.05f);
    }

    public void SetBodyVisible(bool v) { _rig.Visible = v; _tag.Visible = v && _tag.Text != ""; }

    public void SetNameTag(string name)
    {
        _tag.Text = name ?? "";
        _tag.Visible = !string.IsNullOrEmpty(name);
    }

    public void Respawn()
    {
        GlobalPosition = SpawnPoint;
        Velocity = Vector3.Zero;
    }

    public override void _PhysicsProcess(double delta)
    {
        float dt = (float)delta;
        Vector3 vel = Velocity;
        bool onFloor = IsOnFloor();

        _airTime = onFloor ? 0f : _airTime + dt;
        _jumpCooldown = Mathf.Max(0f, _jumpCooldown - dt);
        if (!onFloor) vel.Y -= _gravity * dt;

        // ---- input (keyboard + touch) ----
        Vector2 input = Vector2.Zero;
        bool jump = false;
        if (ControlEnabled)
        {
            if (Input.IsPhysicalKeyPressed(Key.W) || Input.IsPhysicalKeyPressed(Key.Up)) input.Y += 1;
            if (Input.IsPhysicalKeyPressed(Key.S) || Input.IsPhysicalKeyPressed(Key.Down)) input.Y -= 1;
            if (Input.IsPhysicalKeyPressed(Key.D) || Input.IsPhysicalKeyPressed(Key.Right)) input.X += 1;
            if (Input.IsPhysicalKeyPressed(Key.A) || Input.IsPhysicalKeyPressed(Key.Left)) input.X -= 1;
            input += PlayerInput.TouchMove;
            Vector2 pad = PlayerInput.PadStick(JoyAxis.LeftX, JoyAxis.LeftY);
            input += new Vector2(pad.X, -pad.Y);
            if (input.Length() > 1f) input = input.Normalized();
            jump = Input.IsPhysicalKeyPressed(Key.Space) || PlayerInput.TouchJump || PlayerInput.PadButton(JoyButton.A);
        }

        Basis camBasis = Cam != null ? Cam.YawBasis : Basis.Identity;
        Vector3 fwd = -camBasis.Z; fwd.Y = 0; fwd = fwd.Normalized();
        Vector3 right = camBasis.X; right.Y = 0; right = right.Normalized();
        Vector3 dir = fwd * input.Y + right * input.X;

        vel.X = dir.X * WalkSpeed;
        vel.Z = dir.Z * WalkSpeed;

        // coyote time: you can still jump for a moment after walking off a ledge
        bool grounded = onFloor || _airTime < 0.1f;
        if (jump && grounded && _jumpCooldown <= 0f)
        {
            vel.Y = JumpPower;
            _jumpCooldown = 0.25f;
            _airTime = 1f;
        }

        Velocity = vel;
        MoveAndSlide();

        for (int i = 0; i < GetSlideCollisionCount(); i++)
        {
            var col = GetSlideCollision(i);
            if (col.GetCollider() is RigidBody3D rb && !rb.Freeze)
                rb.ApplyCentralImpulse(-col.GetNormal() * 12f);
        }

        // ---- facing ----
        float targetYaw = _rig.Rotation.Y;
        if (ShiftLock && Cam != null) targetYaw = Mathf.Atan2(-fwd.X, -fwd.Z);
        else if (dir.LengthSquared() > 0.001f) targetYaw = Mathf.Atan2(-dir.X, -dir.Z);
        _rig.Rotation = new Vector3(0, Mathf.LerpAngle(_rig.Rotation.Y, targetYaw, 1f - Mathf.Exp(-15f * dt)), 0);

        // ---- animation ----
        HSpeed = new Vector2(Velocity.X, Velocity.Z).Length();
        Airborne = _airTime > 0.12f;
        _rig.Animate(dt, HSpeed, Airborne, Velocity.Y);

        if (GlobalPosition.Y < -250f) Respawn();
    }
}
