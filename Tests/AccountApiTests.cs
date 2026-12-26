using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Threading.Tasks;
using Business.Handlers.Accounts.Queries.GetAccounts;
using Core.Enums;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Tests;

public class AccountApiTests(ApiFixture api)
{
    internal static object Registration(string username) => new
    {
        username, password = ApiFixture.Password, confirmPassword = ApiFixture.Password,
        deviceId = "d", firebaseToken = "f", publicKey = "k"
    };

    [Fact]
    public async Task Register_then_login_works()
    {
        var client = api.NewClient();

        var tokens = await ApiFixture.TokensAsync(
            await client.PostAsJsonAsync("/api/account/register", Registration("register-test")));
        await ApiFixture.TokensAsync(await ApiFixture.SignInAsync(client, "register-test"));

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", tokens.Token);
        Assert.Contains("register-test", await client.GetStringAsync("/api/account/get-profile"));
    }

    [Fact]
    public async Task Username_is_unique_ignoring_case_even_under_a_race()
    {
        var client = api.NewClient();
        var responses = await Task.WhenAll(Enumerable.Range(0, 4).Select(i =>
            client.PostAsJsonAsync("/api/account/register", Registration(i % 2 == 0 ? "race-test" : "RACE-test"))));

        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.OK);
        Assert.All(responses.Where(r => r.StatusCode != HttpStatusCode.OK),
            r => Assert.Equal(HttpStatusCode.Conflict, r.StatusCode));
        await client.PostAsJsonAsync("/api/account/register", Registration("Race-Test"))
            .ShouldFailAsync(HttpStatusCode.Conflict, "AccountAlreadyHave");
    }

    [Fact]
    public async Task Deleting_the_own_profile_needs_the_password_and_keeps_the_name_reserved()
    {
        var (client, account) = await api.LoginAsync();

        await client.PostAsJsonAsync("/api/account/delete-profile", new { password = "Wrong!Pass123" })
            .ShouldFailAsync(HttpStatusCode.BadRequest, "PasswordError");
        await client.PostAsJsonAsync("/api/account/delete-profile", new { password = ApiFixture.Password })
            .ShouldSucceedAsync();

        await client.GetAsync("/api/account/get-profile").ShouldFailAsync(HttpStatusCode.Unauthorized, "Unauthorized");
        await ApiFixture.SignInAsync(client, account.Username)
            .ShouldFailAsync(HttpStatusCode.Unauthorized, "InvalidCredentials");
        await client.PostAsJsonAsync("/api/account/register", Registration(account.Username))
            .ShouldFailAsync(HttpStatusCode.Conflict, "AccountAlreadyHave");
        await api.WithDbAsync(async db => Assert.NotNull(
            (await db.Accounts.IgnoreQueryFilters().SingleAsync(x => x.Id == account.Id)).DeletedAt));
    }

    [Fact]
    public async Task Device_information_is_stored()
    {
        var (client, account) = await api.LoginAsync();

        await client.PostAsJsonAsync("/api/account/update-device-information",
            new { deviceInformation = new { deviceName = "Pixel" } }).ShouldSucceedAsync();

        await api.WithDbAsync(async db => Assert.Equal("Pixel",
            (await db.Accounts.SingleAsync(x => x.Id == account.Id)).DeviceInformation.DeviceName));
    }

    [Theory]
    [InlineData("image/png", "photo.png", true)]
    [InlineData("image/png", "photo.html", false)] // the browser would run it
    [InlineData("image/svg+xml", "photo.svg", false)]
    [InlineData("image/png", "photo", false)]
    public async Task Profile_picture_accepts_only_media_files(string type, string name, bool accepted)
    {
        var (client, _) = await api.LoginAsync();
        var file = new ByteArrayContent([1, 2, 3]) { Headers = { ContentType = new MediaTypeHeaderValue(type) } };
        var upload = client.PostAsync("/api/account/upload-profile-picture",
            new MultipartFormDataContent { { file, "file", name } });

        if (!accepted)
        {
            await upload.ShouldFailAsync(HttpStatusCode.BadRequest, "ValidationFailed");
            return;
        }

        var url = await (await upload).EnsureSuccessStatusCode().Content.ReadFromJsonAsync<string>();
        var download = await client.GetAsync(url);
        Assert.Equal([1, 2, 3], await download.Content.ReadAsByteArrayAsync());
        Assert.Equal("nosniff", Assert.Single(download.Headers.GetValues("X-Content-Type-Options")));
        System.IO.File.Delete(System.IO.Path.Combine(api.MediaFolder, System.IO.Path.GetFileName(url)!));
    }

    [Fact]
    public async Task Saving_a_row_someone_else_changed_is_a_conflict()
    {
        var (_, account) = await api.LoginAsync();

        await api.WithDbAsync(async mine =>
        {
            var row = await mine.Accounts.SingleAsync(x => x.Id == account.Id);
            await api.WithDbAsync(async theirs =>
            {
                (await theirs.Accounts.SingleAsync(x => x.Id == account.Id)).Phone = "1";
                await theirs.SaveChangesAsync();
            });
            row.Phone = "2";
            await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => mine.SaveChangesAsync());
        });
    }

    [Fact]
    public Task Account_search_filters_ignoring_case() => api.WithDbAsync(async db =>
    {
        var (_, account) = await api.LoginAsync(); // no endpoint uses this query yet, so call the handler
        var page = await new GetAccountsQuery.GetAccountsQueryHandler(db).Handle(new GetAccountsQuery
        {
            Query = account.Username.ToUpperInvariant(), AccountType = AccountType.User, Status = AccountStatus.Active,
            StartDate = System.DateTime.UtcNow.AddDays(-1), EndDate = System.DateTime.UtcNow
        }, default);

        Assert.Equal(account.Id, Assert.Single(page.Items).AccountId);
    });
}
