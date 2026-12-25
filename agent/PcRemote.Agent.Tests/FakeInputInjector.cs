using PcRemote.Agent.Commands;

namespace PcRemote.Agent.Tests;

public sealed class FakeInputInjector : IInputInjector
{
    public List<string> Calls { get; } = [];

    public void Move(int dx, int dy) => Calls.Add($"Move {dx},{dy}");

    public void Button(MouseButton button, ClickAction action) => Calls.Add($"Button {button} {action}");

    public void Scroll(int dy, int dx) => Calls.Add($"Scroll {dy},{dx}");

    public bool TimeoutNext { get; set; }

    public void Type(string text, TextMode mode, Action onPasteTimeout)
    {
        Calls.Add(mode == TextMode.Paste ? $"Type {text}" : $"TypeKeys {text}");
        if (TimeoutNext) onPasteTimeout();
    }

    public void Edit(int deleteCount, string text, Action onPasteTimeout)
    {
        Calls.Add($"Edit {deleteCount} {text}");
        if (TimeoutNext) onPasteTimeout();
    }

    public void Key(VirtualKey key, IReadOnlyList<VirtualKey> mods) =>
        Calls.Add($"Key {key.Code:X2}" + string.Concat(mods.Select(m => $"+{m.Code:X2}")));
}
