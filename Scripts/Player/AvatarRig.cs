using Godot;

/// <summary>
/// Builds an original stylised character from AvatarData and animates it (idle / walk / jump).
/// Soft style = rounded body parts, neck, hands, shoes, hair, textured face, optional custom clothes.
/// Origin is the centre of the body so it lines up with the CharacterBody3D capsule.
/// </summary>
public partial class AvatarRig : Node3D
{
    public float TotalHeight { get; private set; } = 5f;
    public float MaxWidth { get; private set; } = 3f;

    private Node3D _lArm, _rArm, _lLeg, _rLeg;
    private float _phase, _time;

    // ------------------------------------------------------------ materials / helpers

    private static StandardMaterial3D Mat(Color c, bool metal) => new StandardMaterial3D
    {
        AlbedoColor = c, Roughness = metal ? 0.35f : 0.75f, Metallic = metal ? 0.7f : 0f
    };

    private static StandardMaterial3D TexMat(Texture2D t, bool metal) => new StandardMaterial3D
    {
        AlbedoTexture = t, Roughness = metal ? 0.35f : 0.75f, Metallic = metal ? 0.7f : 0f
    };

    private static MeshInstance3D Put(Node3D parent, Mesh mesh, Material mat, Vector3 pos)
    {
        var mi = new MeshInstance3D { Mesh = mesh, MaterialOverride = mat, Position = pos };
        parent.AddChild(mi);
        return mi;
    }

    private static MeshInstance3D Rbox(Node3D parent, Vector3 size, float radius, Material mat, Vector3 pos, Rect2? uv = null)
        => Put(parent, RoundedBox.Build(size, radius, uv ?? RoundedBox.FullUv), mat, pos);

    // ------------------------------------------------------------ build

