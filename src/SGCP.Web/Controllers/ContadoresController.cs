using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Caching.Memory;
using SGCP.Web.Models.Dtos;
using SGCP.Web.Services;
namespace SGCP.Web.Controllers;

/// <summary>
/// Contadores del menú lateral (por ejemplo, cuántos productos están bajo su mínimo). La página los pide aparte, después de
/// cargar, para que ninguna pantalla espere por ellos; cada usuario los tiene guardados un minuto.
/// </summary>
[Authorize]
public class ContadoresController(InventarioApi api, IMemoryCache cache, ILogger<ContadoresController> registro) : Controller
{
    [HttpGet("/Contadores")]
    public async Task<IActionResult> Index()
    {
        var clave = "contadores:" + (User.FindFirst("sub")?.Value ?? User.Identity?.Name ?? "");
        if (!cache.TryGetValue(clave, out Dictionary<string, int>? contadores))
        {
            contadores = [];
            try
            {
                if (User.HasClaim("permiso", "inventario.consultar") && !User.IsInRole("COMPRADOR"))
                    contadores["/Almacen/StockBajo"] = (await api.Get<List<ProductoStockBajoDto>>("inventario/stock-bajo")).Count;
            }
            catch (ApiException e)
            {
                // Un contador que no se pudo leer no aparece; la página sigue igual.
                registro.LogWarning("No se pudieron leer los contadores del menú: {Estado}", e.Estado);
            }
            cache.Set(clave, contadores, TimeSpan.FromMinutes(1));
        }
        Response.Headers.CacheControl = "private, max-age=60";
        return Json(contadores);
    }
}
