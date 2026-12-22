using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using PetShelter.Data.Common;
using PetShelter.Data.Entities;
using PetShelter.Data.Enums;
using PetShelter.Services.Animals;
using PetShelter.Services.Images;
using PetShelter.Services.Reports;
using PetShelter.Services.Traits;
using PetShelter.Web.Models.Animals;

namespace PetShelter.Web.Controllers;

public class AnimalsController : Controller
{
    private const string ManagerRoles = RoleNames.ShelterStaff + "," + RoleNames.Administrator;

    private readonly IAnimalService animalService;
    private readonly IAnimalManagementService managementService;
    private readonly IFavoriteService favoriteService;
    private readonly IImageStorage imageStorage;
    private readonly ITraitService traitService;
    private readonly IStrayReportService reportService;
    private readonly UserManager<ApplicationUser> userManager;

    public AnimalsController(
        IAnimalService animalService,
        IAnimalManagementService managementService,
        IFavoriteService favoriteService,
        IImageStorage imageStorage,
        ITraitService traitService,
        IStrayReportService reportService,
        UserManager<ApplicationUser> userManager)
    {
        this.animalService = animalService;
        this.managementService = managementService;
        this.favoriteService = favoriteService;
        this.imageStorage = imageStorage;
        this.traitService = traitService;
        this.reportService = reportService;
        this.userManager = userManager;
    }

    /// <summary>Каталог с филтри. Достъпен и за гости.</summary>
    [AllowAnonymous]
    [HttpGet]
    public async Task<IActionResult> Index([FromQuery] AnimalQueryModel query, CancellationToken cancellationToken)
    {
        var model = new AnimalCatalogViewModel
        {
            Query = query,
            Result = await animalService.SearchAsync(query, cancellationToken),
            Options = await animalService.GetFilterOptionsAsync(cancellationToken),
        };

        return View(model);
    }

    /// <summary>Профил на животно. Непознат номер → страница 404.</summary>
    [AllowAnonymous]
    [HttpGet]
    public async Task<IActionResult> Details(int id, CancellationToken cancellationToken)
    {
        var animal = await animalService.GetDetailsAsync(id, cancellationToken);

        if (animal is null)
        {
            return NotFound();
        }

        ViewData["CanManage"] = await CanManageShelterAsync(animal.Shelter.Id);

        string? userId = userManager.GetUserId(User);
        ViewData["IsFavorite"] = userId is not null
            && await favoriteService.IsFavoriteAsync(userId, id, cancellationToken);

        return View(animal);
    }

    /// <summary>
    /// Формата за ново животно. С <paramref name="fromReport"/> тя е попълнена от сигнал:
    /// приютът приема животното от улицата и то влиза в каталога.
    /// </summary>
    [Authorize(Roles = ManagerRoles)]
    [HttpGet]
    public async Task<IActionResult> Create(int? fromReport, CancellationToken cancellationToken)
    {
        var (isAdmin, shelterId) = await GetManagerContextAsync();

        if (!isAdmin && shelterId is null)
        {
            // Служител, който още не е свързан с приют.
            return Forbid();
        }

        var model = new AnimalFormViewModel
        {
            Form = new AnimalFormModel { ShelterId = shelterId },
            CanChooseShelter = isAdmin,
        };

        if (fromReport is int reportId)
        {
            var report = await reportService.GetDetailsAsync(reportId, cancellationToken);

            if (report?.ShelterId is not int reportShelterId)
            {
                return NotFound();
            }

            if (!await CanManageShelterAsync(reportShelterId))
            {
                return Forbid();
            }

            var draft = await reportService.CreateAnimalDraftAsync(reportShelterId, reportId, cancellationToken);

            if (draft is null)
            {
                TempData["Error"] = "Сигналът вече е приключен и животното не може да се приеме отново.";
                return RedirectToAction(nameof(ReportsController.Details), "Reports", new { id = reportId });
            }

            model.Form = draft;
            model.FromReportId = reportId;
            model.ReportImageUrl = report.ImageUrl;
            model.CanChooseShelter = false;
        }

        model.Options = await animalService.GetFilterOptionsAsync(cancellationToken);
        return View(model);
    }

