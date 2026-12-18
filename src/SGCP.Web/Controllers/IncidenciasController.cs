using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SGCP.Web.Models.Dtos;
using SGCP.Web.Models.ViewModels;
using SGCP.Web.Services;
namespace SGCP.Web.Controllers;

/// <summary>
/// RF-18 · «queda incidencia». La abre la API al rechazar un animal en sanidad, un lote por calidad o frío,
/// o un derivado que consumió un insumo rechazado. Resolverla registra la decisión y no rehabilita nada (v4.3.2).
/// </summary>
[Authorize(Policy = "inventario.consultar")]
public class IncidenciasController(InventarioApi api) : GestionControllerBase
{
    public async Task<IActionResult> Index(string estado = "pendientes", int pagina = 1, int tamanoPagina = 20)
    {
        estado = estado is "resueltas" or "todas" ? estado : "pendientes";
        var filtro = estado switch { "resueltas" => "&resuelta=true", "pendientes" => "&resuelta=false", _ => "" };
        // Rendimiento: solo los lotes y animales de las incidencias de esta página (antes, todos los de la historia).
        var datos = await api.Get<Pagina<IncidenciaDto>>($"incidencias?pagina={pagina}&tamanoPagina={tamanoPagina}{filtro}");
        var lotes = api.Varios<LoteDto>("lotes", datos.Elementos.Where(x => x.LoteId is not null).Select(x => x.LoteId!.Value));
        var productos = Nombres.Productos(api);
        var nombres = Nombres.Usuarios(api, User);
        var m = new IncidenciasViewModel
        {
            Estado = estado,
            Datos = datos,
            Lotes = (await lotes).ToDictionary(x => x.Id),
            Productos = await productos,
            Nombres = await nombres
        };
        // Los animales los lee quien tiene produccion.consultar; sin ese permiso el origen se muestra abreviado.
        if (User.HasClaim("permiso", "produccion.consultar"))
            m.Animales = (await api.Varios<AnimalDto>("animales", datos.Elementos.Where(x => x.AnimalId is not null).Select(x => x.AnimalId!.Value))).ToDictionary(x => x.Id);
        return View(m);
    }

    [Authorize(Policy = "produccion.administrar")]
    public IActionResult Resolver(Guid id) => View("Confirmacion", new ConfirmacionViewModel
    {
        Id = id,
        Accion = "Resolver",
        Titulo = "Resolver incidencia",
        Mensaje = "Registra qué se decidió. Resolver no rehabilita el animal ni el lote: siguen bloqueados y no se pueden faenar, reservar ni despachar.",
        MotivoRequerido = true,
        Volver = "/Incidencias"
    });

    [HttpPost, Authorize(Policy = "produccion.administrar")]
    public async Task<IActionResult> Resolver(ConfirmacionViewModel m)
    {
        if (string.IsNullOrWhiteSpace(m.Motivo))
            ModelState.AddModelError(nameof(m.Motivo), "Registra la resolución.");
        if (!ModelState.IsValid || !await Intentar(async () => await api.Post<object>($"incidencias/{m.Id}/resolver", new { m.Motivo })))
            return View("Confirmacion", m);
        Correcto("Incidencia resuelta. El animal o lote sigue bloqueado.");
        return RedirectToAction(nameof(Index));
    }

    /// <summary>Confirmación de la eliminación (solo con registros.eliminar).</summary>
    [HttpGet, Authorize(Policy = "registros.eliminar")]
    public async Task<IActionResult> Eliminar(Guid id)
    {
        var i = await api.Uno<IncidenciaDto>("incidencias", id);
        if (i is null)
            return NotFound();
        return View("Confirmacion", ConfirmacionViewModel.ParaEliminar(id, $"la incidencia del {Hora.Mostrar(i.Fecha)}", "/Incidencias?estado=resueltas",
            "Una incidencia abierta no se puede eliminar: resuélvela primero con lo que se decidió. Una resuelta queda en la papelera, porque explica el bloqueo de su animal o lote."));
    }
    /// <summary>Llama al DELETE de la API con el motivo y vuelve con el resultado: definitivo, a la papelera o el rechazo.</summary>
    [HttpPost, Authorize(Policy = "registros.eliminar")]
    public Task<IActionResult> Eliminar(ConfirmacionViewModel m) => EliminarRegistro(api, m, "incidencias/" + m.Id, "/Incidencias?estado=resueltas");
}
