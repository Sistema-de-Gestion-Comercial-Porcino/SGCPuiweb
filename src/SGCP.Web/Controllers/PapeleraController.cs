using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SGCP.Web.Models.Dtos;
using SGCP.Web.Models.ViewModels;
using SGCP.Web.Services;
namespace SGCP.Web.Controllers;

/// <summary>
/// Papelera: lo eliminado que se conserva por su historial. Se filtra por tipo y se busca por código, descripción o
/// motivo; «Restaurar» pide un motivo y muestra en la misma pantalla el rechazo de la API (por ejemplo, si el registro
/// del que depende también está en la papelera).
/// </summary>
[Authorize(Policy = "registros.eliminar")]
public class PapeleraController(ClienteApiBase api) : GestionControllerBase
{
    public async Task<IActionResult> Index(string? tipo, string? busqueda, int pagina = 1, int tamanoPagina = 20)
    {
        var m = new PapeleraViewModel { Tipo = tipo, Busqueda = busqueda, TamanoPagina = tamanoPagina };
        m.Tipos = await api.Get<List<TipoPapeleraDto>>("papelera/tipos");
        m.Datos = await api.Get<Pagina<PapeleraElementoDto>>(Query("papelera", busqueda, "tipo", tipo, pagina, tamanoPagina));
        return View(m);
    }

    public async Task<IActionResult> Restaurar(Guid id, string tipo)
    {
        var e = (await api.Get<Pagina<PapeleraElementoDto>>(Query("papelera", null, "tipo", tipo, 1, 100))).Elementos.FirstOrDefault(x => x.Id == id);
        if (e is null)
            return NotFound();
        return View("Confirmacion", new ConfirmacionViewModel
        {
            Id = id,
            Valor = tipo,
            Accion = nameof(Restaurar),
            Titulo = $"Restaurar {e.Etiqueta.ToLowerInvariant()} {e.Codigo}".TrimEnd(),
            Mensaje = "El registro vuelve a su listado. No se deshace nada más: lo anulado sigue anulado y lo inactivo se activa desde su ficha.",
            MotivoRequerido = true,
            Volver = "/Papelera"
        });
    }

    [HttpPost]
    public async Task<IActionResult> Restaurar(ConfirmacionViewModel m)
    {
        if (string.IsNullOrWhiteSpace(m.Motivo))
            ModelState.AddModelError(nameof(m.Motivo), "Escribe el motivo de la restauración.");
        RestauracionDto? r = null;
        if (ModelState.IsValid && await Intentar(async () => r = await api.Post<RestauracionDto>(
                $"papelera/{Uri.EscapeDataString(m.Valor)}/{m.Id}/restaurar?motivo={Uri.EscapeDataString(m.Motivo)}")))
        {
            Correcto(("Se restauró. " + r!.Aviso).Trim());
            return LocalRedirect("/Papelera");
        }
        return View("Confirmacion", m);
    }
}
