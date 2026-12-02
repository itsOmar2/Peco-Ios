using Godot;

/// <summary>Round avatar thumbnail (head + torso in the player's colours) with an optional online dot.</summary>
public partial class AvatarBadge : Control
{
    private AvatarData _a = new AvatarData();
    private bool _showStatus, _online;

    public AvatarBadge()
    {
        CustomMinimumSize = new Vector2(64, 64);
        MouseFilter = MouseFilterEnum.Ignore;
        Resized += QueueRedraw;
    }

    public AvatarBadge Setup(AvatarData a, bool showStatus = false, bool online = false, float size = 64)
    {
        _a = a ?? new AvatarData();
        _showStatus = showStatus;
        _online = online;
        CustomMinimumSize = new Vector2(size, size);
        QueueRedraw();
        return this;
    }

    public override void _Draw()
    {
        float s = Mathf.Min(Size.X, Size.Y);
        var c = new Vector2(Size.X / 2f, Size.Y / 2f);
        DrawCircle(c, s / 2f, new Color("#E3E5E8"));
        Color skin = Color.FromString(_a.Skin, new Color(0.97f, 0.8f, 0.25f));
        Color shirt = Color.FromString(_a.Shirt, new Color(0.1f, 0.35f, 0.75f));
        DrawRect(new Rect2(c.X - s * 0.2f, c.Y + s * 0.1f, s * 0.4f, s * 0.28f), shirt);
        DrawRect(new Rect2(c.X - s * 0.32f, c.Y + s * 0.1f, s * 0.12f, s * 0.26f), skin);
        DrawRect(new Rect2(c.X + s * 0.2f, c.Y + s * 0.1f, s * 0.12f, s * 0.26f), skin);
        DrawRect(new Rect2(c.X - s * 0.18f, c.Y - s * 0.3f, s * 0.36f, s * 0.36f), skin);
        DrawCircle(c + new Vector2(-s * 0.07f, -s * 0.14f), s * 0.03f, new Color(0.1f, 0.1f, 0.12f));
        DrawCircle(c + new Vector2(s * 0.07f, -s * 0.14f), s * 0.03f, new Color(0.1f, 0.1f, 0.12f));
        if (_showStatus)
        {
            var d = c + new Vector2(s * 0.36f, s * 0.36f);
            DrawCircle(d, s * 0.13f, Colors.White);
            DrawCircle(d, s * 0.095f, _online ? LauncherTheme.Green : new Color("#A0A3A8"));
        }
    }
}
