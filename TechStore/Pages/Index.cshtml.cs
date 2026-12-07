using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using TechStore.Models;
using TechStore.Services;

namespace TechStore.Pages
{
    public class IndexModel : PageModel
    {
        private readonly DatabaseService _db;

        public IndexModel(DatabaseService db)
        {
            _db = db;
        }

        public List<Product> Products { get; private set; } = new();

        /// <summary>Фільтр за категорією (?category=Процесори).</summary>
        [BindProperty(SupportsGet = true)]
        public string? Category { get; set; }

        /// <summary>Фільтр за призначенням: "gaming" — ігрові, "office" — офісні.</summary>
        [BindProperty(SupportsGet = true)]
        public string? Type { get; set; }

        public async Task OnGetAsync()
        {
            bool? isGaming = Type switch
            {
                "gaming" => true,
                "office" => false,
                _ => null
            };

            string? category = !string.IsNullOrEmpty(Category) && Categories.All.Contains(Category)
                ? Category
                : null;

            Products = await _db.GetProductsAsync(category, isGaming);
        }

        public async Task<IActionResult> OnPostAddToCartAsync(int id)
        {
            var product = await _db.GetProductByIdAsync(id);

            if (product == null)
            {
                TempData["Error"] = "Товар не знайдено — можливо, його вже видалили з каталогу.";
            }
            else
            {
                CartSession.Add(HttpContext.Session, product);
                TempData["Success"] = $"«{product.Name}» додано до кошика.";
            }

            // Повертаємось на ту ж сторінку з тими самими фільтрами
            return RedirectToPage("/Index", new { Category, Type });
        }
    }
}