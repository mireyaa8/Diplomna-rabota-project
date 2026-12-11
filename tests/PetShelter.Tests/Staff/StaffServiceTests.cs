using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using PetShelter.Data;
using PetShelter.Data.Common;
using PetShelter.Data.Entities;
using PetShelter.Services.Staff;
using PetShelter.Tests.Infrastructure;

namespace PetShelter.Tests.Staff;

/// <summary>
/// Тестове с истински UserManager върху база в паметта — така се проверяват
/// и ролите, а не само полето ShelterId.
/// </summary>
public class StaffServiceTests : IAsyncLifetime
{
    private ApplicationDbContext context = null!;
    private ServiceProvider provider = null!;
    private UserManager<ApplicationUser> userManager = null!;
    private StaffService service = null!;

    public async Task InitializeAsync()
    {
        context = TestData.CreateContext();

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddScoped(_ => context);
        services.AddIdentityCore<ApplicationUser>()
            .AddRoles<IdentityRole>()
            .AddEntityFrameworkStores<ApplicationDbContext>();
        provider = services.BuildServiceProvider();

        var roleManager = provider.GetRequiredService<RoleManager<IdentityRole>>();
        foreach (string role in RoleNames.All)
        {
            await roleManager.CreateAsync(new IdentityRole(role));
        }

        userManager = provider.GetRequiredService<UserManager<ApplicationUser>>();
        service = new StaffService(context, userManager);
    }

    public async Task DisposeAsync()
    {
        await provider.DisposeAsync();
        await context.DisposeAsync();
    }

    private async Task<ApplicationUser> CreateUserAsync(string email, string? role = RoleNames.User)
    {
        var user = new ApplicationUser { UserName = email, Email = email, FirstName = "Иван", LastName = "Иванов" };
        await userManager.CreateAsync(user);
        if (role is not null)
        {
            await userManager.AddToRoleAsync(user, role);
        }

        return user;
    }

    [Fact]
    public async Task Assign_ExistingUser_BecomesStaffOfShelter()
    {
        var user = await CreateUserAsync("ivan@test.bg");
        string stampBefore = (await userManager.GetSecurityStampAsync(user));

        string? error = await service.AssignAsync(" ivan@test.bg ", shelterId: 1);

        Assert.Null(error);
        Assert.Equal(1, user.ShelterId);
        Assert.True(await userManager.IsInRoleAsync(user, RoleNames.ShelterStaff));
        Assert.NotEqual(stampBefore, await userManager.GetSecurityStampAsync(user));

        var staff = Assert.Single(await service.GetStaffAsync());
        Assert.Equal("Иван Иванов", staff.FullName);
        Assert.Equal("Демо приют – София", staff.ShelterName);
    }

    [Fact]
    public async Task Assign_UnknownEmail_ReturnsError()
        => Assert.NotNull(await service.AssignAsync("nobody@test.bg", 1));

    [Fact]
    public async Task Assign_UnknownShelter_ReturnsError()
    {
        await CreateUserAsync("ivan@test.bg");

        Assert.NotNull(await service.AssignAsync("ivan@test.bg", 999));
    }

    [Fact]
    public async Task Assign_Administrator_IsRefused()
    {
        var admin = await CreateUserAsync("admin@test.bg", RoleNames.Administrator);

        Assert.NotNull(await service.AssignAsync("admin@test.bg", 1));
        Assert.Null(admin.ShelterId);
    }

    [Fact]
    public async Task Remove_TakesAwayRoleAndShelter()
    {
        var user = await CreateUserAsync("ivan@test.bg");
        await service.AssignAsync("ivan@test.bg", 1);

        Assert.Null(await service.RemoveAsync(user.Id));

        Assert.Null(user.ShelterId);
        Assert.False(await userManager.IsInRoleAsync(user, RoleNames.ShelterStaff));
        Assert.Empty(await service.GetStaffAsync());
    }
}
