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
        var ruta = $"clientes/{clienteId}/estado-cuenta?desde={desde}&hasta={hasta}";
        var estado = await api.Get<EstadoCuentaDto>(ruta);
        ViewBag.ClienteId = clienteId;
        return View("EstadoCuenta", estado);
    }

    public async Task<IActionResult> Pdf(Guid clienteId, DateOnly? desde, DateOnly? hasta)
    {
        var archivo = await api.Descargar($"clientes/{clienteId}/estado-cuenta/pdf?desde={desde}&hasta={hasta}", "EstadoCuenta.pdf");
        return File(archivo.Contenido, archivo.Tipo, archivo.Nombre);
    }
}
