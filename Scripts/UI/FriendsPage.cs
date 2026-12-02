using Godot;

/// <summary>Friends: add by username, accept/decline requests, join friends' games, remove friends.</summary>
public partial class FriendsPage : ScrollContainer
{
    private Launcher _l;
    private VBoxContainer _list;
    private LineEdit _input;

    public FriendsPage Init(Launcher l)
    {
        _l = l;
        HorizontalScrollMode = ScrollMode.Disabled;
        SizeFlagsVertical = SizeFlags.ExpandFill;
        var v = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        v.AddThemeConstantOverride("separation", 14);
        AddChild(v);

        v.AddChild(UiKit.Heading("Friends", 38));
        v.AddChild(UiKit.Muted("Type a player's username (the @name) to send a friend request."));

        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 10);
        _input = new LineEdit { PlaceholderText = "Username", SizeFlagsHorizontal = SizeFlags.ExpandFill, CustomMinimumSize = new Vector2(0, 42) };
        _input.TextSubmitted += _ => Send();
        row.AddChild(_input);
        row.AddChild(UiKit.Primary("Send Request", Send));
        v.AddChild(row);

        _list = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _list.AddThemeConstantOverride("separation", 8);
        v.AddChild(_list);
        Refresh();
        return this;
    }

    private void Send()
    {
        string t = _input.Text.Trim();
        if (t.Length == 0) return;
        NetManager.I?.AddFriend(t);
        _input.Text = "";
    }

    public void Refresh()
    {
        UiKit.ClearChildren(_list);
        var n = NetManager.I;
        if (n == null || !n.LoggedIn)
        {
            _list.AddChild(UiKit.Muted("You're offline. Connect to a Peco server in Settings to use friends."));
            return;
        }
        var p = n.Friends;

        if (p.Incoming.Count > 0)
        {
            _list.AddChild(UiKit.Heading("Friend Requests (" + p.Incoming.Count + ")", 20));
            foreach (var inc in p.Incoming)
            {
                string who = inc.Name;
                var r = Row(AvatarData.FromJson(inc.Avatar), inc.Display + "  (@" + inc.Name + ")", "wants to be your friend");
                r.AddChild(UiKit.Primary("Accept", () => n.RespondFriend(who, true)));
                r.AddChild(UiKit.Plain("Decline", () => n.RespondFriend(who, false)));
                _list.AddChild(r);
            }
        }

        _list.AddChild(UiKit.Heading("Friends (" + p.Friends.Count + ")", 20));
        if (p.Friends.Count == 0) _list.AddChild(UiKit.Muted("No friends yet."));
        foreach (var f in p.Friends)
        {
            var fr = f;
            string status = !fr.Online ? "Offline" : string.IsNullOrEmpty(fr.Place) ? "Online" : "Playing " + fr.Place;
            var r = Row(AvatarData.FromJson(fr.Avatar), fr.Display + "  (@" + fr.Name + ")", status, fr.Online);
            if (fr.Online && !string.IsNullOrEmpty(fr.Place)) r.AddChild(UiKit.Primary("Join", () => _l.JoinFriend(fr.Name)));
            r.AddChild(UiKit.Plain("Remove", () => n.Unfriend(fr.Name)));
            _list.AddChild(r);
        }

        if (p.Outgoing.Count > 0)
        {
            _list.AddChild(UiKit.Heading("Sent Requests", 20));
            foreach (var o in p.Outgoing) _list.AddChild(Row(null, o.Display + "  (@" + o.Name + ")", "pending..."));
        }
    }

    private static HBoxContainer Row(AvatarData a, string name, string status, bool online = false)
    {
        var h = new HBoxContainer();
        h.AddThemeConstantOverride("separation", 12);
        h.AddChild(new AvatarBadge().Setup(a, a != null, online, 52));
        var col = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ShrinkCenter };
        col.AddChild(new Label { Text = name });
        col.AddChild(UiKit.Muted(status));
        h.AddChild(col);
        return h;
    }
}
