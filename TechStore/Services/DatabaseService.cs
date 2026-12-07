using System.Data.Common;
using System.Text;
using MySqlConnector;
using TechStore.Models;

namespace TechStore.Services
{
    /// <summary>
    /// Єдиний сервіс доступу до MySQL. Лише чисті параметризовані SQL-запити (без Entity Framework).
    /// </summary>
    public class DatabaseService
    {
        private readonly string _connectionString;

        // Socket береться у зворотні лапки, бо це ключове слово MySQL
        private const string ProductColumns =
            "Id, Name, Category, Price, `Socket`, RamType, PowerW, PsuWattage, IsGaming, ImageUrl";

        public DatabaseService(IConfiguration configuration)
        {
            _connectionString = configuration.GetConnectionString("DefaultConnection")
                ?? throw new InvalidOperationException(
                    "У appsettings.json не знайдено рядок підключення 'DefaultConnection'.");
        }

        private async Task<MySqlConnection> OpenConnectionAsync()
        {
            var connection = new MySqlConnection(_connectionString);
            await connection.OpenAsync();
            return connection;
        }

        // =====================================================
        //  ТОВАРИ
        // =====================================================

        /// <summary>Повертає товари; за потреби фільтрує за категорією та/або типом (ігровий/офісний).</summary>
        public async Task<List<Product>> GetProductsAsync(string? category = null, bool? isGaming = null)
        {
            var sql = new StringBuilder($"SELECT {ProductColumns} FROM Products");
            var conditions = new List<string>();

            if (!string.IsNullOrWhiteSpace(category)) conditions.Add("Category = @category");
            if (isGaming.HasValue) conditions.Add("IsGaming = @isGaming");

            if (conditions.Count > 0)
                sql.Append(" WHERE ").Append(string.Join(" AND ", conditions));

            sql.Append(" ORDER BY Id");

            await using var connection = await OpenConnectionAsync();
            await using var command = new MySqlCommand(sql.ToString(), connection);

            if (!string.IsNullOrWhiteSpace(category))
                command.Parameters.AddWithValue("@category", category);
            if (isGaming.HasValue)
                command.Parameters.AddWithValue("@isGaming", isGaming.Value);

            var products = new List<Product>();
            await using var reader = await command.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                products.Add(ReadProduct(reader));
            }

            return products;
        }

        /// <summary>Повертає товар за ID або null, якщо не знайдено.</summary>
        public async Task<Product?> GetProductByIdAsync(int id)
        {
            var sql = $"SELECT {ProductColumns} FROM Products WHERE Id = @id";

            await using var connection = await OpenConnectionAsync();
            await using var command = new MySqlCommand(sql, connection);
            command.Parameters.AddWithValue("@id", id);

            await using var reader = await command.ExecuteReaderAsync();
            if (await reader.ReadAsync())
            {
                return ReadProduct(reader);
            }

            return null;
        }

        /// <summary>Додає новий товар (INSERT). Повертає Id створеного запису.</summary>
        public async Task<int> AddProductAsync(Product product)
        {
            const string sql = @"
                INSERT INTO Products (Name, Category, Price, `Socket`, RamType, PowerW, PsuWattage, IsGaming, ImageUrl)
                VALUES (@name, @category, @price, @socket, @ramType, @powerW, @psuWattage, @isGaming, @imageUrl)";

            await using var connection = await OpenConnectionAsync();
            await using var command = new MySqlCommand(sql, connection);
            AddProductParameters(command, product);

            await command.ExecuteNonQueryAsync();
            return (int)command.LastInsertedId;
        }

        /// <summary>Редагує товар (UPDATE). Повертає true, якщо запис знайдено.</summary>
        public async Task<bool> UpdateProductAsync(Product product)
        {
            const string sql = @"
                UPDATE Products
                SET Name = @name,
                    Category = @category,
                    Price = @price,
                    `Socket` = @socket,
                    RamType = @ramType,
                    PowerW = @powerW,
                    PsuWattage = @psuWattage,
                    IsGaming = @isGaming,
                    ImageUrl = @imageUrl
                WHERE Id = @id";

            await using var connection = await OpenConnectionAsync();
            await using var command = new MySqlCommand(sql, connection);
            AddProductParameters(command, product);
            command.Parameters.AddWithValue("@id", product.Id);

            var affected = await command.ExecuteNonQueryAsync();
            return affected > 0;
        }

