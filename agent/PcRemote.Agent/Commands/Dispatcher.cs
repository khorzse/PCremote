using System.Text.Json;
using PcRemote.Agent.Protocol;

namespace PcRemote.Agent.Commands;

public readonly record struct Reply(string? Line, bool Close);

// A Dispatcher csak sikeres PAIR vagy HELLO után kap üzeneteket. Itt már kizárólag a parancs típusát kell a megfelelő
// művelethez irányítani.
public sealed class Dispatcher(IInputInjector input)
{
    public Action<string>? Notify { get; set; }

    public Reply Handle(string line)
    {
        try
        {
            using var doc = JsonDocument.Parse(line);
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object
                || !root.TryGetProperty("type", out var type)
                || type.ValueKind != JsonValueKind.String)
                return BadMessage("Hiányzó type mező.");

            switch (type.GetString())
            {
                case "PING":
                    return new Reply(Messages.Pong(root.GetProperty("seq").GetInt64(), root.GetProperty("ts").GetInt64()), false);
                case "MOVE":
                    input.Move(root.GetProperty("dx").GetInt32(), root.GetProperty("dy").GetInt32());
                    return Ok;
                case "CLICK":
                    var button = ParseButton(root.GetProperty("button").GetString());
                    var action = ParseAction(root.GetProperty("action").GetString());
                    if (button is null || action is null) return Unsupported("Nem támogatott gomb vagy művelet.");
                    input.Button(button.Value, action.Value);
                    return Ok;
                case "SCROLL":
                    input.Scroll(root.GetProperty("dy").GetInt32(), root.GetProperty("dx").GetInt32());
                    return Ok;
                case "TEXT":
                    // A TEXT és EDIT tartalma nem kerül naplóba, válaszba vagy hibaüzenetbe. Csak a végrehajtó kapja
                    // meg, a hibákhoz rögzített általános szöveg tartozik.
                    var text = root.GetProperty("text").GetString() ?? throw new FormatException();
                    if (text.Length > Messages.MaxTextLength) return BadMessage("Túl hosszú szöveg.");
                    var mode = root.TryGetProperty("mode", out var m) ? m.GetString() : "paste";
                    TextMode textMode;
                    if (mode == "paste") textMode = TextMode.Paste;
                    else if (mode == "type") textMode = TextMode.Type;
                    else return Unsupported("Nem támogatott szövegküldési mód.");
                    input.Type(text, textMode, () => Notify?.Invoke(
                        Messages.Error(ErrorCodes.PasteTimeout, "A PC-n nem történt beillesztés, a szöveg nem ment át.")));
                    return Ok;
                case "EDIT":
                    var del = root.GetProperty("del").GetInt32();
                    var editText = root.GetProperty("text").GetString() ?? throw new FormatException();
                    if (del < 0 || del > Messages.MaxEditDelete) return BadMessage("Érvénytelen törlésszám.");
                    if (editText.Length > Messages.MaxTextLength) return BadMessage("Túl hosszú szöveg.");
                    if (del == 0 && editText.Length == 0) return Ok;
                    input.Edit(del, editText, () => Notify?.Invoke(
                        Messages.Error(ErrorCodes.PasteTimeout, "A PC-n nem történt beillesztés, a szöveg nem ment át.")));
                    return Ok;
                case "KEY":
                    return HandleKey(root);
                case "MEDIA":
                    return PressAction(root, KeyMap.TryGetMedia);
                case "SLIDE":
                    return PressAction(root, KeyMap.TryGetSlide);
                case "BYE":
                    return new Reply(null, true);
                default:
                    return Unsupported("Nem támogatott üzenettípus.");
            }
        }
        catch (Exception e) when (e is JsonException or KeyNotFoundException or InvalidOperationException or FormatException)
        {
            return BadMessage("Érvénytelen üzenet.");
        }
    }

    private Reply HandleKey(JsonElement root)
    {
        var name = root.GetProperty("key").GetString() ?? throw new FormatException();
        var mods = new List<VirtualKey>();
        if (root.TryGetProperty("mods", out var modsElement))
        {
            foreach (var m in modsElement.EnumerateArray())
            {
                var modName = m.GetString() ?? throw new FormatException();
                if (!KeyMap.TryGetModifier(modName, out var mod)) return Unsupported("Nem támogatott módosító.");
                mods.Add(mod);
            }
        }
        if (!KeyMap.TryGetKey(name, out var key)) return Unsupported("Nem támogatott billentyű.");
        input.Key(key, mods);
        return Ok;
    }

    private delegate bool ActionLookup(string action, out VirtualKey key);

    private Reply PressAction(JsonElement root, ActionLookup lookup)
    {
        var action = root.GetProperty("action").GetString() ?? throw new FormatException();
        if (!lookup(action, out var key)) return Unsupported("Nem támogatott művelet.");
        input.Key(key, []);
        return Ok;
    }

    private static readonly Reply Ok = new(null, false);

    private static MouseButton? ParseButton(string? name) => name switch
    {
        "left" => MouseButton.Left,
        "right" => MouseButton.Right,
        "middle" => MouseButton.Middle,
        _ => null
    };

    private static ClickAction? ParseAction(string? name) => name switch
    {
        "click" => ClickAction.Click,
        "double" => ClickAction.Double,
        "down" => ClickAction.Down,
        "up" => ClickAction.Up,
        _ => null
    };

    // A jól formált, de nem támogatott kérés után a kapcsolat megmarad. Hibás vagy hiányos üzenetnél BAD_MESSAGE válasz
    // érkezik, majd bontunk.
    private static Reply Unsupported(string message) =>
        new(Messages.Error(ErrorCodes.Unsupported, message), false);

    private static Reply BadMessage(string message) =>
        new(Messages.Error(ErrorCodes.BadMessage, message), true);
}
