namespace PetShelter.Web.Infrastructure;

/// <summary>
/// Добавя HTTP заглавки за сигурност към всеки отговор. Те казват на браузъра
/// какво му е позволено да прави със страницата и така намаляват щетите от XSS,
/// clickjacking и изтичане на информация.
/// </summary>
public class SecurityHeadersMiddleware
{
    // Откъде браузърът може да зарежда ресурси. Позволени са само нашият сайт и CDN-ът
    // за Bootstrap (cdn.jsdelivr.net). Вградени скриптове (<script>…</script>) не са позволени.
    private const string ContentSecurityPolicy =
        "default-src 'self'; " +
        "script-src 'self' https://cdn.jsdelivr.net; " +
        "style-src 'self' https://cdn.jsdelivr.net; " +
        "font-src 'self' https://cdn.jsdelivr.net; " +
        "img-src 'self' data:; " +
        "connect-src 'self'; " +
        "frame-ancestors 'none'; " +
        "form-action 'self'; " +
        "base-uri 'self'; " +
        "object-src 'none'";

    // Допълнения само за страниците с Google Maps (вж. UsesGoogleMapsAttribute), по списъка
    // в документацията на Google („Content Security Policy guide“). Картата сама създава
    // стилове в страницата, затова там се позволяват вградени стилове — но не и вградени скриптове.
    private static readonly Dictionary<string, string> GoogleMapsSources = new()
    {
        ["script-src"] = "https://*.googleapis.com https://*.gstatic.com *.google.com https://*.ggpht.com *.googleusercontent.com blob:",
        ["style-src"] = "'unsafe-inline' https://fonts.googleapis.com",
        ["font-src"] = "https://fonts.gstatic.com",
        ["img-src"] = "https://*.googleapis.com https://*.gstatic.com *.google.com *.googleusercontent.com",
        ["connect-src"] = "https://*.googleapis.com *.google.com https://*.gstatic.com data: blob:",
    };

    private readonly RequestDelegate next;
    private readonly bool isDevelopment;
    private readonly string contentSecurityPolicy;
    private readonly string googleMapsContentSecurityPolicy;

    public SecurityHeadersMiddleware(RequestDelegate next, IWebHostEnvironment environment)
    {
        this.next = next;
        isDevelopment = environment.IsDevelopment();

        // При разработка Visual Studio презарежда страницата през WebSocket (Hot Reload).
        contentSecurityPolicy = environment.IsDevelopment()
            ? ContentSecurityPolicy.Replace("connect-src 'self'", "connect-src 'self' ws: wss:")
            : ContentSecurityPolicy;

        googleMapsContentSecurityPolicy = AddGoogleMaps(contentSecurityPolicy);
    }

    /// <summary>Добавя адресите на Google към съответните правила и разрешава worker и frame от Google.</summary>
    public static string AddGoogleMaps(string policy)
    {
        var directives = policy
            .Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(directive =>
            {
                string name = directive.Split(' ')[0];
                return GoogleMapsSources.TryGetValue(name, out string? extra) ? $"{directive} {extra}" : directive;
            })
            .ToList();

        directives.Add("frame-src *.google.com");
        directives.Add("worker-src blob:");

        return string.Join("; ", directives);
    }

    public Task InvokeAsync(HttpContext context)
    {
        // Заглавките се задават точно преди отговорът да тръгне към браузъра.
        context.Response.OnStarting(() =>
        {
            var headers = context.Response.Headers;

            // Страницата с подробности за грешка при разработка има вградени стилове и скриптове,
            // затова при нея не слагаме CSP. В Production тази страница не се показва.
            bool isDeveloperErrorPage = isDevelopment && context.Response.StatusCode >= 500;
            if (!isDeveloperErrorPage)
            {
                bool usesGoogleMaps = context.Items.ContainsKey(UsesGoogleMapsAttribute.ItemKey);
                headers["Content-Security-Policy"] = usesGoogleMaps ? googleMapsContentSecurityPolicy : contentSecurityPolicy;
            }

            // Браузърът не „отгатва“ типа на файла (напр. не изпълнява качен .jpg като скрипт).
            headers["X-Content-Type-Options"] = "nosniff";

            // Сайтът не може да бъде вграден в чужда страница (защита от clickjacking).
            headers["X-Frame-Options"] = "DENY";

            // При преход към чужд сайт се изпраща само домейнът, не целият адрес.
            headers["Referrer-Policy"] = "strict-origin-when-cross-origin";

            // Камерата и микрофонът не са нужни. Местоположението ще трябва за сигналите (Етап 3).
            headers["Permissions-Policy"] = "camera=(), microphone=(), geolocation=(self)";

            return Task.CompletedTask;
        });

        return next(context);
    }
}

public static class SecurityHeadersExtensions
{
    public static IApplicationBuilder UseSecurityHeaders(this IApplicationBuilder app)
        => app.UseMiddleware<SecurityHeadersMiddleware>();
}
