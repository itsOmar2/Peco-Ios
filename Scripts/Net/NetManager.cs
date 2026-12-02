using Godot;
using System;
using System.Collections.Generic;
using System.Text;
using System.Text.Json;

// ------------------------------------------------------------------ payload types (JSON over RPC)

public class FriendInfo
{
	public string Name { get; set; }          // username
	public string Display { get; set; } = ""; // display name
	public bool Online { get; set; }
	public string Place { get; set; } = "";
	public string Avatar { get; set; } = "";
}

public class FriendsPayload
{
	public List<FriendInfo> Friends { get; set; } = new List<FriendInfo>();
	public List<FriendInfo> Incoming { get; set; } = new List<FriendInfo>();
	public List<FriendInfo> Outgoing { get; set; } = new List<FriendInfo>();
}

public class GameInfo
{
	public string Name { get; set; }
	public string Owner { get; set; }
	public int Players { get; set; }
}

public class PlayerInfo
{
	public long Id { get; set; }
	public string Name { get; set; }      // display name
	public string User { get; set; } = "";
	public string Avatar { get; set; }
}

public class Account
{
	public string Name { get; set; }
	public string Display { get; set; } = "";
	public int BirthYear { get; set; }
	public int BirthMonth { get; set; }
	public int BirthDay { get; set; }
	public string Salt { get; set; } = "";
	public string Hash { get; set; } = "";
	public List<string> Tokens { get; set; } = new List<string>();   // SHA-256 hashes of "remember me" tokens
	public string Avatar { get; set; } = "";
	public List<string> Friends { get; set; } = new List<string>();
	public List<string> Incoming { get; set; } = new List<string>();
	public List<string> Outgoing { get; set; } = new List<string>();
	public string Created { get; set; } = "";
}

/// <summary>
/// Online layer: Godot high-level multiplayer over WebSocket (TCP). WebSocket works through hosting
/// providers, proxies, mobile networks and the internet - not only your LAN.
/// The SAME script runs on the dedicated server (`-- --server`) and on every client.
/// Methods S_* are client->server, C_* are server->client.
/// </summary>
public partial class NetManager : Node
{
	public static NetManager I { get; private set; }

	// ---------------- client-side events ----------------
	public event Action<bool> ConnectionChanged;
	public event Action<bool, string> AuthResult;
	public event Action<FriendsPayload> FriendsUpdated;
	public event Action<List<GameInfo>> GamesUpdated;
	public event Action<string, string, List<PlayerInfo>> GameJoined;
	public event Action<PlayerInfo> PlayerJoined;
	public event Action<long> PlayerLeft;
	public event Action<long, Vector3, float, float, bool, float> PlayerState;
	public event Action<string, string> Chat;     // display name ("" = system), text
	public event Action<string> Notice;

	public bool IsServer { get; private set; }
	public bool LoggedIn { get; private set; }
	public bool Connecting { get; private set; }
	public string Status { get; private set; } = "Offline";
	public FriendsPayload Friends { get; private set; } = new FriendsPayload();
	public List<GameInfo> Games { get; private set; } = new List<GameInfo>();

	private Action _pending;

	public NetManager() { Name = "Net"; }

	public override void _EnterTree() { I = this; }

	public override void _Ready()
	{
		Multiplayer.ConnectedToServer += OnConnectedOk;
		Multiplayer.ConnectionFailed += OnConnectFailed;
		Multiplayer.ServerDisconnected += OnServerGone;
		Multiplayer.PeerDisconnected += OnPeerDisconnected;
	}

	// =================================================================== CLIENT API

	/// <summary>Accepts "host", "host:port", "ws://host:port", "wss://host" ... and returns a ws:// or wss:// URL.</summary>
	public static string NormalizeUrl(string input)
	{
		string s = (input ?? "").Trim();
		if (s.Length == 0) return "";
		if (s.StartsWith("ws://") || s.StartsWith("wss://")) return s;
		if (s.StartsWith("https://")) return "wss://" + s.Substring(8);
		if (s.StartsWith("http://")) return "ws://" + s.Substring(7);
		s = s.TrimEnd('/');
		int colon = s.LastIndexOf(':');
		string host = colon > 0 ? s.Substring(0, colon) : s;
		string port = colon > 0 ? s.Substring(colon + 1) : "";
		bool local = host == "localhost" || System.Text.RegularExpressions.Regex.IsMatch(host, @"^[\d\.]+$");
		if (port == "443") return "wss://" + host;
		if (port != "") return "ws://" + host + ":" + port;
		return local ? "ws://" + host + ":7777" : "wss://" + host;
	}