    [Authorize(Roles = ManagerRoles)]
    [HttpPost]
    public async Task<IActionResult> Create(AnimalFormViewModel model, CancellationToken cancellationToken)
    {
        var (isAdmin, shelterId) = await GetManagerContextAsync();

        if (!isAdmin)
        {
            if (shelterId is null)
            {
                return Forbid();
            }

            // Служителят не може да добави животно в чужд приют, дори да промени формата.
            model.Form.ShelterId = shelterId;
        }

        // Номерът на сигнала идва от скрито поле, затова сигналът се проверява отново.
        StrayReportDetails? report = null;
        if (model.FromReportId is int reportId)
        {
            report = await reportService.GetDetailsAsync(reportId, cancellationToken);

            if (report?.ShelterId is not int reportShelterId)
            {
                return NotFound();
            }

            if (!await CanManageShelterAsync(reportShelterId))
            {
                return Forbid();
            }

            if (report.Status is not (StrayReportStatus.New or StrayReportStatus.InProgress))
            {
                TempData["Error"] = "Сигналът вече е приключен и животното не може да се приеме отново.";
                return RedirectToAction(nameof(ReportsController.Details), "Reports", new { id = reportId });
            }

            // Животното отива в приюта, към който е насочен сигналът.
            model.Form.ShelterId = reportShelterId;
        }

        await ValidateFormAsync(model.Form, cancellationToken);

        if (!ModelState.IsValid)
        {
            model.CanChooseShelter = isAdmin && report is null;
            model.ReportImageUrl = report?.ImageUrl;
            model.Options = await animalService.GetFilterOptionsAsync(cancellationToken);
            return View(model);
        }

        await AddNewTraitsAsync(model.Form, cancellationToken);
        int id = await managementService.CreateAsync(model.Form, cancellationToken);

        if (report is null)
        {
            TempData["Success"] = $"{model.Form.Name} беше добавен(а) в каталога.";
            return RedirectToAction(nameof(Details), new { id });
        }

        // Снимката от сигнала става първата (основната) снимка на животното.
        string? imageUrl = await imageStorage.CopyAsync(report.ImageUrl, "animals", cancellationToken);
        if (imageUrl is not null)
        {
            await managementService.AddImageAsync(id, imageUrl, cancellationToken);
        }

        // Животното е прието, затова сигналът се приключва.
        await reportService.ChangeStatusAsync(report.ShelterId!.Value, report.Id, StrayReportStatus.Resolved, cancellationToken);

        TempData["Success"] = $"{model.Form.Name} е приет(а) в приюта и вече е в каталога. Сигнал №{report.Id} е „Решен“.";
        return RedirectToAction(nameof(Details), new { id });
    }

    [Authorize(Roles = ManagerRoles)]
    [HttpGet]
    public async Task<IActionResult> Edit(int id, CancellationToken cancellationToken)
    {
        var form = await managementService.GetForEditAsync(id, cancellationToken);

        if (form is null)
        {
            return NotFound();
        }

        if (!await CanManageShelterAsync(form.ShelterId!.Value))
        {
            return Forbid();
        }

        var model = new AnimalFormViewModel
        {
            Form = form,
            AnimalId = id,
            Images = await managementService.GetImagesAsync(id, cancellationToken),
            Options = await animalService.GetFilterOptionsAsync(cancellationToken),
        };

        return View(model);
    }

    [Authorize(Roles = ManagerRoles)]
    [HttpPost]
    public async Task<IActionResult> Edit(int id, AnimalFormViewModel model, CancellationToken cancellationToken)
    {
        int? shelterId = await managementService.GetShelterIdAsync(id, cancellationToken);

        if (shelterId is null)
        {
            return NotFound();
        }

        if (!await CanManageShelterAsync(shelterId.Value))
        {
            return Forbid();
        }

        // Приютът не се сменя при редакция.
        model.Form.ShelterId = shelterId;
        await ValidateFormAsync(model.Form, cancellationToken);

        if (!ModelState.IsValid)
        {
            model.AnimalId = id;
            model.Images = await managementService.GetImagesAsync(id, cancellationToken);
            model.Options = await animalService.GetFilterOptionsAsync(cancellationToken);
            return View(model);
        }

        await AddNewTraitsAsync(model.Form, cancellationToken);
        await managementService.UpdateAsync(id, model.Form, cancellationToken);

        TempData["Success"] = "Промените са запазени.";
        return RedirectToAction(nameof(Details), new { id });
    }

    [Authorize(Roles = ManagerRoles)]
    [HttpGet]
    public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
    {
        var animal = await animalService.GetDetailsAsync(id, cancellationToken);

        if (animal is null)
        {
            return NotFound();
        }

        if (!await CanManageShelterAsync(animal.Shelter.Id))
        {
            return Forbid();
        }

        return View(animal);
    }

    [Authorize(Roles = ManagerRoles)]
    [HttpPost]
    [ActionName(nameof(Delete))]
    public async Task<IActionResult> DeleteConfirmed(int id, CancellationToken cancellationToken)
    {
        int? shelterId = await managementService.GetShelterIdAsync(id, cancellationToken);

        if (shelterId is null)
        {
            return NotFound();
        }

        if (!await CanManageShelterAsync(shelterId.Value))
        {
            return Forbid();
        }

        await managementService.DeleteAsync(id, cancellationToken);

        TempData["Success"] = "Животното беше премахнато от каталога.";

        // Служителят се връща към своя приют, администраторът — към каталога.
        return User.IsInRole(RoleNames.ShelterStaff)
            ? RedirectToAction(nameof(MyShelterController.Index), "MyShelter")
            : RedirectToAction(nameof(Index));
    }

