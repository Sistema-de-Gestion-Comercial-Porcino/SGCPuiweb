using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SGCP.Web.Models.Dtos;
using SGCP.Web.Models.ViewModels;
using SGCP.Web.Services;
namespace SGCP.Web.Controllers;

/// <summary>Cámaras y lugares de almacén (S-F): listado con ocupación, alta, edición, estado, eliminación y detalle.</summary>
[Authorize(Policy = "inventario.consultar")]
public class CamarasController(CamarasApi api) : GestionControllerBase
{
    /// <summary>Listado con búsqueda por código o nombre (la API no distingue mayúsculas ni tildes).</summary>
    public async Task<IActionResult> Index(string? busqueda, int pagina = 1, int tamanoPagina = 20) => View(new ListaViewModel<CamaraDto>
    {
        Busqueda = busqueda ?? "",
        Datos = await api.Get<Pagina<CamaraDto>>(Query("camaras", busqueda, null, null, pagina, tamanoPagina))
    });

    /// <summary>Ficha de la cámara con su ocupación y los lotes que contiene.</summary>
    public async Task<IActionResult> Detalle(Guid id)
    {
        ViewData["Camara"] = await api.Get<CamaraDto>("camaras/" + id);
        return View(await api.Get<OcupacionCamaraDto>($"camaras/{id}/ocupacion"));
    }

    [Authorize(Policy = "inventario.administrar")]
    public async Task<IActionResult> Formulario(Guid? id)
    {
        if (id is null)
            return View(new CamaraFormViewModel());
        var c = await api.Get<CamaraDto>("camaras/" + id);
        return View(new CamaraFormViewModel
        {
            Id = c.Id,
            Codigo = c.Codigo,
            Nombre = c.Nombre,
            Tipo = c.Tipo,
            CapacidadKg = c.CapacidadKg,
            TemperaturaMinima = c.TemperaturaMinima,
            TemperaturaMaxima = c.TemperaturaMaxima
        });
    }

    [HttpPost, Authorize(Policy = "inventario.administrar")]
    public async Task<IActionResult> Formulario(CamaraFormViewModel m)
    {
        if (m.Tipo != "AMBIENTE" && (m.TemperaturaMinima is null || m.TemperaturaMaxima is null))
            ModelState.AddModelError(m.TemperaturaMinima is null ? nameof(m.TemperaturaMinima) : nameof(m.TemperaturaMaxima),
                "Indica la temperatura mínima y la máxima.");
        if (!ModelState.IsValid)
            return View(m);
        // Al editar, si la capacidad baja de lo ocupado la API responde CAMARA_CAPACIDAD_MENOR_A_OCUPADO en el campo capacidad.
        var error = await IntentarConCodigo(async () =>
        {
            if (m.Id is null)
                await api.Post<CreadoDto>("camaras", Cuerpo(m));
            else
                await api.Put<CreadoDto>("camaras/" + m.Id, Cuerpo(m));
        });
        if (error is null)
        {
            Correcto(m.Id is null ? $"Cámara «{m.Nombre.Trim()}» registrada." : $"Cámara «{m.Nombre.Trim()}» actualizada.");
            return RedirectToAction(nameof(Index));
        }
        ErrorEnCampo(error);
        return View(m);
    }

    /// <summary>Confirmación para activar o desactivar. Una cámara con stock no se desactiva (CAMARA_CON_STOCK).</summary>
    [Authorize(Policy = "inventario.administrar")]
    public async Task<IActionResult> Estado(Guid id, string valor)
    {
        var c = await api.Get<CamaraDto>("camaras/" + id);
        var activar = valor == "true";
        return View("Confirmacion", new ConfirmacionViewModel
        {
            Id = id,
            Valor = valor,
            Titulo = activar ? "Activar cámara" : "Desactivar cámara",
            Mensaje = activar
                ? $"«{c.Nombre}» ({c.Codigo}) vuelve a aparecer al confirmar entradas y al registrar el frío."
                : $"«{c.Nombre}» ({c.Codigo}) deja de recibir lotes. Solo se puede desactivar si ya no guarda stock; su historial se conserva.",
            Volver = "/Camaras"
        });
    }

    [HttpPost, Authorize(Policy = "inventario.administrar")]
    public async Task<IActionResult> Estado(ConfirmacionViewModel m)
    {
        if (!await Intentar(async () => await api.Post<object>($"camaras/{m.Id}/estado", new { Activo = m.Valor == "true" })))
            return View("Confirmacion", m);
        Correcto(m.Valor == "true" ? "Cámara activada." : "Cámara desactivada. Su historial se conserva.");
        return RedirectToAction(nameof(Index));
    }

    /// <summary>Confirmación de la eliminación (solo con registros.eliminar).</summary>
    [HttpGet, Authorize(Policy = "registros.eliminar")]
    public async Task<IActionResult> Eliminar(Guid id)
    {
        var c = await api.Get<CamaraDto>("camaras/" + id);
        return View("Confirmacion", ConfirmacionViewModel.ParaEliminar(id, $"la cámara «{c.Nombre}» ({c.Codigo})", "/Camaras",
            "Una cámara que todavía guarda stock no se puede eliminar. Si tuvo existencias o lecturas de frío, queda inactiva en la papelera."));
    }

    /// <summary>Llama al DELETE de la API con el motivo y vuelve con el resultado: definitivo, a la papelera o el rechazo.</summary>
    [HttpPost, Authorize(Policy = "registros.eliminar")]
    public Task<IActionResult> Eliminar(ConfirmacionViewModel m) => EliminarRegistro(api, m, "camaras/" + m.Id, "/Camaras");

    private static object Cuerpo(CamaraFormViewModel m) => new
    {
        Codigo = m.Codigo.Trim(),
        Nombre = m.Nombre.Trim(),
        m.Tipo,
        m.CapacidadKg,
        TemperaturaMinima = m.Tipo == "AMBIENTE" ? null : m.TemperaturaMinima,
        TemperaturaMaxima = m.Tipo == "AMBIENTE" ? null : m.TemperaturaMaxima
    };

    /// <summary>Pone el error de la API junto al campo que lo causó, según su código.</summary>
    private void ErrorEnCampo(ApiException e)
    {
        var campo = e.Codigo switch
        {
            "CAMARA_CODIGO_REPETIDO" => nameof(CamaraFormViewModel.Codigo),
            "CAMARA_CAPACIDAD_INVALIDA" or "CAMARA_CAPACIDAD_MENOR_A_OCUPADO" => nameof(CamaraFormViewModel.CapacidadKg),
            "CAMARA_RANGO_INVALIDO" or "CAMARA_RANGO_REQUERIDO" => nameof(CamaraFormViewModel.TemperaturaMinima),
            _ => ""
        };
        ModelState.AddModelError(campo, e.Message);
    }
}
