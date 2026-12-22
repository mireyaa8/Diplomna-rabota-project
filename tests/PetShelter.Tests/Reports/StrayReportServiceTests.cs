using Microsoft.EntityFrameworkCore;
using PetShelter.Data;
using PetShelter.Data.Entities;
using PetShelter.Data.Enums;
using PetShelter.Data.Seeding;
using PetShelter.Services.Reports;
using PetShelter.Tests.Infrastructure;

namespace PetShelter.Tests.Reports;

public class StrayReportServiceTests
{
    // Демо приютът в София (от SeedData) е на 42.6977, 23.3219.
    private const double SofiaLat = 42.6977;
    private const double SofiaLng = 23.3219;

    private static StrayReportService CreateService(ApplicationDbContext context)
        => new(context, new FixedTimeProvider(TestData.Now));

    private static StrayReportFormModel ValidForm() => new()
    {
        SpeciesId = SeedData.DogSpeciesId,
        Description = "  Куца с предния крак.  ",
        Address = "  до спирката  ",
        Latitude = 42.7,
        Longitude = 23.33,
        TraitIds = [13, 15],
    };

    private static async Task<string> AddUserAsync(ApplicationDbContext context, string email = "user@test.bg")
    {
        var user = new ApplicationUser { UserName = email, Email = email, FirstName = "Мария", LastName = "Иванова" };
        context.Users.Add(user);
        await context.SaveChangesAsync();
        return user.Id;
    }

    private static async Task<int> AddShelterAsync(ApplicationDbContext context, string city, double lat, double lng)
    {
        var shelter = new Shelter { Name = $"Приют {city}", Address = "ул. Тестова 1", City = city, Latitude = lat, Longitude = lng };
        context.Shelters.Add(shelter);
        await context.SaveChangesAsync();
        return shelter.Id;
    }

    [Fact]
    public async Task Validate_ValidForm_HasNoErrors()
    {
        await using var context = TestData.CreateContext();

        Assert.Empty(await CreateService(context).ValidateAsync(ValidForm()));
    }

    [Fact]
    public async Task Validate_UnknownSpeciesTraitAndBadCoordinates_ReturnsErrors()
    {
        await using var context = TestData.CreateContext();
        var form = ValidForm();
        form.SpeciesId = 999;
        form.TraitIds = [1, 999];
        form.Latitude = 91;
        form.Longitude = -181;
        form.NewTraits = "А";

        var errors = await CreateService(context).ValidateAsync(form);

        Assert.True(errors.ContainsKey(nameof(StrayReportFormModel.SpeciesId)));
        Assert.True(errors.ContainsKey(nameof(StrayReportFormModel.TraitIds)));
        Assert.True(errors.ContainsKey(nameof(StrayReportFormModel.Latitude)));
        Assert.True(errors.ContainsKey(nameof(StrayReportFormModel.Longitude)));
        Assert.True(errors.ContainsKey(nameof(StrayReportFormModel.NewTraits)));
    }

    [Fact]
    public async Task Create_AssignsNearestShelterAndSavesTrimmedDataWithTraits()
    {
        await using var context = TestData.CreateContext();
        string userId = await AddUserAsync(context);
        await AddShelterAsync(context, "Варна", 43.2141, 27.9147);

        var created = await CreateService(context).CreateAsync(ValidForm(), userId, "/uploads/reports/a.jpg");

        var report = await context.StrayReports.Include(r => r.Traits).SingleAsync(r => r.Id == created.Id);
        Assert.Equal(SeedData.Shelters[0].Id, report.AssignedShelterId);
        Assert.Equal(SeedData.Shelters[0].Name, created.ShelterName);
        Assert.InRange(created.DistanceKm!.Value, 0.1, 5);
        Assert.Equal(StrayReportStatus.New, report.Status);
        Assert.Equal("Куца с предния крак.", report.Description);
        Assert.Equal("до спирката", report.Address);
        Assert.Equal(TestData.Now.UtcDateTime, report.CreatedOn);
        Assert.Equal([13, 15], report.Traits.Select(t => t.PersonalityTraitId).Order());
    }

