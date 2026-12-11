using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;
using PetShelter.Data.Common;
using PetShelter.Services.Shelters;
using PetShelter.Services.Staff;

namespace PetShelter.Web.Areas.Admin.Controllers;

/// <summary>Формата за назначаване на служител + списъкът със служители.</summary>
public class StaffPageViewModel
{
    [Required(ErrorMessage = "Въведете имейл.")]
    [EmailAddress(ErrorMessage = "Имейлът не е валиден.")]
    [Display(Name = "Имейл на потребителя")]
    public string Email { get; set; } = string.Empty;

    [Required(ErrorMessage = "Изберете приют.")]
    [Display(Name = "Приют")]
    public int? ShelterId { get; set; }

    [BindNever]
    [ValidateNever]
    public IReadOnlyList<StaffListItem> Staff { get; set; } = [];

    [BindNever]
    [ValidateNever]
    public IReadOnlyList<ShelterListItem> Shelters { get; set; } = [];
}

/// <summary>Назначаване на служители към приютите. Само за администратора.</summary>
[Area("Admin")]
[Authorize(Roles = RoleNames.Administrator)]
public class StaffController : Controller
{
    private readonly IStaffService staffService;
    private readonly IShelterService shelterService;

    public StaffController(IStaffService staffService, IShelterService shelterService)
    {
        this.staffService = staffService;
        this.shelterService = shelterService;
    }

    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
        => View(await FillAsync(new StaffPageViewModel(), cancellationToken));

    [HttpPost]
    public async Task<IActionResult> Assign(StaffPageViewModel model, CancellationToken cancellationToken)
    {
        if (ModelState.IsValid)
        {
            string? error = await staffService.AssignAsync(model.Email, model.ShelterId!.Value, cancellationToken);

            if (error is null)
            {
                TempData["Success"] = $"{model.Email.Trim()} вече е служител на приюта.";
                return RedirectToAction(nameof(Index));
            }

            ModelState.AddModelError(nameof(StaffPageViewModel.Email), error);
        }

        return View(nameof(Index), await FillAsync(model, cancellationToken));
    }

    [HttpPost]
    public async Task<IActionResult> Remove(string id, CancellationToken cancellationToken)
    {
        string? error = await staffService.RemoveAsync(id, cancellationToken);

        if (error is null)
        {
            TempData["Success"] = "Служителят е премахнат от приюта.";
        }
        else
        {
            TempData["Error"] = error;
        }

        return RedirectToAction(nameof(Index));
    }

    private async Task<StaffPageViewModel> FillAsync(StaffPageViewModel model, CancellationToken cancellationToken)
    {
        model.Staff = await staffService.GetStaffAsync(cancellationToken);
        model.Shelters = await shelterService.GetAllAsync(cancellationToken);
        return model;
    }
}
