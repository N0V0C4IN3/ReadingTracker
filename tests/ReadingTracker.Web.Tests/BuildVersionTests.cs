using ReadingTracker.Web.Services;

namespace ReadingTracker.Web.Tests;

public sealed class BuildVersionTests
{
    // The label as read: each separator is followed by a non-breaking space (see below).
    private static string Read(string informationalVersion) =>
        BuildVersion.Label(informationalVersion).Replace('\u00A0', ' ');

    [Fact]
    public void A_label_too_long_for_its_line_wraps_before_a_separator_never_after_one()
    {
        var label = BuildVersion.Label("1.2.1-beta.0.7+2a90984.dirty");

        Assert.DoesNotContain("· ", label);
        Assert.Equal(2, label.Split(" ·\u00A0").Length - 1);
    }

    [Fact]
    public void A_release_reads_as_its_version_and_commit()
    {
        Assert.Equal("v1.2.0 · 2a90984", Read("1.2.0+2a90984"));
    }

    [Fact]
    public void A_build_between_releases_keeps_its_pre_release_part()
    {
        Assert.Equal("v1.2.1-beta.0.7 · 2a90984", Read("1.2.1-beta.0.7+2a90984"));
    }

    [Fact]
    public void A_full_commit_hash_is_shortened_to_seven_characters()
    {
        Assert.Equal(
            "v0.0.0-dev · 2a90984",
            Read("0.0.0-dev+2a90984009dd5aed45ae65eba7e337ee364df4b9"));
    }

    [Fact]
    public void A_build_of_uncommitted_changes_says_so()
    {
        Assert.Equal(
            "v1.2.1-beta.0.7 · 2a90984 · modified",
            Read("1.2.1-beta.0.7+2a90984.dirty"));
    }

    [Fact]
    public void A_build_that_knows_no_commit_shows_only_its_version()
    {
        Assert.Equal("v0.0.0-dev", Read("0.0.0-dev"));
    }
}
