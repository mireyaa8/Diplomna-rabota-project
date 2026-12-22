using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using PetShelter.Data.Common;
using PetShelter.Data.Entities;
using PetShelter.Services.Animals;
using PetShelter.Services.Images;
using PetShelter.Services.Reports;
using PetShelter.Services.Traits;
using PetShelter.Web.Infrastructure;
using PetShelter.Web.Models.Reports;

namespace PetShelter.Web.Controllers;

/// <summary>
/// Сигнали за бездомни животни. Подава ги всеки влязъл потребител; сигналът отива
/// автоматично към най-близкия приют. Подателят вижда своите сигнали и как се обработват.
/// </summary>
[Authorize]
public class ReportsController : Controller
{
    private const string ImagesFolder = "reports";

    private readonly IStrayReportService reportService;
    private readonly IAnimalService animalService;
    private readonly ITraitService traitService;
    private readonly IImageStorage imageStorage;
    private readonly UserManager<ApplicationUser> userManager;

    public ReportsController(
        IStrayReportService reportService,
        IAnimalService animalService,
        ITraitService traitService,
        IImageStorage imageStorage,
        UserManager<ApplicationUser> userManager)
    {
        this.reportService = reportService;
        this.animalService = animalService;
        this.traitService = traitService;
        this.imageStorage = imageStorage;
        this.userManager = userManager;
    }

    [HttpGet]
    [UsesGoogleMaps]
    public async Task<IActionResult> Create(CancellationToken cancellationToken)
        => View(new StrayReportFormViewModel { Options = await animalService.GetFilterOptionsAsync(cancellationToken) });

    [HttpPost]
    [UsesGoogleMaps]
    public async Task<IActionResult> Create(StrayReportFormViewModel model, CancellationToken cancellationToken)
    {
        string? userId = userManager.GetUserId(User);
        if (userId is null)
        {
            return Challenge();
        }

        foreach (var (field, message) in await reportService.ValidateAsync(model.Form, cancellationToken))
        {
            ModelState.AddModelError($"{nameof(StrayReportFormViewModel.Form)}.{field}", message);
        }

        // Снимката се проверява по съдържанието, не по името на файла.
        ImageValidationResult? photo = null;
        if (model.Photo is null)
        {
            ModelState.AddModelError(nameof(StrayReportFormViewModel.Photo), "Качете снимка на животното.");
        }
        else
        {
            await using var header = model.Photo.OpenReadStream();
            photo = await ImageFileValidator.ValidateAsync(model.Photo.FileName, model.Photo.Length, header, cancellationToken);
            if (!photo.IsValid)
            {
                ModelState.AddModelError(nameof(StrayReportFormViewModel.Photo), photo.Error!);
            }
        }

        if (!ModelState.IsValid)
        {
            model.Options = await animalService.GetFilterOptionsAsync(cancellationToken);
            return View(model);
        }

        // Новите описания се създават едва след като цялата форма е проверена.
        var newTraitIds = await traitService.GetOrCreateAsync(TraitNames.Parse(model.Form.NewTraits), cancellationToken);
        model.Form.TraitIds = model.Form.TraitIds.Union(newTraitIds).ToList();

        string imageUrl;
        await using (var content = model.Photo!.OpenReadStream())
        {
            imageUrl = await imageStorage.SaveAsync(content, photo!.Extension!, ImagesFolder, cancellationToken);
        }

        var created = await reportService.CreateAsync(model.Form, userId, imageUrl, cancellationToken);

        TempData["Success"] = created.ShelterName is null
            ? "Сигналът е изпратен. Благодарим ви!"
            : $"Сигналът е изпратен до „{created.ShelterName}“ (на {created.DistanceKm:0.#} км). Благодарим ви!";

        return RedirectToAction(nameof(Details), new { id = created.Id });
    }

    [HttpGet]
    public async Task<IActionResult> Mine(CancellationToken cancellationToken)
    {
        string? userId = userManager.GetUserId(User);
        if (userId is null)
        {
            return Challenge();
        }

        return View(await reportService.GetForReporterAsync(userId, cancellationToken));
    }

    [HttpGet]
    public async Task<IActionResult> Details(int id, CancellationToken cancellationToken)
    {
        var report = await reportService.GetDetailsAsync(id, cancellationToken);
        if (report is null)
        {
            return NotFound();
        }

        if (!await CanViewAsync(report))
        {
            return Forbid();
        }

        return View(report);
    }

    /// <summary>
    /// Изтриване на сигнал. Може подателят (своя сигнал) и администраторът (всеки, напр. спам).
    /// Изтрива се и снимката от диска.
    /// </summary>
    [HttpPost]
    public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
    {
        var report = await reportService.GetDetailsAsync(id, cancellationToken);
        if (report is null)
        {
            return NotFound();
        }

        bool isOwnReport = report.ReporterId == userManager.GetUserId(User);
        if (!isOwnReport && !User.IsInRole(RoleNames.Administrator))
        {
            return Forbid();
        }

        string? imageUrl = await reportService.DeleteAsync(id, cancellationToken);
        if (imageUrl is not null)
        {
            imageStorage.Delete(imageUrl);
        }

        TempData["Success"] = $"Сигнал №{id} е изтрит.";

        // Подателят се връща към своите сигнали, а администраторът — към картата със сигналите.
        return isOwnReport
            ? RedirectToAction(nameof(Mine))
            : RedirectToAction("Index", "Map");
    }

    /// <summary>Сигнала виждат подателят, служителите на приюта, към който е насочен, и администраторът.</summary>
    private async Task<bool> CanViewAsync(StrayReportDetails report)
    {
        if (User.IsInRole(RoleNames.Administrator) || report.ReporterId == userManager.GetUserId(User))
        {
            return true;
        }

        if (!User.IsInRole(RoleNames.ShelterStaff) || report.ShelterId is null)
        {
            return false;
        }

        var user = await userManager.GetUserAsync(User);
        return user?.ShelterId == report.ShelterId;
    }
}
