namespace SneakerStore.Models.Entities;

public class ProductVariant
{
    public int Id { get; set; }
    public int ProductId { get; set; }
    public int Size { get; set; }
    public int Stock { get; set; }
    public string Sku { get; set; } = string.Empty;

    public Product Product { get; set; } = null!;
    public ICollection<OrderItem> OrderItems { get; set; } = new List<OrderItem>();
}
