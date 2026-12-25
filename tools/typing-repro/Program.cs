using System.Diagnostics;
using System.Globalization;
using System.Drawing;
using System.IO;
using PcRemote.Agent.Commands;
using System.Text;

namespace TypingRepro;

internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        var o = Options.Parse(args);
        if (o is null)
        {
            Console.WriteLine("Használat: dotnet run --project tools/typing-repro -- [--target notepad|edge|textbox|foreground] [--methods batch,unicode,unicode-enter,vk,clipboard,agent]");
            Console.WriteLine("           [--runs 5] [--stall 200] [--enter-wait 150] [--csv FÁJL] [--text \"…\"] [--probe] [--check-restore] [--delay 5]");
            Console.WriteLine("  élő gépelés (B17): --live [--methods edit-unicode,edit-batch,edit-paste,edit-mixed] [--scenarios tempo,gyors,javitas,backspace,enter,szavak,hosszu]");
            return 2;
        }
        try
        {
            if (o.Probe) { Console.WriteLine(NotepadTarget.Probe()); return 0; }
            if (Native.CapsLockOn() && o.Methods.Contains("vk"))
                throw new InvalidOperationException("A Caps Lock be van kapcsolva – a vk módszer megfordítaná a kis- és nagybetűket.");
            if (o.Target == "foreground") return RunForeground(o);

            ITarget target = o.Target switch
            {
                "notepad" => NotepadTarget.Open(),
                "edge" => EdgeTarget.Open(),
                _ => new TextBoxTarget(o.StallMs)
            };
            if (o.Live)
            {
                var live = new List<RunResult>();
                try
                {
                    foreach (var id in o.Scenarios)
                        foreach (var name in o.Methods)
                        {
                            var m = LiveMethod.All.First(x => x.Name == name);
                            for (int run = 1; run <= o.Runs; run++)
                            {
                                var scenario = LiveScenarios.Create(id, run);
                                live.Add(Measure(target, new LiveMethod(name, m.Strategy, m.SettleMs, m.IntervalMs, scenario), id, scenario.Expected, run, 0));
                            }
                        }
                }
                finally
                {
                    Console.WriteLine(target.Close());
                }
                Report(live, o);
                return 0;
            }
            if (o.CheckRestore)
            {
                try { return CheckRestore(target, o); }
                finally { Console.WriteLine(target.Close()); }
            }
            var results = new List<RunResult>();
            try
            {
                foreach (var (textId, text) in o.Texts)
                    foreach (var method in o.Methods)
                        for (int run = 1; run <= o.Runs; run++)
                            results.Add(Measure(target, Methods.Create(method, o.EnterWaitMs), textId, text, run,
                                target.Name == "textbox" ? o.StallMs : 0));
            }
            finally
            {
                Console.WriteLine(target.Close());
            }
            Report(results, o);
            return 0;
        }
        catch (Exception e)
        {
            Console.WriteLine($"Megszakítva: {e.Message}");
            return 1;
        }
    }

    private static int CheckRestore(ITarget target, Options o)
    {
        var userClipboard = ClipboardSnapshot.From(Clipboard.GetDataObject());
        var file = Path.Combine(Path.GetTempPath(), "pcremote_restore_test.txt");
        File.WriteAllText(file, "minta");
        int failures = 0;
        try
        {
            for (int run = 1; run <= o.Runs; run++)
            {
                var sample = new DataObject();
                sample.SetData(DataFormats.UnicodeText, $"minta {run} – Árvíztűrő");
                sample.SetData("HTML Format", new MemoryStream(Encoding.UTF8.GetBytes($"<b>minta {run}</b>")));
                sample.SetData(DataFormats.FileDrop, new[] { file });
                using var bmp = new Bitmap(4, 4);
                bmp.SetPixel(1, 1, Color.FromArgb(run * 20, 40, 60));
                sample.SetData(DataFormats.Bitmap, bmp);
                using (var png = new MemoryStream())
                {
                    bmp.Save(png, System.Drawing.Imaging.ImageFormat.Png);
                    sample.SetData("PNG", new MemoryStream(png.ToArray()));
                }
                Clipboard.SetDataObject(sample, copy: true, retryTimes: 10, retryDelay: 50);
                var before = ClipboardSnapshot.From(Clipboard.GetDataObject());

                var text = o.Texts[^1].Text;
                var r = Measure(target, new AgentMethod(), "minta", text, run, 0);
                var after = ClipboardSnapshot.From(Clipboard.GetDataObject());
                var diff = before.Differences(after);
                var extra = after.Formats.Except(before.Formats).ToList();
                bool ok = r.Exact && diff.Count == 0 && extra.Count == 0;
                if (!ok) failures++;
                Console.WriteLine($"visszaállítás #{run}: {(ok ? "rendben" : "HIBA")}; {before.Formats.Count} formátum, " +
                                  $"eltérő: [{string.Join(", ", diff)}], többlet: [{string.Join(", ", extra)}], " +
                                  $"ki nem olvasható: [{string.Join(", ", before.Unreadable)}], beillesztés hibátlan: {r.Exact}");
            }
        }
        finally
        {
            if (userClipboard.IsEmpty) Clipboard.Clear();
            else Clipboard.SetDataObject(userClipboard.ToDataObject(), copy: true, retryTimes: 10, retryDelay: 50);
            var back = userClipboard.Differences(ClipboardSnapshot.From(Clipboard.GetDataObject()));
            Console.WriteLine($"Az eredeti vágólapod visszaállítva: {userClipboard.Formats.Count} formátum, eltérő: {back.Count}, " +
                              $"ki nem olvasható volt: {userClipboard.Unreadable.Count}");
            File.Delete(file);
        }
        Console.WriteLine($"Összesítés: {o.Runs - failures}/{o.Runs} futás hibátlan (beillesztés és visszaállítás).");
        return failures == 0 ? 0 : 1;
    }

    private static int RunForeground(Options o)
    {
        var text = o.Texts[^1].Text;
        for (int run = 1; run <= o.Runs; run++)
        {
            for (int s = o.DelaySeconds; s > 0; s--)
            {
                Console.WriteLine($"#{run}: kattints a célablak beviteli mezőjébe, utána ne nyúlj semmihez… {s}");
                Thread.Sleep(1000);
            }
            Native.GetWindowThreadProcessId(Native.GetForegroundWindow(), out var pid);
            string name;
            try { name = Process.GetProcessById((int)pid).ProcessName; } catch (ArgumentException) { name = "?"; }
            var method = new AgentMethod();
            method.Type(text);
            Console.WriteLine($"#{run}: célfolyamat: {name}; {method.Note}");
        }
        return 0;
    }

    // A futás akkor zárul le, ha a célprogram szövege 1,5 másodpercig nem változik, legfeljebb 30 másodperc
    // várakozással. A mért idő az utolsó változásig tart.
    private static RunResult Measure(ITarget target, ITypingMethod method, string textId, string text, int run, int stallMs)
    {
        target.Prepare();
        var clock = Stopwatch.StartNew();
        method.Type(text);

        string last = target.ReadText();
        double lastChange = clock.Elapsed.TotalMilliseconds;
        var stable = Stopwatch.StartNew();
        while (stable.Elapsed < TimeSpan.FromMilliseconds(1500) && clock.Elapsed < TimeSpan.FromSeconds(30))
        {
            Thread.Sleep(50);
            var now = target.ReadText();
            if (now != last) { last = now; lastChange = clock.Elapsed.TotalMilliseconds; stable.Restart(); }
        }
        method.AfterStable();

        int correct = text.Zip(last).Count(p => p.First == p.Second);
        var r = new RunResult(target.Name, method.Name, textId, run, stallMs, text.Length, last.Length, correct,
            EditDistance(text, last), last == text, lastChange, method.Note);
        Console.WriteLine($"{r.Target} {r.Text,-6} {r.Method,-13} #{run}: {correct}/{text.Length} helyes, távolság {r.EditDistance}, " +
                          $"{lastChange:F0} ms, kapott: {last.Replace("\n", "⏎")} {r.Note}");
        return r;
    }

    private static int EditDistance(string a, string b)
    {
        var prev = Enumerable.Range(0, b.Length + 1).ToArray();
        for (int i = 1; i <= a.Length; i++)
        {
            var cur = new int[b.Length + 1];
            cur[0] = i;
            for (int j = 1; j <= b.Length; j++)
                cur[j] = Math.Min(Math.Min(cur[j - 1] + 1, prev[j] + 1), prev[j - 1] + (a[i - 1] == b[j - 1] ? 0 : 1));
            prev = cur;
        }
        return prev[b.Length];
    }

    private static void Report(List<RunResult> results, Options o)
    {
        Console.WriteLine();
        Console.WriteLine($"Összesítés (célpont: {o.Target}, futás módszerenként: {o.Runs})");
        Console.WriteLine("szöveg | módszer       | hibátlan | helyes karakter | átl. távolság | idő medián (ms)");
        foreach (var g in results.GroupBy(r => (r.Text, r.Method)))
        {
            var durations = g.Select(r => r.DurationMs).Order().ToList();
            double correctPct = 100.0 * g.Sum(r => r.Correct) / g.Sum(r => r.Expected);
            Console.WriteLine(string.Create(CultureInfo.InvariantCulture,
                $"{g.Key.Text,-6} | {g.Key.Method,-13} | {g.Count(r => r.Exact)}/{g.Count(),-6} | {correctPct,6:F1} %        | {g.Average(r => r.EditDistance),6:F1}        | {durations[durations.Count / 2]:F0}"));
        }

        var csv = new StringBuilder("target,text,method,run,stall_ms,expected,actual_len,correct,edit_distance,exact,duration_ms,note\n");
        foreach (var r in results)
            csv.Append(string.Create(CultureInfo.InvariantCulture,
                $"{r.Target},{r.Text},{r.Method},{r.Run},{r.StallMs},{r.Expected},{r.ActualLength},{r.Correct},{r.EditDistance},{(r.Exact ? 1 : 0)},{r.DurationMs:F1},\"{r.Note}\"\n"));
        File.WriteAllText(o.CsvPath, csv.ToString());
        Console.WriteLine($"CSV: {Path.GetFullPath(o.CsvPath)}");
    }
}

