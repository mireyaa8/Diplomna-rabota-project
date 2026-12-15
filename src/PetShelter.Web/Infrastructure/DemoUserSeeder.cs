using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using PetShelter.Data;
using PetShelter.Data.Common;
using PetShelter.Data.Entities;
using PetShelter.Data.Seeding;

namespace PetShelter.Web.Infrastructure;

/// <summary>
/// Демо потребители за представяне на проекта: служители на демо приютите и обикновени потребители.
/// Създават се само в Development (SeedDemoData) и само ако в User Secrets има DemoUsers:Password —
/// паролата не стои в кода, както и тази на администратора.
/// Имейлите са с домейна .test, който е запазен за тестове и не може да бъде истински.
/// </summary>
public static class DemoUserSeeder
{
    public const string PasswordKey = "DemoUsers:Password";

    private sealed record DemoUser(string Email, string FirstName, string LastName, string Role, string? ShelterName);

    private static readonly DemoUser[] Users =
    [
        new("staff.sofia@petshelter.test", "Елена", "Петрова", RoleNames.ShelterStaff, SeedData.Shelters[0].Name),
        new("staff.plovdiv@petshelter.test", "Николай", "Стоянов", RoleNames.ShelterStaff, DemoDataSeeder.PlovdivShelterName),
        new("staff.varna@petshelter.test", "Ива", "Димитрова", RoleNames.ShelterStaff, DemoDataSeeder.VarnaShelterName),
        new("maria@petshelter.test", "Мария", "Иванова", RoleNames.User, null),
        new("georgi@petshelter.test", "Георги", "Тодоров", RoleNames.User, null),
    ];

    /// <summary>Създава липсващите демо потребители. Връща броя на новите.</summary>
    public static async Task<int> SeedAsync(IServiceProvider services, ILogger logger)
    {
        var configuration = services.GetRequiredService<IConfiguration>();
        string? password = configuration[PasswordKey];

        if (string.IsNullOrWhiteSpace(password))
        {
            logger.LogWarning("Демо потребителите не са създадени. Добавете {Key} в User Secrets.", PasswordKey);
            return 0;
        }

        var userManager = services.GetRequiredService<UserManager<ApplicationUser>>();
        var dbContext = services.GetRequiredService<ApplicationDbContext>();
        int created = 0;

        foreach (var demo in Users)
        {
            if (await userManager.FindByEmailAsync(demo.Email) is not null)
            {
                continue;
            }

            int? shelterId = null;
            if (demo.ShelterName is not null)
            {
                shelterId = await dbContext.Shelters
                    .Where(s => s.Name == demo.ShelterName)
                    .Select(s => (int?)s.Id)
                    .FirstOrDefaultAsync();

                if (shelterId is null)
                {
                    logger.LogWarning("Няма приют „{Shelter}“ — служителят {Email} не е създаден.", demo.ShelterName, demo.Email);
                    continue;
                }
            }

            var user = new ApplicationUser
            {
                UserName = demo.Email,
                Email = demo.Email,
                EmailConfirmed = true,
                FirstName = demo.FirstName,
                LastName = demo.LastName,
                ShelterId = shelterId,
            };

            var result = await userManager.CreateAsync(user, password);
            if (!result.Succeeded)
            {
                logger.LogError(
                    "Демо потребителят {Email} не беше създаден: {Errors}",
                    demo.Email,
                    string.Join("; ", result.Errors.Select(e => e.Description)));
                continue;
            }

            // Като при регистрация всеки има роля User; служителите получават и ShelterStaff.
            await userManager.AddToRoleAsync(user, RoleNames.User);
            if (demo.Role != RoleNames.User)
            {
                await userManager.AddToRoleAsync(user, demo.Role);
            }

            created++;
        }

        return created;
    }
}
