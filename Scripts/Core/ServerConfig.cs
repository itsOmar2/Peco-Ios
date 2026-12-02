/// <summary>
/// After you deploy the Peco server (see README: Docker / Render / Fly / VPS), put its address here and export the game.
/// Every player will then connect to it automatically - nobody needs to type an address or share your network.
///   e.g.  "wss://peco-server.onrender.com"     (hosted, HTTPS)    or    "ws://203.0.113.10:7777"  (VPS / port-forward)
/// </summary>
public static class ServerConfig
{
    public const string OfficialServer = "";

    public static string Default => string.IsNullOrEmpty(OfficialServer) ? "ws://127.0.0.1:7777" : OfficialServer;
}
