using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using TechStore.Models;
using TechStore.Services;

namespace TechStore.Pages
{
    public class AdminModel : PageModel
    {
        private readonly DatabaseService _db;

        public AdminModel(DatabaseService db)
        {
            _db = db;
        }

        public List<Product> Products { get; private set; } = new();
        public List<Order> Orders { get; private set; } = new();

        /// <summary>Помилки валідації форми «Додати новий товар».</summary>
        public List<string> FormErrors { get; private set; } = new();

        /// <summary>Дані форм додавання та редагування (одночасно надсилається лише одна з них).</summary>
        [BindProperty]
        public ProductInput Input { get; set; } = new();

        /// <summary>true, якщо в сесії є позначка адміністратора (її ставить сторінка Login).</summary>
        private bool IsAdmin =>
            HttpContext.Session.GetString(LoginModel.AdminSessionKey) == "true";

        public class ProductInput
        {
            public int Id { get; set; }
            public string? Name { get; set; }
            public string? Category { get; set; }
            public decimal? Price { get; set; }
            public string? Socket { get; set; }
            public string? RamType { get; set; }
            public int? PowerW { get; set; } = 0;
            public int? PsuWattage { get; set; } = 0;
            public string? ImageUrl { get; set; } = "/images/default.png";
            public bool IsGaming { get; set; }
        }

        public async Task<IActionResult> OnGetAsync()
        {
            if (!IsAdmin) return RedirectToPage("/Login");

            await LoadAsync();
            return Page();
        }

        public async Task<IActionResult> OnPostAddAsync()
        {
            if (!IsAdmin) return RedirectToPage("/Login");

            FormErrors = Validate(Input);
            if (FormErrors.Count > 0)
            {
                await LoadAsync();
                return Page(); // форма залишається заповненою
            }

            var id = await _db.AddProductAsync(ToProduct(Input));
            TempData["Success"] = $"Товар «{Input.Name!.Trim()}» додано в базу (ID {id}).";
            return RedirectToPage();
        }

        public async Task<IActionResult> OnPostEditAsync()
        {
            if (!IsAdmin) return RedirectToPage("/Login");

            var errors = Validate(Input);
            if (Input.Id <= 0) errors.Add("Не вказано товар для редагування.");

            if (errors.Count > 0)
            {
                TempData["Error"] = "Зміни не збережено: " + string.Join(" ", errors);
                return RedirectToPage();
            }

            var updated = await _db.UpdateProductAsync(ToProduct(Input));
            if (updated) TempData["Success"] = $"Товар «{Input.Name!.Trim()}» оновлено.";
            else TempData["Error"] = "Товар не знайдено — можливо, його вже видалили.";

            return RedirectToPage();
        }

        public async Task<IActionResult> OnPostDeleteAsync(int id)
        {
            if (!IsAdmin) return RedirectToPage("/Login");

            var deleted = await _db.DeleteProductAsync(id);
            if (deleted) TempData["Success"] = "Товар видалено з бази даних.";
            else TempData["Error"] = "Товар не знайдено — можливо, його вже видалили.";

            return RedirectToPage();
        }

        // ---------------- допоміжні методи ----------------

        private async Task LoadAsync()
        {
            Products = await _db.GetProductsAsync();
            Orders = await _db.GetRecentOrdersAsync(20);
        }

        private static List<string> Validate(ProductInput p)
        {
            var errors = new List<string>();

            if (string.IsNullOrWhiteSpace(p.Name))
                errors.Add("Вкажіть назву товару.");
            else if (p.Name.Trim().Length > 200)
                errors.Add("Назва не може бути довшою за 200 символів.");

            if (string.IsNullOrWhiteSpace(p.Category) || !Categories.All.Contains(p.Category))
                errors.Add("Оберіть категорію зі списку.");

            if (p.Price is null or < 0)
                errors.Add("Вкажіть коректну ціну (0 або більше).");
            else if (p.Price > 99_999_999m)
                errors.Add("Ціна занадто велика.");

            if (p.PowerW is < 0)
                errors.Add("Споживання не може бути від'ємним.");

            if (p.PsuWattage is < 0)
                errors.Add("Потужність БЖ не може бути від'ємною.");

            if (p.Socket != null && p.Socket.Trim().Length > 20)
                errors.Add("Сокет — не довше 20 символів.");

            if (p.RamType != null && p.RamType.Trim().Length > 10)
                errors.Add("Тип ОЗП — не довше 10 символів.");

            if (p.ImageUrl != null && p.ImageUrl.Trim().Length > 300)
                errors.Add("Шлях до картинки — не довше 300 символів.");

            return errors;
        }

        private static Product ToProduct(ProductInput i) => new Product
        {
            Id = i.Id,
            Name = i.Name!.Trim(),
            Category = i.Category!,
            Price = i.Price ?? 0,
            Socket = i.Socket,
            RamType = i.RamType,
            PowerW = i.PowerW ?? 0,
            PsuWattage = i.PsuWattage ?? 0,
            IsGaming = i.IsGaming,
            ImageUrl = string.IsNullOrWhiteSpace(i.ImageUrl) ? "/images/default.png" : i.ImageUrl.Trim()
        };
    }
}