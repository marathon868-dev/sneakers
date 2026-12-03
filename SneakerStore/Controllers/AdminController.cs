using System.Globalization;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SneakerStore.Data;
using SneakerStore.Models.Entities;
using SneakerStore.Services;
using SneakerStore.ViewModels;

namespace SneakerStore.Controllers;

[Authorize(Roles = "Admin,Manager")]
[Route("admin")]
public class AdminController : Controller
{
    private readonly AppDbContext _db;
    private readonly OrderService _orders;
    private readonly ILogger<AdminController> _logger;

    public AdminController(AppDbContext db, OrderService orders, ILogger<AdminController> logger)
    {
        _db = db;
        _orders = orders;
        _logger = logger;
    }

    [HttpGet("")]
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        try
        {
            var orders = await _db.Orders
                .AsNoTracking()
                .Include(x => x.User)
                .Include(x => x.Status)
                .Include(x => x.Items)
                .OrderByDescending(x => x.CreatedAt)
                .ToListAsync(cancellationToken);

            var products = await _db.Products
                .AsNoTracking()
                .Include(x => x.Category)
                .Include(x => x.Brand)
                .Include(x => x.Variants)
                .Where(x => x.IsActive)
                .ToListAsync(cancellationToken);

            var pending = await _db.Orders
                .AsNoTracking()
                .CountAsync(x => !x.StockApplied && x.Status.Code != "Cancelled", cancellationToken);

            return View(new AdminDashboardViewModel
            {
                OrdersCount = orders.Count,
                Revenue = orders
                    .Where(x => !string.Equals(x.Status.Code, "Cancelled", StringComparison.OrdinalIgnoreCase))
                    .Sum(x => x.TotalAmount),
                ProductsCount = products.Count,
                LowStockCount = products.Count(x => x.Variants.Sum(v => v.Stock) <= 3),
                PendingStockOrders = pending,
                RecentOrders = orders.Take(6).Select(MapSummary).ToList(),
                LowStockProducts = products
                    .Where(x => x.Variants.Sum(v => v.Stock) <= 3)
                    .OrderBy(x => x.Variants.Sum(v => v.Stock))
                    .Take(6)
                    .Select(MapStock)
                    .ToList()
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Ошибка загрузки панели администратора.");
            TempData["Error"] = "Не удалось загрузить панель управления.";
            return View(new AdminDashboardViewModel());
        }
    }

    [HttpGet("orders")]
    public async Task<IActionResult> Orders(string? q, string? status, CancellationToken cancellationToken)
    {
        try
        {
            var query = _db.Orders
                .AsNoTracking()
                .Include(x => x.User)
                .Include(x => x.Status)
                .Include(x => x.Items)
                .AsQueryable();

            if (!string.IsNullOrWhiteSpace(status))
            {
                query = query.Where(x => x.Status.Code == status);
            }

            var orders = await query
                .OrderByDescending(x => x.CreatedAt)
                .ToListAsync(cancellationToken);

            if (!string.IsNullOrWhiteSpace(q))
            {
                var term = q.Trim();
                orders = orders.Where(x =>
                    x.OrderNumber.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                    x.User.FullName.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                    x.User.Login.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                    x.Phone.Contains(term, StringComparison.OrdinalIgnoreCase)).ToList();
            }

            return View(new AdminOrdersViewModel
            {
                Orders = orders.Select(MapSummary).ToList(),
                Statuses = await GetStatusOptionsAsync(cancellationToken),
                Search = q ?? string.Empty,
                Status = status ?? string.Empty
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Ошибка загрузки списка заказов.");
            TempData["Error"] = "Не удалось загрузить список заказов.";
            return View(new AdminOrdersViewModel());
        }
    }

    [HttpGet("orders/{id:int}")]
    public async Task<IActionResult> OrderDetails(int id, CancellationToken cancellationToken)
    {
        var order = await _db.Orders
            .AsNoTracking()
            .Include(x => x.User)
            .Include(x => x.Status)
            .Include(x => x.Items)
            .ThenInclude(x => x.Product)
            .Include(x => x.Items)
            .ThenInclude(x => x.Variant)
            .FirstOrDefaultAsync(x => x.Id == id, cancellationToken);

        if (order is null)
        {
            return NotFound();
        }

        return View(new AdminOrderPageViewModel
        {
            Id = order.Id,
            OrderNumber = order.OrderNumber,
            CreatedAt = order.CreatedAt,
            StatusCode = order.Status.Code,
            CustomerName = order.User.FullName,
            CustomerLogin = order.User.Login,
            Phone = order.Phone,
            Address = order.Address,
            TotalAmount = order.TotalAmount,
            StockApplied = order.StockApplied,
            Lines = order.Items.Select(x => new OrderLineViewModel
            {
                ProductName = x.Product.Name,
                ImageUrl = x.Product.ImageUrl,
                Size = x.Variant.Size,
                Quantity = x.Quantity,
                UnitPrice = x.UnitPrice
            }).ToList(),
            Statuses = await GetStatusOptionsAsync(cancellationToken),
            StatusId = order.StatusId,
            EditPhone = order.Phone,
            EditAddress = order.Address
        });
    }

    [HttpPost("orders/{id:int}")]
    public async Task<IActionResult> OrderDetails(
        int id,
        [FromForm] int statusId,
        [FromForm] string editPhone,
        [FromForm] string editAddress)
    {
        if (string.IsNullOrWhiteSpace(editPhone) ||
            !Regex.IsMatch(editPhone.Trim(), @"^[0-9+\-\s()]{10,20}$"))
        {
            TempData["Error"] = "Телефон должен содержать 10–20 символов: цифры, пробелы, скобки, «+» и «-».";
            return RedirectToAction(nameof(OrderDetails), new { id });
        }

        if (string.IsNullOrWhiteSpace(editAddress) || editAddress.Length > 300)
        {
            TempData["Error"] = "Укажите корректный адрес (до 300 символов).";
            return RedirectToAction(nameof(OrderDetails), new { id });
        }

        try
        {
            await _orders.UpdateOrderAsync(id, statusId, editPhone, editAddress);
            TempData["Toast"] = "Заказ обновлён.";
        }
        catch (OrderValidationException ex)
        {
            TempData["Error"] = ex.Message;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Ошибка обновления заказа {OrderId}.", id);
            TempData["Error"] = "Не удалось обновить заказ.";
        }

        return RedirectToAction(nameof(OrderDetails), new { id });
    }

    [HttpGet("orders/new")]
    public async Task<IActionResult> NewOrder(CancellationToken cancellationToken)
    {
        var model = new AdminOrderCreateViewModel
        {
            Items = new List<AdminOrderItemInput> { new() }
        };
        await PopulateOrderCreateOptionsAsync(model, cancellationToken);
        return View(model);
    }

    [HttpPost("orders/new")]
    public async Task<IActionResult> NewOrder(AdminOrderCreateViewModel model, CancellationToken cancellationToken)
    {
        model.Items = (model.Items ?? new List<AdminOrderItemInput>())
            .Where(x => x.VariantId.HasValue || x.Quantity > 0)
            .ToList();

        if (model.Items.Count == 0)
        {
            ModelState.AddModelError(nameof(model.Items), "Добавьте хотя бы одну позицию.");
        }

        if (!ModelState.IsValid)
        {
            await PopulateOrderCreateOptionsAsync(model, cancellationToken);
            return View(model);
        }

        try
        {
            var items = model.Items
                .Where(x => x.VariantId.HasValue && x.Quantity > 0)
                .Select(x => (VariantId: x.VariantId!.Value, Quantity: x.Quantity))
                .ToList();

            if (items.Count == 0)
            {
                ModelState.AddModelError(string.Empty, "Добавьте хотя бы одну позицию в заказ.");
                await PopulateOrderCreateOptionsAsync(model, cancellationToken);
                return View(model);
            }

            var order = await _orders.CreateAdminOrderAsync(
                model.UserId!.Value,
                model.StatusId!.Value,
                model.Phone,
                model.Address,
                items,
                cancellationToken);

            TempData["Toast"] = $"Заказ {order.OrderNumber} создан.";
            return RedirectToAction(nameof(OrderDetails), new { id = order.Id });
        }
        catch (OrderValidationException ex)
        {
            ModelState.AddModelError(string.Empty, ex.Message);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Ошибка создания заказа администратором.");
            ModelState.AddModelError(string.Empty, "Не удалось создать заказ.");
        }

        await PopulateOrderCreateOptionsAsync(model, cancellationToken);
        return View(model);
    }

    [HttpGet("products")]
    public async Task<IActionResult> Products(CancellationToken cancellationToken)
    {
        try
        {
            var products = await _db.Products
                .AsNoTracking()
                .Include(x => x.Category)
                .Include(x => x.Brand)
                .Include(x => x.Variants)
                .Where(x => x.IsActive)
                .OrderBy(x => x.Name)
                .ToListAsync(cancellationToken);

            var pending = await _db.Orders
                .AsNoTracking()
                .CountAsync(x => !x.StockApplied && x.Status.Code != "Cancelled", cancellationToken);

            var mapped = products.Select(MapStock).ToList();
            return View(new AdminStocksPageViewModel
            {
                Products = mapped,
                LowStockCount = mapped.Count(x => x.IsLowStock),
                OutOfStockCount = mapped.Count(x => x.IsOutOfStock),
                PendingStockOrders = pending
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Ошибка загрузки остатков.");
            TempData["Error"] = "Не удалось загрузить остатки товаров.";
            return View(new AdminStocksPageViewModel());
        }
    }

    [HttpPost("products/stocks")]
    public async Task<IActionResult> UpdateStocks(IFormCollection form, CancellationToken cancellationToken)
    {
        try
        {
            var variants = await _db.ProductVariants.ToListAsync(cancellationToken);
            var changed = 0;
            var errors = new List<string>();

            foreach (var variant in variants)
            {
                var key = $"stock_{variant.Id}";
                if (!form.TryGetValue(key, out var raw))
                {
                    continue;
                }

                if (!int.TryParse(raw.ToString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var stock) || stock < 0)
                {
                    errors.Add($"Размер {variant.Size}: остаток должен быть целым неотрицательным числом.");
                    continue;
                }

                if (variant.Stock != stock)
                {
                    variant.Stock = stock;
                    changed++;
                }
            }

            if (errors.Count > 0)
            {
                TempData["Error"] = string.Join(" ", errors.Take(3));
                return RedirectToAction(nameof(Products));
            }

            await _db.SaveChangesAsync(cancellationToken);
            TempData["Toast"] = changed > 0
                ? $"Остатки сохранены. Изменено позиций: {changed}."
                : "Изменений нет.";
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Ошибка сохранения остатков.");
            TempData["Error"] = "Не удалось сохранить остатки.";
        }

        return RedirectToAction(nameof(Products));
    }

    [HttpPost("products/recalculate")]
    public async Task<IActionResult> RecalculateStocks(CancellationToken cancellationToken)
    {
        try
        {
            var result = await _orders.ApplyPendingStockAsync(cancellationToken);
            TempData["Toast"] = result.OrdersApplied == 0 && result.OrdersSkipped == 0
                ? "Все заказы уже учтены — пересчёт не требуется."
                : $"Пересчёт выполнен: применено заказов {result.OrdersApplied}, списано {result.UnitsApplied} ед., пропущено {result.OrdersSkipped}.";
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Ошибка пересчёта остатков.");
            TempData["Error"] = "Не удалось пересчитать остатки.";
        }

        return RedirectToAction(nameof(Products));
    }

    private async Task<List<OrderStatusOptionViewModel>> GetStatusOptionsAsync(CancellationToken cancellationToken)
    {
        return await _db.OrderStatuses
            .AsNoTracking()
            .OrderBy(x => x.Id)
            .Select(x => new OrderStatusOptionViewModel { Id = x.Id, Code = x.Code, Name = x.Name })
            .ToListAsync(cancellationToken);
    }

    private async Task PopulateOrderCreateOptionsAsync(AdminOrderCreateViewModel model, CancellationToken cancellationToken)
    {
        var users = await _db.Users
            .AsNoTracking()
            .Include(x => x.Role)
            .OrderBy(x => x.FullName)
            .ToListAsync(cancellationToken);

        var variants = await _db.ProductVariants
            .AsNoTracking()
            .Include(x => x.Product)
            .ThenInclude(x => x.Brand)
            .Where(x => x.Product.IsActive)
            .OrderBy(x => x.Product.Name)
            .ThenBy(x => x.Size)
            .ToListAsync(cancellationToken);

        model.Users = users.Select(x => new UserOptionViewModel
        {
            Id = x.Id,
            FullName = x.FullName,
            Login = x.Login,
            RoleName = x.Role.Name
        }).ToList();

        model.Statuses = await GetStatusOptionsAsync(cancellationToken);
        model.Variants = variants.Select(x => new VariantOptionFullViewModel
        {
            Id = x.Id,
            ProductName = x.Product.Name,
            BrandName = x.Product.Brand.Name,
            Size = x.Size,
            Stock = x.Stock,
            Price = x.Product.Price
        }).ToList();

        if (model.Items.Count == 0)
        {
            model.Items.Add(new AdminOrderItemInput());
        }
    }

    private static OrderSummaryViewModel MapSummary(Order order)
    {
        return new OrderSummaryViewModel
        {
            Id = order.Id,
            OrderNumber = order.OrderNumber,
            CustomerName = order.User.FullName,
            CreatedAt = order.CreatedAt,
            StatusCode = order.Status.Code,
            StatusName = order.Status.Name,
            TotalAmount = order.TotalAmount,
            ItemsCount = order.Items.Sum(x => x.Quantity)
        };
    }

    private static ProductStockViewModel MapStock(Product product)
    {
        return new ProductStockViewModel
        {
            Id = product.Id,
            Name = product.Name,
            ImageUrl = product.ImageUrl,
            CategoryName = product.Category.Name,
            BrandName = product.Brand.Name,
            TotalStock = product.Variants.Sum(x => x.Stock),
            Variants = product.Variants
                .OrderBy(x => x.Size)
                .Select(x => new VariantStockViewModel { Id = x.Id, Size = x.Size, Stock = x.Stock })
                .ToList()
        };
    }
}