    /// <summary>Качване на една или няколко снимки. Всяка се проверява поотделно.</summary>
    [Authorize(Roles = ManagerRoles)]
    [HttpPost]
    [RequestSizeLimit(60 * 1024 * 1024)]
    [RequestFormLimits(MultipartBodyLengthLimit = 60 * 1024 * 1024)]
    public async Task<IActionResult> UploadImages(int id, List<IFormFile> files, CancellationToken cancellationToken)
    {
        int? shelterId = await managementService.GetShelterIdAsync(id, cancellationToken);

        if (shelterId is null)
        {
            return NotFound();
        }

        if (!await CanManageShelterAsync(shelterId.Value))
        {
            return Forbid();
        }

        int existing = (await managementService.GetImagesAsync(id, cancellationToken)).Count;
        var errors = new List<string>();
        int uploaded = 0;

        foreach (var file in files)
        {
            if (existing + uploaded >= AnimalManagementService.MaxImagesPerAnimal)
            {
                errors.Add($"Едно животно може да има най-много {AnimalManagementService.MaxImagesPerAnimal} снимки.");
                break;
            }

            ImageValidationResult validation;
            await using (var header = file.OpenReadStream())
            {
                validation = await ImageFileValidator.ValidateAsync(file.FileName, file.Length, header, cancellationToken);
            }

            if (!validation.IsValid)
            {
                errors.Add(validation.Error!);
                continue;
            }

            await using var content = file.OpenReadStream();
            string url = await imageStorage.SaveAsync(content, validation.Extension!, "animals", cancellationToken);
            await managementService.AddImageAsync(id, url, cancellationToken);
            uploaded++;
        }

        if (uploaded > 0)
        {
            TempData["Success"] = uploaded == 1 ? "Снимката е качена." : $"Качени са {uploaded} снимки.";
        }

        if (errors.Count > 0)
        {
            TempData["Error"] = string.Join(" ", errors.Distinct());
        }
        else if (files.Count == 0)
        {
            TempData["Error"] = "Изберете поне една снимка.";
        }

        return RedirectToAction(nameof(Edit), new { id });
    }

    [Authorize(Roles = ManagerRoles)]
    [HttpPost]
    public async Task<IActionResult> SetMainImage(int id, int imageId, CancellationToken cancellationToken)
    {
        int? shelterId = await managementService.GetShelterIdAsync(id, cancellationToken);

        if (shelterId is null || !await CanManageShelterAsync(shelterId.Value))
        {
            return shelterId is null ? NotFound() : Forbid();
        }

        if (!await managementService.SetMainImageAsync(id, imageId, cancellationToken))
        {
            return NotFound();
        }

        TempData["Success"] = "Основната снимка е сменена.";
        return RedirectToAction(nameof(Edit), new { id });
    }

    [Authorize(Roles = ManagerRoles)]
    [HttpPost]
    public async Task<IActionResult> DeleteImage(int id, int imageId, CancellationToken cancellationToken)
    {
        int? shelterId = await managementService.GetShelterIdAsync(id, cancellationToken);

        if (shelterId is null || !await CanManageShelterAsync(shelterId.Value))
        {
            return shelterId is null ? NotFound() : Forbid();
        }

        string? url = await managementService.DeleteImageAsync(id, imageId, cancellationToken);

        if (url is null)
        {
            return NotFound();
        }

        imageStorage.Delete(url);

        TempData["Success"] = "Снимката е изтрита.";
        return RedirectToAction(nameof(Edit), new { id });
    }

    /// <summary>Дали текущият потребител е администратор и в кой приют работи.</summary>
    private async Task<(bool IsAdmin, int? ShelterId)> GetManagerContextAsync()
    {
        if (User.IsInRole(RoleNames.Administrator))
        {
            return (true, null);
        }

        if (!User.IsInRole(RoleNames.ShelterStaff))
        {
            return (false, null);
        }

        var user = await userManager.GetUserAsync(User);
        return (false, user?.ShelterId);
    }

    /// <summary>Администраторът управлява всички приюти, служителят — само своя.</summary>
    private async Task<bool> CanManageShelterAsync(int shelterId)
    {
        var (isAdmin, userShelterId) = await GetManagerContextAsync();
        return isAdmin || userShelterId == shelterId;
    }

    /// <summary>
    /// Чертите от полето „Друго“: съществуващите се използват наново, а липсващите се създават.
    /// Вика се след проверката на формата, за да не се създадат черти при грешна форма.
    /// </summary>
    private async Task AddNewTraitsAsync(AnimalFormModel form, CancellationToken cancellationToken)
    {
        var ids = await traitService.GetOrCreateAsync(TraitNames.Parse(form.NewTraits), cancellationToken);
        form.TraitIds = form.TraitIds.Union(ids).ToList();
        form.NewTraits = null;
    }

    /// <summary>Добавя към ModelState грешките, които се проверяват в базата.</summary>
    private async Task ValidateFormAsync(AnimalFormModel form, CancellationToken cancellationToken)
    {
        var errors = await managementService.ValidateAsync(form, cancellationToken);

        foreach (var (field, message) in errors)
        {
            ModelState.AddModelError($"{nameof(AnimalFormViewModel.Form)}.{field}", message);
        }
    }
}
