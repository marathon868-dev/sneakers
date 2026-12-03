using System.Globalization;
using CsvHelper;
using CsvHelper.Configuration;
using Microsoft.EntityFrameworkCore;
using SneakerStore.Data;
using SneakerStore.Models.Entities;

namespace SneakerStore.Data;

public class DataSeeder
{
    private readonly AppDbContext _db;
    private readonly IWebHostEnvironment _environment;
    private readonly ILogger<DataSeeder> _logger;

    public DataSeeder(AppDbContext db, IWebHostEnvironment environment, ILogger<DataSeeder> logger)
    {
        _db = db;
        _environment = environment;
        _logger = logger;
    }

    public async Task SeedAsync(CancellationToken cancellationToken = default)
    {
        await _db.Database.EnsureCreatedAsync(cancellationToken);

        if (await _db.Products.AnyAsync(cancellationToken))
        {
            _logger.LogInformation("База данных уже содержит товары — импорт пропущен.");
            return;
        }

        var importDirectory = Path.Combine(_environment.ContentRootPath, "Data", "Import");
        if (!Directory.Exists(importDirectory))
        {
            _logger.LogWarning("Каталог импорта не найден: {Directory}", importDirectory);
            return;
        }

        var config = new CsvConfiguration(CultureInfo.InvariantCulture)
        {
            PrepareHeaderForMatch = args => args.Header.Trim(),
            TrimOptions = TrimOptions.Trim,
            MissingFieldFound = null
        };

        List<T> Read<T>(string fileName)
        {
            var path = Path.Combine(importDirectory, fileName);
            if (!File.Exists(path))
            {
                throw new FileNotFoundException($"Не найден файл импорта: {path}");
            }

            using var reader = new StreamReader(path);
            using var csv = new CsvReader(reader, config);
            return csv.GetRecords<T>().ToList();
        }

        await using var transaction = await _db.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            var roleNames = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["Admin"] = "Администратор",
                ["Manager"] = "Менеджер",
                ["Customer"] = "Покупатель"
            };

            var roles = new Dictionary<string, Role>(StringComparer.OrdinalIgnoreCase);
            foreach (var (code, name) in roleNames)
            {
                var role = new Role { Code = code, Name = name };
                roles[code] = role;
                _db.Roles.Add(role);
            }

