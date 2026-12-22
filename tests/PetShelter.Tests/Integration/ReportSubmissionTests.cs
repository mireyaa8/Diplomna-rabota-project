using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using PetShelter.Data;
using PetShelter.Data.Common;
using PetShelter.Data.Entities;
using PetShelter.Data.Enums;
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

    public Task<string?> CopyAsync(string url, string folder, CancellationToken cancellationToken = default)
    {
        if (!Saved.Contains(url))
        {
            return Task.FromResult<string?>(null);
        }

        string copy = $"/uploads/{folder}/test-{Saved.Count + 1}{Path.GetExtension(url)}";
        Saved.Add(copy);
        return Task.FromResult<string?>(copy);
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

    private async Task<int> AddReportAsync(string reporterId, string imageUrl)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var report = new StrayReport { ReporterId = reporterId, ImageUrl = imageUrl, Latitude = 42.7, Longitude = 23.3 };
        db.StrayReports.Add(report);
        await db.SaveChangesAsync();
        return report.Id;
    }

    private async Task<bool> ReportExistsAsync(int id)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return await db.StrayReports.AnyAsync(r => r.Id == id);
    }

    [Fact]
    public async Task Delete_OwnReport_RemovesReportAndPhoto()
    {
        await factory.EnsureTestUserAsync();
        string imageUrl = "/uploads/reports/own-delete.jpg";
        factory.Images.Saved.Add(imageUrl);
        int id = await AddReportAsync("test-user", imageUrl);
        var client = factory.CreateClientWithRole(RoleNames.User);
        string token = await GetAntiforgeryTokenAsync(client);

        var response = await client.PostAsync(
            $"/Reports/Delete/{id}",
            new FormUrlEncodedContent(new Dictionary<string, string> { ["__RequestVerificationToken"] = token }));

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("/Reports/Mine", response.Headers.Location!.ToString());
        Assert.False(await ReportExistsAsync(id));
        Assert.DoesNotContain(imageUrl, factory.Images.Saved);
    }

    [Fact]
    public async Task Delete_OtherUsersReport_IsForbiddenAndKeepsReport()
    {
        await factory.EnsureTestUserAsync();
        string otherId;
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var other = new ApplicationUser { UserName = "owner-delete@test.bg", FirstName = "Друг", LastName = "Човек" };
            db.Users.Add(other);
            await db.SaveChangesAsync();
            otherId = other.Id;
        }

        int id = await AddReportAsync(otherId, "/uploads/reports/other-delete.jpg");
        var client = factory.CreateClientWithRole(RoleNames.User);
        string token = await GetAntiforgeryTokenAsync(client);

        var response = await client.PostAsync(
            $"/Reports/Delete/{id}",
            new FormUrlEncodedContent(new Dictionary<string, string> { ["__RequestVerificationToken"] = token }));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.True(await ReportExistsAsync(id));
    }

    private async Task<int> AddShelterReportAsync(string imageUrl)
    {
        factory.Images.Saved.Add(imageUrl);
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var report = new StrayReport
        {
            ReporterId = "test-user",
            ImageUrl = imageUrl,
            Latitude = 42.7,
            Longitude = 23.3,
            SpeciesId = SeedData.DogSpeciesId,
            AssignedShelterId = SeedData.Shelters[0].Id,
        };
        db.StrayReports.Add(report);
        await db.SaveChangesAsync();
        return report.Id;
    }

    private static FormUrlEncodedContent AcceptForm(string token, int reportId, string? gender)
    {
        var fields = new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = token,
            ["FromReportId"] = reportId.ToString(),
            ["Form.Name"] = "Рижко",
            ["Form.SpeciesId"] = SeedData.DogSpeciesId.ToString(),
            ["Form.Size"] = nameof(AnimalSize.Medium),
            ["Form.AgeMode"] = "Unknown",
            ["Form.PrimaryColor"] = nameof(AnimalColor.Ginger),
            ["Form.Description"] = "Намерен до спирката, спокоен и дружелюбен.",
            ["Form.Status"] = nameof(AnimalStatus.Available),
        };

        if (gender is not null)
        {
            fields["Form.Gender"] = gender;
        }

        return new FormUrlEncodedContent(fields);
    }

    [Fact]
    public async Task AcceptIntoShelter_CreatesAnimalWithReportPhotoAndResolvesReport()
    {
        await factory.EnsureTestUserAsync();
        int reportId = await AddShelterReportAsync("/uploads/reports/accept.jpg");
        var client = factory.CreateClientWithRole(RoleNames.Administrator);

        string html = await client.GetStringAsync($"/Animals/Create?fromReport={reportId}");
        Assert.Contains($"От сигнал №{reportId}", WebUtility.HtmlDecode(html));
        string token = Regex.Match(html, "name=\"__RequestVerificationToken\" type=\"hidden\" value=\"([^\"]+)\"").Groups[1].Value;

        var response = await client.PostAsync("/Animals/Create", AcceptForm(token, reportId, nameof(Gender.Male)));

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        string location = response.Headers.Location!.ToString();
        Assert.StartsWith("/Animals/Details/", location);

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        int animalId = int.Parse(location.Split('/').Last());
        var animal = await db.Animals.Include(a => a.Images).SingleAsync(a => a.Id == animalId);
        Assert.Equal(SeedData.Shelters[0].Id, animal.ShelterId);
        var image = Assert.Single(animal.Images);
        Assert.True(image.IsMain);
        Assert.NotEqual("/uploads/reports/accept.jpg", image.Url);
        Assert.Equal(StrayReportStatus.Resolved, (await db.StrayReports.SingleAsync(r => r.Id == reportId)).Status);

        // Сигналът е приключен: второ приемане не е възможно.
        var again = await client.GetAsync($"/Animals/Create?fromReport={reportId}");
        Assert.Equal(HttpStatusCode.Redirect, again.StatusCode);
    }

    [Fact]
    public async Task AcceptIntoShelter_WithoutGender_ShowsErrorAndKeepsReportOpen()
    {
        await factory.EnsureTestUserAsync();
        int reportId = await AddShelterReportAsync("/uploads/reports/accept-no-gender.jpg");
        var client = factory.CreateClientWithRole(RoleNames.Administrator);
        string html = await client.GetStringAsync($"/Animals/Create?fromReport={reportId}");
        string token = Regex.Match(html, "name=\"__RequestVerificationToken\" type=\"hidden\" value=\"([^\"]+)\"").Groups[1].Value;

        var response = await client.PostAsync("/Animals/Create", AcceptForm(token, reportId, gender: null));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("Изберете пол.", WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync()));

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        Assert.Equal(StrayReportStatus.New, (await db.StrayReports.SingleAsync(r => r.Id == reportId)).Status);
    }
}
