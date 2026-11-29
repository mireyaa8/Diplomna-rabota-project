using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PetShelter.Services.Animals;
using PetShelter.Web.Models.Animals;

namespace PetShelter.Web.Controllers;

public class AnimalsController : Controller
{
    private readonly IAnimalService animalService;

    public AnimalsController(IAnimalService animalService)
    {
        this.animalService = animalService;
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

        return View(animal);
    }
}
