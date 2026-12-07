using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using TechStore.Models;
using TechStore.Services;

namespace TechStore.Pages
{
    public class ConfiguratorModel : PageModel
    {
        private readonly DatabaseService _db;

        public ConfiguratorModel(DatabaseService db)
        {
            _db = db;
        }

        /// <summary>Усі товари у форматі JSON (camelCase) для клієнтського JS.</summary>
        public string ProductsJson { get; private set; } = "[]";

        public async Task OnGetAsync()
        {
            var products = await _db.GetProductsAsync();
            ProductsJson = JsonSerializer.Serialize(products, new JsonSerializerOptions(JsonSerializerDefaults.Web));
        }

        /// <summary>Додає в кошик усі обрані компоненти (selectedIds = "3,8,12,...").</summary>
        public async Task<IActionResult> OnPostAddBuildAsync(string? selectedIds)
        {
            var ids = (selectedIds ?? string.Empty)
                .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Select(s => int.TryParse(s, out var id) ? id : 0)
                .Where(id => id > 0)
                .Distinct()
                .ToList();

            if (ids.Count == 0)
            {
                TempData["Error"] = "Не обрано жодного компонента.";
                return RedirectToPage();
            }

            // Ціну й назву беремо з БД, а не з браузера
            var products = new List<Product>();
            foreach (var id in ids)
            {
                var product = await _db.GetProductByIdAsync(id);
                if (product != null) products.Add(product);
            }

            if (products.Count == 0)
            {
                TempData["Error"] = "Обрані товари більше недоступні. Спробуйте зібрати конфігурацію ще раз.";
                return RedirectToPage();
            }

            // Серверна перевірка сумісності: кнопка в браузері блокується, але
            // запит можна відправити й вручну, тому перевіряємо ще й тут.
            var cpu = products.FirstOrDefault(p => p.Category == Categories.Cpu);
            var mobo = products.FirstOrDefault(p => p.Category == Categories.Motherboard);
            var ram = products.FirstOrDefault(p => p.Category == Categories.Ram);

            if (cpu != null && mobo != null &&
                !string.Equals(cpu.Socket, mobo.Socket, StringComparison.OrdinalIgnoreCase))
            {
                TempData["Error"] = "Несумісність сокетів процесора та материнської плати.";
                return RedirectToPage();
            }

            if (mobo != null && ram != null &&
                !string.Equals(mobo.RamType, ram.RamType, StringComparison.OrdinalIgnoreCase))
            {
                TempData["Error"] = "Ця плата не підтримує обраний тип оперативної пам'яті.";
                return RedirectToPage();
            }

            foreach (var product in products)
            {
                CartSession.Add(HttpContext.Session, product);
            }

            TempData["Success"] = $"Збірку додано до кошика (позицій: {products.Count}).";
            return RedirectToPage("/Cart");
        }
    }
}