using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PetShelter.Data.Common;
using PetShelter.Services.Traits;

namespace PetShelter.Web.Areas.Admin.Controllers;

/// <summary>
/// Чертите на характера: администраторът решава кои са главни (показват се като отметки)
/// и маха ненужните черти, добавени от потребителите.
/// </summary>
[Area("Admin")]
[Authorize(Roles = RoleNames.Administrator)]
public class TraitsController : Controller
{
    private readonly ITraitService traitService;

    public TraitsController(ITraitService traitService)
    {
        this.traitService = traitService;
    }

    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
        => View(await traitService.GetAllAsync(cancellationToken));

    [HttpPost]
    public async Task<IActionResult> SetMain(int id, bool isMain, CancellationToken cancellationToken)
    {
        if (!await traitService.SetMainAsync(id, isMain, cancellationToken))
        {
            return NotFound();
        }

        TempData["Success"] = isMain ? "Чертата вече е главна." : "Чертата вече не е главна.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
    {
        string? error = await traitService.DeleteAsync(id, cancellationToken);

        if (error is null)
        {
            TempData["Success"] = "Чертата е изтрита.";
        }
        else
        {
            TempData["Error"] = error;
        }

        return RedirectToAction(nameof(Index));
    }
}
