using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using MySqlConnector;
using TechStore.Models;
using TechStore.Services;

namespace TechStore.Pages
{
    public class CartModel : PageModel
    {
        private readonly DatabaseService _db;

        public CartModel(DatabaseService db)
        {
            _db = db;
        }

        public List<CartItem> Items { get; private set; } = new();
        public decimal Total => Items.Sum(i => i.Total);

        /// <summary>Номер щойно оформленого замовлення (для зеленого повідомлення).</summary>
        public int? OrderId { get; private set; }

        /// <summary>Загальна помилка (змінилися ціни, збій БД тощо).</summary>
        public string? ErrorMessage { get; private set; }

        [BindProperty]
        public CheckoutInput Checkout { get; set; } = new();

        public class CheckoutInput
        {
            [Required(ErrorMessage = "Вкажіть ПІБ.")]
            [StringLength(150, MinimumLength = 5, ErrorMessage = "ПІБ має містити від 5 до 150 символів.")]
            public string CustomerName { get; set; } = string.Empty;

            [Required(ErrorMessage = "Вкажіть номер телефону.")]
            [RegularExpression(@"^\+?[0-9\s\-\(\)]{10,20}$",
                ErrorMessage = "Введіть коректний номер, напр. +380501234567.")]
            public string Phone { get; set; } = string.Empty;

            [Required(ErrorMessage = "Вкажіть адресу доставки.")]
            [StringLength(300, MinimumLength = 5, ErrorMessage = "Адреса має містити від 5 до 300 символів.")]
            public string Address { get; set; } = string.Empty;
        }

        public void OnGet()
        {
            Items = CartSession.Get(HttpContext.Session);

            var raw = TempData["OrderId"];
            if (raw != null && int.TryParse(raw.ToString(), out var orderId))
            {
                OrderId = orderId;
            }
        }

        public IActionResult OnPostRemove(int id)
        {
            CartSession.Remove(HttpContext.Session, id);
            TempData["Success"] = "Товар видалено з кошика.";
            return RedirectToPage();
        }

        public IActionResult OnPostUpdateQuantity(int id, int quantity)
        {
            CartSession.SetQuantity(HttpContext.Session, id, Math.Clamp(quantity, 1, 99));
            return RedirectToPage();
        }

        public async Task<IActionResult> OnPostCheckoutAsync()
        {
            var cart = CartSession.Get(HttpContext.Session);

            if (cart.Count == 0)
            {
                TempData["Error"] = "Кошик порожній — немає що оформлювати.";
                return RedirectToPage();
            }

            if (!ModelState.IsValid)
            {
                Items = cart;
                return Page();
            }

            try
            {
                // Перевіряємо актуальність цін і наявності товарів у каталозі
                var catalog = (await _db.GetProductsAsync()).ToDictionary(p => p.Id);
                var actual = new List<CartItem>();
                var changed = false;

                foreach (var item in cart)
                {
                    if (!catalog.TryGetValue(item.ProductId, out var product))
                    {
                        changed = true; // товар видалили з каталогу
                        continue;
                    }

                    if (product.Price != item.Price) changed = true;

                    item.Name = product.Name;
                    item.Category = product.Category;
                    item.Price = product.Price;
                    actual.Add(item);
                }

                if (changed)
                {
                    CartSession.Save(HttpContext.Session, actual);
                    Items = actual;
                    ErrorMessage = "Ціни або наявність деяких товарів змінилися. Перевірте кошик і підтвердіть замовлення ще раз.";
                    return Page();
                }

                var orderId = await _db.CreateOrderAsync(
                    Checkout.CustomerName, Checkout.Phone, Checkout.Address, actual);

                CartSession.Clear(HttpContext.Session);
                TempData["OrderId"] = orderId;
                return RedirectToPage();
            }
            catch (MySqlException)
            {
                Items = cart;
                ErrorMessage = "Не вдалося зберегти замовлення: помилка бази даних. Перевірте, чи запущено MySQL, і спробуйте ще раз.";
                return Page();
            }
        }
    }
}