	private void OpenConnection(string url, Action onConnected)
	{
		Disconnect();
		string full = NormalizeUrl(url);
		if (full == "")
		{
			Status = "Enter a server address in Settings.";
			AuthResult?.Invoke(false, Status);
			return;
		}
		var peer = new WebSocketMultiplayerPeer();
		var err = peer.CreateClient(full);
		if (err != Error.Ok)
		{
			Status = "Could not connect: " + err;
			AuthResult?.Invoke(false, Status);
			return;
		}
		_pending = onConnected;
		Connecting = true;
		Multiplayer.MultiplayerPeer = peer;
		Status = "Connecting to " + full + "...";
		ConnectionChanged?.Invoke(false);
	}

	public void Disconnect()
	{
		if (IsServer) return;
		var cur = Multiplayer.MultiplayerPeer;
		if (cur != null && !(cur is OfflineMultiplayerPeer)) cur.Close();
		Multiplayer.MultiplayerPeer = new OfflineMultiplayerPeer();
		bool was = LoggedIn || Connecting;
		_pending = null;
		Connecting = false;
		LoggedIn = false;
		Status = "Offline";
		Friends = new FriendsPayload();
		Games = new List<GameInfo>();
		if (was) ConnectionChanged?.Invoke(false);
	}

	public void Register(string url, string user, string display, int by, int bm, int bd, string password)
	{
		OpenConnection(url, () => RpcId(1, nameof(S_Register), user, display, by, bm, bd, password, AppSettings.Data.Avatar.ToJson()));
	}

	public void LoginPassword(string url, string user, string password)
	{
		OpenConnection(url, () => RpcId(1, nameof(S_LoginPassword), user, password, AppSettings.Data.Avatar.ToJson()));
	}

	/// <summary>Automatic login with the saved "remember me" token.</summary>
	public void LoginToken()
	{
		var d = AppSettings.Data;
		if (string.IsNullOrEmpty(d.AccountName) || string.IsNullOrEmpty(d.SessionToken)) return;
		OpenConnection(d.ServerUrl, () => RpcId(1, nameof(S_LoginToken), d.AccountName, d.SessionToken, d.Avatar.ToJson()));
	}

	public void Logout()
	{
		var d = AppSettings.Data;
		if (LoggedIn && !string.IsNullOrEmpty(d.SessionToken)) RpcId(1, nameof(S_Logout), d.SessionToken);
		d.AccountName = ""; d.DisplayName = ""; d.SessionToken = "";
		AppSettings.Save();
		Disconnect();
	}

	private void OnConnectedOk()
	{
		Connecting = false;
		Status = "Signing in...";
		var p = _pending;
		_pending = null;
		p?.Invoke();
	}

	private void OnConnectFailed()
	{
		Connecting = false;
		Status = "Could not reach the server. Check the address and that the server is running.";
		Multiplayer.MultiplayerPeer = new OfflineMultiplayerPeer();
		ConnectionChanged?.Invoke(false);
		AuthResult?.Invoke(false, Status);
		Notice?.Invoke(Status);
	}

	private void OnServerGone()
	{
		if (IsServer) return;
		bool was = LoggedIn;
		LoggedIn = false;
		Connecting = false;
		Status = "Disconnected from server";
		Friends = new FriendsPayload();
		Games = new List<GameInfo>();
		Multiplayer.MultiplayerPeer = new OfflineMultiplayerPeer();
		ConnectionChanged?.Invoke(false);
		if (was) Notice?.Invoke(Status);
	}

	private bool CanSend() => !IsServer && LoggedIn;

	public void RequestGames() { if (CanSend()) RpcId(1, nameof(S_ListGames)); }
	public void JoinGame(string name) { if (CanSend()) RpcId(1, nameof(S_JoinGame), name); else Notice?.Invoke("Sign in first to play online."); }
	public void JoinFriend(string friend) { if (CanSend()) RpcId(1, nameof(S_JoinFriend), friend); }
	public void LeaveGame() { if (CanSend()) RpcId(1, nameof(S_Leave)); }
	public void Publish(string name, string json) { if (CanSend()) RpcId(1, nameof(S_Publish), name, json); else Notice?.Invoke("Sign in first to publish."); }
	public void AddFriend(string name) { if (CanSend()) RpcId(1, nameof(S_FriendRequest), name); else Notice?.Invoke("Sign in first to add friends."); }
	public void RespondFriend(string name, bool accept) { if (CanSend()) RpcId(1, nameof(S_FriendRespond), name, accept); }
	public void Unfriend(string name) { if (CanSend()) RpcId(1, nameof(S_Unfriend), name); }
	public void UpdateAvatar() { if (CanSend()) RpcId(1, nameof(S_UpdateAvatar), AppSettings.Data.Avatar.ToJson()); }
	public void ChangeDisplayName(string name) { if (CanSend()) RpcId(1, nameof(S_ChangeDisplay), name); }
	public void SendChat(string text) { if (CanSend() && !string.IsNullOrWhiteSpace(text)) RpcId(1, nameof(S_Chat), text); }
	public void SendState(Vector3 pos, float yaw, float speed, bool air, float vy)
	{
		if (CanSend()) RpcId(1, nameof(S_State), pos, yaw, speed, air, vy);
	}

