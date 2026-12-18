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
    public async Task<IActionResult> Anular(Guid id, string? motivo)
    {
        // Recorrido web 15 dic: el rechazo se perdía al redirigir y la pantalla no decía nada. Ahora vuelve con el
        // mensaje junto al campo y el motivo escrito.
        if (string.IsNullOrWhiteSpace(motivo))
            ModelState.AddModelError("motivo", "Escribe el motivo de la anulación.");
        else if (await Intentar(async () => await api.Post<object>($"notas-venta/{id}/anular", new { Motivo = motivo.Trim() })))
        {
            Correcto("La nota de venta fue anulada.");
            return RedirectToAction(nameof(Detalle), new { id });
        }
        return View(nameof(Detalle), await api.Get<NotaVentaDto>($"notas-venta/{id}"));
    }

    [Authorize(Policy = "saldos.consultar")]
    public async Task<IActionResult> Index(Guid? clienteId, DateOnly? desde, DateOnly? hasta, bool incluirAnuladas = false, int pagina = 1)
    {
        // Recorrido web 15 dic: se elige el cliente por su nombre y los filtros se conservan al filtrar y al paginar.
        if (desde > hasta)
        {
            ViewBag.ErrorFiltro = "«Desde» debe ser anterior o igual a «Hasta». Se muestran todas las fechas.";
            desde = hasta = null;
        }
        var ruta = $"notas-venta?clienteId={clienteId}&desde={desde:yyyy-MM-dd}&hasta={hasta:yyyy-MM-dd}&incluirAnuladas={incluirAnuladas}&pagina={Math.Max(1, pagina)}&tamanoPagina=20";
        var notas = await api.Get<Pagina<NotaVentaDto>>(ruta);
        ViewBag.Clientes = (await api.Todos<ClienteDto>("clientes")).OrderBy(x => x.Nombre).ToList();
        ViewBag.ClienteId = clienteId;
        ViewBag.Desde = desde?.ToString("yyyy-MM-dd");
        ViewBag.Hasta = hasta?.ToString("yyyy-MM-dd");
        ViewBag.IncluirAnuladas = incluirAnuladas;
        return View(notas);
    }

    public async Task<IActionResult> Pdf(Guid id)
    {
        var archivo = await api.Descargar($"notas-venta/{id}/pdf", $"NotaVenta.pdf");
        return File(archivo.Contenido, archivo.Tipo, archivo.Nombre);
    }
}
