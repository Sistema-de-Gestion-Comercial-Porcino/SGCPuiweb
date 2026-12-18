using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SGCP.Web.Models.Dtos;
using SGCP.Web.Models.ViewModels;
using SGCP.Web.Services;
namespace SGCP.Web.Controllers;

/// <summary>
/// Catálogo de tipos de cliente. Cada tipo muestra cuántos clientes tiene y cuánto compró en los últimos 12 meses, para
/// saber a qué segmento le vendemos más (nuestro cliente objetivo).
/// </summary>
[Authorize(Policy = "clientes.consultar")]
public class TiposClienteController(ClientesApi api) : GestionControllerBase
{
    public async Task<IActionResult> Index(Guid? editar)
    {
        var tipos = await api.Get<List<TipoClienteDto>>("tipos-cliente");
        var actual = editar is null ? null : tipos.FirstOrDefault(x => x.Id == editar);
        ViewData["Tipos"] = tipos;
        return View(actual is null ? new TipoClienteFormViewModel() : new TipoClienteFormViewModel { Id = actual.Id, Nombre = actual.Nombre, Descripcion = actual.Descripcion });
    }

    [HttpPost, Authorize(Policy = "clientes.administrar")]
    public async Task<IActionResult> Index(TipoClienteFormViewModel m)
    {
        if (ModelState.IsValid && await Intentar(async () =>
        {
            var cuerpo = new { m.Nombre, m.Descripcion };
            if (m.Id is null) await api.Post<object>("tipos-cliente", cuerpo);
            else await api.Put<object>("tipos-cliente/" + m.Id, cuerpo);
        }))
        {
            Correcto(m.Id is null ? $"Tipo «{m.Nombre}» agregado: ya se puede elegir en la ficha del cliente." : "Tipo actualizado. Sus clientes tienen el nombre nuevo.");
            return RedirectToAction(nameof(Index));
        }
        ViewData["Tipos"] = await api.Get<List<TipoClienteDto>>("tipos-cliente");
        return View(m);
    }

    [HttpPost, Authorize(Policy = "clientes.administrar")]
    public async Task<IActionResult> Estado(Guid id, bool activo)
    {
        try
        {
            await api.Post<object>($"tipos-cliente/{id}/estado", new { Activo = activo });
            Correcto(activo ? "Tipo activado." : "Tipo desactivado: ya no se ofrece para clientes nuevos; los que lo tienen lo conservan.");
        }
        catch (ApiException e) when (e.Estado != 401 && e.Estado != 403) { TempData["Error"] = e.Message; }
        return RedirectToAction(nameof(Index));
    }
}