    public void Build(AvatarData a)
    {
        foreach (Node c in GetChildren()) { RemoveChild(c); c.QueueFree(); }

        bool soft = a.Style != "Blocky";
        float legH = 2, torsoH = 2, headS = 1, torsoW = 2, torsoD = 1, armW = 1, armD = 1, legW = 1, legD = 1;
        bool metal = false;
        switch (a.Body)
        {
            case "Slim": torsoW = 1.6f; torsoD = 0.8f; armW = armD = 0.7f; legW = legD = 0.75f; break;
            case "Chunky": torsoW = 2.6f; torsoD = 1.4f; armW = armD = 1.3f; legW = legD = 1.2f; break;
            case "Tall": legH = 2.6f; torsoH = 2.6f; torsoW = 1.8f; torsoD = 0.9f; armW = armD = 0.9f; legW = legD = 0.9f; break;
            case "Mini": legH = 1.4f; torsoH = 1.4f; headS = 1.3f; torsoW = 1.4f; torsoD = 0.8f; armW = armD = 0.7f; legW = legD = 0.7f; break;
            case "Robot": torsoW = 2.2f; torsoD = 1.3f; armW = armD = 0.8f; legW = legD = 0.9f; metal = true; break;
        }
        float sh = Mathf.Clamp(a.Height, 0.6f, 1.6f), sw = Mathf.Clamp(a.Width, 0.6f, 1.6f);
        legH *= sh; torsoH *= sh; headS *= (sh + sw) / 2f;
        torsoW *= sw; torsoD *= sw; armW *= sw; armD *= sw; legW *= sw; legD *= sw;

        // head dimensions by shape
        float headW = headS, headH = headS, headR;
        switch (a.Head)
        {
            case "Round": headR = headS * 0.5f; break;
            case "Block": headR = headS * 0.07f; break;
            case "Egg": headW = headS * 0.92f; headH = headS * 1.18f; headR = headW * 0.5f; break;
            default: headR = soft ? headS * 0.34f : headS * 0.07f; break;
        }
        float neckGap = headS * 0.06f;

        TotalHeight = legH + torsoH + neckGap + headH;
        MaxWidth = torsoW + armW * 2f;
        float y0 = -TotalHeight / 2f;
        float torsoBottom = y0 + legH;
        float torsoTop = torsoBottom + torsoH;
        float RR(float dim) => soft ? dim * 0.3f : dim * 0.04f;

        Color skin = Color.FromString(a.Skin, new Color(0.95f, 0.78f, 0.63f));
        Color shirt = Color.FromString(a.Shirt, new Color(0.18f, 0.43f, 0.87f));
        Color pants = Color.FromString(a.Pants, new Color(0.23f, 0.29f, 0.42f));
        Color shoe = Color.FromString(a.ShoeColor, new Color(0.17f, 0.17f, 0.18f));
        Color hairC = Color.FromString(a.HairColor, new Color(0.35f, 0.23f, 0.12f));
        Color hatC = Color.FromString(a.HatColor, new Color(0.85f, 0.25f, 0.25f));

        bool shirtTex = !string.IsNullOrEmpty(a.ShirtTex);
        bool pantsTex = !string.IsNullOrEmpty(a.PantsTex);
        Material skinMat = Mat(skin, metal);
        Material torsoMat = shirtTex ? TexMat(AvatarTextures.Shirt(a.ShirtTex, shirt, skin), metal) : Mat(shirt, metal);
        Material armMat = shirtTex ? torsoMat : skinMat;
        Material legMat = pantsTex ? TexMat(AvatarTextures.Pants(a.PantsTex, pants), metal) : Mat(pants, metal);
        Rect2 torsoUv = shirtTex ? new Rect2(0, 0, 0.5f, 1) : RoundedBox.FullUv;
        Rect2 armUv = shirtTex ? new Rect2(0.5f, 0, 0.5f, 1) : RoundedBox.FullUv;

        // ---- torso ----
        Rbox(this, new Vector3(torsoW, torsoH, torsoD), RR(Mathf.Min(torsoW, torsoD)), torsoMat,
            new Vector3(0, torsoBottom + torsoH / 2f, 0), torsoUv);

        // ---- legs + shoes ----
        float legBoxH = legH * 1.08f;
        float hipY = torsoBottom + legH * 0.08f;
        _lLeg = BuildLeg(new Vector3(-legW / 2f, hipY, 0), legW, legBoxH, legD, legMat, shoe, RR(legW), pantsTex);
        _rLeg = BuildLeg(new Vector3(legW / 2f, hipY, 0), legW, legBoxH, legD, legMat, shoe, RR(legW), pantsTex);

        // ---- arms + hands ----
        float armH = torsoH * 0.95f;
        float armX = torsoW / 2f + armW / 2f - armW * 0.05f;
        float shoulderY = torsoTop - armW * 0.45f;
        _lArm = BuildArm(new Vector3(-armX, shoulderY, 0), armW, armH, armD, armMat, armUv, skinMat, shirt, shirtTex, soft, metal);
        _rArm = BuildArm(new Vector3(armX, shoulderY, 0), armW, armH, armD, armMat, armUv, skinMat, shirt, shirtTex, soft, metal);

        // ---- neck + head (attached: head overlaps the neck, neck overlaps the torso) ----
        Put(this, new CylinderMesh { TopRadius = headW * 0.2f, BottomRadius = headW * 0.22f, Height = headS * 0.34f, RadialSegments = 16 },
            skinMat, new Vector3(0, torsoTop + neckGap * 0.4f, 0));
        float headCenterY = torsoTop + neckGap + headH / 2f;
        Rbox(this, new Vector3(headW, headH, headW), headR, TexMat(AvatarTextures.Head(a.Skin, a.Face), metal),
            new Vector3(0, headCenterY, 0));
        float headTop = torsoTop + neckGap + headH;

        BuildHair(a.Hair, headCenterY, headTop, headW, headH, hairC);
        BuildHat(a.Hat, new Vector3(0, headTop, 0), headW, hatC);
        if (a.CustomHat != null) BuildCustomHat(a.CustomHat, new Vector3(0, headTop, 0), headW);
    }

    private Node3D BuildLeg(Vector3 pivotPos, float w, float boxH, float d, Material legMat, Color shoe, float r, bool tex)
    {
        var pivot = new Node3D { Position = pivotPos };
        AddChild(pivot);
        Rbox(pivot, new Vector3(w, boxH, d), r, legMat, new Vector3(0, -boxH / 2f, 0));
        Rbox(pivot, new Vector3(w * 1.1f, boxH * 0.17f, d * 1.55f), Mathf.Min(w, d) * 0.3f, Mat(shoe, false),
            new Vector3(0, -boxH + boxH * 0.085f, -d * 0.25f));
        return pivot;
    }

