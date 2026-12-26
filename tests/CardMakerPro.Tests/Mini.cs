using System.Reflection;
using System.Runtime.CompilerServices;

namespace CardMakerPro.Tests;

/// <summary>Marks a test. These few lines stand in for a test framework, so the tests run
/// anywhere the .NET SDK does with nothing to download.</summary>
[AttributeUsage(AttributeTargets.Method)] public sealed class FactAttribute : Attribute;

public sealed class Failed(string why) : Exception(why);

public static class Assert
{
    public static void True(bool b, string? why = null, [CallerArgumentExpression(nameof(b))] string e = "") { if (!b) throw new Failed(why ?? "expected true: " + e); }
    public static void False(bool b, string? why = null, [CallerArgumentExpression(nameof(b))] string e = "") { if (b) throw new Failed(why ?? "expected false: " + e); }
    public static void Null(object? o, [CallerArgumentExpression(nameof(o))] string e = "") { if (o is not null) throw new Failed($"expected null: {e} was {o}"); }
    public static void NotNull(object? o, [CallerArgumentExpression(nameof(o))] string e = "") { if (o is null) throw new Failed("was null: " + e); }
    public static void Equal<T>(T want, T got, [CallerArgumentExpression(nameof(got))] string e = "")
    {
        bool same = want is System.Collections.IEnumerable a && got is System.Collections.IEnumerable b && want is not string
            ? a.Cast<object?>().SequenceEqual(b.Cast<object?>()) : EqualityComparer<T>.Default.Equals(want, got);
        if (!same) throw new Failed($"{e}: expected {want}, got {got}");
    }
    public static void Near(double want, double got, double tol, [CallerArgumentExpression(nameof(got))] string e = "") { if (!(Math.Abs(want - got) <= tol)) throw new Failed($"{e}: expected {want} ± {tol}, got {got}"); }
    public static void Contains(string part, string? all) { if (all is null || !all.Contains(part)) throw new Failed($"\"{part}\" is not in \"{all}\""); }
    public static void Contains<T>(T item, IEnumerable<T> all) { if (!all.Contains(item)) throw new Failed($"{item} is not in the list"); }
    public static void Contains<T>(IEnumerable<T> all, Func<T, bool> f) { if (!all.Any(f)) throw new Failed("nothing in the list matches"); }
    public static void DoesNotContain<T>(IEnumerable<T> all, Func<T, bool> f) { if (all.Any(f)) throw new Failed("something in the list matches"); }
    public static void NotEmpty(System.Collections.IEnumerable all) { if (!all.Cast<object?>().Any()) throw new Failed("was empty"); }
    public static void All<T>(IEnumerable<T> all, Action<T> f) { foreach (var x in all) f(x); }
}

public static class Runner
{
    public static async Task<int> Main(string[] args)
    {
        if (args is ["--samples", var folder]) { Samples.Write(folder); return 0; }
        int ok = 0, bad = 0;
        // The results are also left beside the program, for when its console window has gone.
        using var log = new StreamWriter(Path.Combine(AppContext.BaseDirectory, "test-results.txt")) { AutoFlush = true };
        void Say(string line) { Console.WriteLine(line); log.WriteLine(line); }
        foreach (var t in typeof(Runner).Assembly.GetTypes().Where(t => t.GetMethods().Any(m => m.GetCustomAttribute<FactAttribute>() is not null)).OrderBy(t => t.Name))
            foreach (var m in t.GetMethods().Where(m => m.GetCustomAttribute<FactAttribute>() is not null))
            {
                if (args.Length > 0 && !$"{t.Name}.{m.Name}".Contains(args[0], StringComparison.OrdinalIgnoreCase)) continue;
                try
                {
                    var o = Activator.CreateInstance(t);
                    try { if (m.Invoke(o, null) is Task task) await task; }
                    finally { (o as IDisposable)?.Dispose(); }
                    ok++; Say($"  ok    {t.Name}.{m.Name}");
                }
                catch (Exception e)
                {
                    var x = e is TargetInvocationException { InnerException: { } i } ? i : e;
                    bad++; Say($"  FAIL  {t.Name}.{m.Name}: {(x is Failed ? x.Message : x.ToString())}");
                }
            }
        Say($"{ok} passed, {bad} failed.");
        if (ok + bad == 0) { Say("No test matches."); return 1; }
        return bad == 0 ? 0 : 1;
    }
}
