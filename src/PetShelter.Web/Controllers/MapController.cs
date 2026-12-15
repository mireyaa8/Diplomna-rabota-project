using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using PetShelter.Data.Common;
using PetShelter.Data.Entities;
using PetShelter.Services.Map;
using PetShelter.Web.Infrastructure;
using PetShelter.Web.Models.Map;

namespace PetShelter.Web.Controllers;

/// <summary>
/// Интерактивна карта (Google Maps) с приютите и отворените сигнали. Публична е —
/// всеки вижда къде има приют и къде са забелязани бездомни животни.
/// </summary>
public class MapController : Controller
{
    private readonly IMapService mapService;
    private readonly UserManager<ApplicationUser> userManager;
    private readonly GoogleMapsOptions mapsOptions;

    public MapController(IMapService mapService, UserManager<ApplicationUser> userManager, IOptions<GoogleMapsOptions> mapsOptions)
    {
        this.mapService = mapService;
        this.userManager = userManager;
        this.mapsOptions = mapsOptions.Value;
    }

    [HttpGet]
    [UsesGoogleMaps]
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        // Без ключ картата не може да се покаже — тогава страницата показва същите данни като списък.
        var data = mapsOptions.IsConfigured
            ? null
            : await mapService.GetDataAsync(await GetViewerAsync(), cancellationToken);

        return View(new MapPageViewModel(mapsOptions.IsConfigured, data));
    }

    /// <summary>Точките за картата (JSON). Скриптът map.js ги зарежда след отварянето на страницата.</summary>
    [HttpGet]
    public async Task<IActionResult> Data(CancellationToken cancellationToken)
    {
        var data = await mapService.GetDataAsync(await GetViewerAsync(), cancellationToken);

        return Json(new
        {
            shelters = data.Shelters.Select(s => new
            {
                s.Id,
                s.Name,
                s.City,
                s.Address,
                lat = s.Latitude,
                lng = s.Longitude,
                s.AvailableAnimals,
                url = Url.Action("Index", "Animals", new { shelterId = s.Id }),
            }),
            reports = data.Reports.Select(r => new
            {
                r.Id,
                lat = r.Latitude,
                lng = r.Longitude,
                status = r.Status.ToString(),
                statusText = r.Status.ToDisplay(),
                r.Species,
                r.Address,
                r.ImageUrl,
                createdOn = r.CreatedOn.ToLocalTime().ToString("dd.MM.yyyy HH:mm"),
                url = r.CanOpen ? Url.Action("Details", "Reports", new { id = r.Id }) : null,
            }),
        });
    }

    private async Task<MapViewer> GetViewerAsync()
    {
        if (User.Identity?.IsAuthenticated != true)
        {
            return MapViewer.Anonymous;
        }

        int? shelterId = null;
        if (User.IsInRole(RoleNames.ShelterStaff))
        {
            shelterId = (await userManager.GetUserAsync(User))?.ShelterId;
        }

        return new MapViewer(userManager.GetUserId(User), User.IsInRole(RoleNames.Administrator), shelterId);
    }
}
