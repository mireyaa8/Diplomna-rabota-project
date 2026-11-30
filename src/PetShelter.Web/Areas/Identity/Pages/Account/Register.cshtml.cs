using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using PetShelter.Data.Common;
using PetShelter.Data.Entities;
using static PetShelter.Data.Common.DataConstants.User;

namespace PetShelter.Web.Areas.Identity.Pages.Account;

/// <summary>
/// Собствена страница за регистрация: пита за име и фамилия
/// и дава на новия потребител ролята „User“.
/// </summary>
[AllowAnonymous]
public class RegisterModel : PageModel
{
    private readonly SignInManager<ApplicationUser> signInManager;
    private readonly UserManager<ApplicationUser> userManager;
    private readonly ILogger<RegisterModel> logger;

    public RegisterModel(
        SignInManager<ApplicationUser> signInManager,
        UserManager<ApplicationUser> userManager,
        ILogger<RegisterModel> logger)
    {
        this.signInManager = signInManager;
        this.userManager = userManager;
        this.logger = logger;
    }

    [BindProperty]
    public InputModel Input { get; set; } = new();

    public string? ReturnUrl { get; set; }

    public class InputModel
    {
        [Required(ErrorMessage = "Въведете име.")]
        [StringLength(NameMaxLength, MinimumLength = 2, ErrorMessage = "Името трябва да е между {2} и {1} знака.")]
        [Display(Name = "Име")]
        public string FirstName { get; set; } = string.Empty;

        [Required(ErrorMessage = "Въведете фамилия.")]
        [StringLength(NameMaxLength, MinimumLength = 2, ErrorMessage = "Фамилията трябва да е между {2} и {1} знака.")]
        [Display(Name = "Фамилия")]
        public string LastName { get; set; } = string.Empty;

        [Required(ErrorMessage = "Въведете имейл.")]
        [EmailAddress(ErrorMessage = "Имейлът не е валиден.")]
        [Display(Name = "Имейл")]
        public string Email { get; set; } = string.Empty;

        [Required(ErrorMessage = "Въведете парола.")]
        [StringLength(100, MinimumLength = 8, ErrorMessage = "Паролата трябва да е поне {2} знака.")]
        [DataType(DataType.Password)]
        [Display(Name = "Парола")]
        public string Password { get; set; } = string.Empty;

        [Required(ErrorMessage = "Повторете паролата.")]
        [DataType(DataType.Password)]
        [Compare(nameof(Password), ErrorMessage = "Паролите не съвпадат.")]
        [Display(Name = "Повторете паролата")]
        public string ConfirmPassword { get; set; } = string.Empty;
    }

    public void OnGet(string? returnUrl = null)
    {
        ReturnUrl = returnUrl;
    }

    public async Task<IActionResult> OnPostAsync(string? returnUrl = null)
    {
        ReturnUrl = returnUrl;

        if (!ModelState.IsValid)
        {
            return Page();
        }

        var user = new ApplicationUser
        {
            UserName = Input.Email,
            Email = Input.Email,
            FirstName = Input.FirstName.Trim(),
            LastName = Input.LastName.Trim(),
        };

        var result = await userManager.CreateAsync(user, Input.Password);

        if (!result.Succeeded)
        {
            foreach (var error in result.Errors)
            {
                ModelState.AddModelError(string.Empty, error.Description);
            }

            return Page();
        }

        // Всеки нов профил получава ролята „User“. Служителите и администраторите
        // се назначават от администратора.
        await userManager.AddToRoleAsync(user, RoleNames.User);
        logger.LogInformation("Създаден е нов потребител {UserId}.", user.Id);

        await signInManager.SignInAsync(user, isPersistent: false);

        // LocalRedirect: пренасочва само към адреси от нашия сайт (защита от open redirect).
        return LocalRedirect(Url.IsLocalUrl(returnUrl) ? returnUrl! : "~/");
    }
}
