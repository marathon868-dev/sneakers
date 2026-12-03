using Microsoft.AspNetCore.Mvc;
using SneakerStore.Models;
using SneakerStore.Services;
using SneakerStore.ViewModels;

namespace SneakerStore.Controllers;

[Route("")]
public class HomeController : Controller
{
    private readonly CatalogService _catalog;
    private readonly ILogger<HomeController> _logger;

    public HomeController(CatalogService catalog, ILogger<HomeController> logger)
    {
        _catalog = catalog;
        _logger = logger;
    }

    [HttpGet("")]
    public async Task<IActionResult> Index(string? q, string? category, string? sort, CancellationToken cancellationToken)
    {
        try
        {
            var model = await _catalog.GetCatalogAsync(q, category, sort, cancellationToken);
            return View(model);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Ошибка загрузки каталога.");
            TempData["Error"] = "Не удалось загрузить каталог. Проверьте подключение к базе данных.";
            return View(new CatalogPageViewModel());
        }
    }

    [HttpGet("catalog/filter")]
    public async Task<IActionResult> Filter(string? q, string? category, string? sort, CancellationToken cancellationToken)
    {
        try
        {
            var model = await _catalog.GetCatalogAsync(q, category, sort, cancellationToken);
            return PartialView("_ProductGrid", model);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Ошибка динамической фильтрации каталога.");
            ViewData["CatalogError"] = "Не удалось обновить каталог.";
            return PartialView("_ProductGrid", new CatalogPageViewModel());
        }
    }

    [HttpGet("product/{id:int}")]
    public async Task<IActionResult> Product(int id, CancellationToken cancellationToken)
    {
        try
        {
            var model = await _catalog.GetProductDetailsAsync(id, cancellationToken);
            if (model is null)
            {
                return NotFound();
            }

            return View(model);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Ошибка загрузки товара {ProductId}.", id);
            return StatusCode(StatusCodes.Status500InternalServerError);
        }
    }

    [Route("error")]
    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error()
    {
        return View(new ErrorViewModel { RequestId = HttpContext.TraceIdentifier });
    }

    [Route("status-code")]
    public IActionResult StatusCodePage(int code)
    {
        ViewData["StatusCode"] = code;
        ViewData["Title"] = code == 404 ? "Страница не найдена" : "Произошла ошибка";
        return View("StatusCode");
    }
}
