using PcRemote.Agent.Commands;

namespace TypingRepro;

internal sealed record LiveEdit(int Delete, string Text, int DelayMs);

internal sealed record LiveScenario(string Id, IReadOnlyList<LiveEdit> Edits)
{
    public string Expected
    {
        get
        {
            var s = "";
            foreach (var e in Edits) s = s[..Math.Max(0, s.Length - e.Delete)] + e.Text;
            return s;
        }
    }
}

internal static class LiveScenarios
{
    public static readonly string[] All = ["tempo", "gyors", "javitas", "backspace", "enter", "szavak", "hosszu"];

    public static LiveScenario Create(string id, int run)
    {
        var rnd = new Random(HashCode.Combine(id.GetHashCode(StringComparison.Ordinal), run) & 0x7fffffff);
        var edits = new List<LiveEdit>();
        void Chars(string text, int min, int max)
        {
            for (int i = 0; i < text.Length; i++)
            {
                int len = char.IsHighSurrogate(text[i]) && i + 1 < text.Length ? 2 : 1;
                edits.Add(new LiveEdit(0, text.Substring(i, len), rnd.Next(min, max + 1)));
                i += len - 1;
            }
        }
        switch (id)
        {
            case "tempo":
                Chars("Árvíztűrő tükörfúrógép", 80, 150);
                break;
            case "gyors":
                Chars("Árvíztűrő tükörfúrógép\nÉkezetes szöveg: őű ŐŰ", 25, 45);
                break;
            case "javitas":
                Chars("Ez egy tukorfurogep", 80, 150);
                edits.Add(new LiveEdit("tukorfurogep".Length, "tükörfúrógép ", 200));
                Chars("teszt", 80, 150);
                break;
            case "backspace":
                Chars("Árvíztűrő tükörfúrógép", 80, 150);
                for (int i = 0; i < 4; i++) edits.Add(new LiveEdit(1, "", 120));
                Chars("ógép", 80, 150);
                break;
            case "enter":
                Chars("Első sor", 80, 150);
                edits.Add(new LiveEdit(0, "\n", 150));
                Chars("Második sor", 80, 150);
                edits.Add(new LiveEdit(0, "\n", 150));
                Chars("Harmadik sor", 80, 150);
                break;
            case "szavak":
                foreach (var w in new[] { "Árvíztűrő ", "tükörfúrógép ", "és ", "ékezetes ", "mondat." })
                    edits.Add(new LiveEdit(0, w, rnd.Next(250, 351)));
                break;
            case "hosszu":
                Chars("Eleje: ", 80, 150);
                edits.Add(new LiveEdit(0, "Árvíztűrő tükörfúrógép és ékezetes mondat.", 200));
                break;
            default:
                throw new ArgumentException(id);
        }
        return new LiveScenario(id, edits);
    }
}

internal sealed class LiveMethod(string name, EditStrategy strategy, int settleMs, int intervalMs, LiveScenario scenario) : ITypingMethod
{
    public static readonly (string Name, EditStrategy Strategy, int SettleMs, int IntervalMs)[] All =
    [
        ("edit-unicode", EditStrategy.Unicode, 0, 0), ("edit-batch", EditStrategy.Batch, 0, 0),
        ("edit-paste", EditStrategy.Paste, 0, 0), ("edit-mixed", EditStrategy.Mixed, 0, 0),
        ("edit-s50", EditStrategy.Unicode, 50, 0), ("edit-s150", EditStrategy.Unicode, 150, 0),
        ("edit-p30", EditStrategy.Unicode, 0, 30), ("edit-p30-s100", EditStrategy.Unicode, 100, 30),
        ("edit-p60", EditStrategy.Unicode, 0, 60), ("edit-p90", EditStrategy.Unicode, 0, 90),
    ];

    private int _timeouts;

    public string Name => name;
    public string Note => $"változások: {scenario.Edits.Count}, PASTE_TIMEOUT: {_timeouts}";

    public void Type(string text)
    {
        var injector = AgentMethod.Injector;
        injector.EditStrategy = strategy;
        injector.EditSettleMs = settleMs;
        injector.EditCharIntervalMs = intervalMs;
        foreach (var e in scenario.Edits)
        {
            Thread.Sleep(e.DelayMs);
            injector.Edit(e.Delete, e.Text, () => Interlocked.Increment(ref _timeouts));
        }
        injector.WaitUntilKeyboardIdle(TimeSpan.FromSeconds(30));
    }
}
