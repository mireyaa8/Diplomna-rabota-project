using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PetShelter.Data.Common;
using PetShelter.Services.Shelters;

using PetShelter.Web.Infrastructure;

namespace PetShelter.Web.Areas.Admin.Controllers;

/// <summary>Управление на приютите. Само за администратора.</summary>
[Area("Admin")]
[Authorize(Roles = RoleNames.Administrator)]
public class SheltersController : Controller
{
    private readonly IShelterService shelterService;

    public SheltersController(IShelterService shelterService)
    {
        this.shelterService = shelterService;
    }

    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
        => View(await shelterService.GetAllAsync(cancellationToken));

    [HttpGet]
    [UsesGoogleMaps]
    public IActionResult Create() => View(new ShelterFormModel());

    [HttpPost]
    [UsesGoogleMaps]
    public async Task<IActionResult> Create(ShelterFormModel model, CancellationToken cancellationToken)
    {
        await ValidateAsync(model, null, cancellationToken);

        if (!ModelState.IsValid)
        {
            return View(model);
        }

        await shelterService.CreateAsync(model, cancellationToken);

        TempData["Success"] = $"Приютът „{model.Name.Trim()}“ е добавен.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    [UsesGoogleMaps]
    public async Task<IActionResult> Edit(int id, CancellationToken cancellationToken)
    {
        var model = await shelterService.GetForEditAsync(id, cancellationToken);
        return model is null ? NotFound() : View(model);
    }

    [HttpPost]
    [UsesGoogleMaps]
    public async Task<IActionResult> Edit(int id, ShelterFormModel model, CancellationToken cancellationToken)
    {
        await ValidateAsync(model, id, cancellationToken);

        if (!ModelState.IsValid)
        {
            return View(model);
        }

        if (!await shelterService.UpdateAsync(id, model, cancellationToken))
        {
            return NotFound();
        }

        TempData["Success"] = "Промените са запазени.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
    {
        string? error = await shelterService.DeleteAsync(id, cancellationToken);

        if (error is null)
        {
            TempData["Success"] = "Приютът е премахнат.";
        }
        else
        {
            TempData["Error"] = error;
        }

        return RedirectToAction(nameof(Index));
    }

    private async Task ValidateAsync(ShelterFormModel model, int? id, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            return;
        }

        string? error = await shelterService.ValidateAsync(model, id, cancellationToken);
        if (error is not null)
        {
            ModelState.AddModelError(nameof(ShelterFormModel.Name), error);
        }
    }
}
