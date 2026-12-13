// TEMPORARY PROBE — throwaway, for measuring the first book page after load. Remove before commit.
using System.Diagnostics;
using System.Net.Http.Json;
using System.Text.Json;

namespace ReadingTracker.Web.Services;

public static class PerfProbe
{
    /// <summary>Reads the body first, then times the parse alone, so a slow download is not counted as parsing.</summary>
    public static async Task<T?> Json<T>(HttpContent content, CancellationToken cancellationToken)
    {
        var text = await content.ReadAsStringAsync(cancellationToken);
        var watch = Stopwatch.StartNew();
        var value = JsonSerializer.Deserialize<T>(text, PrototypeJsonContext.ProbeOptions);
        Mark($"json {Name(typeof(T))} {text.Length}B parse {watch.Elapsed.TotalMilliseconds:F1}ms");
        return value;
    }

    public static void Mark(string what) =>
        Console.WriteLine($"[probe] {DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()} {what}");

    private static string Name(Type type) =>
        type.IsGenericType ? $"{type.Name.Split('`')[0]}<{string.Join(",", type.GetGenericArguments().Select(Name))}>" : type.Name;
}