    [Fact]
    public async Task Create_NearVarna_GoesToVarnaShelter()
    {
        await using var context = TestData.CreateContext();
        string userId = await AddUserAsync(context);
        int varnaId = await AddShelterAsync(context, "Варна", 43.2141, 27.9147);
        var form = ValidForm();
        form.Latitude = 43.2;
        form.Longitude = 27.9;

        var created = await CreateService(context).CreateAsync(form, userId, "/uploads/reports/a.jpg");

        Assert.Equal(varnaId, (await context.StrayReports.SingleAsync()).AssignedShelterId);
        Assert.Equal("Приют Варна", created.ShelterName);
    }

    [Fact]
    public async Task GetForReporter_ReturnsOnlyOwnReports_NewestFirst()
    {
        await using var context = TestData.CreateContext();
        string me = await AddUserAsync(context);
        string other = await AddUserAsync(context, "other@test.bg");
        var service = CreateService(context);
        await service.CreateAsync(ValidForm(), me, "/uploads/reports/1.jpg");
        await service.CreateAsync(ValidForm(), other, "/uploads/reports/2.jpg");
        context.StrayReports.Single(r => r.ImageUrl == "/uploads/reports/1.jpg").CreatedOn = TestData.Now.UtcDateTime.AddDays(-1);
        await service.CreateAsync(ValidForm(), me, "/uploads/reports/3.jpg");
        await context.SaveChangesAsync();

        var mine = await service.GetForReporterAsync(me);

        Assert.Equal(["/uploads/reports/3.jpg", "/uploads/reports/1.jpg"], mine.Select(r => r.ImageUrl));
        Assert.All(mine, r => Assert.Equal("Мария Иванова", r.ReporterName));
    }

    [Fact]
    public async Task GetForShelter_CountsAndFiltersByStatus()
    {
        await using var context = TestData.CreateContext();
        string userId = await AddUserAsync(context);
        var service = CreateService(context);
        int first = (await service.CreateAsync(ValidForm(), userId, "/uploads/reports/1.jpg")).Id;
        await service.CreateAsync(ValidForm(), userId, "/uploads/reports/2.jpg");
        await service.ChangeStatusAsync(SeedData.Shelters[0].Id, first, StrayReportStatus.Resolved);

        var all = await service.GetForShelterAsync(SeedData.Shelters[0].Id);
        var onlyNew = await service.GetForShelterAsync(SeedData.Shelters[0].Id, StrayReportStatus.New);

        Assert.Equal(1, all.NewCount);
        Assert.Equal(1, all.ClosedCount);
        Assert.Equal(2, all.Reports.Count);
        Assert.Equal("/uploads/reports/2.jpg", Assert.Single(onlyNew.Reports).ImageUrl);
    }

    [Fact]
    public async Task ChangeStatus_ClosingSetsResolvedOn_ReopeningClearsIt()
    {
        await using var context = TestData.CreateContext();
        string userId = await AddUserAsync(context);
        var service = CreateService(context);
        int id = (await service.CreateAsync(ValidForm(), userId, "/uploads/reports/1.jpg")).Id;

        Assert.True(await service.ChangeStatusAsync(SeedData.Shelters[0].Id, id, StrayReportStatus.Rejected));
        Assert.Equal(TestData.Now.UtcDateTime, (await context.StrayReports.SingleAsync()).ResolvedOn);

        Assert.True(await service.ChangeStatusAsync(SeedData.Shelters[0].Id, id, StrayReportStatus.InProgress));
        Assert.Null((await context.StrayReports.SingleAsync()).ResolvedOn);
    }