internal sealed record RunResult(string Target, string Method, string Text, int Run, int StallMs, int Expected,
    int ActualLength, int Correct, int EditDistance, bool Exact, double DurationMs, string Note);

internal sealed record Options(string Target, string[] Methods, int Runs, int StallMs, int EnterWaitMs, string CsvPath,
    (string Id, string Text)[] Texts, bool Probe, bool CheckRestore, int DelaySeconds, bool Live, string[] Scenarios)
{
    public static readonly (string, string)[] DefaultTexts =
    [
        ("1sor", "Árvíztűrő tükörfúrógép"),
        ("3sor", "Árvíztűrő tükörfúrógép\nÁrvíztűrő tükörfúrógép\nÁrvíztűrő tükörfúrógép"),
    ];

    public static Options? Parse(string[] args)
    {
        string target = "notepad", csv = "typing_repro.csv";
        string[]? methods = null;
        string[] scenarios = LiveScenarios.All;
        int runs = 5, stall = 200, enterWait = 150;
        (string, string)[] texts = DefaultTexts;
        bool probe = false, checkRestore = false, live = false;
        int delay = 5;
        for (int i = 0; i < args.Length; i++)
        {
            string? next = i + 1 < args.Length ? args[i + 1] : null;
            switch (args[i])
            {
                case "--probe": probe = true; continue;
                case "--check-restore": checkRestore = true; continue;
                case "--live": live = true; continue;
                case "--delay" when int.TryParse(next, out delay) && delay >= 1: break;
                case "--target" when next is "notepad" or "edge" or "textbox" or "foreground": target = next; break;
                case "--methods" when next is not null:
                    methods = next.Split(',', StringSplitOptions.RemoveEmptyEntries);
                    break;
                case "--scenarios" when next is not null:
                    scenarios = next.Split(',', StringSplitOptions.RemoveEmptyEntries);
                    if (scenarios.Any(s => !LiveScenarios.All.Contains(s))) return null;
                    break;
                case "--runs" when int.TryParse(next, out runs) && runs > 0: break;
                case "--stall" when int.TryParse(next, out stall) && stall >= 0: break;
                case "--enter-wait" when int.TryParse(next, out enterWait) && enterWait >= 0: break;
                case "--csv" when next is not null: csv = next; break;
                case "--text" when next is not null: texts = [("egyedi", next.Replace("\\n", "\n"))]; break;
                default: return null;
            }
            i++;
        }
        var allowed = live ? LiveMethod.All.Select(m => m.Name).ToArray() : TypingRepro.Methods.All;
        methods ??= allowed;
        if (methods.Any(m => !allowed.Contains(m))) return null;
        if (live && target is "textbox" or "foreground") return null;
        return new Options(target, methods, runs, stall, enterWait, csv, texts, probe, checkRestore, delay, live, scenarios);
    }
}
