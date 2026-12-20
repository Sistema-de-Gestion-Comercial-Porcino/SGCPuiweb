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
public class ContadoresController(InventarioApi api, ClientesApi clientes, IMemoryCache cache, ILogger<ContadoresController> registro) : Controller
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
                if (User.HasClaim("permiso", "clientes.consultar") && !User.IsInRole("COMPRADOR"))
                {
                    // «Lo que esperan» cuenta solo lo que ya volvió y falta avisar; «Atención», lo pendiente.
                    var avisos = clientes.Get<List<AvisoDisponibilidadDto>>("avisos-disponibilidad?pendientes=true");
                    var atenciones = clientes.Get<List<AtencionDto>>("atenciones?estado=PENDIENTE");
                    contadores["/Avisos"] = (await avisos).Count(x => x.DisponibleAhora);
                    contadores["/Atencion"] = (await atenciones).Count;
                    contadores["/Mensajes"] = (await clientes.Get<List<PendienteMensajeDto>>("mensajes/pendientes")).Count;
                }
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
