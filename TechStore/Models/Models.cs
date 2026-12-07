using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Http;

namespace TechStore.Models
{
    /// <summary>Назви категорій товарів (єдине джерело істини для всього проєкту).</summary>
    public static class Categories
    {
        public const string Cpu = "Процесори";
        public const string Motherboard = "Материнські плати";
        public const string Ram = "Оперативна пам'ять";
        public const string Gpu = "Відеокарти";
        public const string Ssd = "SSD накопичувачі";
        public const string Psu = "Блоки живлення";
        public const string Case = "Корпуси";
        public const string Peripherals = "Периферія та монітори";

        public static readonly string[] All =
        {
            Cpu, Motherboard, Ram, Gpu, Ssd, Psu, Case, Peripherals
        };

        /// <summary>Клас іконки Bootstrap Icons для категорії (використовується для заглушок картинок).</summary>
        public static string GetIcon(string category) => category switch
        {
            Cpu => "bi-cpu",
            Motherboard => "bi-motherboard",
            Ram => "bi-memory",
            Gpu => "bi-gpu-card",
            Ssd => "bi-device-ssd",
            Psu => "bi-lightning-charge",
            Case => "bi-pc",
            Peripherals => "bi-display",
            _ => "bi-box-seam"
        };
    }

    public class Product
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string Category { get; set; } = string.Empty;
        public decimal Price { get; set; }

        /// <summary>Сокет (AM4, LGA1700...) — для процесорів і материнських плат.</summary>
        public string? Socket { get; set; }

        /// <summary>Тип пам'яті (DDR4/DDR5) — для материнських плат і ОЗП.</summary>
        public string? RamType { get; set; }

        /// <summary>Енергоспоживання деталі, Вт (TDP).</summary>
        public int PowerW { get; set; }

        /// <summary>Потужність блока живлення, Вт (лише для БЖ).</summary>
        public int PsuWattage { get; set; }

        /// <summary>true — ігровий товар, false — офісний/бюджетний.</summary>
        public bool IsGaming { get; set; }

        public string ImageUrl { get; set; } = "/images/default.png";

        /// <summary>Ціна у форматі "4 800 грн".</summary>
        public string PriceText =>
            Price.ToString("#,0", CultureInfo.InvariantCulture).Replace(',', ' ') + " грн";

        /// <summary>Короткі характеристики: "Сокет: AM4 | Пам'ять: DDR4 | TDP: 65W".</summary>
        public string Specs
        {
            get
            {
                var parts = new List<string>();
                if (!string.IsNullOrWhiteSpace(Socket)) parts.Add($"Сокет: {Socket}");
                if (!string.IsNullOrWhiteSpace(RamType)) parts.Add($"Пам'ять: {RamType}");
                if (PowerW > 0) parts.Add($"TDP: {PowerW}W");
                if (PsuWattage > 0) parts.Add($"Потужність: {PsuWattage}W");
                return parts.Count > 0 ? string.Join(" | ", parts) : "—";
            }
        }
    }

    public class CartItem
    {
        public int ProductId { get; set; }
        public string Name { get; set; } = string.Empty;
        public string Category { get; set; } = string.Empty;
        public decimal Price { get; set; }
        public int Quantity { get; set; } = 1;

        [JsonIgnore]
        public decimal Total => Price * Quantity;
    }

    public class Order
    {
        public int Id { get; set; }
        public string CustomerName { get; set; } = string.Empty;
        public string Phone { get; set; } = string.Empty;
        public string Address { get; set; } = string.Empty;
        public decimal TotalAmount { get; set; }
        public DateTime CreatedAt { get; set; }
        public List<OrderItem> Items { get; set; } = new();
    }

    public class OrderItem
    {
        public int Id { get; set; }
        public int OrderId { get; set; }

        /// <summary>null, якщо товар пізніше видалили з каталогу.</summary>
        public int? ProductId { get; set; }
        public string ProductName { get; set; } = string.Empty;
        public decimal Price { get; set; }
        public int Quantity { get; set; }
    }

    /// <summary>
    /// Робота з кошиком, що зберігається в ISession у вигляді JSON.
    /// Працює без авторизації.
    /// </summary>
    public static class CartSession
    {
        private const string Key = "TechStoreCart";

        public static List<CartItem> Get(ISession session)
        {
            var json = session.GetString(Key);
            if (string.IsNullOrEmpty(json)) return new List<CartItem>();

            try
            {
                return JsonSerializer.Deserialize<List<CartItem>>(json) ?? new List<CartItem>();
            }
            catch (JsonException)
            {
                return new List<CartItem>();
            }
        }

        public static void Save(ISession session, List<CartItem> cart)
        {
            session.SetString(Key, JsonSerializer.Serialize(cart));
        }

        /// <summary>Додає товар у кошик (якщо вже є — збільшує кількість).</summary>
        public static void Add(ISession session, Product product, int quantity = 1)
        {
            var cart = Get(session);
            var existing = cart.FirstOrDefault(c => c.ProductId == product.Id);

            if (existing != null)
            {
                existing.Quantity += quantity;
            }
            else
            {
                cart.Add(new CartItem
                {
                    ProductId = product.Id,
                    Name = product.Name,
                    Category = product.Category,
                    Price = product.Price,
                    Quantity = quantity
                });
            }

            Save(session, cart);
        }

        public static void Remove(ISession session, int productId)
        {
            var cart = Get(session);
            cart.RemoveAll(c => c.ProductId == productId);
            Save(session, cart);
        }

        /// <summary>Встановлює кількість; якщо quantity &lt;= 0 — видаляє позицію.</summary>
        public static void SetQuantity(ISession session, int productId, int quantity)
        {
            var cart = Get(session);
            var item = cart.FirstOrDefault(c => c.ProductId == productId);
            if (item == null) return;

            if (quantity <= 0) cart.Remove(item);
            else item.Quantity = quantity;

            Save(session, cart);
        }

        public static void Clear(ISession session)
        {
            session.Remove(Key);
        }

        /// <summary>Загальна кількість одиниць товарів у кошику.</summary>
        public static int Count(ISession session) => Get(session).Sum(c => c.Quantity);

        public static decimal Total(ISession session) => Get(session).Sum(c => c.Total);
    }
}