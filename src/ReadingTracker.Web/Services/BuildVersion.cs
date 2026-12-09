using System.Reflection;

namespace ReadingTracker.Web.Services;

/// <summary>
/// Which build of the app this is, for the account menu: so a reader (or whoever deployed it) can
/// tell from a phone which build the pi is serving.
/// </summary>
/// <remarks>
/// The version is stamped in at build time by tools/version.sh, through the image builds'
/// InformationalVersion argument (docs/releasing.md): 1.2.0+2a90984 at a release, 1.2.1-beta.0.7+2a90984 seven
/// commits after it. A build without the stamp, like dotnet run, is 0.0.0-dev
/// (Directory.Build.props), with the commit the SDK adds where git can be asked. The SDK always
/// writes the informational version, so there is always one to read.
/// </remarks>
public static class BuildVersion
{
    /// <summary>This build's label, for example "v1.2.0 · 2a90984".</summary>
    public static string Current { get; } = Label(
        typeof(BuildVersion).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()!
            .InformationalVersion);

    /// <summary>
    /// The version with a v before it and the commit after it, cut to the seven characters git
    /// shows (the SDK appends a commit's full hash, tools/version.sh its short one), and
    /// "modified" for a build of uncommitted changes (tools/version.sh's .dirty).
    /// </summary>
    public static string Label(string informationalVersion)
    {
        var plus = informationalVersion.IndexOf('+');
        if (plus < 0)
        {
            return $"v{informationalVersion}";
        }

        var version = informationalVersion[..plus];
        var metadata = informationalVersion[(plus + 1)..].Split('.');
        var commit = metadata[0][..Math.Min(7, metadata[0].Length)];
        return metadata.Contains("dirty")
            ? $"v{version}{Separator}{commit}{Separator}modified"
            : $"v{version}{Separator}{commit}";
    }

    // A non-breaking space after the dot: a label too long for the menu's width wraps before a
    // separator, never after one, so no line ends in a dot with nothing after it.
    private const string Separator = " · ";
}