            var statusNames = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["New"] = "Новый",
                ["Processing"] = "В сборке",
                ["Shipped"] = "Отправлен",
                ["Delivered"] = "Доставлен",
                ["Cancelled"] = "Отменён"
            };

            var statuses = new Dictionary<string, OrderStatus>(StringComparer.OrdinalIgnoreCase);
            foreach (var (code, name) in statusNames)
            {
                var status = new OrderStatus { Code = code, Name = name };
                statuses[code] = status;
                _db.OrderStatuses.Add(status);
            }

            var categories = Read<CategoryRecord>("categories.csv")
                .Select(x => new Category { Name = x.Name, Slug = x.Slug })
                .ToList();
            _db.Categories.AddRange(categories);

            var brands = Read<BrandRecord>("brands.csv")
                .Select(x => new Brand { Name = x.Name })
                .ToList();
            _db.Brands.AddRange(brands);

            var users = Read<UserRecord>("users.csv")
                .Select(x => new User
                {
                    Login = x.Login.Trim().ToLowerInvariant(),
                    FullName = x.FullName,
                    Role = roles[x.RoleCode],
                    CreatedAt = DateTime.UtcNow.AddMonths(-6)
                })
                .ToList();
            _db.Users.AddRange(users);

            var categoryBySlug = categories.ToDictionary(x => x.Slug, StringComparer.OrdinalIgnoreCase);
            var brandByName = brands.ToDictionary(x => x.Name, StringComparer.OrdinalIgnoreCase);
            var products = new List<Product>();

            foreach (var record in Read<ProductRecord>("products.csv"))
            {
                if (!categoryBySlug.TryGetValue(record.CategorySlug, out var category))
                {
                    _logger.LogWarning("Категория {Slug} не найдена для товара {Product}", record.CategorySlug, record.Name);
                    continue;
                }

                if (!brandByName.TryGetValue(record.Brand, out var brand))
                {
                    _logger.LogWarning("Бренд {Brand} не найден для товара {Product}", record.Brand, record.Name);
                    continue;
                }

                products.Add(new Product
                {
                    Name = record.Name,
                    Slug = record.Slug,
                    Description = record.Description,
                    Category = category,
                    Brand = brand,
                    Price = record.Price,
                    Rating = record.Rating,
                    ReviewCount = record.ReviewCount,
                    ImageUrl = record.ImageUrl,
                    IsActive = true,
                    CreatedAt = DateTime.UtcNow.AddDays(-Math.Max(0, record.CreatedDaysAgo))
                });
            }

            _db.Products.AddRange(products);
            var productBySlug = products.ToDictionary(x => x.Slug, StringComparer.OrdinalIgnoreCase);

            var variants = new List<ProductVariant>();
            foreach (var record in Read<VariantRecord>("variants.csv"))
            {
                if (!productBySlug.TryGetValue(record.ProductSlug, out var product))
                {
                    _logger.LogWarning("Товар {Slug} не найден для варианта размера {Size}", record.ProductSlug, record.Size);
                    continue;
                }

                variants.Add(new ProductVariant
                {
                    Product = product,
                    Size = record.Size,
                    Stock = Math.Max(0, record.Stock),
                    Sku = $"SL-{product.Slug.ToUpperInvariant()}-{record.Size}"
                });
            }

            _db.ProductVariants.AddRange(variants);
            var variantByKey = variants.ToDictionary(x => (x.Product.Slug, x.Size));

            var orders = Read<OrderRecord>("orders.csv");
            var orderItems = Read<OrderItemRecord>("order_items.csv");
            var usersByLogin = users.ToDictionary(x => x.Login, StringComparer.OrdinalIgnoreCase);
            var now = DateTime.UtcNow;

            foreach (var record in orders)
            {
                if (!usersByLogin.TryGetValue(record.UserLogin, out var user))
                {
                    _logger.LogWarning("Пользователь {Login} не найден для заказа {Order}", record.UserLogin, record.OrderNumber);
                    continue;
                }

                if (!statuses.TryGetValue(record.StatusCode, out var status))
                {
                    _logger.LogWarning("Статус {Status} не найден для заказа {Order}", record.StatusCode, record.OrderNumber);
                    continue;
                }

                var monthStart = new DateTime(now.Year, now.Month, 1, 10, 0, 0, DateTimeKind.Utc)
                    .AddMonths(record.MonthOffset);
                var createdAt = monthStart.AddDays(Math.Max(0, record.Day - 1)).AddHours(2);
                if (createdAt > now)
                {
                    createdAt = now.AddMinutes(-30);
                }

                var order = new Order
                {
                    OrderNumber = record.OrderNumber,
                    User = user,
                    Status = status,
                    CreatedAt = createdAt,
                    Address = record.Address,
                    Phone = record.Phone,
                    StockApplied = record.StockApplied
                };

                foreach (var itemRecord in orderItems.Where(x => string.Equals(x.OrderNumber, record.OrderNumber, StringComparison.OrdinalIgnoreCase)))
                {
                    if (!productBySlug.TryGetValue(itemRecord.ProductSlug, out var product) ||
                        !variantByKey.TryGetValue((product.Slug, itemRecord.Size), out var variant))
                    {
                        _logger.LogWarning("Не найдена позиция {Product}/{Size} для заказа {Order}",
                            itemRecord.ProductSlug, itemRecord.Size, record.OrderNumber);
                        continue;
                    }

                    var quantity = Math.Max(1, itemRecord.Quantity);
                    order.Items.Add(new OrderItem
                    {
                        Product = product,
                        Variant = variant,
                        Quantity = quantity,
                        UnitPrice = product.Price
                    });
                }

                order.TotalAmount = order.Items.Sum(x => x.Quantity * x.UnitPrice);
                _db.Orders.Add(order);
            }

            await _db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            _logger.LogInformation("Импорт завершён: {Products} товаров, {Variants} размеров, {Orders} заказов.",
                products.Count, variants.Count, orders.Count);
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }
    }

    private sealed class CategoryRecord
    {
        public string Name { get; set; } = string.Empty;
        public string Slug { get; set; } = string.Empty;
    }

    private sealed class BrandRecord
    {
        public string Name { get; set; } = string.Empty;
    }

    private sealed class UserRecord
    {
        public string Login { get; set; } = string.Empty;
        public string FullName { get; set; } = string.Empty;
        public string RoleCode { get; set; } = string.Empty;
    }

    private sealed class ProductRecord
    {
        public string Name { get; set; } = string.Empty;
        public string Slug { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public string CategorySlug { get; set; } = string.Empty;
        public string Brand { get; set; } = string.Empty;
        public decimal Price { get; set; }
        public decimal Rating { get; set; }
        public int ReviewCount { get; set; }
        public string ImageUrl { get; set; } = string.Empty;
        public int CreatedDaysAgo { get; set; }
    }

    private sealed class VariantRecord
    {
        public string ProductSlug { get; set; } = string.Empty;
        public int Size { get; set; }
        public int Stock { get; set; }
    }

    private sealed class OrderRecord
    {
        public string OrderNumber { get; set; } = string.Empty;
        public string UserLogin { get; set; } = string.Empty;
        public string StatusCode { get; set; } = string.Empty;
        public int MonthOffset { get; set; }
        public int Day { get; set; }
        public string Address { get; set; } = string.Empty;
        public string Phone { get; set; } = string.Empty;
        public bool StockApplied { get; set; }
    }

    private sealed class OrderItemRecord
    {
        public string OrderNumber { get; set; } = string.Empty;
        public string ProductSlug { get; set; } = string.Empty;
        public int Size { get; set; }
        public int Quantity { get; set; }
    }
}