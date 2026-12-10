using System.Diagnostics;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PetShelter.Services.Animals;
using PetShelter.Web.Models;

namespace PetShelter.Web.Controllers;

[AllowAnonymous]
public class HomeController : Controller
{
    private const int LatestAnimalsCount = 3;

    private readonly IAnimalService animalService;

    public HomeController(IAnimalService animalService)
    {
        this.animalService = animalService;
    }

    /// <summary>Началната страница показва и последно добавените животни.</summary>
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
        => View(await animalService.GetLatestAsync(LatestAnimalsCount, cancellationToken));

    public IActionResult Privacy() => View();

    /// <summary>Собствена страница за необработени грешки (500).</summary>
    [IgnoreAntiforgeryToken]
    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error()
        => View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });

    /// <summary>
    /// Извиква се от UseStatusCodePagesWithReExecute за отговори 4xx/5xx без съдържание.
    /// </summary>
    [Route("Home/StatusCode/{code:int}")]
    [IgnoreAntiforgeryToken] // грешката може да дойде и от POST заявка
    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult HandleStatusCode(int code)
    {
        // Запазваме истинския код, дори когато сме стигнали тук чрез пренасочване.
        Response.StatusCode = code;

        return code switch
        {
            404 => View("NotFound"),
            403 => View("Forbidden"),
            429 => View("TooManyRequests"),
            _ => View("Error", new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier }),
        };
    }
}
