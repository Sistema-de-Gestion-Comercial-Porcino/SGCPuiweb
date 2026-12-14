using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SGCP.Web.Models.Dtos;
using SGCP.Web.Models.ViewModels;
using SGCP.Web.Services;
namespace SGCP.Web.Controllers;

/// <summary>RF-18 · animales y control sanitario. Un animal rechazado queda bloqueado y no se faena.</summary>
[Authorize(Policy = "produccion.consultar")]
public class SanidadController(SanidadApi api) : GestionControllerBase
{
    public async Task<IActionResult> Index(string? busqueda, string? estado, int pagina = 1, int tamanoPagina = 20)
    {
        if (tamanoPagina is not (10 or 20 or 50 or 100)) tamanoPagina = 20;
        if (estado is not (null or "" or "PENDIENTE" or "APTO" or "BLOQUEADO" or "FAENADO")) estado = null;
        var ruta = $"animales?pagina={pagina}&tamanoPagina={tamanoPagina}"
            + (string.IsNullOrWhiteSpace(busqueda) ? "" : "&busqueda=" + Uri.EscapeDataString(busqueda.Trim()))
            + (string.IsNullOrEmpty(estado) ? "" : "&estado=" + estado);
        return View(new ListaViewModel<AnimalDto>
        {
            Datos = await api.Get<Pagina<AnimalDto>>(ruta),
            Busqueda = busqueda?.Trim() ?? "",
            Filtro = estado ?? ""
        });
    }

    public async Task<IActionResult> Detalle(Guid id)
    {
        var animal = await Buscar(id);
        if (animal is null)
            return NotFound();
        return View(new AnimalFichaViewModel
        {
            Animal = animal,
            Controles = await api.Get<List<ControlSanitarioDto>>($"animales/{id}/controles-sanitarios"),
            Nombres = await Nombres.Usuarios(api, User)
        });
    }

    [Authorize(Policy = "produccion.administrar")]
    public async Task<IActionResult> Formulario(Guid? id)
    {
        if (id is null)
            return View(new AnimalFormViewModel());
        var a = await Buscar(id.Value);
        if (a is null)
            return NotFound();
        return View(new AnimalFormViewModel
        {
            Id = a.Id,
            Identificacion = a.Identificacion,
            Procedencia = a.Procedencia,
            Proveedor = a.Proveedor,
            PesoIngreso = a.PesoIngreso
        });
    }

    [HttpPost, Authorize(Policy = "produccion.administrar")]
    public async Task<IActionResult> Formulario(AnimalFormViewModel m)
    {
        var cuerpo = new { m.Identificacion, m.Procedencia, m.Proveedor, m.PesoIngreso };
        if (ModelState.IsValid && await Intentar(async () =>
        {
            if (m.Id is null)
                await api.Post<CreadoDto>("animales", cuerpo);
            else
                await api.Put<CreadoDto>("animales/" + m.Id, cuerpo);
        }))
        {
            Correcto("Animal registrado. Queda pendiente hasta su control sanitario.");
            return RedirectToAction(nameof(Index));
        }
        return View(m);
    }

    [Authorize(Policy = "produccion.administrar")]
    public async Task<IActionResult> Control(Guid id)
    {
        var a = await Buscar(id);
        if (a is null)
            return NotFound();
        if (a.Estado is "BLOQUEADO" or "FAENADO")
        {
            TempData["Error"] = a.Estado == "BLOQUEADO"
                ? "Este animal ya fue rechazado: no admite otro control y su incidencia ya está registrada."
                : "Este animal ya fue faenado: no admite otro control sanitario.";
            return RedirectToAction(nameof(Detalle), new { id });
        }
        return View(new ControlSanitarioFormViewModel { AnimalId = id, Animal = a.Identificacion + " · " + a.Procedencia, EstadoActual = a.Estado });
    }

    [HttpPost, Authorize(Policy = "produccion.administrar")]
    public async Task<IActionResult> Control(ControlSanitarioFormViewModel m)
    {
        if (ModelState.IsValid && await Intentar(async () => await api.Post<CreadoDto>($"animales/{m.AnimalId}/controles-sanitarios", new
        {
            m.Resultado,
            m.Observacion,
            Fecha = Hora.Utc(m.Fecha)
        })))
        {
            Correcto(m.Resultado == "RECHAZADO"
                ? "Control registrado. El animal quedó rechazado y no podrá faenarse."
                : "Control registrado. El animal quedó apto para faeneo.");
            return RedirectToAction(nameof(Detalle), new { id = m.AnimalId });
        }
        return View(m);
    }

    // La API no expone GET animales/{id}; se busca en el listado completo.
    private async Task<AnimalDto?> Buscar(Guid id) =>
        (await api.Todos<AnimalDto>("animales")).FirstOrDefault(x => x.Id == id);

    /// <summary>Confirmación de la eliminación (solo con registros.eliminar).</summary>
    [HttpGet, Authorize(Policy = "registros.eliminar")]
    public async Task<IActionResult> Eliminar(Guid id)
    {
        var a = await Buscar(id);
        if (a is null)
            return NotFound();
        return View("Confirmacion", ConfirmacionViewModel.ParaEliminar(id, $"el animal {a.Identificacion}", "/Sanidad",
            "Un animal con una orden planificada o en proceso no se puede eliminar. Si tiene controles u órdenes, queda inactivo en la papelera."));
    }
    /// <summary>Llama al DELETE de la API con el motivo y vuelve con el resultado: definitivo, a la papelera o el rechazo.</summary>
    [HttpPost, Authorize(Policy = "registros.eliminar")]
    public Task<IActionResult> Eliminar(ConfirmacionViewModel m) => EliminarRegistro(api, m, "animales/" + m.Id, "/Sanidad");

    /// <summary>Confirmación de la eliminación de un control sanitario. Valor lleva el animal para volver a su ficha.</summary>
    [HttpGet, Authorize(Policy = "registros.eliminar")]
    public async Task<IActionResult> EliminarControl(Guid id, Guid animalId)
    {
        var a = await Buscar(animalId);
        if (a is null)
            return NotFound();
        var m = ConfirmacionViewModel.ParaEliminar(id, $"un control sanitario del animal {a.Identificacion}", "/Sanidad/Detalle/" + animalId,
            "Solo se elimina el último control de un animal sin órdenes; el animal vuelve al estado del control anterior. Un rechazo que abrió una incidencia se conserva.");
        m.Accion = "EliminarControl";
        m.Valor = animalId.ToString();
        return View("Confirmacion", m);
    }
    /// <summary>Llama al DELETE del control en la API y vuelve a la ficha del animal.</summary>
    [HttpPost, Authorize(Policy = "registros.eliminar")]
    public Task<IActionResult> EliminarControl(ConfirmacionViewModel m) => Guid.TryParse(m.Valor, out var animal)
        ? EliminarRegistro(api, m, $"animales/{animal}/controles-sanitarios/{m.Id}", "/Sanidad/Detalle/" + animal)
        : Task.FromResult<IActionResult>(BadRequest());
}