        /// <summary>Видаляє товар (DELETE). Повертає true, якщо запис було видалено.</summary>
        public async Task<bool> DeleteProductAsync(int id)
        {
            const string sql = "DELETE FROM Products WHERE Id = @id";

            await using var connection = await OpenConnectionAsync();
            await using var command = new MySqlCommand(sql, connection);
            command.Parameters.AddWithValue("@id", id);

            var affected = await command.ExecuteNonQueryAsync();
            return affected > 0;
        }

        // =====================================================
        //  ЗАМОВЛЕННЯ
        // =====================================================

        /// <summary>
        /// Зберігає замовлення в Orders та OrderItems в одній транзакції.
        /// Повертає номер створеного замовлення.
        /// </summary>
        public async Task<int> CreateOrderAsync(string customerName, string phone, string address, List<CartItem> items)
        {
            if (items == null || items.Count == 0)
                throw new InvalidOperationException("Кошик порожній — немає що оформлювати.");

            var total = items.Sum(i => i.Price * i.Quantity);

            await using var connection = await OpenConnectionAsync();
            await using var transaction = await connection.BeginTransactionAsync();

            int orderId;

            const string orderSql = @"
                INSERT INTO Orders (CustomerName, Phone, Address, TotalAmount, CreatedAt)
                VALUES (@customerName, @phone, @address, @total, @createdAt)";

            await using (var orderCommand = new MySqlCommand(orderSql, connection, transaction))
            {
                orderCommand.Parameters.AddWithValue("@customerName", customerName.Trim());
                orderCommand.Parameters.AddWithValue("@phone", phone.Trim());
                orderCommand.Parameters.AddWithValue("@address", address.Trim());
                orderCommand.Parameters.AddWithValue("@total", total);
                orderCommand.Parameters.AddWithValue("@createdAt", DateTime.Now);

                await orderCommand.ExecuteNonQueryAsync();
                orderId = (int)orderCommand.LastInsertedId;
            }

            // Підзапит для ProductId дає NULL, якщо товар уже видалили з каталогу —
            // тоді замовлення все одно збережеться без помилки зовнішнього ключа.
            const string itemSql = @"
                INSERT INTO OrderItems (OrderId, ProductId, ProductName, Price, Quantity)
                VALUES (@orderId, (SELECT Id FROM Products WHERE Id = @productId), @productName, @price, @quantity)";

            foreach (var item in items)
            {
                await using var itemCommand = new MySqlCommand(itemSql, connection, transaction);
                itemCommand.Parameters.AddWithValue("@orderId", orderId);
                itemCommand.Parameters.AddWithValue("@productId", item.ProductId);
                itemCommand.Parameters.AddWithValue("@productName", item.Name);
                itemCommand.Parameters.AddWithValue("@price", item.Price);
                itemCommand.Parameters.AddWithValue("@quantity", item.Quantity);

                await itemCommand.ExecuteNonQueryAsync();
            }

            await transaction.CommitAsync();
            return orderId;
        }

