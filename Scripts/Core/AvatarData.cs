using System.Text.Json;

/// <summary>Custom hat made in the Create > Avatar tab.</summary>
public class HatDef
{
    public string Shape { get; set; } = "Cylinder";   // Cylinder, Cone, Dome, Sphere, Box
    public string Color { get; set; } = "#D94040";
    public float SX { get; set; } = 1f;
    public float SY { get; set; } = 1f;
    public float SZ { get; set; } = 1f;
    public float OffY { get; set; } = 0f;
    public float OffZ { get; set; } = 0f;

    public static readonly string[] Shapes = { "Cylinder", "Cone", "Dome", "Sphere", "Box" };
}

/// <summary>Everything that defines how a player looks. Saved in settings and sent to the server.</summary>
public class AvatarData
{
    public string Style { get; set; } = "Soft";       // Soft (rounded) / Blocky
    public string Body { get; set; } = "Classic";
    public string Head { get; set; } = "Soft";
    public string Face { get; set; } = "Smile";
    public string Hair { get; set; } = "Short";
    public string Hat { get; set; } = "None";
    public string Skin { get; set; } = "#F2C6A0";
    public string Shirt { get; set; } = "#2F6FDE";
    public string Pants { get; set; } = "#3A4A6B";
    public string HatColor { get; set; } = "#D94040";
    public string HairColor { get; set; } = "#5A3A1E";
    public string ShoeColor { get; set; } = "#2B2B2E";
    public float Height { get; set; } = 1f;
    public float Width { get; set; } = 1f;

    // user-created clothing (base64 PNG) and custom hat
    public string ShirtTex { get; set; } = "";
    public string PantsTex { get; set; } = "";
    public string ShirtItem { get; set; } = "";
    public string PantsItem { get; set; } = "";
    public string HatItem { get; set; } = "";
    public HatDef CustomHat { get; set; } = null;

    public static readonly string[] Styles = { "Soft", "Blocky" };
    public static readonly string[] Bodies = { "Classic", "Slim", "Chunky", "Tall", "Mini", "Robot" };
    public static readonly string[] Heads = { "Soft", "Round", "Block", "Egg" };
    public static readonly string[] Faces = { "Smile", "Cool", "Angry", "Surprised" };
    public static readonly string[] Hairs = { "None", "Short", "Spiky", "Long", "Bun", "Mohawk", "Curly" };
    public static readonly string[] Hats = { "None", "Cap", "TopHat", "Crown", "Horns", "Antenna" };

    public string ToJson() => JsonSerializer.Serialize(this);

    public static AvatarData FromJson(string json)
    {
        try { return JsonSerializer.Deserialize<AvatarData>(json) ?? new AvatarData(); }
        catch { return new AvatarData(); }
    }

    public AvatarData Clone() => FromJson(ToJson());

    /// <summary>Copy without the (large) clothing textures - used for friend lists / thumbnails.</summary>
    public string ToLightJson()
    {
        var c = Clone();
        c.ShirtTex = "";
        c.PantsTex = "";
        return c.ToJson();
    }
}