    private Node3D BuildArm(Vector3 pivotPos, float w, float h, float d, Material armMat, Rect2 armUv, Material skinMat,
        Color shirt, bool shirtTex, bool soft, bool metal)
    {
        var pivot = new Node3D { Position = pivotPos };
        AddChild(pivot);
        float top = w * 0.45f;                 // arm box top, relative to the shoulder pivot
        float centerY = top - h / 2f;
        Rbox(pivot, new Vector3(w, h, d), soft ? w * 0.45f : w * 0.04f, armMat, new Vector3(0, centerY, 0), armUv);
        if (!shirtTex)
            Rbox(pivot, new Vector3(w * 1.1f, h * 0.45f, d * 1.1f), soft ? w * 0.45f : w * 0.04f, Mat(shirt, metal),
                new Vector3(0, top - h * 0.225f, 0));
        // hand
        Put(pivot, new SphereMesh { Radius = w * 0.52f, Height = w * 1.04f, RadialSegments = 16, Rings = 8 }, skinMat,
            new Vector3(0, top - h + w * 0.12f, 0));
        return pivot;
    }

    // ------------------------------------------------------------ hair

    private void BuildHair(string style, float cy, float top, float s, float hh, Color c)
    {
        if (style == "None" || string.IsNullOrEmpty(style)) return;
        var m = Mat(c, false);

        void Cap()
        {
            var cap = Put(this, new SphereMesh { Radius = s * 0.56f, Height = s * 1.12f, RadialSegments = 20, Rings = 10 }, m,
                new Vector3(0, top - hh * 0.22f, s * 0.1f));
            cap.Scale = new Vector3(1f, 0.52f, 1.02f);
        }

        switch (style)
        {
            case "Short":
                Cap();
                break;
            case "Spiky":
                Cap();
                for (int i = 0; i < 7; i++)
                {
                    float ang = i * Mathf.Tau / 7f;
                    var sp = Put(this, new CylinderMesh { TopRadius = 0f, BottomRadius = s * 0.13f, Height = s * 0.4f, RadialSegments = 8 }, m,
                        new Vector3(Mathf.Cos(ang) * s * 0.3f, top + s * 0.02f, Mathf.Sin(ang) * s * 0.3f + s * 0.08f));
                    sp.RotationDegrees = new Vector3(Mathf.Sin(ang) * 22f, 0, -Mathf.Cos(ang) * 22f);
                }
                break;
            case "Long":
                Cap();
                Rbox(this, new Vector3(s * 1.08f, hh * 1.2f, s * 0.38f), s * 0.17f, m, new Vector3(0, cy - hh * 0.2f, s * 0.42f));
                break;
            case "Bun":
                Cap();
                Put(this, new SphereMesh { Radius = s * 0.22f, Height = s * 0.44f }, m, new Vector3(0, top + s * 0.1f, s * 0.12f));
                break;
            case "Mohawk":
                for (int i = 0; i < 6; i++)
                    Put(this, new CylinderMesh { TopRadius = 0f, BottomRadius = s * 0.14f, Height = s * (0.5f - i * 0.03f), RadialSegments = 8 }, m,
                        new Vector3(0, top + s * 0.05f, -s * 0.32f + i * s * 0.13f));
                break;
            case "Curly":
                Cap();
                for (int i = 0; i < 9; i++)
                {
                    float ang = i * Mathf.Tau / 9f;
                    Put(this, new SphereMesh { Radius = s * 0.17f, Height = s * 0.34f }, m,
                        new Vector3(Mathf.Cos(ang) * s * 0.4f, top - hh * 0.12f, Mathf.Sin(ang) * s * 0.4f + s * 0.08f));
                }
                break;
        }
    }

    // ------------------------------------------------------------ hats

