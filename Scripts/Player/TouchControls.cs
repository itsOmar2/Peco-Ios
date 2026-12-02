using Godot;
using System.Collections.Generic;

/// <summary>Shared input state written by the touch UI and read by the character.</summary>
public static class PlayerInput
{
    public static Vector2 TouchMove;
    public static bool TouchJump;

    /// <summary>Stick of the first connected gamepad that is being used (Xbox / PlayStation / generic, via SDL mappings).</summary>
    public static Vector2 PadStick(JoyAxis ax, JoyAxis ay, float dead = 0.2f)
    {
        foreach (int d in Input.GetConnectedJoypads())
        {
            var v = new Vector2(Input.GetJoyAxis(d, ax), Input.GetJoyAxis(d, ay));
            float len = v.Length();
            if (len > dead) return v.Normalized() * Mathf.Min(1f, (len - dead) / (1f - dead));
        }
        return Vector2.Zero;
    }

    public static float PadTrigger(JoyAxis a)
    {
        float best = 0f;
        foreach (int d in Input.GetConnectedJoypads()) best = Mathf.Max(best, Input.GetJoyAxis(d, a));
        return best > 0.1f ? best : 0f;
    }

    public static bool PadButton(JoyButton b)
    {
        foreach (int d in Input.GetConnectedJoypads())
            if (Input.IsJoyButtonPressed(d, b)) return true;
        return false;
    }
}

/// <summary>Mobile controls: left virtual joystick, right-side camera drag + pinch zoom, jump button.</summary>
public partial class TouchControls : Control
{
    public PlayerCamera Cam;

    private int _stickId = -1, _jumpId = -1;
    private Vector2 _stickOrigin, _stickPos;
    private readonly Dictionary<int, Vector2> _camTouches = new Dictionary<int, Vector2>();
    private const float StickR = 90f;
    private const float JumpR = 62f;

    private Vector2 DefaultStick => new Vector2(150, Size.Y - 150);
    private Vector2 JumpCenter => new Vector2(Size.X - 130, Size.Y - 130);

    public TouchControls()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
    }

    public override void _ExitTree()
    {
        PlayerInput.TouchMove = Vector2.Zero;
        PlayerInput.TouchJump = false;
    }

    public override void _Input(InputEvent e)
    {
        if (e is InputEventScreenTouch t)
        {
            if (t.Pressed)
            {
                if (_jumpId < 0 && t.Position.DistanceTo(JumpCenter) < JumpR * 1.4f) { _jumpId = t.Index; PlayerInput.TouchJump = true; }
                else if (_stickId < 0 && t.Position.X < Size.X * 0.42f) { _stickId = t.Index; _stickOrigin = t.Position; _stickPos = t.Position; }
                else _camTouches[t.Index] = t.Position;
            }
            else
            {
                if (t.Index == _jumpId) { _jumpId = -1; PlayerInput.TouchJump = false; }
                else if (t.Index == _stickId) { _stickId = -1; PlayerInput.TouchMove = Vector2.Zero; }
                else _camTouches.Remove(t.Index);
            }
            QueueRedraw();
        }
        else if (e is InputEventScreenDrag d)
        {
            if (d.Index == _stickId)
            {
                _stickPos = d.Position;
                Vector2 v = (_stickPos - _stickOrigin) / StickR;
                if (v.Length() > 1f) v = v.Normalized();
                PlayerInput.TouchMove = new Vector2(v.X, -v.Y);
                QueueRedraw();
            }
            else if (_camTouches.ContainsKey(d.Index) && Cam != null)
            {
                if (_camTouches.Count >= 2)
                {
                    // pinch zoom
                    var keys = new List<int>(_camTouches.Keys);
                    float before = _camTouches[keys[0]].DistanceTo(_camTouches[keys[1]]);
                    _camTouches[d.Index] = d.Position;
                    float after = _camTouches[keys[0]].DistanceTo(_camTouches[keys[1]]);
                    if (before > 1f) Cam.Distance = Mathf.Clamp(Cam.Distance * before / Mathf.Max(after, 1f), 0.5f, 80f);
                }
                else
                {
                    _camTouches[d.Index] = d.Position;
                    Cam.AddLook(d.Relative);
                }
            }
        }
    }

    public override void _Draw()
    {
        Vector2 baseP = _stickId >= 0 ? _stickOrigin : DefaultStick;
        Vector2 knob = _stickId >= 0 ? baseP + (_stickPos - baseP).LimitLength(StickR) : baseP;
        DrawCircle(baseP, StickR, new Color(1, 1, 1, 0.14f));
        DrawArc(baseP, StickR, 0, Mathf.Tau, 48, new Color(1, 1, 1, 0.45f), 3f);
        DrawCircle(knob, 38f, new Color(1, 1, 1, 0.45f));

        DrawCircle(JumpCenter, JumpR, new Color(1, 1, 1, _jumpId >= 0 ? 0.45f : 0.2f));
        DrawArc(JumpCenter, JumpR, 0, Mathf.Tau, 48, new Color(1, 1, 1, 0.5f), 3f);
        DrawString(ThemeDB.FallbackFont, JumpCenter + new Vector2(-JumpR, 7), "JUMP", HorizontalAlignment.Center, JumpR * 2f, 20, Colors.White);
    }
}
