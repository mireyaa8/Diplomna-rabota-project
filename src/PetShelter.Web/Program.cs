using System.Globalization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Localization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PetShelter.Data;
using PetShelter.Data.Entities;
using PetShelter.Services.Admin;
using PetShelter.Services.Ai;
using PetShelter.Services.Animals;
using PetShelter.Services.Images;
using PetShelter.Services.Map;
using PetShelter.Services.Reports;
using PetShelter.Services.Shelters;
using PetShelter.Services.Staff;
using PetShelter.Services.Traits;
using PetShelter.Web.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

// ---------- База данни ----------
// Връзката идва от appsettings.json или от User Secrets (с предимство).
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException("Липсва връзка 'DefaultConnection' към базата данни.");

builder.Services.AddDbContext<ApplicationDbContext>(options => options.UseSqlServer(connectionString));
builder.Services.AddDatabaseDeveloperPageExceptionFilter();

// ---------- Потребители и роли (ASP.NET Core Identity) ----------
builder.Services
    .AddDefaultIdentity<ApplicationUser>(options =>
    {
        options.SignIn.RequireConfirmedAccount = false;
        options.Password.RequiredLength = 8;
        options.Password.RequireDigit = true;
        options.Password.RequireUppercase = true;
        options.Password.RequireNonAlphanumeric = false;
        options.Lockout.MaxFailedAccessAttempts = 5;
        options.User.RequireUniqueEmail = true;
    })
    .AddRoles<IdentityRole>()
    .AddErrorDescriber<BulgarianIdentityErrorDescriber>()
    .AddEntityFrameworkStores<ApplicationDbContext>();

// Проверка на „печата за сигурност“ всяка минута: ако администраторът смени ролите на потребител,
// старата бисквитка спира да важи почти веднага (по подразбиране е 30 минути).
builder.Services.Configure<SecurityStampValidatorOptions>(options =>
{
    options.ValidationInterval = TimeSpan.FromMinutes(1);
});

// Бисквитката за вход: само през HTTPS и недостъпна за JavaScript (защита срещу XSS).
builder.Services.ConfigureApplicationCookie(options =>
{
    options.Cookie.HttpOnly = true;
    options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
    options.ExpireTimeSpan = TimeSpan.FromDays(14);
    options.SlidingExpiration = true;
    // Отказан достъп → нашата страница 403 вместо стандартната на Identity.
    options.AccessDeniedPath = "/Home/StatusCode/403";
});

// Банер за съгласие с бисквитките: незадължителните бисквитки се записват само след съгласие.
builder.Services.Configure<CookiePolicyOptions>(options =>
{
    options.CheckConsentNeeded = _ => true;
    options.MinimumSameSitePolicy = SameSiteMode.Lax;
});

// Съобщенията след запис („Промените са запазени“) се пазят в бисквитка за една заявка.
// Тя е необходима за работата на сайта, затова не чака съгласие.
builder.Services.Configure<CookieTempDataProviderOptions>(options =>
{
    options.Cookie.IsEssential = true;
});

// ---------- MVC ----------
// AutoValidateAntiforgeryToken: всяка POST заявка се проверява срещу CSRF атаки.
builder.Services.AddControllersWithViews(options =>
{
    options.Filters.Add(new AutoValidateAntiforgeryTokenAttribute());
});
builder.Services.AddRazorPages();

// Ограничение на опитите за вход и регистрация от един IP адрес (защита от brute force).
builder.Services.AddAccountRateLimiting(builder.Configuration);

// ---------- Услуги (бизнес логика) ----------
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddScoped<IAdminDashboardService, AdminDashboardService>();
builder.Services.AddScoped<IAnimalService, AnimalService>();
builder.Services.AddScoped<IAnimalManagementService, AnimalManagementService>();
builder.Services.AddScoped<IFavoriteService, FavoriteService>();
builder.Services.AddSingleton<IImageStorage, LocalImageStorage>();
builder.Services.AddScoped<IShelterService, ShelterService>();
builder.Services.AddScoped<IShelterPanelService, ShelterPanelService>();
builder.Services.AddScoped<IStaffService, StaffService>();
builder.Services.AddScoped<ITraitService, TraitService>();
builder.Services.AddScoped<IStrayReportService, StrayReportService>();
builder.Services.AddScoped<IMapService, MapService>();
builder.Services.Configure<GoogleMapsOptions>(builder.Configuration.GetSection(GoogleMapsOptions.SectionName));

// Strategy: тестов анализатор, докато не бъде добавена истинската AI услуга.
builder.Services.AddScoped<IAnimalImageAnalyzer, FakeAnimalImageAnalyzer>();

var duplicateOptions = builder.Configuration.GetSection("DuplicateDetection").Get<DuplicateDetectionOptions>()
    ?? new DuplicateDetectionOptions();
builder.Services.AddSingleton(duplicateOptions);
builder.Services.AddSingleton<IDuplicateReportDetector, DuplicateReportDetector>();

var app = builder.Build();

// ---------- Обработка на грешки ----------
if (app.Environment.IsDevelopment())
{
    app.UseMigrationsEndPoint();
}
else
{
    // Необработено изключение → собствена страница 500.
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

// Българска култура (дати като 17.11.2026), но с точка за десетичен знак — така координатите
// 42.6977 се приемат еднакво от формите и от браузъра, независимо от настройките на компютъра.
var bulgarianCulture = (CultureInfo)CultureInfo.GetCultureInfo("bg-BG").Clone();
bulgarianCulture.NumberFormat.NumberDecimalSeparator = ".";
bulgarianCulture.NumberFormat.NumberGroupSeparator = " ";
app.UseRequestLocalization(new RequestLocalizationOptions
{
    DefaultRequestCulture = new RequestCulture(bulgarianCulture),
    SupportedCultures = [bulgarianCulture],
    SupportedUICultures = [bulgarianCulture],
});

// HTTP заглавки за сигурност (CSP, X-Frame-Options и др.) към всеки отговор.
app.UseSecurityHeaders();

// 404, 403 и др. → собствени страници.
app.UseStatusCodePagesWithReExecute("/Home/StatusCode/{0}");

app.UseHttpsRedirection();
app.UseStaticFiles();
app.UseCookiePolicy();

app.UseRouting();
app.UseRateLimiter();

app.UseAuthentication();
app.UseAuthorization();

// Маршрут за областите (Areas), например /Admin/Dashboard.
app.MapControllerRoute(
    name: "areas",
    pattern: "{area:exists}/{controller=Dashboard}/{action=Index}/{id?}");

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

app.MapRazorPages();

// При интеграционните тестове (среда „Testing“) базата се създава от самите тестове,
// в паметта, затова миграциите на SQL Server не се изпълняват.
if (!app.Environment.IsEnvironment("Testing"))
{
    await app.InitializeDatabaseAsync();
}

app.Run();

// Нужно за интеграционните тестове (WebApplicationFactory<Program>).
public partial class Program
{
}
