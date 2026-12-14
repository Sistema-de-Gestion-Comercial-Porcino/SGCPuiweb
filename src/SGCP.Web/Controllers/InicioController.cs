using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SGCP.Web.Models.Dtos;
using SGCP.Web.Models.ViewModels;
using SGCP.Web.Services;
namespace SGCP.Web.Controllers;

[Authorize]
public class InicioController(ClienteApiBase api) : Controller
{
    public async Task<IActionResult> Index(DateOnly? desde, DateOnly? hasta)
    {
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
