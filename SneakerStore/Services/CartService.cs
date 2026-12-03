using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SneakerStore.Data;
using SneakerStore.ViewModels;

namespace SneakerStore.Services;

public class CartService
{
    private const string SessionKey = "sneakerstore.cart.v1";
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly IHttpContextAccessor _httpContextAccessor;
    private readonly AppDbContext _db;
    private readonly PricingService _pricing;

    public CartService(IHttpContextAccessor httpContextAccessor, AppDbContext db, PricingService pricing)
    {
        _httpContextAccessor = httpContextAccessor;
        _db = db;
        _pricing = pricing;
    }

    private ISession? Session => _httpContextAccessor.HttpContext?.Session;

    public List<CartItem> GetItems()
    {
        var session = Session;
        if (session is null)
        {
            return new List<CartItem>();
        }

        var json = session.GetString(SessionKey);
        if (string.IsNullOrWhiteSpace(json))
        {
            return new List<CartItem>();
        }

        try
        {
            return JsonSerializer.Deserialize<List<CartItem>>(json, JsonOptions) ?? new List<CartItem>();
        }
        catch (JsonException)
        {
            session.Remove(SessionKey);
            return new List<CartItem>();
        }
    }

    public int Count => GetItems().Sum(x => x.Quantity);

    public void Add(int variantId, int quantity)
    {
        var session = Session;
        if (session is null || quantity <= 0)
        {
            return;
        }

        var items = GetItems();
        var existing = items.FirstOrDefault(x => x.VariantId == variantId);
        if (existing is null)
        {
            items.Add(new CartItem(variantId, quantity));
        }
        else
        {
            existing.Quantity += quantity;
        }

        Save(items);
    }

    public void SetQuantity(int variantId, int quantity)
    {
        var items = GetItems();
        var existing = items.FirstOrDefault(x => x.VariantId == variantId);
        if (existing is null)
        {
            return;
        }

        if (quantity <= 0)
        {
            items.Remove(existing);
        }
        else
        {
            existing.Quantity = quantity;
        }

        Save(items);
    }

    public void Remove(int variantId)
    {
        var items = GetItems();
        items.RemoveAll(x => x.VariantId == variantId);
        Save(items);
    }

    public void Clear()
    {
        Session?.Remove(SessionKey);
    }

    public async Task<CartViewModel> GetCartAsync(CancellationToken cancellationToken = default)
    {
        var items = GetItems();
        if (items.Count == 0)
        {
            return new CartViewModel();
        }

        var variantIds = items.Select(x => x.VariantId).Distinct().ToList();
        var variants = await _db.ProductVariants
            .AsNoTracking()
            .Include(x => x.Product)
            .ThenInclude(x => x.Brand)
            .Where(x => variantIds.Contains(x.Id))
            .ToListAsync(cancellationToken);

        var orderedLastMonth = await _pricing.GetOrderedLastMonthProductIdsAsync(cancellationToken);
        var result = new CartViewModel();

        foreach (var item in items)
        {
            var variant = variants.FirstOrDefault(x => x.Id == item.VariantId);
            if (variant is null)
            {
                continue;
            }

            var pricing = _pricing.Calculate(variant.Product, orderedLastMonth.Contains(variant.ProductId));
            result.Lines.Add(new CartLineViewModel
            {
                VariantId = variant.Id,
                ProductId = variant.ProductId,
                ProductName = variant.Product.Name,
                ProductSlug = variant.Product.Slug,
                ImageUrl = variant.Product.ImageUrl,
                BrandName = variant.Product.Brand.Name,
                Size = variant.Size,
                Quantity = item.Quantity,
                Stock = variant.Stock,
                UnitPrice = pricing.Price
            });
        }

        return result;
    }

    private void Save(List<CartItem> items)
    {
        var session = Session;
        if (session is null)
        {
            return;
        }

        if (items.Count == 0)
        {
            session.Remove(SessionKey);
            return;
        }

        session.SetString(SessionKey, JsonSerializer.Serialize(items, JsonOptions));
    }
}

public class CartItem
{
    public CartItem()
    {
    }

    public CartItem(int variantId, int quantity)
    {
        VariantId = variantId;
        Quantity = quantity;
    }

    public int VariantId { get; set; }
    public int Quantity { get; set; }
}
