using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SGCP.Web.Models.Dtos;
using SGCP.Web.Services;

namespace SGCP.Web.Controllers;

[Authorize(Policy = "documentos.comerciales")]
public class NotasVentaController(CobranzaApi api) : GestionControllerBase
{
    [Authorize(Policy = "pagos.administrar")]
    [HttpPost]
    public async Task<IActionResult> Emitir(Guid pedidoId)
    {
        Guid notaId = Guid.Empty;
        if (await Intentar(async () =>
        {
            var nota = await api.Post<NotaVentaDto>($"pedidos/{pedidoId}/nota-venta");
            notaId = nota.Id;
            Correcto($"Se emitió la nota de venta {nota.Codigo}.");
        }))
            return RedirectToAction(nameof(Detalle), new { id = notaId });

        return Redirect($"/Pedidos/Detalle/{pedidoId}");
    }

    public async Task<IActionResult> Detalle(Guid id) =>
        View(await api.Get<NotaVentaDto>($"notas-venta/{id}"));

    [Authorize(Policy = "pagos.administrar")]
    [HttpPost]
    public async Task<IActionResult> Anular(Guid id, string motivo)
    {
        if (await Intentar(async () => await api.Post<object>($"notas-venta/{id}/anular", new { Motivo = motivo })))
        {
            Correcto("La nota de venta fue anulada.");
            return RedirectToAction(nameof(Detalle), new { id });
        }
        return RedirectToAction(nameof(Detalle), new { id });
    }

    [Authorize(Policy = "saldos.consultar")]
    public async Task<IActionResult> Index(Guid? clienteId, DateOnly? desde, DateOnly? hasta, bool incluirAnuladas = false, int pagina = 1)
    {
        var ruta = $"notas-venta?clienteId={clienteId}&desde={desde}&hasta={hasta}&incluirAnuladas={incluirAnuladas}&pagina={pagina}&tamanoPagina=20";
        var notas = await api.Get<Pagina<NotaVentaDto>>(ruta);
        ViewBag.ClienteId = clienteId;
        ViewBag.IncluirAnuladas = incluirAnuladas;
        return View(notas);
    }

    public async Task<IActionResult> Pdf(Guid id)
    {
        var archivo = await api.Descargar($"notas-venta/{id}/pdf", $"NotaVenta.pdf");
        return File(archivo.Contenido, archivo.Tipo, archivo.Nombre);
    }
}
