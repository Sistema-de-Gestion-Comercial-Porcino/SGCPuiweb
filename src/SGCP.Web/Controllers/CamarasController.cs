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

    [Authorize(Policy = "inventario.administrar")]
    public IActionResult Formulario() => View(new CamaraFormViewModel());

    [HttpPost, Authorize(Policy = "inventario.administrar")]
    public async Task<IActionResult> Formulario(CamaraFormViewModel m)
    {
        if (m.Tipo != "AMBIENTE" && (m.TemperaturaMinima is null || m.TemperaturaMaxima is null))
            ModelState.AddModelError(m.TemperaturaMinima is null ? nameof(m.TemperaturaMinima) : nameof(m.TemperaturaMaxima),
                "Indica la temperatura mínima y la máxima.");
        if (!ModelState.IsValid)
            return View(m);
        var error = await IntentarConCodigo(async () => await api.Post<CreadoDto>("camaras", Cuerpo(m)));
        if (error is null)
        {
            Correcto($"Cámara «{m.Nombre.Trim()}» registrada.");
            return RedirectToAction(nameof(Index));
        }
        ErrorEnCampo(error);
        return View(m);
    }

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
