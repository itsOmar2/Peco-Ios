using Godot;

/// <summary>3D world root. Also owns non-serialized lighting/sky nodes.</summary>
public partial class Workspace : Node3D
{
    public Workspace() { Name = "Workspace"; }

    public override void _Ready()
    {
        var sun = new DirectionalLight3D
        {
            Name = "Sun",
            ShadowEnabled = true,
            LightEnergy = 1.1f,
            RotationDegrees = new Vector3(-50, -30, 0),
            DirectionalShadowMaxDistance = 300f
        };
        AddChild(sun);

        var skyMat = new ProceduralSkyMaterial
        {
            SkyTopColor = new Color(0.25f, 0.5f, 0.85f),
            SkyHorizonColor = new Color(0.65f, 0.78f, 0.92f),
            GroundHorizonColor = new Color(0.65f, 0.78f, 0.92f),
            GroundBottomColor = new Color(0.3f, 0.32f, 0.34f)
        };
        var env = new Godot.Environment
        {
            BackgroundMode = Godot.Environment.BGMode.Sky,
            Sky = new Sky { SkyMaterial = skyMat },
            AmbientLightSource = Godot.Environment.AmbientSource.Sky,
            AmbientLightEnergy = 0.9f,
            TonemapMode = Godot.Environment.ToneMapper.Filmic,
            GlowEnabled = true,
            SsaoEnabled = true
        };
        AddChild(new WorldEnvironment { Name = "Environment", Environment = env });
    }
}
