using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SGCP.Web.Models.Dtos;
using SGCP.Web.Services;
namespace SGCP.Web.Controllers;

/// <summary>
/// Sprint 6 · Seguimiento del pedido, como el enlace de seguimiento de una tienda en línea: el cliente abre
/// /Seguimiento/CODIGO sin iniciar sesión y ve en qué paso va su pedido. No muestra precios, teléfono ni dirección.
/// </summary>
[AllowAnonymous]
public class SeguimientoController(PedidosApi api) : Controller
{
    /// <summary>Formulario «Rastrea tu pedido». Con <paramref name="codigo"/>, va directo a su página.</summary>
    [HttpGet("/Seguimiento")]
    public IActionResult Index(string? codigo) =>
        string.IsNullOrWhiteSpace(codigo) ? View()
            : RedirectToAction(nameof(Ver), new { codigo = new string(codigo.ToUpperInvariant().Where(char.IsLetterOrDigit).ToArray()) });

    [HttpGet("/Seguimiento/{codigo}")]
    public async Task<IActionResult> Ver(string codigo)
    {
        try
        {
            return View(await api.Get<SeguimientoDto>("seguimiento/" + Uri.EscapeDataString(codigo)));
        }
        catch (ApiException e) when (e.Estado is 400 or 404 or 429 or 503)
        {
            ViewData["Codigo"] = codigo;
            ViewData["Error"] = e.Estado == 429 ? "Hiciste muchas consultas seguidas. Espera un minuto y vuelve a intentar." : e.Message;
            Response.StatusCode = e.Estado;
            return View(nameof(Index));
        }
    }
}
