using Microsoft.EntityFrameworkCore;
using SneakerStore.Data;
using SneakerStore.Models.Entities;
using SneakerStore.ViewModels;

namespace SneakerStore.Services;

public class CatalogService
{
    private readonly AppDbContext _db;
    private readonly PricingService _pricing;

    public CatalogService(AppDbContext db, PricingService pricing)
    {
        _db = db;
        _pricing = pricing;
    }

    public async Task<CatalogPageViewModel> GetCatalogAsync(
        string? search,
        string? category,
        string? sort,
        CancellationToken cancellationToken = default)
    {
        var products = await _db.Products
            .AsNoTracking()
            .Include(x => x.Category)
            .Include(x => x.Brand)
            .Include(x => x.Variants)
            .Where(x => x.IsActive)
            .OrderByDescending(x => x.CreatedAt)
            .ToListAsync(cancellationToken);

        var orderedLastMonth = await _pricing.GetOrderedLastMonthProductIdsAsync(cancellationToken);
        var cards = products
            .Select(x => MapCard(x, orderedLastMonth.Contains(x.Id)))
            .ToList();

        var searchTerm = (search ?? string.Empty).Trim();
        var categorySlug = (category ?? string.Empty).Trim();
        var sortKey = string.IsNullOrWhiteSpace(sort) ? "popular" : sort.Trim();

        IEnumerable<ProductCardViewModel> filtered = cards;

        if (!string.IsNullOrEmpty(searchTerm))
        {
            filtered = filtered.Where(x =>
                x.Name.Contains(searchTerm, StringComparison.OrdinalIgnoreCase) ||
                x.BrandName.Contains(searchTerm, StringComparison.OrdinalIgnoreCase) ||
                x.CategoryName.Contains(searchTerm, StringComparison.OrdinalIgnoreCase));
        }

        if (!string.IsNullOrEmpty(categorySlug))
        {
            filtered = filtered.Where(x =>
                string.Equals(x.CategorySlug, categorySlug, StringComparison.OrdinalIgnoreCase));
        }

        filtered = sortKey switch
        {
            "price-asc" => filtered.OrderBy(x => x.Price),
            "price-desc" => filtered.OrderByDescending(x => x.Price),
            "rating" => filtered.OrderByDescending(x => x.Rating).ThenByDescending(x => x.ReviewCount),
            "discount" => filtered.OrderByDescending(x => x.DiscountPercent).ThenByDescending(x => x.ReviewCount),
            _ => filtered.OrderByDescending(x => x.ReviewCount).ThenByDescending(x => x.Rating)
        };

        var categories = await _db.Categories
            .AsNoTracking()
            .OrderBy(x => x.Name)
            .Select(x => new CategoryFilterViewModel
            {
                Name = x.Name,
                Slug = x.Slug,
                Count = x.Products.Count(p => p.IsActive)
            })
            .ToListAsync(cancellationToken);

        foreach (var item in categories)
        {
            item.IsActive = string.Equals(item.Slug, categorySlug, StringComparison.OrdinalIgnoreCase);
        }

        return new CatalogPageViewModel
        {
            Products = filtered.ToList(),
            Categories = categories,
            Search = searchTerm,
            Category = categorySlug,
            Sort = sortKey,
            TotalCount = cards.Count,
            DiscountCount = cards.Count(x => x.HasDiscount),
            LowStockCount = cards.Count(x => x.IsLowStock),
            HeroProduct = cards
                .Where(x => x.HasDiscount && !x.IsOutOfStock && x.CategorySlug != "kids")
                .OrderByDescending(x => x.ReviewCount)
                .ThenByDescending(x => x.Rating)
                .FirstOrDefault()
                ?? cards.FirstOrDefault(x => !x.IsOutOfStock)
                ?? cards.FirstOrDefault()
        };
    }

    public async Task<ProductDetailsViewModel?> GetProductDetailsAsync(int id, CancellationToken cancellationToken = default)
    {
        var product = await _db.Products
            .AsNoTracking()
            .Include(x => x.Category)
            .Include(x => x.Brand)
            .Include(x => x.Variants)
            .FirstOrDefaultAsync(x => x.Id == id && x.IsActive, cancellationToken);

        if (product is null)
        {
            return null;
        }

        var orderedLastMonth = await _pricing.GetOrderedLastMonthProductIdsAsync(cancellationToken);
        var card = MapCard(product, orderedLastMonth.Contains(product.Id));

        var relatedProducts = await _db.Products
            .AsNoTracking()
            .Include(x => x.Category)
            .Include(x => x.Brand)
            .Include(x => x.Variants)
            .Where(x => x.IsActive && x.Id != product.Id && x.CategoryId == product.CategoryId)
            .OrderByDescending(x => x.ReviewCount)
            .Take(5)
            .ToListAsync(cancellationToken);

        if (relatedProducts.Count < 4)
        {
            var extra = await _db.Products
                .AsNoTracking()
                .Include(x => x.Category)
                .Include(x => x.Brand)
                .Include(x => x.Variants)
                .Where(x => x.IsActive && x.Id != product.Id && x.CategoryId != product.CategoryId)
                .OrderByDescending(x => x.ReviewCount)
                .Take(5)
                .ToListAsync(cancellationToken);

            relatedProducts.AddRange(extra.Where(x => relatedProducts.All(r => r.Id != x.Id)));
        }

        return new ProductDetailsViewModel
        {
            Card = card,
            Description = product.Description,
            Variants = card.Variants,
            Related = relatedProducts
                .Take(4)
                .Select(x => MapCard(x, orderedLastMonth.Contains(x.Id)))
                .ToList()
        };
    }

    public async Task<List<ProductCardViewModel>> GetCardsByCategoryAsync(
        string categorySlug,
        int limit,
        CancellationToken cancellationToken = default)
    {
        var products = await _db.Products
            .AsNoTracking()
            .Include(x => x.Category)
            .Include(x => x.Brand)
            .Include(x => x.Variants)
            .Where(x => x.IsActive && x.Category.Slug == categorySlug)
            .OrderByDescending(x => x.ReviewCount)
            .Take(limit)
            .ToListAsync(cancellationToken);

        var orderedLastMonth = await _pricing.GetOrderedLastMonthProductIdsAsync(cancellationToken);
        return products.Select(x => MapCard(x, orderedLastMonth.Contains(x.Id))).ToList();
    }

    private ProductCardViewModel MapCard(Product product, bool hadOrdersLastMonth)
    {
        var pricing = _pricing.Calculate(product, hadOrdersLastMonth);
        var variants = product.Variants
            .OrderBy(x => x.Size)
            .Select(x => new VariantOptionViewModel
            {
                Id = x.Id,
                Size = x.Size,
                Stock = x.Stock
            })
            .ToList();

        return new ProductCardViewModel
        {
            Id = product.Id,
            Name = product.Name,
            Slug = product.Slug,
            CategoryName = product.Category.Name,
            CategorySlug = product.Category.Slug,
            BrandName = product.Brand.Name,
            ImageUrl = product.ImageUrl,
            Price = pricing.Price,
            OldPrice = pricing.OldPrice,
            DiscountPercent = pricing.DiscountPercent,
            Stock = variants.Sum(x => x.Stock),
            Rating = product.Rating,
            ReviewCount = product.ReviewCount,
            Variants = variants
        };
    }
}
