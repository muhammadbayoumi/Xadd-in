// Task 1's order, checked with no view, no window and no dispatcher. noui.py builds it on the changed Validator and runs it.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using mbi.platform;
using mbi.platform.editing;
using mbi.platform.hosting;
using mbi.platform.modules;
using mbi.platform.validation;

internal static class Order
{
    private sealed class Same : IContentHasher { public string Sha256Hex(string text) => text; }

    private sealed class Quiet : IModuleLog
    {
        public void Info(string message) { }
        public void Warning(string message) { }
        public void Error(string message, Exception exception) => throw exception;
    }

    // The debounce ends when the check says; the module's checks start at once and end when the check answers them.
    private sealed class Clock : IValidationScheduler, IDisposable
    {
        public Action Due;
        public IDisposable After(TimeSpan delay, Action action) { Due = action; return this; }
        public Task<T> Background<T>(Func<Task<T>> work) => work();
        public void Dispose() => Due = null;
    }

    private sealed class Rig
    {
        public readonly InMemoryTableStore Store = new InMemoryTableStore(new Same());
        public readonly List<TaskCompletionSource<FindingSet>> Runs = new List<TaskCompletionSource<FindingSet>>();
        public readonly Clock Clock = new Clock();
        public readonly EditService Edits;
        public readonly Validator Validator;

        public Rig()
        {
            var schema = new TableSchema("types", "Types", new[] { "Type" }, new[]
            {
                new ColumnSpec("Type", ColumnType.Text, required: true),
                new ColumnSpec("Diameter", ColumnType.Number, required: true, unit: "mm", numberFormat: "0"),
            }, new TableSheetLayout("Types", "Types", "One row per type."));
            Store.Add("types", "Types", 1, new[] { "Type", "Diameter" }, new[] { new[] { CellValue.FromText("P1"), CellValue.FromNumber(900) } });
            Edits = new EditService(new[] { schema }, Store, new Same());
            Edits.Reload();
            Validator = new Validator(Edits, (snapshot, token) => { var run = new TaskCompletionSource<FindingSet>(); Runs.Add(run); return run.Task; },
                                      id => null, Clock, new Quiet(), TimeSpan.Zero);
        }

        public void Change(double diameter) { Store.SetCell("types", 2, "Diameter", CellValue.FromNumber(diameter)); Edits.Reload(); }

        // On a thread of its own, as a check that ends in the background.
        public void End(int run, string rule) => Task.Run(() => Runs[run].SetResult(new FindingSet(
            new[] { new Finding(rule, Severity.Warning, rule, null, "checks", new[] { TableEntities.Row("types", "P1") }, null, null) }, 1, "")));

        public string Now() { Thread.Sleep(150); return string.Join(",", Validator.Current.Findings.Select(f => f.RuleId)); }
    }

    private static bool Is(string what, string found, string wanted)
    {
        Console.WriteLine($"   {(found == wanted ? "ok  " : "FAIL")} {what}: {found}");
        return found == wanted;
    }

    private static int Main()
    {
        var late = new Rig();
        late.Validator.Start();                                      // A
        late.Change(1000); late.Clock.Due();                         // B, on the changed table
        late.End(1, "B"); string first = late.Now();
        late.End(0, "A");
        bool ok = Is("B ends before A", first + " then " + late.Now(), "B then B");

        var changed = new Rig();
        changed.Validator.Start();
        changed.Change(1000);                                        // before A is taken, and no newer run has started
        changed.End(0, "A");
        ok &= Is("a change before the result", changed.Now() + "|", "|");

        var waits = new Rig();
        bool done = false;
        waits.Validator.Changed += (s, e) => done = Task.Run(() => waits.Change(1200)).Wait(2000);
        waits.Validator.Start();
        waits.End(0, "A"); waits.Now();
        ok &= Is("a listener that waits for another thread's change", done ? "goes on" : "blocks", "goes on");
        return ok ? 0 : 1;
    }
}
