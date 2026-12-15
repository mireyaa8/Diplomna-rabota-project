using PetShelter.Services.Map;

namespace PetShelter.Web.Models.Map;

/// <summary>Страницата „Карта“: дали има ключ за Google Maps и (ако няма) данните за списъка.</summary>
public record MapPageViewModel(bool IsMapConfigured, MapData? FallbackData);
