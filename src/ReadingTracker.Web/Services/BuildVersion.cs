using System.Reflection;

namespace ReadingTracker.Web.Services;

/// <summary>
/// Which build of the app this is, for the account menu: so a reader (or whoever deployed it) can
/// tell from a phone which build the pi is serving.
/// </summary>
/// <remarks>
/// The version is stamped in at build time by tools/version.sh, through the image builds'
/// VERSION argument (docs/releasing.md): 1.2.0+2a90984 at a release, 1.2.1-beta.0.7+2a90984 seven
/// commits after it. A build without the stamp, like dotnet run, is 0.0.0-dev
/// (Directory.Build.props), with the commit the SDK adds where git can be asked.
/// </remarks>
public static class BuildVersion
{
    /// <summary>This build's label, for example "v1.2.0 · 2a90984".</summary>
    public static string Current { get; } = Label(
        typeof(BuildVersion).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()
            ?.InformationalVersion ?? "0.0.0-dev");

    /// <summary>
    /// The version with a v before it and the commit after it, cut to the seven characters git
    /// shows: the SDK appends a commit's full hash, tools/version.sh its short one.
    /// </summary>
    public static string Label(string informationalVersion)
    {
        var (version, commit) = informationalVersion.Split('+', 2) switch
        {
            [var v, var c] => (v, c),
            [var v] => (v, ""),
            _ => (informationalVersion, ""),
        };

        return commit.Length == 0 ? $"v{version}" : $"v{version} · {commit[..Math.Min(7, commit.Length)]}";
    }
}
