using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using PetShelter.Data;
using PetShelter.Data.Common;
using PetShelter.Data.Entities;

namespace PetShelter.Services.Staff;

/// <summary>Ред в списъка със служители.</summary>
public record StaffListItem(string UserId, string FullName, string Email, int ShelterId, string ShelterName);

public interface IStaffService
{
    Task<IReadOnlyList<StaffListItem>> GetStaffAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Прави регистриран потребител служител на приют. Връща текст на грешка или null при успех.
    /// </summary>
    Task<string?> AssignAsync(string email, int shelterId, CancellationToken cancellationToken = default);

    /// <summary>Премахва ролята „служител“ и връзката с приюта. Връща текст на грешка или null.</summary>
    Task<string?> RemoveAsync(string userId, CancellationToken cancellationToken = default);
}

/// <summary>
/// Назначаване на служители към приюти. Използва UserManager на Identity, защото ролите
/// и потребителите се управляват от него (той пази и кеша на ролите в бисквитката).
/// </summary>
public class StaffService : IStaffService
{
    private readonly ApplicationDbContext dbContext;
    private readonly UserManager<ApplicationUser> userManager;

    public StaffService(ApplicationDbContext dbContext, UserManager<ApplicationUser> userManager)
    {
        this.dbContext = dbContext;
        this.userManager = userManager;
    }

    public async Task<IReadOnlyList<StaffListItem>> GetStaffAsync(CancellationToken cancellationToken = default)
        => await dbContext.Users
            .AsNoTracking()
            .Where(u => u.ShelterId != null && u.Shelter != null)
            .OrderBy(u => u.Shelter!.Name)
            .ThenBy(u => u.FirstName)
            .Select(u => new StaffListItem(
                u.Id,
                u.FirstName + " " + u.LastName,
                u.Email ?? string.Empty,
                u.ShelterId!.Value,
                u.Shelter!.Name))
            .ToListAsync(cancellationToken);

    public async Task<string?> AssignAsync(string email, int shelterId, CancellationToken cancellationToken = default)
    {
        var user = await userManager.FindByEmailAsync(email.Trim());
        if (user is null)
        {
            return "Няма регистриран потребител с този имейл. Служителят първо трябва да си направи профил.";
        }

        if (!await dbContext.Shelters.AnyAsync(s => s.Id == shelterId, cancellationToken))
        {
            return "Изберете приют от списъка.";
        }

        if (await userManager.IsInRoleAsync(user, RoleNames.Administrator))
        {
            return "Администраторът вече има достъп до всички приюти.";
        }

        user.ShelterId = shelterId;
        var update = await userManager.UpdateAsync(user);
        if (!update.Succeeded)
        {
            return string.Join(" ", update.Errors.Select(e => e.Description));
        }

        if (!await userManager.IsInRoleAsync(user, RoleNames.ShelterStaff))
        {
            await userManager.AddToRoleAsync(user, RoleNames.ShelterStaff);
        }

        // Ролите се пазят в бисквитката за вход. Новият „печат“ я прави невалидна,
        // така че при следващата заявка потребителят влиза наново с новата роля.
        await userManager.UpdateSecurityStampAsync(user);
        return null;
    }

    public async Task<string?> RemoveAsync(string userId, CancellationToken cancellationToken = default)
    {
        var user = await userManager.FindByIdAsync(userId);
        if (user is null)
        {
            return "Потребителят не е намерен.";
        }

        user.ShelterId = null;
        await userManager.UpdateAsync(user);

        if (await userManager.IsInRoleAsync(user, RoleNames.ShelterStaff))
        {
            await userManager.RemoveFromRoleAsync(user, RoleNames.ShelterStaff);
        }

        await userManager.UpdateSecurityStampAsync(user);
        return null;
    }
}