    [Fact]
    public async Task ChangeStatus_ReportOfAnotherShelter_IsRejected()
    {
        await using var context = TestData.CreateContext();
        string userId = await AddUserAsync(context);
        int varnaId = await AddShelterAsync(context, "Варна", 43.2141, 27.9147);
        var service = CreateService(context);
        int id = (await service.CreateAsync(ValidForm(), userId, "/uploads/reports/1.jpg")).Id;

        Assert.False(await service.ChangeStatusAsync(varnaId, id, StrayReportStatus.Resolved));
        Assert.False(await service.ChangeStatusAsync(SeedData.Shelters[0].Id, id, (StrayReportStatus)99));
        Assert.Equal(StrayReportStatus.New, (await context.StrayReports.SingleAsync()).Status);
    }

    [Fact]
    public async Task GetDetails_ReturnsTraitNamesAndShelter()
    {
        await using var context = TestData.CreateContext();
        string userId = await AddUserAsync(context);
        int id = (await CreateService(context).CreateAsync(ValidForm(), userId, "/uploads/reports/1.jpg")).Id;

        var details = await CreateService(context).GetDetailsAsync(id);

        Assert.NotNull(details);
        Assert.Equal("Куче", details.Species);
        Assert.Equal(SeedData.Shelters[0].Name, details.ShelterName);
        Assert.Equal(["Плах", "Нуждае се от специални грижи"], details.Traits);
        Assert.Null(await CreateService(context).GetDetailsAsync(999));
    }

    [Fact]
    public async Task Delete_RemovesReportReturnsImageAndClearsDuplicateLinks()
    {
        await using var context = TestData.CreateContext();
        string userId = await AddUserAsync(context);
        var service = CreateService(context);
        int original = (await service.CreateAsync(ValidForm(), userId, "/uploads/reports/1.jpg")).Id;
        int repeat = (await service.CreateAsync(ValidForm(), userId, "/uploads/reports/2.jpg")).Id;
        (await context.StrayReports.SingleAsync(r => r.Id == repeat)).PossibleDuplicateOfId = original;
        await context.SaveChangesAsync();

        string? imageUrl = await service.DeleteAsync(original);

        Assert.Equal("/uploads/reports/1.jpg", imageUrl);
        var left = await context.StrayReports.SingleAsync();
        Assert.Equal(repeat, left.Id);
        Assert.Null(left.PossibleDuplicateOfId);
    }

    [Fact]
    public async Task Delete_UnknownReport_ReturnsNull()
    {
        await using var context = TestData.CreateContext();

        Assert.Null(await CreateService(context).DeleteAsync(999));
    }

    [Fact]
    public async Task CreateAnimalDraft_OpenReport_CopiesSpeciesDescriptionAndTraits()
    {
        await using var context = TestData.CreateContext();
        string userId = await AddUserAsync(context);
        var service = CreateService(context);
        int id = (await service.CreateAsync(ValidForm(), userId, "/uploads/reports/1.jpg")).Id;

        var draft = await service.CreateAnimalDraftAsync(SeedData.Shelters[0].Id, id);

        Assert.NotNull(draft);
        Assert.Equal(SeedData.Shelters[0].Id, draft.ShelterId);
        Assert.Equal(SeedData.DogSpeciesId, draft.SpeciesId);
        Assert.Equal("Куца с предния крак.", draft.Description);
        Assert.Equal([13, 15], draft.TraitIds.Order());
        Assert.Equal(AnimalStatus.Available, draft.Status);

        // Полът и размерът не са в сигнала: служителят трябва да ги избере.
        Assert.Null(draft.Gender);
        Assert.Null(draft.Size);
    }

    [Fact]
    public async Task CreateAnimalDraft_ClosedReportOrOtherShelter_ReturnsNull()
    {
        await using var context = TestData.CreateContext();
        string userId = await AddUserAsync(context);
        int varnaId = await AddShelterAsync(context, "Варна", 43.2141, 27.9147);
        var service = CreateService(context);
        int id = (await service.CreateAsync(ValidForm(), userId, "/uploads/reports/1.jpg")).Id;

        Assert.Null(await service.CreateAnimalDraftAsync(varnaId, id));

        await service.ChangeStatusAsync(SeedData.Shelters[0].Id, id, StrayReportStatus.Resolved);
        Assert.Null(await service.CreateAnimalDraftAsync(SeedData.Shelters[0].Id, id));
    }
}
