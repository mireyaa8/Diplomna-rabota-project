using System.Net;
using PetShelter.Data.Common;

namespace PetShelter.Tests.Integration;

/// <summary>Права по роли и HTTP заглавки за сигурност.</summary>
public class SecurityTests : IClassFixture<AuthenticatedWebApplicationFactory>
{
    private readonly AuthenticatedWebApplicationFactory factory;

    public SecurityTests(AuthenticatedWebApplicationFactory factory)
    {
        this.factory = factory;
    }

    [Fact]
    public async Task AdminDashboard_Administrator_ReturnsDashboard()
    {
        var client = factory.CreateClientWithRole(RoleNames.Administrator);

        var response = await client.GetAsync("/Admin/Dashboard");
        string html = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("Админ панел", html);
    }

    [Theory]
    [InlineData(RoleNames.User)]
    [InlineData(RoleNames.ShelterStaff)]
    public async Task AdminDashboard_OtherRoles_ReturnCustom403Page(string role)
    {
        var client = factory.CreateClientWithRole(role);

        var response = await client.GetAsync("/Admin/Dashboard");
        string html = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Contains("Нямате достъп", html);
    }

    [Theory]
    [InlineData("/Admin/Shelters")]
    [InlineData("/Admin/Shelters/Create")]
    [InlineData("/Admin/Staff")]
    [InlineData("/Admin/Traits")]
    public async Task AdminPages_OnlyForAdministrator(string url)
    {
        var admin = await factory.CreateClientWithRole(RoleNames.Administrator).GetAsync(url);
        var staff = await factory.CreateClientWithRole(RoleNames.ShelterStaff).GetAsync(url);

        Assert.Equal(HttpStatusCode.OK, admin.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, staff.StatusCode);
    }

    [Fact]
    public async Task MyShelter_StaffWithoutShelter_SeesExplanation()
    {
        var client = factory.CreateClientWithRole(RoleNames.ShelterStaff);

        var response = await client.GetAsync("/MyShelter");
        string html = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("Още не сте назначен към приют", html);
    }

    [Theory]
    [InlineData(RoleNames.User)]
    [InlineData(RoleNames.Administrator)]
    public async Task MyShelter_OtherRoles_AreForbidden(string role)
    {
        var response = await factory.CreateClientWithRole(role).GetAsync("/MyShelter");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Theory]
    [InlineData("/Reports/Create")]
    [InlineData("/Reports/Mine")]
    public async Task ReportPages_AnyLoggedInUser_ReturnsOk(string url)
    {
        var response = await factory.CreateClientWithRole(RoleNames.User).GetAsync(url);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Theory]
    [InlineData("/Reports/Create")]
    [InlineData("/Reports/Mine")]
    public async Task ReportPages_AnonymousUser_IsRedirectedToLogin(string url)
    {
        var response = await factory.CreateClientWithoutRedirects().GetAsync(url);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Contains("/Identity/Account/Login", response.Headers.Location?.ToString());
    }

    [Fact]
    public async Task ReportDetails_Unknown_Returns404()
    {
        var response = await factory.CreateClientWithRole(RoleNames.User).GetAsync("/Reports/Details/999999");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task ShelterReports_StaffWithoutShelter_SeesExplanation()
    {
        var response = await factory.CreateClientWithRole(RoleNames.ShelterStaff).GetAsync("/MyShelter/Reports");
        string html = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("Още не сте назначен към приют", html);
    }

    [Fact]
    public async Task MyShelter_AnonymousUser_IsRedirectedToLogin()
    {
        var response = await factory.CreateClientWithoutRedirects().GetAsync("/MyShelter");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Contains("/Identity/Account/Login", response.Headers.Location?.ToString());
    }

    [Fact]
    public async Task AdminDashboard_AnonymousUser_IsStillRedirectedToLogin()
    {
        var client = factory.CreateClientWithoutRedirects();

        var response = await client.GetAsync("/Admin/Dashboard");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
    }

    [Theory]
    [InlineData("/")]
    [InlineData("/no-such-page")]
    public async Task Responses_IncludeSecurityHeaders(string url)
    {
        var client = factory.CreateClient();

        var response = await client.GetAsync(url);

        Assert.Equal("nosniff", response.Headers.GetValues("X-Content-Type-Options").Single());
        Assert.Equal("DENY", response.Headers.GetValues("X-Frame-Options").Single());
        Assert.Equal("strict-origin-when-cross-origin", response.Headers.GetValues("Referrer-Policy").Single());

        string csp = response.Headers.GetValues("Content-Security-Policy").Single();
        Assert.Contains("default-src 'self'", csp);
        Assert.Contains("frame-ancestors 'none'", csp);
        Assert.DoesNotContain("unsafe-inline", csp);
    }

    [Theory]
    [InlineData("/Map")]
    [InlineData("/Reports/Create")]
    public async Task MapPages_AllowGoogleMapsButNoInlineScripts(string url)
    {
        var response = await factory.CreateClientWithRole(RoleNames.User).GetAsync(url);

        string csp = response.Headers.GetValues("Content-Security-Policy").Single();
        string scriptSrc = csp.Split(';').Select(d => d.Trim()).Single(d => d.StartsWith("script-src"));
        Assert.Contains("https://*.googleapis.com", scriptSrc);
        Assert.DoesNotContain("unsafe-inline", scriptSrc);
        Assert.DoesNotContain("unsafe-eval", scriptSrc);
        Assert.Contains("frame-ancestors 'none'", csp);
    }

    [Fact]
    public async Task OtherPages_DoNotAllowGoogleMaps()
    {
        var response = await factory.CreateClient().GetAsync("/Animals");

        Assert.DoesNotContain("googleapis", response.Headers.GetValues("Content-Security-Policy").Single());
    }

    [Fact]
    public async Task MapPage_WithoutApiKey_ShowsListInstead()
    {
        var response = await factory.CreateClient().GetAsync("/Map");
        string html = System.Net.WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("Интерактивната карта още не е настроена", html);
        Assert.DoesNotContain("maps.googleapis.com/maps/api/js", html);
    }

    [Fact]
    public async Task MapData_Anonymous_ReturnsSheltersAsJson()
    {
        var response = await factory.CreateClient().GetAsync("/Map/Data");
        string json = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("application/json", response.Content.Headers.ContentType?.MediaType);
        Assert.Contains("\"shelters\":[{", json);
        Assert.Contains("\"reports\":", json);
    }
}
