using PetShelter.Data;
using PetShelter.Data.Entities;
using PetShelter.Data.Enums;
using PetShelter.Data.Seeding;
using PetShelter.Services.Map;
using PetShelter.Tests.Infrastructure;

namespace PetShelter.Tests.Map;

public class MapServiceTests
{
    private static async Task<(int Open, int InProgress, int Closed, int Varna)> SeedReportsAsync(ApplicationDbContext context)
    {
        var reporter = new ApplicationUser { Id = "reporter", UserName = "r@test.bg", FirstName = "Р", LastName = "П" };
        var varna = new Shelter { Name = "Приют Варна", Address = "ул. 1", City = "Варна", Latitude = 43.2, Longitude = 27.9 };
        context.Shelters.Add(varna);

        StrayReport Report(StrayReportStatus status, int? shelterId) => new()
        {
            Reporter = reporter,
            ImageUrl = "/uploads/reports/a.jpg",
            Latitude = 42.7,
            Longitude = 23.3,
            Status = status,
            AssignedShelterId = shelterId,
            CreatedOn = TestData.Now.UtcDateTime,
        };

        var open = Report(StrayReportStatus.New, SeedData.Shelters[0].Id);
        var inProgress = Report(StrayReportStatus.InProgress, SeedData.Shelters[0].Id);
        var closed = Report(StrayReportStatus.Resolved, SeedData.Shelters[0].Id);
        context.StrayReports.AddRange(open, inProgress, closed);
        await context.SaveChangesAsync();

        return (open.Id, inProgress.Id, closed.Id, varna.Id);
    }

    [Fact]
    public async Task GetData_ReturnsAllShelters_WithAvailableAnimalCount()
    {
        await using var context = TestData.CreateContext();
        int shelterId = SeedData.Shelters[0].Id;
        context.Animals.AddRange(
            TestData.Animal("Рекс", shelterId: shelterId),
            TestData.Animal("Мики", shelterId: shelterId, status: AnimalStatus.Adopted));
        await context.SaveChangesAsync();

        var data = await new MapService(context).GetDataAsync(MapViewer.Anonymous);

        var shelter = Assert.Single(data.Shelters);
        Assert.Equal(1, shelter.AvailableAnimals);
        Assert.Equal(SeedData.Shelters[0].Latitude, shelter.Latitude);
    }

    [Fact]
    public async Task GetData_ShowsOnlyOpenReports()
    {
        await using var context = TestData.CreateContext();
        var ids = await SeedReportsAsync(context);

        var data = await new MapService(context).GetDataAsync(MapViewer.Anonymous);

        Assert.Equal([ids.Open, ids.InProgress], data.Reports.Select(r => r.Id).Order());
        Assert.All(data.Reports, r => Assert.False(r.CanOpen));
    }

    [Fact]
    public async Task GetData_CanOpen_ForReporterAdminAndStaffOfTheShelter()
    {
        await using var context = TestData.CreateContext();
        var ids = await SeedReportsAsync(context);
        var service = new MapService(context);

        Assert.All((await service.GetDataAsync(new MapViewer("reporter", false, null))).Reports, r => Assert.True(r.CanOpen));
        Assert.All((await service.GetDataAsync(new MapViewer("admin", true, null))).Reports, r => Assert.True(r.CanOpen));
        Assert.All((await service.GetDataAsync(new MapViewer("staff", false, SeedData.Shelters[0].Id))).Reports, r => Assert.True(r.CanOpen));
        Assert.All((await service.GetDataAsync(new MapViewer("staff2", false, ids.Varna))).Reports, r => Assert.False(r.CanOpen));
        Assert.All((await service.GetDataAsync(new MapViewer("someone", false, null))).Reports, r => Assert.False(r.CanOpen));
    }
}
