using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using ReadingTracker.Web.Components;
using ReadingTracker.Web.Services;

namespace ReadingTracker.Web.Tests;

/// <summary>
/// The warm-up's made-up book has to be what Library and Catalog would say: a sample that no
/// longer fits its record only warms less, and nothing on screen would ever say so.
/// </summary>
public sealed class BookPageWarmUpTests
{
    [Fact]
    public void The_sessions_fit_their_record() => AssertFits<ReadingSessionView>(Element(BookPageWarmUp.Samples.Sessions));

    [Fact]
    public void The_quotes_fit_their_record() => AssertFits<QuoteView>(Element(BookPageWarmUp.Samples.Quotes));

    [Fact]
    public void The_book_fits_its_record() => AssertFits<CatalogBook>(BookPageWarmUp.Samples.Book);

    [Fact]
    public void The_entry_fits_its_record() => AssertFits<LibraryEntry>(BookPageWarmUp.Samples.Entry);

    [Fact]
    public async Task Each_sample_reads_as_the_page_reads_it()
    {
        Assert.NotEmpty((await ReadAsync<IReadOnlyList<ReadingSessionView>>(BookPageWarmUp.Samples.Sessions))!);
        Assert.NotEmpty((await ReadAsync<IReadOnlyList<QuoteView>>(BookPageWarmUp.Samples.Quotes))!);
        Assert.NotNull((await ReadAsync<CatalogBook>(BookPageWarmUp.Samples.Book))!.Description);
        Assert.NotNull((await ReadAsync<LibraryEntry>(BookPageWarmUp.Samples.Entry))!.Book);
    }

    private static string Element(string array) =>
        JsonDocument.Parse(array).RootElement[0].GetRawText();

    /// <summary>
    /// Every property the record is read into is in the sample, and nothing else is, at the top
    /// level. Computed ones (a getter and no setter) are never in an answer.
    /// </summary>
    private static void AssertFits<T>(string json)
    {
        var expected = typeof(T).GetProperties().Where(property => property.SetMethod is not null).Select(property => JsonNamingPolicy.CamelCase.ConvertName(property.Name)).Order();
        var actual = JsonDocument.Parse(json).RootElement.EnumerateObject().Select(property => property.Name).Order();

        Assert.Equal(expected, actual);
    }

    private static async Task<T?> ReadAsync<T>(string json)
    {
        using var content = new StringContent(json, Encoding.UTF8, "application/json");
        return await content.ReadFromJsonAsync<T>();
    }
}
