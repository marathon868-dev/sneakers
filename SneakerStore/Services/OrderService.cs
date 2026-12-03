using Microsoft.EntityFrameworkCore;
using SneakerStore.Data;
using SneakerStore.Models.Entities;

namespace SneakerStore.Services;

public class OrderValidationException : Exception
{
    public OrderValidationException(string message) : base(message)
    {
    }
}

public record StockRecalculationResult(int OrdersApplied, int OrdersSkipped, int UnitsApplied);

public class OrderService
{
    private readonly AppDbContext _db;
    private readonly PricingService _pricing;
    private readonly ILogger<OrderService> _logger;

    public OrderService(AppDbContext db, PricingService pricing, ILogger<OrderService> logger)
    {
        _db = db;
        _pricing = pricing;
        _logger = logger;
    }

    public async Task<Order> CreateOrderAsync(
        int userId,
        IReadOnlyCollection<CartItem> cartItems,
        string phone,
        string address,
        CancellationToken cancellationToken = default)
    {
        if (cartItems.Count == 0)
        {
            throw new OrderValidationException("Корзина пуста.");
        }

        await using var transaction = await _db.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            var status = await GetStatusAsync("New", cancellationToken);
            var order = await BuildOrderAsync(
                userId,
                status,
                phone,
                address,
                cartItems.Select(x => (x.VariantId, x.Quantity)).ToList(),
                applyStock: true,
                cancellationToken);

            _db.Orders.Add(order);
            await _db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return order;
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }
    }

    public async Task<Order> CreateAdminOrderAsync(
        int userId,
        int statusId,
        string phone,
        string address,
        IReadOnlyCollection<(int VariantId, int Quantity)> items,
        CancellationToken cancellationToken = default)
    {
        if (items.Count == 0)
        {
            throw new OrderValidationException("Добавьте хотя бы одну позицию в заказ.");
        }

        await using var transaction = await _db.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            var status = await _db.OrderStatuses.FirstOrDefaultAsync(x => x.Id == statusId, cancellationToken)
                ?? throw new OrderValidationException("Статус заказа не найден.");

            var userExists = await _db.Users.AnyAsync(x => x.Id == userId, cancellationToken);
            if (!userExists)
            {
                throw new OrderValidationException("Покупатель не найден.");
            }

            var applyStock = !string.Equals(status.Code, "Cancelled", StringComparison.OrdinalIgnoreCase);
            var normalized = items
                .Where(x => x.Quantity > 0)
                .GroupBy(x => x.VariantId)
                .Select(x => (VariantId: x.Key, Quantity: x.Sum(y => y.Quantity)))
                .ToList();

            var order = await BuildOrderAsync(
                userId,
                status,
                phone,
                address,
                normalized,
                applyStock,
                cancellationToken);

            _db.Orders.Add(order);
            await _db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return order;
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }
    }

    public async Task<Order> UpdateOrderAsync(
        int orderId,
        int statusId,
        string phone,
        string address,
        CancellationToken cancellationToken = default)
    {
        await using var transaction = await _db.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            var order = await _db.Orders
                .Include(x => x.Status)
                .Include(x => x.Items)
                .ThenInclude(x => x.Variant)
                .FirstOrDefaultAsync(x => x.Id == orderId, cancellationToken)
                ?? throw new OrderValidationException("Заказ не найден.");

            var newStatus = await _db.OrderStatuses.FirstOrDefaultAsync(x => x.Id == statusId, cancellationToken)
                ?? throw new OrderValidationException("Статус заказа не найден.");

            var wasCancelled = string.Equals(order.Status.Code, "Cancelled", StringComparison.OrdinalIgnoreCase);
            var becomesCancelled = string.Equals(newStatus.Code, "Cancelled", StringComparison.OrdinalIgnoreCase);

            if (!wasCancelled && becomesCancelled && order.StockApplied)
            {
                foreach (var item in order.Items)
                {
                    item.Variant.Stock += item.Quantity;
                }

                order.StockApplied = false;
            }
            else if (wasCancelled && !becomesCancelled && !order.StockApplied)
            {
                foreach (var item in order.Items)
                {
                    if (item.Variant.Stock < item.Quantity)
                    {
                        throw new OrderValidationException(
                            $"Недостаточно остатка по артикулу {item.Variant.Sku}. Верните заказ в отмену или пополните остаток.");
                    }
                }

                foreach (var item in order.Items)
                {
                    item.Variant.Stock -= item.Quantity;
                }

                order.StockApplied = true;
            }

            order.Status = newStatus;
            order.Phone = phone.Trim();
            order.Address = address.Trim();

            await _db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return order;
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }
    }

    public async Task<StockRecalculationResult> ApplyPendingStockAsync(CancellationToken cancellationToken = default)
    {
        await using var transaction = await _db.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            var orders = await _db.Orders
                .Include(x => x.Status)
                .Include(x => x.Items)
                .ThenInclude(x => x.Variant)
                .Where(x => !x.StockApplied)
                .ToListAsync(cancellationToken);

            var applied = 0;
            var skipped = 0;
            var units = 0;

            foreach (var order in orders)
            {
                if (string.Equals(order.Status.Code, "Cancelled", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                if (order.Items.Any(x => x.Variant.Stock < x.Quantity))
                {
                    skipped++;
                    continue;
                }

                foreach (var item in order.Items)
                {
                    item.Variant.Stock -= item.Quantity;
                    units += item.Quantity;
                }

                order.StockApplied = true;
                applied++;
            }

            await _db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);

            _logger.LogInformation("Пересчёт остатков: применено заказов {Applied}, пропущено {Skipped}, списано единиц {Units}.",
                applied, skipped, units);

            return new StockRecalculationResult(applied, skipped, units);
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }
    }

    private async Task<Order> BuildOrderAsync(
        int userId,
        OrderStatus status,
        string phone,
        string address,
        IReadOnlyCollection<(int VariantId, int Quantity)> items,
        bool applyStock,
        CancellationToken cancellationToken)
    {
        var variantIds = items.Select(x => x.VariantId).Distinct().ToList();
        var variants = await _db.ProductVariants
            .Include(x => x.Product)
            .Where(x => variantIds.Contains(x.Id))
            .ToListAsync(cancellationToken);

        if (variants.Count != variantIds.Count)
        {
            throw new OrderValidationException("Один из товаров больше недоступен.");
        }

        var orderedLastMonth = await _pricing.GetOrderedLastMonthProductIdsAsync(cancellationToken);
        var order = new Order
        {
            OrderNumber = await GenerateOrderNumberAsync(cancellationToken),
            UserId = userId,
            Status = status,
            CreatedAt = DateTime.UtcNow,
            Phone = phone.Trim(),
            Address = address.Trim(),
            StockApplied = false
        };

        foreach (var (variantId, quantity) in items)
        {
            if (quantity <= 0)
            {
                throw new OrderValidationException("Количество товара должно быть больше нуля.");
            }

            var variant = variants.First(x => x.Id == variantId);
            if (variant.Stock < quantity)
            {
                throw new OrderValidationException(
                    $"«{variant.Product.Name}», размер {variant.Size}: в наличии только {variant.Stock} шт.");
            }

            var pricing = _pricing.Calculate(variant.Product, orderedLastMonth.Contains(variant.ProductId));
            order.Items.Add(new OrderItem
            {
                ProductId = variant.ProductId,
                VariantId = variant.Id,
                Quantity = quantity,
                UnitPrice = pricing.Price
            });

            if (applyStock)
            {
                variant.Stock -= quantity;
                order.StockApplied = true;
            }
        }

        order.TotalAmount = order.Items.Sum(x => x.Quantity * x.UnitPrice);
        return order;
    }

    private async Task<OrderStatus> GetStatusAsync(string code, CancellationToken cancellationToken)
    {
        return await _db.OrderStatuses.FirstOrDefaultAsync(x => x.Code == code, cancellationToken)
            ?? throw new OrderValidationException("Справочник статусов заказов не заполнен.");
    }

    private async Task<string> GenerateOrderNumberAsync(CancellationToken cancellationToken)
    {
        var year = DateTime.UtcNow.Year;
        var maxId = await _db.Orders.MaxAsync(x => (int?)x.Id, cancellationToken) ?? 0;
        return $"SN-{year}-{maxId + 1001}";
    }
}
