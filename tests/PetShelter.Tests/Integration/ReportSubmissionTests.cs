using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using PetShelter.Data;
using PetShelter.Data.Common;
using PetShelter.Data.Entities;
using PetShelter.Data.Seeding;
using PetShelter.Services.Images;

namespace PetShelter.Tests.Integration;

/// <summary>Снимките в тестовете не се записват на диска, а само се преброяват.</summary>
public class FakeImageStorage : IImageStorage
{
    public List<string> Saved { get; } = new();

    public Task<string> SaveAsync(Stream content, string extension, string folder, CancellationToken cancellationToken = default)
    {
        string url = $"/uploads/{folder}/test-{Saved.Count + 1}{extension}";
        Saved.Add(url);
        return Task.FromResult(url);
    }

    public void Delete(string url) => Saved.Remove(url);
}

/// <summary>Приложение за тестовете на сигналите: фалшиво хранилище за снимки и потребител „test-user“ в базата.</summary>
public class ReportsWebApplicationFactory : AuthenticatedWebApplicationFactory
{
    public FakeImageStorage Images { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.ConfigureServices(services =>
        {
            services.RemoveAll<IImageStorage>();
            services.AddSingleton<IImageStorage>(Images);
        });
    }

    public async Task EnsureTestUserAsync()
    {
        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        if (!await db.Users.AnyAsync(u => u.Id == "test-user"))
        {
            db.Users.Add(new ApplicationUser { Id = "test-user", UserName = "test@test.bg", FirstName = "Тест", LastName = "Потребител" });
            await db.SaveChangesAsync();
        }
    }
}

/// <summary>Подаване на сигнал през истинската форма: токен против CSRF, файл и всички полета.</summary>
public class ReportSubmissionTests : IClassFixture<ReportsWebApplicationFactory>
{
    // Първите байтове на JPEG файл — достатъчни за проверката на съдържанието.
    private static readonly byte[] JpegBytes = [0xFF, 0xD8, 0xFF, 0xE0, 0x00, 0x10, 0x4A, 0x46, 0x49, 0x46, 0x00, 0x01];

    private readonly ReportsWebApplicationFactory factory;

    public ReportSubmissionTests(ReportsWebApplicationFactory factory)
    {
        this.factory = factory;
    }

    private static async Task<string> GetAntiforgeryTokenAsync(HttpClient client)
    {
        string html = await client.GetStringAsync("/Reports/Create");
        return Regex.Match(html, "name=\"__RequestVerificationToken\" type=\"hidden\" value=\"([^\"]+)\"").Groups[1].Value;
    }

    private static MultipartFormDataContent CreateForm(string token, bool withPhoto)
    {
        var form = new MultipartFormDataContent
        {
            { new StringContent(token), "__RequestVerificationToken" },
            { new StringContent("42.70"), "Form.Latitude" },
            { new StringContent("23.33"), "Form.Longitude" },
            { new StringContent(SeedData.DogSpeciesId.ToString()), "Form.SpeciesId" },
            { new StringContent("13"), "Form.TraitIds" },
            { new StringContent("Червен нашийник"), "Form.NewTraits" },
            { new StringContent("Стои до спирката."), "Form.Description" },
        };

        if (withPhoto)
        {
            form.Add(new ByteArrayContent(JpegBytes), "Photo", "kuche.jpg");
        }

        return form;
    }

    [Fact]
    public async Task Create_ValidForm_SavesReportAndRedirectsToDetails()
    {
        await factory.EnsureTestUserAsync();
        var client = factory.CreateClientWithRole(RoleNames.User);
        string token = await GetAntiforgeryTokenAsync(client);

        var response = await client.PostAsync("/Reports/Create", CreateForm(token, withPhoto: true));

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        string location = response.Headers.Location!.ToString();
        Assert.StartsWith("/Reports/Details/", location);

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        int id = int.Parse(location.Split('/').Last());
        var report = await db.StrayReports.Include(r => r.Traits).ThenInclude(t => t.PersonalityTrait).SingleAsync(r => r.Id == id);
        Assert.Equal("test-user", report.ReporterId);
        Assert.Equal(SeedData.Shelters[0].Id, report.AssignedShelterId);
        Assert.Contains(report.ImageUrl, factory.Images.Saved);
        Assert.Contains(report.Traits, t => t.PersonalityTraitId == 13);
        Assert.Contains(report.Traits, t => t.PersonalityTrait.Name == "Червен нашийник");

        var details = await client.GetAsync(location);
        Assert.Equal(HttpStatusCode.OK, details.StatusCode);
        Assert.Contains("Червен нашийник", WebUtility.HtmlDecode(await details.Content.ReadAsStringAsync()));
    }

    [Fact]
    public async Task Create_WithoutPhoto_ShowsErrorAndSavesNothing()
    {
        var client = factory.CreateClientWithRole(RoleNames.User);
        string token = await GetAntiforgeryTokenAsync(client);
        int before = factory.Images.Saved.Count;

        var response = await client.PostAsync("/Reports/Create", CreateForm(token, withPhoto: false));
        string html = WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("Качете снимка на животното.", html);
        Assert.Equal(before, factory.Images.Saved.Count);
    }

    [Fact]
    public async Task Details_OtherUsersReport_IsForbidden()
    {
        await factory.EnsureTestUserAsync();
        int id;
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var other = new ApplicationUser { UserName = "other@test.bg", FirstName = "Друг", LastName = "Човек" };
            var report = new StrayReport { Reporter = other, ImageUrl = "/uploads/reports/x.jpg", Latitude = 42.7, Longitude = 23.3 };
            db.StrayReports.Add(report);
            await db.SaveChangesAsync();
            id = report.Id;
        }

        var response = await factory.CreateClientWithRole(RoleNames.User).GetAsync($"/Reports/Details/{id}");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }
}
