using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using PetShelter.Data.Common;
using PetShelter.Data.Entities;
using PetShelter.Services.Animals;
using PetShelter.Web.Models.Animals;

namespace PetShelter.Web.Controllers;

public class AnimalsController : Controller
{
    private const string ManagerRoles = RoleNames.ShelterStaff + "," + RoleNames.Administrator;

    private readonly IAnimalService animalService;
    private readonly IAnimalManagementService managementService;
    private readonly UserManager<ApplicationUser> userManager;

    public AnimalsController(
        IAnimalService animalService,
        IAnimalManagementService managementService,
        UserManager<ApplicationUser> userManager)
    {
        this.animalService = animalService;
        this.managementService = managementService;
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
        return View(animal);
    }

    [Authorize(Roles = ManagerRoles)]
    [HttpGet]
    public async Task<IActionResult> Create(CancellationToken cancellationToken)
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
            Options = await animalService.GetFilterOptionsAsync(cancellationToken),
        };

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

        await ValidateFormAsync(model.Form, cancellationToken);

        if (!ModelState.IsValid)
        {
            model.CanChooseShelter = isAdmin;
            model.Options = await animalService.GetFilterOptionsAsync(cancellationToken);
            return View(model);
        }

        int id = await managementService.CreateAsync(model.Form, cancellationToken);

        TempData["Success"] = $"{model.Form.Name} беше добавен(а) в каталога.";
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
            model.Options = await animalService.GetFilterOptionsAsync(cancellationToken);
            return View(model);
        }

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
        return RedirectToAction(nameof(Index));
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
