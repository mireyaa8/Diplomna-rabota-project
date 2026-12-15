namespace PetShelter.Web.Infrastructure;

/// <summary>
/// Настройки за Google Maps от раздел „GoogleMaps“. Ключът се пази в User Secrets
/// (при разработка) или в настройките на сървъра — никога в кода и в GitHub.
/// </summary>
public class GoogleMapsOptions
{
    public const string SectionName = "GoogleMaps";

    /// <summary>API ключ за Maps JavaScript API. Без него картата не се показва, а се показва списък.</summary>
    public string? ApiKey { get; set; }

    /// <summary>
    /// Map ID — нужен е за съвременните маркери (AdvancedMarkerElement).
    /// „DEMO_MAP_ID“ е готовият демо идентификатор на Google и е достатъчен за проекта.
    /// </summary>
    public string MapId { get; set; } = "DEMO_MAP_ID";

    public bool IsConfigured => !string.IsNullOrWhiteSpace(ApiKey);
}
