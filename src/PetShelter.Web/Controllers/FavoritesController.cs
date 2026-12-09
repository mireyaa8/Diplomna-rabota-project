using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using PetShelter.Data.Entities;
using PetShelter.Services.Animals;

namespace PetShelter.Web.Controllers;

/// <summary>Любими животни — само за влезли потребители.</summary>
[Authorize]
public class FavoritesController : Controller
{
    private readonly IFavoriteService favoriteService;
    private readonly UserManager<ApplicationUser> userManager;

    public FavoritesController(IFavoriteService favoriteService, UserManager<ApplicationUser> userManager)
    {
        this.favoriteService = favoriteService;
        this.userManager = userManager;
    }

    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        string userId = userManager.GetUserId(User)!;
        var favorites = await favoriteService.GetFavoritesAsync(userId, cancellationToken);

        return View(favorites);
    }

    [HttpPost]
    public async Task<IActionResult> Toggle(int id, string? returnUrl, CancellationToken cancellationToken)
    {
        string userId = userManager.GetUserId(User)!;
        bool? isFavorite = await favoriteService.ToggleAsync(userId, id, cancellationToken);

        if (isFavorite is null)
        {
            return NotFound();
        }

        TempData["Success"] = isFavorite.Value ? "Добавено в любими." : "Премахнато от любими.";

        // Връщаме потребителя там, откъдето е натиснал бутона — само към наш адрес.
        return Url.IsLocalUrl(returnUrl)
            ? LocalRedirect(returnUrl)
            : RedirectToAction("Details", "Animals", new { id });
    }
}
