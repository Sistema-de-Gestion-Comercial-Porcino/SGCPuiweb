using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SGCP.Web.Models.Dtos;
using SGCP.Web.Models.ViewModels;
using SGCP.Web.Services;
namespace SGCP.Web.Controllers;

public abstract class GestionControllerBase : Controller
{
    protected async Task<bool> Intentar(Func<Task> accion, Func<ApiException, ApiException>? adaptar = null)
    {
        try
        { await accion(); return true; }
        catch (ApiException e) when (e.Estado != 401
        && e.Estado != 403)
        { ErroresFormulario.Agregar(ModelState, adaptar is null ? e : adaptar(e)); return false; }
    }
    /// <summary>Como Intentar, pero devuelve el error de la API para que la pantalla pueda traducir su código.</summary>
    protected async Task<ApiException?> IntentarConCodigo(Func<Task> accion)
    {
        try
        { await accion(); return null; }
        catch (ApiException e) when (e.Estado != 401 && e.Estado != 403)
        { ErroresFormulario.Agregar(ModelState, e, incluirResumen: false); return e; }
    }
    protected void Correcto(string texto) => TempData["Exito"] = texto;

    /// <summary>Texto para la persona según lo que hizo la API: borrado definitivo o a la papelera, con los vínculos.</summary>
    public static string MensajeEliminacion(EliminacionDto r) => r.Modo == "FISICO"
        ? "Se eliminó definitivamente."
        : "Se movió a la papelera porque tiene: " + string.Join(", ", r.Vinculos) + ".";

    /// <summary>
    /// POST común de las confirmaciones de eliminación: llama al DELETE de la API con el motivo y vuelve al listado con el
    /// resultado. Si la API lo rechaza (por ejemplo, un producto con stock) la confirmación se muestra otra vez con el error.
    /// </summary>
    protected async Task<IActionResult> EliminarRegistro(ClienteApiBase api, ConfirmacionViewModel m, string ruta, string volver)
    {
        if (string.IsNullOrWhiteSpace(m.Motivo))
            ModelState.AddModelError(nameof(m.Motivo), "Escribe el motivo de la eliminación.");
        EliminacionDto? r = null;
        if (ModelState.IsValid && await Intentar(async () => r = await api.Eliminar(ruta, m.Motivo)))
        {
            Correcto(MensajeEliminacion(r!));
            return LocalRedirect(volver);
        }
        return View("Confirmacion", m);
    }
    protected string Query(string ruta,
            string? busqueda,
            string? nombreFiltro,
            string? filtro,
            int pagina,
            int tamano,
            string? extraNombre = null,
            string? extra = null) => Microsoft.AspNetCore.WebUtilities.QueryHelpers.AddQueryString(ruta,
            new Dictionary<string,
            string?> { { "busqueda", busqueda },
                    { nombreFiltro ?? "filtro", filtro },
                    { "pagina", pagina.ToString() },
                    { "tamanoPagina", tamano.ToString() },
                    { extraNombre ?? "extra", extra } });
    protected static T Convertir<T>(object valor) => System.Text.Json.JsonSerializer.Deserialize<T>(System.Text.Json.JsonSerializer.Serialize(valor))!;
}