	// =================================================================== SERVER STATE

	private readonly Dictionary<string, Account> _accounts = new Dictionary<string, Account>();   // key = lowercase username
	private readonly Dictionary<long, string> _peerUser = new Dictionary<long, string>();
	private readonly Dictionary<string, long> _userPeer = new Dictionary<string, long>();
	private readonly Dictionary<long, string> _peerRoom = new Dictionary<long, string>();
	private readonly Dictionary<string, HashSet<long>> _rooms = new Dictionary<string, HashSet<long>>();
	private readonly Dictionary<long, int> _authFails = new Dictionary<long, int>();
	private readonly Dictionary<long, ulong> _lastChat = new Dictionary<long, ulong>();
	private Dictionary<string, string> _games = new Dictionary<string, string>();                 // game -> owner username
	private const string ServerDir = "user://server";

	public void StartServer(int port)
	{
		IsServer = true;
		DirAccess.MakeDirRecursiveAbsolute(ServerDir + "/worlds");
		LoadAccounts();
		LoadGames();

		if (_games.Count == 0) // seed a sample game so the server is never empty
		{
			var dm = new DataModel { WorldName = "Baseplate" };
			WorldSerializer.PopulateBaseplate(dm);
			WriteGame("Baseplate", WorldSerializer.ToJson(dm, "Baseplate"), "Peco");
			dm.Free();
		}

		var peer = new WebSocketMultiplayerPeer();
		var err = peer.CreateServer(port);
		if (err != Error.Ok) { GD.PrintErr("[Peco server] cannot listen on TCP " + port + ": " + err); return; }
		Multiplayer.MultiplayerPeer = peer;
		GD.Print($"[Peco server] listening (WebSocket) on port {port}. {_accounts.Count} accounts, {_games.Count} games.");
	}

	// ---- persistence ----

	private void LoadAccounts()
	{
		try
		{
			string p = ServerDir + "/accounts.json";
			if (!FileAccess.FileExists(p)) return;
			var list = JsonSerializer.Deserialize<List<Account>>(FileAccess.GetFileAsString(p));
			if (list != null) foreach (var a in list) if (!string.IsNullOrEmpty(a.Name)) _accounts[a.Name.ToLowerInvariant()] = a;
		}
		catch (Exception e) { GD.PrintErr("accounts load: " + e.Message); }
	}

	private void SaveAccounts()
	{
		using var f = FileAccess.Open(ServerDir + "/accounts.json", FileAccess.ModeFlags.Write);
		f?.StoreString(JsonSerializer.Serialize(new List<Account>(_accounts.Values)));
	}

	private void LoadGames()
	{
		try
		{
			string p = ServerDir + "/games.json";
			if (FileAccess.FileExists(p))
				_games = JsonSerializer.Deserialize<Dictionary<string, string>>(FileAccess.GetFileAsString(p)) ?? new Dictionary<string, string>();
		}
		catch (Exception e) { GD.PrintErr("games load: " + e.Message); }
	}

	private void WriteGame(string name, string json, string owner)
	{
		using (var f = FileAccess.Open($"{ServerDir}/worlds/{name}.json", FileAccess.ModeFlags.Write)) f?.StoreString(json);
		_games[name] = owner;
		using var g = FileAccess.Open(ServerDir + "/games.json", FileAccess.ModeFlags.Write);
		g?.StoreString(JsonSerializer.Serialize(_games));
	}

	// ---- validation / crypto helpers ----

	private static string CleanGameName(string s)
	{
		var sb = new StringBuilder();
		foreach (char c in (s ?? "").Trim())
			if (char.IsLetterOrDigit(c) || c == '_' || c == '-' || c == ' ') sb.Append(c);
		string r = sb.ToString().Trim();
		return r.Length > 32 ? r.Substring(0, 32) : r;
	}

	private static bool ValidUser(string u)
	{
		if (u == null || u.Length < 3 || u.Length > 16) return false;
		foreach (char c in u) if (!(c < 128 && (char.IsLetterOrDigit(c) || c == '_'))) return false;
		string l = u.ToLowerInvariant();
		return l != "peco" && l != "admin" && l != "system" && l != "moderator";
	}

