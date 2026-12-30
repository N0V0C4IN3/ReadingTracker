using System.Net;
using System.Net.Http.Json;
using Microsoft.JSInterop;
using ReadingTracker.Web.Services;

namespace ReadingTracker.Web.Tests;

/// <summary>
/// What the browser is told about a reader being signed in, which decides how the next visit opens. The
/// layout reports every page's answer to "is anyone signed in"; signing out forgets first.
/// </summary>
public class RememberedReaderTests
{
    private readonly FakeLocalStorage _browser = new();
    private readonly RememberedReader _remembered;

    public RememberedReaderTests() => _remembered = new(_browser);

    private bool Remembered => _browser[RememberedReader.StorageKey] is not null;

    [Fact]
    public async Task A_visitor_is_not_remembered()
    {
        await _remembered.SeenAsync(signedIn: false);

        Assert.False(Remembered);
    }

    [Fact]
    public async Task A_reader_signed_in_with_Google_is_remembered_from_the_page_they_come_back_to()
    {
        await _remembered.SeenAsync(signedIn: false);   // authentication/login-callback
        await _remembered.SeenAsync(signedIn: true);

        Assert.True(Remembered);
    }

    [Fact]
    public async Task Nothing_about_who_they_are_is_kept()
    {
        await _remembered.SeenAsync(signedIn: true);

        Assert.Equal("1", _browser[RememberedReader.StorageKey]);
    }

    /// <summary>Google's sign-out goes by way of authentication/logout, where the reader is still signed in.</summary>
    [Fact]
    public async Task Signing_out_of_Google_forgets_the_reader_though_a_page_is_opened_before_it_is_done()
    {
        await _remembered.SeenAsync(signedIn: true);

        await _remembered.ForgetAsync();
        await _remembered.SeenAsync(signedIn: true);    // authentication/logout
        await _remembered.SeenAsync(signedIn: false);   // the welcome page

        Assert.False(Remembered);
    }

    [Fact]
    public async Task The_dev_sign_in_is_remembered_and_its_sign_out_forgotten()
    {
        var gateway = new StubHttpMessageHandler
        {
            Respond = _ => new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(new { idToken = DevToken.For("dev-reader") }) },
        };
        var http = new HttpClient(gateway) { BaseAddress = new Uri("http://localhost:5100/") };
        var provider = new DevAuthenticationStateProvider(new DevSignInSession(http, _browser));
        async Task See() => await _remembered.SeenAsync((await provider.GetAuthenticationStateAsync()).User.Identity!.IsAuthenticated);

        await See();
        Assert.False(Remembered);

        Assert.True(await provider.SignInAsync("dev-reader"));
        await See();
        Assert.True(Remembered);

        await _remembered.ForgetAsync();
        await provider.SignOutAsync();
        await See();
        Assert.False(Remembered);
    }

    [Fact]
    public async Task Signing_in_again_on_the_same_page_load_is_remembered_again()
    {
        await _remembered.SeenAsync(signedIn: true);
        await _remembered.ForgetAsync();
        await _remembered.SeenAsync(signedIn: false);

        await _remembered.SeenAsync(signedIn: true);

        Assert.True(Remembered);
    }

    [Fact]
    public async Task A_sign_in_that_ran_out_is_still_remembered()
    {
        _browser.Seed(RememberedReader.StorageKey, "1");

        await _remembered.SeenAsync(signedIn: false);

        Assert.True(Remembered);
    }

    [Fact]
    public async Task A_browser_that_refuses_storage_stops_nothing()
    {
        var remembered = new RememberedReader(new RefusingStorage());

        await remembered.SeenAsync(signedIn: true);
        await remembered.ForgetAsync();
    }

    private sealed class RefusingStorage : IJSRuntime
    {
        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args) =>
            throw new JSException("The operation is insecure.");

        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args) =>
            InvokeAsync<TValue>(identifier, args);
    }
}
