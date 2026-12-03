using Microsoft.EntityFrameworkCore;
using SneakerStore.Data;
using SneakerStore.Models.Entities;

namespace SneakerStore.Services;

public record ProductPricing(decimal Price, decimal OldPrice, int DiscountPercent);

public class PricingService
{
    public const int PromoDiscountPercent = 25;

    private readonly AppDbContext _db;

    public PricingService(AppDbContext db)
    {
        _db = db;
    }

    public DateTime GetLastMonthStart(DateTime now)
    {
        return new DateTime(now.Year, now.Month, 1, 0, 0, 0, DateTimeKind.Utc).AddMonths(-1);
    }

    public async Task<HashSet<int>> GetOrderedLastMonthProductIdsAsync(CancellationToken cancellationToken = default)
    {
        var now = DateTime.UtcNow;
        var start = GetLastMonthStart(now);
        var end = start.AddMonths(1);

        var ids = await _db.OrderItems
            .AsNoTracking()
            .Where(x => x.Order.CreatedAt >= start && x.Order.CreatedAt < end)
            .Select(x => x.ProductId)
            .Distinct()
            .ToListAsync(cancellationToken);

        return ids.ToHashSet();
    }

    public ProductPricing Calculate(Product product, bool hadOrdersLastMonth)
    {
        if (hadOrdersLastMonth || PromoDiscountPercent <= 0)
        {
            return new ProductPricing(product.Price, product.Price, 0);
        }

        var discounted = Math.Round(
            product.Price * (100 - PromoDiscountPercent) / 100m,
            0,
            MidpointRounding.AwayFromZero);

        return new ProductPricing(discounted, product.Price, PromoDiscountPercent);
    }
}
