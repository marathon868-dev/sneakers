using System.ComponentModel.DataAnnotations;

namespace SneakerStore.ViewModels;

public class AdminDashboardViewModel
{
    public int OrdersCount { get; set; }
    public decimal Revenue { get; set; }
    public int ProductsCount { get; set; }
    public int LowStockCount { get; set; }
    public int PendingStockOrders { get; set; }
    public List<OrderSummaryViewModel> RecentOrders { get; set; } = new();
    public List<ProductStockViewModel> LowStockProducts { get; set; } = new();
}

public class ProductStockViewModel
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string ImageUrl { get; set; } = string.Empty;
    public string CategoryName { get; set; } = string.Empty;
    public string BrandName { get; set; } = string.Empty;
    public int TotalStock { get; set; }
    public List<VariantStockViewModel> Variants { get; set; } = new();

    public bool IsLowStock => TotalStock <= 3;
    public bool IsOutOfStock => TotalStock <= 0;
}

public class VariantStockViewModel
{
    public int Id { get; set; }
    public int Size { get; set; }
    public int Stock { get; set; }
}

public class AdminOrdersViewModel
{
    public List<OrderSummaryViewModel> Orders { get; set; } = new();
    public List<OrderStatusOptionViewModel> Statuses { get; set; } = new();
    public string Search { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
}

public class AdminStocksPageViewModel
{
    public List<ProductStockViewModel> Products { get; set; } = new();
    public int LowStockCount { get; set; }
    public int OutOfStockCount { get; set; }
    public int PendingStockOrders { get; set; }
}

public class OrderStatusOptionViewModel
{
    public int Id { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
}

public class AdminOrderPageViewModel
{
    public int Id { get; set; }
    public string OrderNumber { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public string StatusCode { get; set; } = string.Empty;
    public string CustomerName { get; set; } = string.Empty;
    public string CustomerLogin { get; set; } = string.Empty;
    public string Phone { get; set; } = string.Empty;
    public string Address { get; set; } = string.Empty;
    public decimal TotalAmount { get; set; }
    public bool StockApplied { get; set; }
    public List<OrderLineViewModel> Lines { get; set; } = new();
    public List<OrderStatusOptionViewModel> Statuses { get; set; } = new();

    [Required(ErrorMessage = "Выберите статус")]
    public int StatusId { get; set; }

    [Required(ErrorMessage = "Укажите телефон")]
    [RegularExpression(@"^[0-9+\-\s()]{10,20}$", ErrorMessage = "Некорректный телефон")]
    public string EditPhone { get; set; } = string.Empty;

    [Required(ErrorMessage = "Укажите адрес")]
    [StringLength(300)]
    public string EditAddress { get; set; } = string.Empty;
}

public class AdminOrderCreateViewModel
{
    [Required(ErrorMessage = "Выберите покупателя")]
    public int? UserId { get; set; }

    [Required(ErrorMessage = "Выберите статус")]
    public int? StatusId { get; set; }

    [Required(ErrorMessage = "Укажите телефон")]
    [RegularExpression(@"^[0-9+\-\s()]{10,20}$", ErrorMessage = "Телефон может содержать только цифры, пробелы, скобки, «+» и «-»")]
    public string Phone { get; set; } = string.Empty;

    [Required(ErrorMessage = "Укажите адрес")]
    [StringLength(300)]
    public string Address { get; set; } = string.Empty;

    public List<AdminOrderItemInput> Items { get; set; } = new() { new() };

    public List<UserOptionViewModel> Users { get; set; } = new();
    public List<OrderStatusOptionViewModel> Statuses { get; set; } = new();
    public List<VariantOptionFullViewModel> Variants { get; set; } = new();
}

public class AdminOrderItemInput
{
    [Range(1, int.MaxValue, ErrorMessage = "Выберите товар и размер")]
    public int? VariantId { get; set; }

    [Range(1, 99, ErrorMessage = "Количество должно быть от 1 до 99")]
    public int Quantity { get; set; } = 1;
}

public class UserOptionViewModel
{
    public int Id { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string Login { get; set; } = string.Empty;
    public string RoleName { get; set; } = string.Empty;
}

public class VariantOptionFullViewModel
{
    public int Id { get; set; }
    public string ProductName { get; set; } = string.Empty;
    public string BrandName { get; set; } = string.Empty;
    public int Size { get; set; }
    public int Stock { get; set; }
    public decimal Price { get; set; }
    public string DisplayName => ProductName.StartsWith(BrandName, StringComparison.OrdinalIgnoreCase)
        ? $"{ProductName} — {Size} ({Stock} шт.)"
        : $"{BrandName} {ProductName} — {Size} ({Stock} шт.)";
}
