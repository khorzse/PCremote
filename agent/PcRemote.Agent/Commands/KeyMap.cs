namespace PcRemote.Agent.Commands;

public readonly record struct VirtualKey(ushort Code, bool Extended);

// A protokoll billentyűneveit Windows virtuális kódokra és a szükséges kiterjesztett jelzőre fordítjuk. Ismeretlen név
// esetén nem találgatunk, hanem UNSUPPORTED választ adunk.
public static class KeyMap
{
    private static readonly Dictionary<string, VirtualKey> Keys = Build();

    private static readonly Dictionary<string, VirtualKey> Modifiers = new()
    {
        ["CTRL"] = new(0x11, false),
        ["SHIFT"] = new(0x10, false),
        ["ALT"] = new(0x12, false),
        ["WIN"] = new(0x5B, true),
    };

    public static bool TryGetKey(string name, out VirtualKey key) => Keys.TryGetValue(name, out key);

    public static bool TryGetModifier(string name, out VirtualKey key) => Modifiers.TryGetValue(name, out key);

    private static readonly Dictionary<string, VirtualKey> MediaActions = new()
    {
        ["PLAY_PAUSE"] = new(0xB3, true),
        ["NEXT"] = new(0xB0, true),
        ["PREV"] = new(0xB1, true),
        ["STOP"] = new(0xB2, true),
        ["VOL_UP"] = new(0xAF, true),
        ["VOL_DOWN"] = new(0xAE, true),
        ["MUTE"] = new(0xAD, true),
    };

    // A prezentációs műveletek a vetítőprogramok által általánosan használt billentyűkre képződnek le. A parancs mindig
    // az előtérben lévő alkalmazáshoz kerül.
    private static readonly Dictionary<string, VirtualKey> SlideActions = new()
    {
        ["NEXT"] = new(0x22, true),
        ["PREV"] = new(0x21, true),
        ["BLACK"] = new(0x42, false),
        ["START"] = new(0x74, false),
        ["END"] = new(0x1B, false),
    };

    public static bool TryGetMedia(string action, out VirtualKey key) => MediaActions.TryGetValue(action, out key);

    public static bool TryGetSlide(string action, out VirtualKey key) => SlideActions.TryGetValue(action, out key);

    private static Dictionary<string, VirtualKey> Build()
    {
        var map = new Dictionary<string, VirtualKey>
        {
            ["ENTER"] = new(0x0D, false),
            ["ESC"] = new(0x1B, false),
            ["TAB"] = new(0x09, false),
            ["BACKSPACE"] = new(0x08, false),
            ["SPACE"] = new(0x20, false),
            ["LEFT"] = new(0x25, true),
            ["UP"] = new(0x26, true),
            ["RIGHT"] = new(0x27, true),
            ["DOWN"] = new(0x28, true),
            ["HOME"] = new(0x24, true),
            ["END"] = new(0x23, true),
            ["PAGE_UP"] = new(0x21, true),
            ["PAGE_DOWN"] = new(0x22, true),
            ["DELETE"] = new(0x2E, true),
            ["WIN"] = new(0x5B, true),
        };
        for (char c = 'A'; c <= 'Z'; c++) map[c.ToString()] = new(c, false);
        for (char c = '0'; c <= '9'; c++) map[c.ToString()] = new(c, false);
        for (int i = 1; i <= 12; i++) map[$"F{i}"] = new((ushort)(0x70 + i - 1), false);
        return map;
    }
}