	private static string CleanDisplay(string d)
	{
		var sb = new StringBuilder();
		foreach (char c in (d ?? "").Trim())
			if (char.IsLetterOrDigit(c) || c == ' ' || c == '_' || c == '-' || c == '.') sb.Append(c);
		string r = System.Text.RegularExpressions.Regex.Replace(sb.ToString().Trim(), @"\s+", " ");
		return r.Length > 24 ? r.Substring(0, 24).Trim() : r;
	}

	private static bool ValidBirthday(int y, int m, int d)
	{
		try
		{
			var dt = new DateTime(y, m, d);
			return y >= 1900 && dt <= DateTime.UtcNow.Date;
		}
		catch { return false; }
	}

	private static byte[] HashPassword(string password, byte[] salt) =>
		System.Security.Cryptography.Rfc2898DeriveBytes.Pbkdf2(password, salt, 100_000, System.Security.Cryptography.HashAlgorithmName.SHA256, 32);

	private static string HashToken(string token) =>
		Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(Encoding.UTF8.GetBytes(token)));

	private static string NewToken() =>
		Convert.ToHexString(System.Security.Cryptography.RandomNumberGenerator.GetBytes(32));

	private string UserOf(long id) => _peerUser.TryGetValue(id, out var k) ? k : null;

	private static string LightAvatar(string json)
	{
		if (string.IsNullOrEmpty(json)) return "";
		return AvatarData.FromJson(json).ToLightJson();
	}

	// ---- auth ----

	private bool AuthAllowed(long id)
{
	if (_authFails.TryGetValue(id, out int n) && n >= 6)
	{
		Multiplayer.MultiplayerPeer.DisconnectPeer((int)id);
		return false;
	}
	return true;
}
	private void AuthFail(long id, string msg)
	{
		_authFails[id] = (_authFails.TryGetValue(id, out int n) ? n : 0) + 1;
		RpcId(id, nameof(C_AuthResult), false, msg, "", "", "");
	}

	private void FinishLogin(long id, Account acc, string token, string avatarJson)
	{
		string key = acc.Name.ToLowerInvariant();
		if (_userPeer.ContainsKey(key)) { RpcId(id, nameof(C_AuthResult), false, "This account is already online on another device.", "", "", ""); return; }
		if (!string.IsNullOrEmpty(avatarJson) && avatarJson.Length < 1_200_000) acc.Avatar = avatarJson;
		SaveAccounts();
		_authFails.Remove(id);
		_peerUser[id] = key;
		_userPeer[key] = id;
		RpcId(id, nameof(C_AuthResult), true, "", acc.Name, acc.Display, token);
		PushFriends(key);
		PushPresence(key);
		SendGameList(id);
		GD.Print($"[Peco server] {acc.Name} ({acc.Display}) signed in.");
	}

	// ---- friends helpers ----

	private FriendInfo InfoOf(string key, bool withPresence)
	{
		if (!_accounts.TryGetValue(key, out var a)) return null;
		var fi = new FriendInfo { Name = a.Name, Display = a.Display, Avatar = LightAvatar(a.Avatar) };
		if (withPresence)
		{
			fi.Online = _userPeer.TryGetValue(key, out long pid);
			if (fi.Online && _peerRoom.TryGetValue(pid, out var g)) fi.Place = g;
		}
		return fi;
	}

	private FriendsPayload BuildFriends(Account me)
	{
		var p = new FriendsPayload();
		foreach (string k in me.Friends) { var i = InfoOf(k, true); if (i != null) p.Friends.Add(i); }
		foreach (string k in me.Incoming) { var i = InfoOf(k, false); if (i != null) p.Incoming.Add(i); }
		foreach (string k in me.Outgoing) { var i = InfoOf(k, false); if (i != null) p.Outgoing.Add(i); }
		return p;
	}

	private void PushFriends(string key)
	{
		if (_userPeer.TryGetValue(key, out long pid) && _accounts.TryGetValue(key, out var acc))
			RpcId(pid, nameof(C_Friends), JsonSerializer.Serialize(BuildFriends(acc)));
	}

	private void PushPresence(string key)
	{
		if (!_accounts.TryGetValue(key, out var acc)) return;
		foreach (string f in acc.Friends) PushFriends(f);
	}

	private void Tell(long id, string msg) => RpcId(id, nameof(C_Notice), msg);

	private void SendGameList(long id)
	{
		var list = new List<GameInfo>();
		foreach (var kv in _games)
		{
			string owner = _accounts.TryGetValue(kv.Value.ToLowerInvariant(), out var oa) ? oa.Display : kv.Value;
			list.Add(new GameInfo { Name = kv.Key, Owner = owner, Players = _rooms.TryGetValue(kv.Key, out var r) ? r.Count : 0 });
		}
		RpcId(id, nameof(C_GameList), JsonSerializer.Serialize(list));
	}

	private void BroadcastGameLists()
	{
		foreach (long id in _peerUser.Keys) SendGameList(id);
	}

	// ---- rooms ----

	private void JoinRoom(long id, string game)
	{
		if (!_games.ContainsKey(game)) { Tell(id, "That game no longer exists."); return; }
		string path = $"{ServerDir}/worlds/{game}.json";
		if (!FileAccess.FileExists(path)) { Tell(id, "Game data missing on the server."); return; }
		LeaveRoom(id);

		if (!_rooms.TryGetValue(game, out var members)) { members = new HashSet<long>(); _rooms[game] = members; }
		string key = UserOf(id);
		var me = _accounts[key];

		var others = new List<PlayerInfo>();
		foreach (long m in members)
		{
			var ma = _accounts[UserOf(m)];
			others.Add(new PlayerInfo { Id = m, Name = ma.Display, User = ma.Name, Avatar = ma.Avatar });
		}
		foreach (long m in members)
		{
			RpcId(m, nameof(C_PlayerJoined), id, me.Display, me.Avatar);
			RpcId(m, nameof(C_Chat), "", me.Display + " joined the game.");
		}

		members.Add(id);
		_peerRoom[id] = game;
		RpcId(id, nameof(C_GameJoined), game, FileAccess.GetFileAsString(path), JsonSerializer.Serialize(others));
		PushPresence(key);
		BroadcastGameLists();
	}

	private void LeaveRoom(long id)
	{
		if (!_peerRoom.TryGetValue(id, out var game)) return;
		_peerRoom.Remove(id);
		string key = UserOf(id);
		string who = key != null && _accounts.TryGetValue(key, out var a) ? a.Display : "A player";
		if (_rooms.TryGetValue(game, out var members))
		{
			members.Remove(id);
			foreach (long m in members)
			{
				RpcId(m, nameof(C_PlayerLeft), id);
				RpcId(m, nameof(C_Chat), "", who + " left the game.");
			}
			if (members.Count == 0) _rooms.Remove(game);
		}
		if (key != null) PushPresence(key);
		BroadcastGameLists();
	}

	private void OnPeerDisconnected(long id)
	{
		_authFails.Remove(id);
		_lastChat.Remove(id);
		if (!IsServer) return;
		LeaveRoom(id);
		if (_peerUser.Remove(id, out var key))
		{
			_userPeer.Remove(key);
			PushPresence(key);
		}
	}

	// =================================================================== SERVER RPCs (client -> server)

	[Rpc(MultiplayerApi.RpcMode.AnyPeer, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
	public void S_Register(string user, string display, int by, int bm, int bd, string password, string avatarJson)
	{
		if (!Multiplayer.IsServer()) return;
		long id = Multiplayer.GetRemoteSenderId();
		if (UserOf(id) != null || !AuthAllowed(id)) return;

		if (!ValidUser(user)) { AuthFail(id, "Username must be 3-16 letters, numbers or _ (and not a reserved name)."); return; }
		string disp = CleanDisplay(display);
		if (disp.Length < 1) { AuthFail(id, "Display name must be 1-24 characters (letters, numbers, spaces)."); return; }
		if (!ValidBirthday(by, bm, bd)) { AuthFail(id, "Please enter a valid birthday."); return; }
		if (password == null || password.Length < 6 || password.Length > 64) { AuthFail(id, "Password must be 6-64 characters."); return; }
		string key = user.ToLowerInvariant();
		if (_accounts.ContainsKey(key)) { AuthFail(id, "That username is already taken."); return; }

		byte[] salt = System.Security.Cryptography.RandomNumberGenerator.GetBytes(16);
		string token = NewToken();
		var acc = new Account
		{
			Name = user, Display = disp, BirthYear = by, BirthMonth = bm, BirthDay = bd,
			Salt = Convert.ToBase64String(salt), Hash = Convert.ToBase64String(HashPassword(password, salt)),
			Created = DateTime.UtcNow.ToString("o")
		};
		acc.Tokens.Add(HashToken(token));
		_accounts[key] = acc;
		FinishLogin(id, acc, token, avatarJson);
	}

	[Rpc(MultiplayerApi.RpcMode.AnyPeer, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
	public void S_LoginPassword(string user, string password, string avatarJson)
	{
		if (!Multiplayer.IsServer()) return;
		long id = Multiplayer.GetRemoteSenderId();
		if (UserOf(id) != null || !AuthAllowed(id)) return;
		string key = (user ?? "").Trim().ToLowerInvariant();
		if (!_accounts.TryGetValue(key, out var acc) || string.IsNullOrEmpty(acc.Hash) || password == null)
		{ AuthFail(id, "Wrong username or password."); return; }

		byte[] expected = Convert.FromBase64String(acc.Hash);
		byte[] actual = HashPassword(password, Convert.FromBase64String(acc.Salt));
		if (!System.Security.Cryptography.CryptographicOperations.FixedTimeEquals(expected, actual))
		{ AuthFail(id, "Wrong username or password."); return; }

		string token = NewToken();
		acc.Tokens.Add(HashToken(token));
		while (acc.Tokens.Count > 6) acc.Tokens.RemoveAt(0);
		FinishLogin(id, acc, token, avatarJson);
	}

	[Rpc(MultiplayerApi.RpcMode.AnyPeer, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
	public void S_LoginToken(string user, string token, string avatarJson)
	{
		if (!Multiplayer.IsServer()) return;
		long id = Multiplayer.GetRemoteSenderId();
		if (UserOf(id) != null || !AuthAllowed(id)) return;
		string key = (user ?? "").Trim().ToLowerInvariant();
		if (!_accounts.TryGetValue(key, out var acc) || string.IsNullOrEmpty(token) || !acc.Tokens.Contains(HashToken(token)))
		{ AuthFail(id, "Your session expired. Please log in again."); return; }
		FinishLogin(id, acc, token, avatarJson);
	}

	[Rpc(MultiplayerApi.RpcMode.AnyPeer, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
	public void S_Logout(string token)
	{
		if (!Multiplayer.IsServer()) return;
		string key = UserOf(Multiplayer.GetRemoteSenderId());
		if (key == null || string.IsNullOrEmpty(token)) return;
		_accounts[key].Tokens.Remove(HashToken(token));
		SaveAccounts();
	}

	[Rpc(MultiplayerApi.RpcMode.AnyPeer, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
	public void S_ChangeDisplay(string name)
	{
		if (!Multiplayer.IsServer()) return;
		long id = Multiplayer.GetRemoteSenderId();
		string key = UserOf(id);
		if (key == null) return;
		string disp = CleanDisplay(name);
		if (disp.Length < 1) { Tell(id, "Display name must be 1-24 characters."); return; }
		_accounts[key].Display = disp;
		SaveAccounts();
		RpcId(id, nameof(C_AuthResult), true, "", _accounts[key].Name, disp, "");
		PushFriends(key);
		PushPresence(key);
		Tell(id, "Display name changed to " + disp + ".");
	}

	[Rpc(MultiplayerApi.RpcMode.AnyPeer, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
	public void S_ListGames()
	{
		if (!Multiplayer.IsServer()) return;
		long id = Multiplayer.GetRemoteSenderId();
		if (UserOf(id) != null) SendGameList(id);
	}

	[Rpc(MultiplayerApi.RpcMode.AnyPeer, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
	public void S_Publish(string name, string json)
	{
		if (!Multiplayer.IsServer()) return;
		long id = Multiplayer.GetRemoteSenderId();
		string key = UserOf(id);
		if (key == null) return;
		string game = CleanGameName(name);
		if (game.Length == 0) game = "Untitled";
		if (json == null || json.Length > 8_000_000) { Tell(id, "World is too large to publish."); return; }
		try
		{
			var wf = JsonSerializer.Deserialize<WorldFile>(json);
			if (wf?.DataModel == null) throw new Exception("bad world");
		}
		catch { Tell(id, "That world file is invalid."); return; }

		var me = _accounts[key];
		if (_games.TryGetValue(game, out var owner) && !string.Equals(owner, me.Name, StringComparison.OrdinalIgnoreCase))
		{ Tell(id, "A game called '" + game + "' already exists. Rename your world and publish again."); return; }
		if (_rooms.ContainsKey(game)) { Tell(id, "Players are in that game right now. Try again later."); return; }

		WriteGame(game, json, me.Name);
		Tell(id, $"Published '{game}'. It is now playable online.");
		BroadcastGameLists();
	}

	[Rpc(MultiplayerApi.RpcMode.AnyPeer, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
	public void S_JoinGame(string game)
	{
		if (!Multiplayer.IsServer()) return;
		long id = Multiplayer.GetRemoteSenderId();
		if (UserOf(id) == null) return;
		JoinRoom(id, game);
	}

	[Rpc(MultiplayerApi.RpcMode.AnyPeer, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
	public void S_Leave()
	{
		if (!Multiplayer.IsServer()) return;
		LeaveRoom(Multiplayer.GetRemoteSenderId());
	}

	[Rpc(MultiplayerApi.RpcMode.AnyPeer, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
	public void S_State(Vector3 pos, float yaw, float speed, bool air, float vy)
	{
		if (!Multiplayer.IsServer()) return;
		long id = Multiplayer.GetRemoteSenderId();
		if (!_peerRoom.TryGetValue(id, out var game) || !_rooms.TryGetValue(game, out var members)) return;
		foreach (long m in members)
			if (m != id) RpcId(m, nameof(C_State), id, pos, yaw, speed, air, vy);
	}

	[Rpc(MultiplayerApi.RpcMode.AnyPeer, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
	public void S_Chat(string text)
	{
		if (!Multiplayer.IsServer()) return;
		long id = Multiplayer.GetRemoteSenderId();
		string key = UserOf(id);
		if (key == null || !_peerRoom.TryGetValue(id, out var game) || !_rooms.TryGetValue(game, out var members)) return;

		ulong now = Time.GetTicksMsec();
		if (_lastChat.TryGetValue(id, out ulong last) && now - last < 700) return; // rate limit
		_lastChat[id] = now;

		var sb = new StringBuilder();
		foreach (char c in (text ?? "").Trim()) if (!char.IsControl(c)) sb.Append(c);
		string msg = sb.ToString();
		if (msg.Length > 140) msg = msg.Substring(0, 140);
		msg = System.Text.RegularExpressions.Regex.Replace(msg, @"(https?://|www\.)\S+", "###", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
		if (msg.Length == 0) return;

		string disp = _accounts[key].Display;
		foreach (long m in members) RpcId(m, nameof(C_Chat), disp, msg);
	}

	[Rpc(MultiplayerApi.RpcMode.AnyPeer, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
	public void S_UpdateAvatar(string json)
	{
		if (!Multiplayer.IsServer()) return;
		string key = UserOf(Multiplayer.GetRemoteSenderId());
		if (key == null) return;
		if (json != null && json.Length < 1_200_000) _accounts[key].Avatar = json;
		SaveAccounts();
		PushPresence(key);
	}

	[Rpc(MultiplayerApi.RpcMode.AnyPeer, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
	public void S_FriendRequest(string target)
	{
		if (!Multiplayer.IsServer()) return;
		long id = Multiplayer.GetRemoteSenderId();
		string key = UserOf(id);
		if (key == null) return;
		string tk = (target ?? "").Trim().TrimStart('@').ToLowerInvariant();
		if (!_accounts.TryGetValue(tk, out var other)) { Tell(id, $"No player with the username '{target}'."); return; }
		var me = _accounts[key];
		if (tk == key) { Tell(id, "You can't add yourself."); return; }
		if (me.Friends.Contains(tk)) { Tell(id, $"You're already friends with {other.Display}."); return; }
		if (me.Outgoing.Contains(tk)) { Tell(id, "Request already sent."); return; }

		if (me.Incoming.Contains(tk)) // they already asked us -> accept
		{
			me.Incoming.Remove(tk); other.Outgoing.Remove(key);
			me.Friends.Add(tk); other.Friends.Add(key);
			Tell(id, $"You and {other.Display} are now friends!");
		}
		else
		{
			me.Outgoing.Add(tk); other.Incoming.Add(key);
			Tell(id, $"Friend request sent to {other.Display}.");
			if (_userPeer.TryGetValue(tk, out long op)) Tell(op, $"{me.Display} (@{me.Name}) sent you a friend request.");
		}
		SaveAccounts();
		PushFriends(key); PushFriends(tk);
	}

	[Rpc(MultiplayerApi.RpcMode.AnyPeer, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
	public void S_FriendRespond(string from, bool accept)
	{
		if (!Multiplayer.IsServer()) return;
		long id = Multiplayer.GetRemoteSenderId();
		string key = UserOf(id);
		if (key == null) return;
		string fk = (from ?? "").ToLowerInvariant();
		var me = _accounts[key];
		if (!me.Incoming.Contains(fk) || !_accounts.TryGetValue(fk, out var other)) return;
		me.Incoming.Remove(fk); other.Outgoing.Remove(key);
		if (accept)
		{
			me.Friends.Add(fk); other.Friends.Add(key);
			if (_userPeer.TryGetValue(fk, out long op)) Tell(op, $"{me.Display} accepted your friend request!");
		}
		SaveAccounts();
		PushFriends(key); PushFriends(fk);
	}

	[Rpc(MultiplayerApi.RpcMode.AnyPeer, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
	public void S_Unfriend(string name)
	{
		if (!Multiplayer.IsServer()) return;
		string key = UserOf(Multiplayer.GetRemoteSenderId());
		if (key == null) return;
		string fk = (name ?? "").ToLowerInvariant();
		if (!_accounts.TryGetValue(fk, out var other)) return;
		_accounts[key].Friends.Remove(fk);
		other.Friends.Remove(key);
		SaveAccounts();
		PushFriends(key); PushFriends(fk);
	}

	[Rpc(MultiplayerApi.RpcMode.AnyPeer, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
	public void S_JoinFriend(string friend)
	{
		if (!Multiplayer.IsServer()) return;
		long id = Multiplayer.GetRemoteSenderId();
		string key = UserOf(id);
		if (key == null) return;
		string fk = (friend ?? "").ToLowerInvariant();
		if (!_accounts[key].Friends.Contains(fk)) { Tell(id, "You can only join friends."); return; }
		if (!_userPeer.TryGetValue(fk, out long fp) || !_peerRoom.TryGetValue(fp, out var game))
		{ Tell(id, "Your friend isn't in a game right now."); return; }
		JoinRoom(id, game);
	}

	// =================================================================== CLIENT RPCs (server -> client)

	private bool FromServer() => Multiplayer.GetRemoteSenderId() == 1;

	[Rpc(MultiplayerApi.RpcMode.AnyPeer, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
	public void C_AuthResult(bool ok, string message, string user, string display, string token)
	{
		if (!FromServer()) return;
		if (ok)
		{
			LoggedIn = true;
			Connecting = false;
			var d = AppSettings.Data;
			d.AccountName = user;
			d.DisplayName = display;
			if (!string.IsNullOrEmpty(token)) d.SessionToken = token;
			AppSettings.Save();
			Status = "Online as " + display;
			AuthResult?.Invoke(true, "");
			ConnectionChanged?.Invoke(true);
		}
		else
		{
			Status = message;
			AuthResult?.Invoke(false, message);
			Notice?.Invoke(message);
			Multiplayer.MultiplayerPeer?.Close();
			Multiplayer.MultiplayerPeer = new OfflineMultiplayerPeer();
			Connecting = false;
			LoggedIn = false;
			ConnectionChanged?.Invoke(false);
		}
	}

	[Rpc(MultiplayerApi.RpcMode.AnyPeer, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
	public void C_Friends(string json)
	{
		if (!FromServer()) return;
		try { Friends = JsonSerializer.Deserialize<FriendsPayload>(json) ?? new FriendsPayload(); }
		catch { Friends = new FriendsPayload(); }
		FriendsUpdated?.Invoke(Friends);
	}

	[Rpc(MultiplayerApi.RpcMode.AnyPeer, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
	public void C_GameList(string json)
	{
		if (!FromServer()) return;
		try { Games = JsonSerializer.Deserialize<List<GameInfo>>(json) ?? new List<GameInfo>(); }
		catch { Games = new List<GameInfo>(); }
		GamesUpdated?.Invoke(Games);
	}

	[Rpc(MultiplayerApi.RpcMode.AnyPeer, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
	public void C_GameJoined(string game, string worldJson, string playersJson)
	{
		if (!FromServer()) return;
		List<PlayerInfo> players;
		try { players = JsonSerializer.Deserialize<List<PlayerInfo>>(playersJson) ?? new List<PlayerInfo>(); }
		catch { players = new List<PlayerInfo>(); }
		GameJoined?.Invoke(game, worldJson, players);
	}

	[Rpc(MultiplayerApi.RpcMode.AnyPeer, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
	public void C_PlayerJoined(long id, string display, string avatar)
	{
		if (!FromServer()) return;
		PlayerJoined?.Invoke(new PlayerInfo { Id = id, Name = display, Avatar = avatar });
	}

	[Rpc(MultiplayerApi.RpcMode.AnyPeer, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
	public void C_PlayerLeft(long id)
	{
		if (!FromServer()) return;
		PlayerLeft?.Invoke(id);
	}

	[Rpc(MultiplayerApi.RpcMode.AnyPeer, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
	public void C_State(long id, Vector3 pos, float yaw, float speed, bool air, float vy)
	{
		if (!FromServer()) return;
		PlayerState?.Invoke(id, pos, yaw, speed, air, vy);
	}

	[Rpc(MultiplayerApi.RpcMode.AnyPeer, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
	public void C_Chat(string display, string text)
	{
		if (!FromServer()) return;
		Chat?.Invoke(display, text);
	}

	[Rpc(MultiplayerApi.RpcMode.AnyPeer, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
	public void C_Notice(string msg)
	{
		if (!FromServer()) return;
		Notice?.Invoke(msg);
	}
}
