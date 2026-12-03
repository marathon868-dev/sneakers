using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SneakerStore.Data;
using SneakerStore.ViewModels;

namespace SneakerStore.Controllers;

[Route("")]
public class AccountController : Controller
{
    private readonly AppDbContext _db;
    private readonly ILogger<AccountController> _logger;

    public AccountController(AppDbContext db, ILogger<AccountController> logger)
    {
        _db = db;
        _logger = logger;
    }

    [HttpGet("login")]
    public IActionResult Login(string? returnUrl = null)
    {
        return View(new LoginViewModel { ReturnUrl = returnUrl });
    }

    [HttpPost("login")]
    public async Task<IActionResult> Login(LoginViewModel model)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        try
        {
            var login = model.Login.Trim().ToLowerInvariant();
            var user = await _db.Users
                .Include(x => x.Role)
                .FirstOrDefaultAsync(x => x.Login == login);

            if (user is null)
            {
                ModelState.AddModelError(nameof(model.Login), "Пользователь с таким логином не найден.");
                return View(model);
            }

            var claims = new List<Claim>
            {
                new(ClaimTypes.NameIdentifier, user.Id.ToString()),
                new(ClaimTypes.Name, user.FullName),
                new(ClaimTypes.Role, user.Role.Code),
                new("Login", user.Login),
                new("RoleName", user.Role.Name)
            };

            var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
            await HttpContext.SignInAsync(
                CookieAuthenticationDefaults.AuthenticationScheme,
                new ClaimsPrincipal(identity),
                new AuthenticationProperties { IsPersistent = true });

            TempData["Toast"] = $"Добро пожаловать, {user.FullName}!";

            if (!string.IsNullOrWhiteSpace(model.ReturnUrl) && Url.IsLocalUrl(model.ReturnUrl))
            {
                return LocalRedirect(model.ReturnUrl);
            }

            return RedirectToAction("Index", "Home");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Ошибка авторизации по логину {Login}.", model.Login);
            ModelState.AddModelError(string.Empty, "Не удалось выполнить вход. Попробуйте ещё раз.");
            return View(model);
        }
    }

    [HttpPost("logout")]
    public async Task<IActionResult> Logout()
    {
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        TempData["Toast"] = "Вы вышли из аккаунта.";
        return RedirectToAction("Index", "Home");
    }

    [Authorize]
    [HttpGet("account")]
    public async Task<IActionResult> Index()
    {
        var userId = GetUserId();
        if (userId == 0)
        {
            return RedirectToAction(nameof(Login));
        }

        try
        {
            var user = await _db.Users
                .AsNoTracking()
                .Include(x => x.Role)
                .FirstOrDefaultAsync(x => x.Id == userId);

            if (user is null)
            {
                await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
                return RedirectToAction(nameof(Login));
            }

            var orders = await _db.Orders
                .AsNoTracking()
                .Include(x => x.Status)
                .Include(x => x.Items)
                .Where(x => x.UserId == userId)
                .OrderByDescending(x => x.CreatedAt)
                .ToListAsync();

            return View(new AccountViewModel
            {
                Login = user.Login,
                FullName = user.FullName,
                RoleName = user.Role.Name,
                Orders = orders.Select(x => new OrderSummaryViewModel
                {
                    Id = x.Id,
                    OrderNumber = x.OrderNumber,
                    CreatedAt = x.CreatedAt,
                    StatusCode = x.Status.Code,
                    StatusName = x.Status.Name,
                    TotalAmount = x.TotalAmount,
                    ItemsCount = x.Items.Sum(i => i.Quantity)
                }).ToList()
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Ошибка загрузки личного кабинета.");
            TempData["Error"] = "Не удалось загрузить данные аккаунта.";
            return RedirectToAction("Index", "Home");
        }
    }

    [HttpGet("access-denied")]
    public IActionResult AccessDenied()
    {
        return View();
    }

    private int GetUserId()
    {
        var value = User.FindFirstValue(ClaimTypes.NameIdentifier);
        return int.TryParse(value, out var id) ? id : 0;
    }
}
