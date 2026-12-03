using System.ComponentModel.DataAnnotations;

namespace SneakerStore.ViewModels;

public class ProductCardViewModel
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Slug { get; set; } = string.Empty;
    public string CategoryName { get; set; } = string.Empty;
    public string CategorySlug { get; set; } = string.Empty;
    public string BrandName { get; set; } = string.Empty;
    public string ImageUrl { get; set; } = string.Empty;
    public decimal Price { get; set; }
    public decimal OldPrice { get; set; }
    public int DiscountPercent { get; set; }
    public int Stock { get; set; }
    public decimal Rating { get; set; }
    public int ReviewCount { get; set; }
    public List<VariantOptionViewModel> Variants { get; set; } = new();

    public bool IsLowStock => Stock > 0 && Stock <= 3;
    public bool IsOutOfStock => Stock <= 0;
    public bool HasDiscount => DiscountPercent > 0;
    public IEnumerable<VariantOptionViewModel> AvailableVariants => Variants.Where(x => x.Stock > 0);
}

public class VariantOptionViewModel
{
    public int Id { get; set; }
    public int Size { get; set; }
    public int Stock { get; set; }
}

public class CategoryFilterViewModel
{
    public string Name { get; set; } = string.Empty;
    public string Slug { get; set; } = string.Empty;
    public int Count { get; set; }
    public bool IsActive { get; set; }
}

public class CatalogPageViewModel
{
    public List<ProductCardViewModel> Products { get; set; } = new();
    public List<CategoryFilterViewModel> Categories { get; set; } = new();
    public string Search { get; set; } = string.Empty;
    public string Category { get; set; } = string.Empty;
    public string Sort { get; set; } = "popular";
    public int TotalCount { get; set; }
    public int DiscountCount { get; set; }
    public int LowStockCount { get; set; }
    public ProductCardViewModel? HeroProduct { get; set; }
}

public class ProductDetailsViewModel
{
    public ProductCardViewModel Card { get; set; } = new();
    public string Description { get; set; } = string.Empty;
    public List<ProductCardViewModel> Related { get; set; } = new();
    public List<VariantOptionViewModel> Variants { get; set; } = new();
}

public class CartLineViewModel
{
    public int VariantId { get; set; }
    public int ProductId { get; set; }
    public string ProductName { get; set; } = string.Empty;
    public string ProductSlug { get; set; } = string.Empty;
    public string ImageUrl { get; set; } = string.Empty;
    public string BrandName { get; set; } = string.Empty;
    public int Size { get; set; }
    public int Quantity { get; set; }
    public int Stock { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal LineTotal => UnitPrice * Quantity;
}

public class CartViewModel
{
    public List<CartLineViewModel> Lines { get; set; } = new();
    public decimal Total => Lines.Sum(x => x.LineTotal);
    public int Count => Lines.Sum(x => x.Quantity);
    public bool IsEmpty => Lines.Count == 0;
}

public class CheckoutViewModel
{
    [Required(ErrorMessage = "Укажите имя получателя")]
    [StringLength(120, ErrorMessage = "Имя не должно быть длиннее 120 символов")]
    [Display(Name = "Получатель")]
    public string FullName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Укажите телефон")]
    [RegularExpression(@"^[0-9+\-\s()]{10,20}$", ErrorMessage = "Телефон может содержать только цифры, пробелы, скобки, «+» и «-»")]
    [Display(Name = "Телефон")]
    public string Phone { get; set; } = string.Empty;

    [Required(ErrorMessage = "Выберите способ доставки")]
    [Display(Name = "Способ доставки")]
    public string DeliveryMethod { get; set; } = "courier";

    [Required(ErrorMessage = "Укажите адрес доставки")]
    [StringLength(300, ErrorMessage = "Адрес не должен быть длиннее 300 символов")]
    [Display(Name = "Адрес")]
    public string Address { get; set; } = string.Empty;

    [StringLength(500, ErrorMessage = "Комментарий не должен быть длиннее 500 символов")]
    [Display(Name = "Комментарий")]
    public string? Comment { get; set; }

    [Required(ErrorMessage = "Выберите способ оплаты")]
    [Display(Name = "Способ оплаты")]
    public string PaymentMethod { get; set; } = "card";

    public CartViewModel Cart { get; set; } = new();
}

public class LoginViewModel
{
    [Required(ErrorMessage = "Введите логин")]
    [StringLength(64, ErrorMessage = "Логин слишком длинный")]
    [Display(Name = "Логин")]
    public string Login { get; set; } = string.Empty;

    public string? ReturnUrl { get; set; }
}

public class OrderSummaryViewModel
{
    public int Id { get; set; }
    public string OrderNumber { get; set; } = string.Empty;
    public string CustomerName { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public string StatusCode { get; set; } = string.Empty;
    public string StatusName { get; set; } = string.Empty;
    public decimal TotalAmount { get; set; }
    public int ItemsCount { get; set; }
}

public class AccountViewModel
{
    public string Login { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public string RoleName { get; set; } = string.Empty;
    public List<OrderSummaryViewModel> Orders { get; set; } = new();
}

public class OrderPageViewModel
{
    public int Id { get; set; }
    public string OrderNumber { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public string StatusCode { get; set; } = string.Empty;
    public string StatusName { get; set; } = string.Empty;
    public string CustomerName { get; set; } = string.Empty;
    public string Phone { get; set; } = string.Empty;
    public string Address { get; set; } = string.Empty;
    public decimal TotalAmount { get; set; }
    public List<OrderLineViewModel> Lines { get; set; } = new();
    public bool IsNewOrder { get; set; }
    public bool CanManage { get; set; }
}

public class OrderLineViewModel
{
    public string ProductName { get; set; } = string.Empty;
    public string ImageUrl { get; set; } = string.Empty;
    public int Size { get; set; }
    public int Quantity { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal LineTotal => UnitPrice * Quantity;
}
