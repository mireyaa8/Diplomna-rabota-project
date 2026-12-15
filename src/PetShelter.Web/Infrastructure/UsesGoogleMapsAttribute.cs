using Microsoft.AspNetCore.Mvc.Filters;

namespace PetShelter.Web.Infrastructure;

/// <summary>
/// Отбелязва страница, която зарежда Google Maps. Само за тези страници
/// SecurityHeadersMiddleware разширява Content Security Policy с адресите на Google.
/// Така останалите страници запазват строгата политика.
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public class UsesGoogleMapsAttribute : ActionFilterAttribute
{
    public const string ItemKey = "UsesGoogleMaps";

    public override void OnActionExecuting(ActionExecutingContext context)
        => context.HttpContext.Items[ItemKey] = true;
}
