using Godot;

/// <summary>
/// Interactive transform gizmo (X=red, Y=green, Z=blue). Picking and dragging are done with
/// ray/line math (no physics), so it works regardless of collision settings.
///   Move   : arrows along world axes
///   Scale  : cube handles along the part's local axes (+face grows, opposite face stays)
///   Rotate : rings around the part's local axes (snaps to RotateSnapDeg)
/// </summary>
public partial class Gizmo : Node3D
{
    public Part Target;
    public Camera3D Cam;
    public bool Active;
    public float MoveSnap = 0.5f, ScaleSnap = 0.5f, RotateSnapDeg = 15f;
    public StudioTool Tool { get; private set; } = StudioTool.Move;

    private static readonly Color[] AxisColors =
    {
        new Color(0.95f, 0.25f, 0.25f), new Color(0.3f, 0.9f, 0.3f), new Color(0.3f, 0.5f, 1f)
    };

    private bool _dragging;
    private int _axis;
    private float _gScale = 1f;
    private Vector3 _startPos, _startSize, _dragDir, _dragOrigin;
    private Basis _startBasis;
    private float _startParam, _startAngle;

    public Gizmo()
    {
        Name = "Gizmo";
        TopLevel = true;
        Visible = false;
        BuildVisuals();
    }

    public void SetTool(StudioTool t)
    {
        if (t == Tool || t == StudioTool.Select) return;
        Tool = t;
        BuildVisuals();
    }

    private void BuildVisuals()
    {
        foreach (Node c in GetChildren()) { RemoveChild(c); c.QueueFree(); }
        for (int i = 0; i < 3; i++)
        {
            var mat = new StandardMaterial3D
            {
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                AlbedoColor = AxisColors[i],
                NoDepthTest = true,
                RenderPriority = 10
            };
            Vector3 dir = i == 0 ? Vector3.Right : i == 1 ? Vector3.Up : Vector3.Back;
            Vector3 rotArrow = i == 0 ? new Vector3(0, 0, -90) : i == 1 ? Vector3.Zero : new Vector3(90, 0, 0);

            if (Tool == StudioTool.Rotate)
            {
                Vector3 rotRing = i == 0 ? new Vector3(0, 0, 90) : i == 1 ? Vector3.Zero : new Vector3(90, 0, 0);
                AddChild(new MeshInstance3D
                {
                    Mesh = new TorusMesh { InnerRadius = 0.97f, OuterRadius = 1.03f, Rings = 48, RingSegments = 8 },
                    MaterialOverride = mat,
                    RotationDegrees = rotRing
                });
            }
            else
            {
                AddChild(new MeshInstance3D
                {
                    Mesh = new CylinderMesh { TopRadius = 0.025f, BottomRadius = 0.025f, Height = 1f, RadialSegments = 8 },
                    MaterialOverride = mat,
                    Position = dir * 0.5f,
                    RotationDegrees = rotArrow
                });
                if (Tool == StudioTool.Move)
                    AddChild(new MeshInstance3D
                    {
                        Mesh = new CylinderMesh { TopRadius = 0f, BottomRadius = 0.1f, Height = 0.3f, RadialSegments = 12 },
                        MaterialOverride = mat,
                        Position = dir * 1.15f,
                        RotationDegrees = rotArrow
                    });
                else
                    AddChild(new MeshInstance3D
                    {
                        Mesh = new BoxMesh { Size = Vector3.One * 0.18f },
                        MaterialOverride = mat,
                        Position = dir * 1.1f
                    });
            }
        }
    }

    private Basis GizmoBasis()
    {
        if (Tool == StudioTool.Move || Target == null) return Basis.Identity;
        return Target.GlobalTransform.Basis.Orthonormalized();
    }

    private static Vector3 AxisOf(Basis b, int i) => (i == 0 ? b.X : i == 1 ? b.Y : b.Z).Normalized();

    public override void _Process(double delta)
    {
        bool valid = Active && Target != null && IsInstanceValid(Target) && Target.IsInsideTree() && Cam != null;
        Visible = valid;
        if (!valid) return;
        Vector3 origin = Target.GlobalPosition;
        _gScale = Mathf.Max((origin - Cam.GlobalPosition).Length() * 0.14f, 0.5f);
        GlobalTransform = new Transform3D(GizmoBasis().Scaled(Vector3.One * _gScale), origin);
    }

    // ---- math ----

