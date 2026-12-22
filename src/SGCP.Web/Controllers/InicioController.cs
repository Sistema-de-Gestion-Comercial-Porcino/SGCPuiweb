using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SGCP.Web.Models.Dtos;
using SGCP.Web.Models.ViewModels;
using Microsoft.Extensions.Options;
using SGCP.Web.Models;
using SGCP.Web.Services;
namespace SGCP.Web.Controllers;

[Authorize]
public class InicioController(ClienteApiBase api, TiendaServicio tienda, IOptions<NegocioOpciones> negocio) : Controller
{
    /// <summary>Sin sesión, «/» es la tienda pública; con sesión, el resumen de cada perfil.</summary>
    [AllowAnonymous]
    public async Task<IActionResult> Index(DateOnly? desde, DateOnly? hasta)
    {
        if (User.Identity?.IsAuthenticated != true)
            return View("~/Views/Tienda/Index.cshtml", await TiendaViewModel.Crear(tienda, negocio.Value));
        if (User.IsInRole("COMPRADOR")) return View(new ResumenViewModel { Datos = await api.Get<ResumenDto>("resumen") });
        var ruta = Microsoft.AspNetCore.WebUtilities.QueryHelpers.AddQueryString("tablero", new Dictionary<string, string?>
        {
            ["desde"] = desde?.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture),
            ["hasta"] = hasta?.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture)
        });
        try { return View(new ResumenViewModel { Tablero = await api.Get<TableroDto>(ruta) }); }
        catch (ApiException e) when (e.Estado == 404)
        {
            return View(new ResumenViewModel { Datos = await api.Get<ResumenDto>("resumen") });
        }
        catch (ApiException e) when (e.Estado == 400)
        {
            ErroresFormulario.Agregar(ModelState, e);
            return View(new ResumenViewModel { Tablero = await api.Get<TableroDto>("tablero") });
        }
    }
}
