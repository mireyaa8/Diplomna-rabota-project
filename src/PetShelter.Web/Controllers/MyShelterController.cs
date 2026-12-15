using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using PetShelter.Data.Common;
using PetShelter.Data.Entities;
using PetShelter.Data.Enums;
using PetShelter.Services.Shelters;
using PetShelter.Web.Infrastructure;

namespace PetShelter.Web.Controllers;

/// <summary>
/// „Моят приют“ — работното място на служителя: всички животни на приюта на едно място,
/// бърза смяна на статуса и връзки към добавяне и редакция.
/// Приютът винаги се взима от профила на служителя, никога от адреса на заявката.
/// </summary>
[Authorize(Roles = RoleNames.ShelterStaff)]
public class MyShelterController : Controller
{
    private readonly IShelterPanelService panelService;
    private readonly UserManager<ApplicationUser> userManager;

    public MyShelterController(IShelterPanelService panelService, UserManager<ApplicationUser> userManager)
    {
        this.panelService = panelService;
        this.userManager = userManager;
    }

    [HttpGet]
    public async Task<IActionResult> Index(AnimalStatus? status, string? searchTerm, CancellationToken cancellationToken)
    {
        int? shelterId = await GetShelterIdAsync();
        if (shelterId is null)
        {
            return View("NoShelter");
        }

        var model = await panelService.GetAsync(shelterId.Value, status, searchTerm, cancellationToken);
        if (model is null)
        {
            // Приютът е премахнат от администратора.
            return View("NoShelter");
        }

        ViewData["Status"] = status;
        ViewData["SearchTerm"] = searchTerm;
        return View(model);
    }

    [HttpPost]
    public async Task<IActionResult> ChangeStatus(
        int id,
        AnimalStatus status,
        AnimalStatus? filter,
        string? searchTerm,
        CancellationToken cancellationToken)
    {
        int? shelterId = await GetShelterIdAsync();
        if (shelterId is null)
        {
            return Forbid();
        }

        if (!await panelService.ChangeStatusAsync(shelterId.Value, id, status, cancellationToken))
        {
            return NotFound();
        }

        TempData["Success"] = $"Статусът е сменен на „{status.ToDisplay()}“.";
        return RedirectToAction(nameof(Index), new { status = filter, searchTerm });
    }

    private async Task<int?> GetShelterIdAsync()
    {
        var user = await userManager.GetUserAsync(User);
        return user?.ShelterId;
    }
}