    private void BuildHat(string hat, Vector3 top, float s, Color c)
    {
        var m = Mat(c, false);
        switch (hat)
        {
            case "Cap":
                Put(this, new CylinderMesh { TopRadius = s * 0.55f, BottomRadius = s * 0.6f, Height = s * 0.3f, RadialSegments = 20 }, m, top + new Vector3(0, s * 0.1f, 0));
                Rbox(this, new Vector3(s * 0.85f, s * 0.07f, s * 0.5f), s * 0.03f, m, top + new Vector3(0, s * 0.0f, -s * 0.5f));
                break;
            case "TopHat":
                Put(this, new CylinderMesh { TopRadius = s * 0.85f, BottomRadius = s * 0.85f, Height = s * 0.06f, RadialSegments = 24 }, m, top + new Vector3(0, s * 0.03f, 0));
                Put(this, new CylinderMesh { TopRadius = s * 0.5f, BottomRadius = s * 0.5f, Height = s * 0.85f, RadialSegments = 24 }, m, top + new Vector3(0, s * 0.45f, 0));
                break;
            case "Crown":
                var gold = Mat(c, true);
                Put(this, new CylinderMesh { TopRadius = s * 0.5f, BottomRadius = s * 0.5f, Height = s * 0.3f, RadialSegments = 20 }, gold, top + new Vector3(0, s * 0.15f, 0));
                for (int i = 0; i < 5; i++)
                {
                    float ang = i * Mathf.Tau / 5f;
                    Put(this, new CylinderMesh { TopRadius = 0f, BottomRadius = s * 0.1f, Height = s * 0.3f, RadialSegments = 8 }, gold,
                        top + new Vector3(Mathf.Cos(ang) * s * 0.4f, s * 0.45f, Mathf.Sin(ang) * s * 0.4f));
                }
                break;
            case "Horns":
                var h1 = Put(this, new CylinderMesh { TopRadius = 0f, BottomRadius = s * 0.12f, Height = s * 0.6f, RadialSegments = 10 }, m, top + new Vector3(-s * 0.35f, s * 0.22f, 0));
                h1.RotationDegrees = new Vector3(0, 0, 25);
                var h2 = Put(this, new CylinderMesh { TopRadius = 0f, BottomRadius = s * 0.12f, Height = s * 0.6f, RadialSegments = 10 }, m, top + new Vector3(s * 0.35f, s * 0.22f, 0));
                h2.RotationDegrees = new Vector3(0, 0, -25);
                break;
            case "Antenna":
                Put(this, new CylinderMesh { TopRadius = s * 0.03f, BottomRadius = s * 0.03f, Height = s * 0.5f, RadialSegments = 8 }, m, top + new Vector3(0, s * 0.22f, 0));
                Put(this, new SphereMesh { Radius = s * 0.1f, Height = s * 0.2f }, m, top + new Vector3(0, s * 0.5f, 0));
                break;
        }
    }

    private void BuildCustomHat(HatDef d, Vector3 top, float s)
    {
        Color c = Color.FromString(d.Color, new Color(0.85f, 0.25f, 0.25f));
        var mat = Mat(c, false);
        Mesh mesh;
        float lift = 0.5f;
        switch (d.Shape)
        {
            case "Cone": mesh = new CylinderMesh { TopRadius = 0f, BottomRadius = 0.5f, Height = 1f, RadialSegments = 20 }; break;
            case "Dome": mesh = new SphereMesh { Radius = 0.5f, Height = 1f, RadialSegments = 24, Rings = 12 }; lift = 0.2f; break;
            case "Sphere": mesh = new SphereMesh { Radius = 0.5f, Height = 1f, RadialSegments = 24, Rings = 12 }; lift = 0.3f; break;
            case "Box": mesh = new BoxMesh { Size = Vector3.One }; break;
            default: mesh = new CylinderMesh { TopRadius = 0.5f, BottomRadius = 0.5f, Height = 1f, RadialSegments = 24 }; break;
        }
        var mi = Put(this, mesh, mat, top + new Vector3(0, s * d.SY * lift + d.OffY * s, d.OffZ * s));
        mi.Scale = new Vector3(s * d.SX, s * d.SY, s * d.SZ);
    }

    // ------------------------------------------------------------ animation

    public void Animate(float dt, float speed, bool airborne, float vy)
    {
        if (_lArm == null) return;
        _time += dt;
        Vector3 la, ra, ll, rl;

        if (airborne)
        {
            float up = vy > 0f ? 2.6f : 2.0f;   // arms thrown up and out
            la = new Vector3(0, 0, -up);
            ra = new Vector3(0, 0, up);
            ll = new Vector3(-0.4f, 0, 0.1f);
            rl = new Vector3(0.3f, 0, -0.1f);
        }
        else if (speed > 0.5f)
        {
            _phase += dt * Mathf.Min(speed, 24f) * 0.55f;
            float s = Mathf.Sin(_phase) * 0.9f;
            la = new Vector3(s, 0, 0);
            ra = new Vector3(-s, 0, 0);
            ll = new Vector3(-s, 0, 0);
            rl = new Vector3(s, 0, 0);
        }
        else
        {
            float b = Mathf.Sin(_time * 2f) * 0.04f;
            la = new Vector3(0, 0, -0.06f - b);
            ra = new Vector3(0, 0, 0.06f + b);
            ll = Vector3.Zero;
            rl = Vector3.Zero;
        }

        float k = 1f - Mathf.Exp(-16f * dt);
        _lArm.Rotation = _lArm.Rotation.Lerp(la, k);
        _rArm.Rotation = _rArm.Rotation.Lerp(ra, k);
        _lLeg.Rotation = _lLeg.Rotation.Lerp(ll, k);
        _rLeg.Rotation = _rLeg.Rotation.Lerp(rl, k);
    }
}
