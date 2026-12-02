using Godot;

/// <summary>Blue wireframe box drawn around the selected Part.</summary>
public partial class SelectionOutline : MeshInstance3D
{
    public Part Target;
    private readonly ImmediateMesh _im = new ImmediateMesh();

    public SelectionOutline()
    {
        Name = "SelectionOutline";
        Mesh = _im;
        TopLevel = true;
        CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
        MaterialOverride = new StandardMaterial3D
        {
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            AlbedoColor = new Color(0.2f, 0.7f, 1f),
            NoDepthTest = true
        };
    }

    public override void _Process(double delta)
    {
        _im.ClearSurfaces();
        if (Target == null || !IsInstanceValid(Target) || !Target.IsInsideTree())
        {
            Visible = false;
            return;
        }
        Visible = true;
        GlobalTransform = new Transform3D(Target.GlobalTransform.Basis.Orthonormalized(), Target.GlobalPosition);
        Vector3 h = Target.Size / 2f + Vector3.One * 0.03f;

        _im.SurfaceBegin(Mesh.PrimitiveType.Lines);
        for (int i = 0; i < 8; i++)
            foreach (int bit in new[] { 1, 2, 4 })
            {
                if ((i & bit) != 0) continue;
                _im.SurfaceAddVertex(Corner(i, h));
                _im.SurfaceAddVertex(Corner(i | bit, h));
            }
        _im.SurfaceEnd();
    }

    private static Vector3 Corner(int i, Vector3 h) =>
        new Vector3((i & 1) != 0 ? h.X : -h.X, (i & 2) != 0 ? h.Y : -h.Y, (i & 4) != 0 ? h.Z : -h.Z);
}