        /// <summary>Повертає останні замовлення разом зі списками куплених товарів (для адмін-панелі).</summary>
        public async Task<List<Order>> GetRecentOrdersAsync(int limit = 20)
        {
            var orders = new List<Order>();

            await using var connection = await OpenConnectionAsync();

            // 1) Замовлення
            const string ordersSql = @"
                SELECT Id, CustomerName, Phone, Address, TotalAmount, CreatedAt
                FROM Orders
                ORDER BY CreatedAt DESC, Id DESC
                LIMIT @limit";

            await using (var ordersCommand = new MySqlCommand(ordersSql, connection))
            {
                ordersCommand.Parameters.AddWithValue("@limit", limit);

                await using var reader = await ordersCommand.ExecuteReaderAsync();
                while (await reader.ReadAsync())
                {
                    orders.Add(new Order
                    {
                        Id = reader.GetInt32(reader.GetOrdinal("Id")),
                        CustomerName = reader.GetString(reader.GetOrdinal("CustomerName")),
                        Phone = reader.GetString(reader.GetOrdinal("Phone")),
                        Address = reader.GetString(reader.GetOrdinal("Address")),
                        TotalAmount = reader.GetDecimal(reader.GetOrdinal("TotalAmount")),
                        CreatedAt = reader.GetDateTime(reader.GetOrdinal("CreatedAt"))
                    });
                }
            }

            if (orders.Count == 0) return orders;

            // 2) Позиції цих замовлень одним запитом
            var idParameters = orders.Select((_, index) => $"@id{index}").ToList();
            var itemsSql = $@"
                SELECT Id, OrderId, ProductId, ProductName, Price, Quantity
                FROM OrderItems
                WHERE OrderId IN ({string.Join(", ", idParameters)})
                ORDER BY Id";

            await using (var itemsCommand = new MySqlCommand(itemsSql, connection))
            {
                for (int i = 0; i < orders.Count; i++)
                {
                    itemsCommand.Parameters.AddWithValue($"@id{i}", orders[i].Id);
                }

                var ordersById = orders.ToDictionary(o => o.Id);

                await using var reader = await itemsCommand.ExecuteReaderAsync();
                while (await reader.ReadAsync())
                {
                    var productIdOrdinal = reader.GetOrdinal("ProductId");

                    var item = new OrderItem
                    {
                        Id = reader.GetInt32(reader.GetOrdinal("Id")),
                        OrderId = reader.GetInt32(reader.GetOrdinal("OrderId")),
                        ProductId = reader.IsDBNull(productIdOrdinal) ? null : reader.GetInt32(productIdOrdinal),
                        ProductName = reader.GetString(reader.GetOrdinal("ProductName")),
                        Price = reader.GetDecimal(reader.GetOrdinal("Price")),
                        Quantity = reader.GetInt32(reader.GetOrdinal("Quantity"))
                    };

                    if (ordersById.TryGetValue(item.OrderId, out var order))
                    {
                        order.Items.Add(item);
                    }
                }
            }

            return orders;
        }

        // =====================================================
        //  ДОПОМІЖНІ МЕТОДИ
        // =====================================================

        private static Product ReadProduct(DbDataReader reader)
        {
            return new Product
            {
                Id = reader.GetInt32(reader.GetOrdinal("Id")),
                Name = reader.GetString(reader.GetOrdinal("Name")),
                Category = reader.GetString(reader.GetOrdinal("Category")),
                Price = reader.GetDecimal(reader.GetOrdinal("Price")),
                Socket = GetNullableString(reader, "Socket"),
                RamType = GetNullableString(reader, "RamType"),
                PowerW = reader.GetInt32(reader.GetOrdinal("PowerW")),
                PsuWattage = reader.GetInt32(reader.GetOrdinal("PsuWattage")),
                IsGaming = reader.GetBoolean(reader.GetOrdinal("IsGaming")),
                ImageUrl = GetNullableString(reader, "ImageUrl") ?? "/images/default.png"
            };
        }

        private static string? GetNullableString(DbDataReader reader, string column)
        {
            var ordinal = reader.GetOrdinal(column);
            return reader.IsDBNull(ordinal) ? null : reader.GetString(ordinal);
        }

        private static void AddProductParameters(MySqlCommand command, Product product)
        {
            command.Parameters.AddWithValue("@name", product.Name.Trim());
            command.Parameters.AddWithValue("@category", product.Category);
            command.Parameters.AddWithValue("@price", product.Price);
            command.Parameters.AddWithValue("@socket", NullIfEmpty(product.Socket));
            command.Parameters.AddWithValue("@ramType", NullIfEmpty(product.RamType));
            command.Parameters.AddWithValue("@powerW", product.PowerW);
            command.Parameters.AddWithValue("@psuWattage", product.PsuWattage);
            command.Parameters.AddWithValue("@isGaming", product.IsGaming);
            command.Parameters.AddWithValue("@imageUrl",
                string.IsNullOrWhiteSpace(product.ImageUrl) ? "/images/default.png" : product.ImageUrl.Trim());
        }

        /// <summary>Порожні рядки зберігаємо в БД як NULL.</summary>
        private static object NullIfEmpty(string? value) =>
            string.IsNullOrWhiteSpace(value) ? DBNull.Value : value.Trim();
    }
}