using System.Globalization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SGCP.Web.Models.Dtos;
using SGCP.Web.Services;

namespace SGCP.Web.Controllers;

[Authorize(Policy = "documentos.comerciales")]
public class EstadoCuentaController(CobranzaApi api) : Controller
{
    /// <summary>«Mi estado de cuenta» del comprador: siempre su propio cliente, sin poder elegir otro.</summary>
    [Authorize(Roles = "COMPRADOR")]
    public async Task<IActionResult> Mio(DateOnly? desde, DateOnly? hasta)
    {
        var yo = await api.Get<PerfilDto>("auth/yo");
        if (yo.ClienteId is not { } clienteId) return RedirectToAction("SinPermiso", "Cuenta");
        return await Index(clienteId, desde, hasta);
    }

    public async Task<IActionResult> Index(Guid clienteId, DateOnly? desde, DateOnly? hasta)
    {
        // Rango invertido: se avisa en la misma pantalla y se muestra el mes en curso, en lugar de una página de error.
        if (RangoInvertido(desde, hasta))
        {
            ViewBag.ErrorFiltro = "«Desde» debe ser anterior o igual a «Hasta». Se muestra el mes en curso.";
            desde = hasta = null;
        }
        var estado = await api.Get<EstadoCuentaDto>($"clientes/{clienteId}/estado-cuenta{Rango(desde, hasta)}");
        ViewBag.ClienteId = clienteId;
        // La vista vive en Views/Cobranza: se indica la ruta completa (antes daba error 500, «view not found»).
        return View("~/Views/Cobranza/EstadoCuenta.cshtml", estado);
    }

    public async Task<IActionResult> Pdf(Guid clienteId, DateOnly? desde, DateOnly? hasta)
    {
        if (RangoInvertido(desde, hasta)) desde = hasta = null;
        var archivo = await api.Descargar($"clientes/{clienteId}/estado-cuenta/pdf{Rango(desde, hasta)}", "EstadoCuenta.pdf");
        return File(archivo.Contenido, archivo.Tipo, archivo.Nombre);
    }

    private static bool RangoInvertido(DateOnly? desde, DateOnly? hasta) => desde is { } d && hasta is { } h && d > h;

    /// <summary>La API recibe las fechas como yyyy-MM-dd. Interpolarlas con la cultura es-BO daba «17/12/2026» y la API las rechazaba.</summary>
    private static string Rango(DateOnly? desde, DateOnly? hasta)
    {
        var partes = new List<string>();
        if (desde is { } d) partes.Add("desde=" + d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        if (hasta is { } h) partes.Add("hasta=" + h.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        return partes.Count == 0 ? "" : "?" + string.Join("&", partes);
    }
}
