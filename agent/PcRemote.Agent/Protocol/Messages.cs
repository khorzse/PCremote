using System.Text.Json;

namespace PcRemote.Agent.Protocol;

public static class Messages
{
    public const int DefaultPort = 47800;

    // Az üzenetsor 8 KB, a TEXT és az EDIT szövege 1000 UTF-16 kódegység, az EDIT törlésszáma pedig 1000 lehet. A
    // túllépés hibás üzenetnek számít és bontást okoz.
    public const int MaxLineBytes = 8 * 1024;

    public const int MaxTextLength = 1000;

    public const int MaxEditDelete = 1000;

    public static string Pong(long seq, long ts) =>
        JsonSerializer.Serialize(new { type = "PONG", seq, ts });

    public const int ProtocolVersion = 1;

    public static string PairOk(string secret, string agentName) =>
        JsonSerializer.Serialize(new { type = "PAIR_OK", secret, agentName });

    public static string HelloOk(string agentName) =>
        JsonSerializer.Serialize(new { type = "HELLO_OK", agentName, proto = ProtocolVersion });

    public static string Error(string code, string message) =>
        JsonSerializer.Serialize(new { type = "ERROR", code, message });
}

public static class ErrorCodes
{
    public const string AuthFailed = "AUTH_FAILED";
    public const string TokenInvalid = "TOKEN_INVALID";
    public const string NotAuthenticated = "NOT_AUTHENTICATED";
    public const string ProtoMismatch = "PROTO_MISMATCH";
    public const string BadMessage = "BAD_MESSAGE";
    public const string Unsupported = "UNSUPPORTED";
    public const string PasteTimeout = "PASTE_TIMEOUT";
}
