using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace TechStore.Pages
{
    public class LoginModel : PageModel
    {
        /// <summary>Ключ у HttpContext.Session, за яким визначається, що користувач — адміністратор.</summary>
        public const string AdminSessionKey = "IsAdmin";

        private const string AdminLogin = "nikitka";
        private const string AdminPassword = "280978";

        [BindProperty]
        public string? Username { get; set; }

        [BindProperty]
        public string? Password { get; set; }

        public string? ErrorMessage { get; private set; }

        public IActionResult OnGet()
        {
            // Уже авторизований — одразу в адмінку
            if (HttpContext.Session.GetString(AdminSessionKey) == "true")
            {
                return RedirectToPage("/Admin");
            }

            return Page();
        }

        public IActionResult OnPost()
        {
            if (string.Equals(Username?.Trim(), AdminLogin, StringComparison.Ordinal) &&
                string.Equals(Password, AdminPassword, StringComparison.Ordinal))
            {
                HttpContext.Session.SetString(AdminSessionKey, "true");
                return RedirectToPage("/Admin");
            }

            Password = null;
            ErrorMessage = "Невірний логін або пароль.";
            return Page();
        }

        public IActionResult OnPostLogout()
        {
            HttpContext.Session.Remove(AdminSessionKey);
            TempData["Success"] = "Ви вийшли з адмін-панелі.";
            return RedirectToPage("/Index");
        }
    }
}