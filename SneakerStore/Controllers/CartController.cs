using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SneakerStore.Data;
using SneakerStore.Services;
using SneakerStore.ViewModels;

namespace SneakerStore.Controllers;

[Route("cart")]
public class CartController : Controller
{
    private readonly CartService _cart;
    private readonly AppDbContext _db;
    private readonly OrderService _orders;
    private readonly ILogger<CartController> _logger;

    public CartController(CartService cart, AppDbContext db, OrderService orders, ILogger<CartController> logger)
    {
        _cart = cart;
        _db = db;
        _orders = orders;
        _logger = logger;
    }

    [HttpGet("")]
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        var model = await _cart.GetCartAsync(cancellationToken);
        return View(model);
    }

    [HttpPost("add")]
    public async Task<IActionResult> Add(int variantId, int quantity, string? returnUrl, CancellationToken cancellationToken)
    {
        try
        {
            if (quantity <= 0 || quantity > 99)
            {
                TempData["Error"] = "Количество должно быть от 1 до 99.";
                return RedirectBack(returnUrl);
            }

            var variant = await _db.ProductVariants
                .AsNoTracking()
                .Include(x => x.Product)
                .FirstOrDefaultAsync(x => x.Id == variantId, cancellationToken);

            if (variant is null)
            {
                TempData["Error"] = "Товар не найден.";
                return RedirectBack(returnUrl);
            }

            var alreadyInCart = _cart.GetItems().FirstOrDefault(x => x.VariantId == variantId)?.Quantity ?? 0;
            if (variant.Stock <= 0)
            {
                TempData["Error"] = "Этой пары нет в наличии.";
                return RedirectBack(returnUrl);
            }

            if (alreadyInCart + quantity > variant.Stock)
            {
                TempData["Error"] = $"«{variant.Product.Name}», размер {variant.Size}: доступно только {variant.Stock} шт.";
                return RedirectBack(returnUrl);
            }

            _cart.Add(variantId, quantity);
            TempData["Toast"] = $"«{variant.Product.Name}» ({variant.Size}) добавлены в корзину.";
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Ошибка добавления варианта {VariantId} в корзину.", variantId);
            TempData["Error"] = "Не удалось добавить товар в корзину.";
        }

        return RedirectBack(returnUrl);
    }

    [HttpPost("update")]
    public async Task<IActionResult> Update(int variantId, int quantity, CancellationToken cancellationToken)
    {
        try
        {
            if (quantity <= 0)
            {
                _cart.Remove(variantId);
                return RedirectToAction(nameof(Index));
            }

            if (quantity > 99)
            {
                TempData["Error"] = "Максимальное количество — 99 шт.";
                return RedirectToAction(nameof(Index));
            }

            var variant = await _db.ProductVariants
                .AsNoTracking()
                .Include(x => x.Product)
                .FirstOrDefaultAsync(x => x.Id == variantId, cancellationToken);

            if (variant is null)
            {
                TempData["Error"] = "Товар не найден.";
                return RedirectToAction(nameof(Index));
            }

            if (quantity > variant.Stock)
            {
                TempData["Error"] = $"«{variant.Product.Name}», размер {variant.Size}: доступно только {variant.Stock} шт.";
                return RedirectToAction(nameof(Index));
            }

            _cart.SetQuantity(variantId, quantity);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Ошибка изменения количества варианта {VariantId}.", variantId);
            TempData["Error"] = "Не удалось изменить количество.";
        }

        return RedirectToAction(nameof(Index));
    }

    [HttpPost("remove")]
    public IActionResult Remove(int variantId)
    {
        _cart.Remove(variantId);
        TempData["Toast"] = "Товар удалён из корзины.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost("clear")]
    public IActionResult Clear()
    {
        _cart.Clear();
        TempData["Toast"] = "Корзина очищена.";
        return RedirectToAction(nameof(Index));
    }

    [Authorize]
    [HttpGet("checkout")]
    public async Task<IActionResult> Checkout(CancellationToken cancellationToken)
    {
        var cart = await _cart.GetCartAsync(cancellationToken);
        if (cart.IsEmpty)
        {
            TempData["Error"] = "Корзина пуста — добавьте товары перед оформлением.";
            return RedirectToAction(nameof(Index));
        }

        var userId = GetUserId();
        var phone = await _db.Orders
            .AsNoTracking()
            .Where(x => x.UserId == userId)
            .OrderByDescending(x => x.CreatedAt)
            .Select(x => x.Phone)
            .FirstOrDefaultAsync(cancellationToken) ?? string.Empty;

        return View(new CheckoutViewModel
        {
            FullName = User.Identity?.Name ?? string.Empty,
            Phone = phone,
            Cart = cart
        });
    }

    [Authorize]
    [HttpPost("checkout")]
    public async Task<IActionResult> Checkout(CheckoutViewModel model, CancellationToken cancellationToken)
    {
        var cart = await _cart.GetCartAsync(cancellationToken);
        model.Cart = cart;

        if (cart.IsEmpty)
        {
            ModelState.AddModelError(string.Empty, "Корзина пуста.");
        }

        if (!ModelState.IsValid)
        {
            return View(model);
        }

        try
        {
            var order = await _orders.CreateOrderAsync(
                GetUserId(),
                _cart.GetItems(),
                model.Phone,
                model.Address,
                cancellationToken);

            _cart.Clear();
            TempData["Toast"] = $"Заказ {order.OrderNumber} успешно оформлен.";
            return RedirectToAction("Details", "Orders", new { id = order.Id, created = 1 });
        }
        catch (OrderValidationException ex)
        {
            ModelState.AddModelError(string.Empty, ex.Message);
            return View(model);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Ошибка оформления заказа.");
            ModelState.AddModelError(string.Empty, "Не удалось оформить заказ. Попробуйте ещё раз.");
            return View(model);
        }
    }

    private int GetUserId()
    {
        var value = User.FindFirstValue(ClaimTypes.NameIdentifier);
        return int.TryParse(value, out var id) ? id : 0;
    }

    private IActionResult RedirectBack(string? returnUrl)
    {
        if (!string.IsNullOrWhiteSpace(returnUrl) && Url.IsLocalUrl(returnUrl))
        {
            return LocalRedirect(returnUrl);
        }

        return RedirectToAction("Index", "Home");
    }
}