    /// parameter s along line (p0 + d*s) at the point closest to the ray (ro + rd*t)
    private static float LineParam(Vector3 ro, Vector3 rd, Vector3 p0, Vector3 d)
    {
        Vector3 w0 = p0 - ro;
        float b = d.Dot(rd), dd = d.Dot(w0), e = rd.Dot(w0);
        float denom = 1f - b * b;
        if (Mathf.Abs(denom) < 1e-6f) return 0f;
        return (b * e - dd) / denom;
    }

    private float AngleOnPlane(Vector3 ro, Vector3 rd)
    {
        Vector3 n = _dragDir;
        float den = n.Dot(rd);
        if (Mathf.Abs(den) < 1e-4f) return _startAngle;
        float t = (_dragOrigin - ro).Dot(n) / den;
        Vector3 h = ro + rd * t - _dragOrigin;
        Vector3 u = Mathf.Abs(n.Y) < 0.9f ? n.Cross(Vector3.Up).Normalized() : n.Cross(Vector3.Right).Normalized();
        Vector3 v = n.Cross(u);
        return Mathf.Atan2(h.Dot(v), h.Dot(u));
    }

    private static float Snap(float v, float step) => step <= 0f ? v : Mathf.Round(v / step) * step;

    // ---- interaction ----

    public bool TryBeginDrag(Vector3 ro, Vector3 rd)
    {
        if (!Visible || Target == null) return false;
        Basis b = GizmoBasis();
        Vector3 o = Target.GlobalPosition;
        int best = -1;
        float bestScore = float.MaxValue;

        for (int i = 0; i < 3; i++)
        {
            Vector3 d = AxisOf(b, i);
            if (Tool == StudioTool.Rotate)
            {
                float den = d.Dot(rd);
                if (Mathf.Abs(den) < 1e-4f) continue;
                float t = (o - ro).Dot(d) / den;
                if (t < 0f) continue;
                float err = Mathf.Abs((ro + rd * t - o).Length() - _gScale);
                if (err < 0.12f * _gScale && err < bestScore) { best = i; bestScore = err; }
            }
            else
            {
                float s = Mathf.Clamp(LineParam(ro, rd, o, d), 0f, 1.25f * _gScale);
                Vector3 w = o + d * s - ro;
                float along = w.Dot(rd);
                if (along <= 0f) continue;
                float dist = (w - rd * along).Length();
                if (dist < 0.09f * _gScale && dist < bestScore) { best = i; bestScore = dist; }
            }
        }
        if (best < 0) return false;

        _dragging = true;
        _axis = best;
        _dragDir = AxisOf(b, best);
        _dragOrigin = o;
        _startPos = Target.Position;
        _startSize = Target.Size;
        _startBasis = Target.GlobalTransform.Basis.Orthonormalized();
        if (Tool == StudioTool.Rotate) _startAngle = AngleOnPlane(ro, rd);
        else _startParam = LineParam(ro, rd, o, _dragDir);
        return true;
    }

    public void Drag(Vector3 ro, Vector3 rd)
    {
        if (!_dragging || Target == null || !IsInstanceValid(Target)) return;
        switch (Tool)
        {
            case StudioTool.Move:
            {
                float delta = Snap(LineParam(ro, rd, _dragOrigin, _dragDir) - _startParam, MoveSnap);
                Target.Position = _startPos + _dragDir * delta;
                break;
            }
            case StudioTool.Scale:
            {
                float delta = Snap(LineParam(ro, rd, _dragOrigin, _dragDir) - _startParam, ScaleSnap);
                Vector3 size = _startSize;
                float ns = Mathf.Max(0.05f, _startSize[_axis] + delta);
                size[_axis] = ns;
                Target.Size = size;
                Target.Position = _startPos + _dragDir * ((ns - _startSize[_axis]) * 0.5f);
                break;
            }
            case StudioTool.Rotate:
            {
                float diff = AngleOnPlane(ro, rd) - _startAngle;
                while (diff > Mathf.Pi) diff -= Mathf.Tau;
                while (diff < -Mathf.Pi) diff += Mathf.Tau;
                diff = Snap(diff, Mathf.DegToRad(RotateSnapDeg));
                Target.GlobalTransform = new Transform3D(new Basis(_dragDir, diff) * _startBasis, Target.GlobalPosition);
                break;
            }
        }
    }

    public void EndDrag() => _dragging = false;
}
