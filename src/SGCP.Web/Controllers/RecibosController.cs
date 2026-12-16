using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SGCP.Web.Models.Dtos;
using SGCP.Web.Services;

namespace SGCP.Web.Controllers;

[Authorize(Policy = "documentos.comerciales")]
public class RecibosController(CobranzaApi api) : GestionControllerBase
{
    public async Task<IActionResult> Detalle(Guid id) =>
        View(await api.Get<ReciboDto>($"pagos/{id}/recibo"));

    public async Task<IActionResult> Pdf(Guid id)
    {
        var archivo = await api.Descargar($"pagos/{id}/recibo/pdf", $"Recibo.pdf");
        return File(archivo.Contenido, archivo.Tipo, archivo.Nombre);
    }
}
