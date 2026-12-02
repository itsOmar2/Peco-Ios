# Peco (Godot 4 .NET / C#)

Studio + Player + online worlds, accounts, friends, chat, avatar creator, shirts/pants/hats. PC, mobile, gamepad.

## Setup
1. Godot 4.x **.NET edition** + .NET 8 SDK.
2. In `RobloxClone.csproj` set `Godot.NET.Sdk/<your editor version>` (Help > About), e.g. `4.4.1` (keep yours if you already changed it).
3. Open the project, press **Build** (Alt+B) so NuGet restores MoonSharp, then **F5**.

## Accounts
First launch shows **Create account**: username (login + friend name, unique), display name (shown to everyone),
birthday, password. Passwords are stored on the server as salted PBKDF2 hashes; the app only keeps a "remember me" token.
"Play offline" skips the account (single player only). Log out / change display name in **Settings**.

## Online for EVERYONE (not just your LAN)
Networking uses **WebSocket (TCP)**, so it works over the internet, mobile data, behind routers and on cheap hosts.
Someone has to run the Peco server somewhere reachable - I can't host it for you - but you only do this ONCE:

1. **Host the server** (pick one):
   - **Any VPS** (Hetzner, DigitalOcean, ...): `docker build -t peco .` then
     `docker run -d -p 7777:7777 -v peco-data:/root/.local/share/godot/app_userdata/Peco peco`
     -> address `ws://YOUR_SERVER_IP:7777`  (open TCP 7777 in the firewall).
   - **Render / Fly.io / Railway / Cloud Run**: create a service from this repo's `Dockerfile`. They set `$PORT`
     (the server reads it) and give you HTTPS -> address `wss://your-app.onrender.com`.
     Add a persistent volume/disk mounted at `/root/.local/share/godot/app_userdata/Peco`, otherwise accounts reset on redeploy.
   - **No Docker**: `./run_server.sh /path/to/Godot_mono 7777` on any always-on PC (port-forward TCP 7777 for friends outside your network).
2. **Tell the game where it is**: open `Scripts/Core/ServerConfig.cs`, set `OfficialServer = "wss://your-app.onrender.com"`, export the game.
   Every player then connects automatically. (Players can also type any address in the sign-up screen or Settings.)
3. Test locally first: run the server, address `ws://127.0.0.1:7777`; on your LAN use `ws://192.168.x.x:7777`.

Use `wss://` (HTTPS hosting) for real players so passwords are encrypted in transit.

## In-game
- Players see each other (display names above heads), chat with **Enter** (or the Chat button on mobile), hold **Tab** for the player list.
- Pause menu: Resume, Respawn character, Leave.
- Friends: add by username (@name), accept requests, see who is online, **Join** a friend's game.
- Publish a world: Studio > **Publish** (or Create > Game > Publish Online).

## Create tab
- **Avatar**: shirts / pants from your own pictures (save the template, paint over it, choose picture) and a hat designer.
- **Game**: Peco Studio (PC), saved worlds, publish.

## Studio
Fly with **WASD / arrows** (works with any keyboard layout, no need to hold right-click), Q/E down/up, Shift fast,
hold right mouse to look, F focus, Del, F2 rename, **Ctrl+Z / Ctrl+Y undo / redo**, Ctrl+D duplicate, Ctrl+S save, Ctrl+1..4 tools.

## Controller / mobile
Gamepad: left stick move, right stick camera, A/Cross jump, L2/R2 zoom, L3 shift-lock, Start pause. Menus: D-pad + A, LB/RB tabs.
Mobile: touch stick, camera drag, pinch zoom, Jump, Lock, Chat. Android export needs the Internet permission.

## Honest limits
Parts and Lua scripts still run separately on each player's machine (players, avatars, chat are synced). There is no
moderation beyond a rate limit, length limit and link blocking in chat - add a word filter / report system before a public launch.
