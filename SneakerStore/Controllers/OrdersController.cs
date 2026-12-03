using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SneakerStore.Data;
using SneakerStore.ViewModels;

namespace SneakerStore.Controllers;

[Authorize]
public class OrdersController : Controller
{
    private readonly AppDbContext _db;

    public OrdersController(AppDbContext db)
    {
        _db = db;
    }

    [HttpGet("order/{id:int}")]
    public async Task<IActionResult> Details(int id, int? created = null)
    {
        var order = await _db.Orders
            .AsNoTracking()
            .Include(x => x.User)
            .Include(x => x.Status)
            .Include(x => x.Items)
            .ThenInclude(x => x.Product)
            .Include(x => x.Items)
            .ThenInclude(x => x.Variant)
            .FirstOrDefaultAsync(x => x.Id == id);

        if (order is null)
        {
            return NotFound();
        }

        var isStaff = User.IsInRole("Admin") || User.IsInRole("Manager");
        if (!isStaff && order.UserId != GetUserId())
        {
            return Forbid();
        }

        return View(new OrderPageViewModel
        {
            Id = order.Id,
            OrderNumber = order.OrderNumber,
            CreatedAt = order.CreatedAt,
            StatusCode = order.Status.Code,
            StatusName = order.Status.Name,
            CustomerName = order.User.FullName,
            Phone = order.Phone,
            Address = order.Address,
            TotalAmount = order.TotalAmount,
            IsNewOrder = created == 1,
            CanManage = isStaff,
            Lines = order.Items.Select(x => new OrderLineViewModel
            {
                ProductName = x.Product.Name,
                ImageUrl = x.Product.ImageUrl,
                Size = x.Variant.Size,
                Quantity = x.Quantity,
                UnitPrice = x.UnitPrice
            }).ToList()
        });
    }

    private int GetUserId()
    {
        var value = User.FindFirstValue(ClaimTypes.NameIdentifier);
        return int.TryParse(value, out var id) ? id : 0;
    }
}
