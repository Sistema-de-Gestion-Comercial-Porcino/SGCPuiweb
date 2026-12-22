using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SGCP.Web.Models.Dtos;
using SGCP.Web.Models.ViewModels;
using SGCP.Web.Services;
namespace SGCP.Web.Controllers;

// Sprint 6 · «Por avisar», plantillas de WhatsApp y «Cómo va tu negocio».

public record MensajeEnviadoForm(string Clave, string Referencia, Guid? ClienteId);

/// <summary>
/// «Por avisar»: a qué clientes les falta un mensaje, con el texto listo. Al tocar «Enviar por WhatsApp» se abre WhatsApp y
/// queda registrado; «Ya está» lo quita de la lista sin enviar. Las plantillas las cambia quien administra clientes.
/// </summary>
[Authorize(Policy = "clientes.consultar")]
public class MensajesController(ClientesApi api, PlantillasMensajes plantillas) : GestionControllerBase
{
    public async Task<IActionResult> Index()
    {
        var todos = await api.Get<List<PendienteMensajeDto>>("mensajes/pendientes");
        var f = this.Filtrar("Buscar por cliente, teléfono o detalle…",
            selects: FiltrosLista.DeCodigos("tipo", "Qué avisar", "Todos los avisos", todos.Select(x => x.Tipo).Order(), x => x));
        var filtrados = todos.Where(x => f.Coincide(x.Cliente, x.Telefono, x.Detalle, x.Mensaje) && f.Es("tipo", x.Tipo)).ToList();
        ViewData["PorTipo"] = filtrados.GroupBy(x => x.Tipo).ToDictionary(x => x.Key, x => x.Count());
        return View(this.Paginar(f, filtrados, todos.Count));
    }

    [HttpPost]
    public async Task<IActionResult> Omitir(string clave, string referencia, Guid? clienteId)
    {
        if (await Intentar(() => api.Post<object>("mensajes/enviados", new { clave, referencia, clienteId, omitido = true })))
            Correcto("Quitado de la lista.");
        else
            TempData["Error"] = "No se pudo quitar de la lista.";
        return RedirectToAction(nameof(Index));
    }

    public async Task<IActionResult> Plantillas(string? editar)
    {
        ViewData["Editar"] = editar;
        return View(ListarPlantillas(await plantillas.Todas(), editar ?? Request.Query["ver"].FirstOrDefault()));
    }

    /// <summary>Plantillas filtradas y paginadas; la que se está editando siempre queda en la página que se muestra.</summary>
    private List<PlantillaDto> ListarPlantillas(List<PlantillaDto> todas, string? editar)
    {
        var f = this.Filtrar("Buscar por nombre, uso o texto…",
            selects: FiltrosLista.SiNo("cambiada", "Texto", "Cambiadas y originales", "Cambiadas", "Con el texto original"));
        var filtradas = todas.Where(x => f.Coincide(x.Nombre, x.Uso, x.Texto) && f.Es("cambiada", x.Personalizada ? "true" : "false")).ToList();
        var indice = editar is null ? -1 : filtradas.FindIndex(x => x.Clave == editar);
        if (indice >= 0)
            f.Pagina = indice / f.TamanoPagina + 1;
        return this.Paginar(f, filtradas, todas.Count);
    }

    [HttpPost, Authorize(Policy = "clientes.administrar")]
    public async Task<IActionResult> Plantillas(string clave, string texto)
    {
        if (await Intentar(() => api.Put<PlantillaDto>($"mensajes/plantillas/{Uri.EscapeDataString(clave)}", new { texto = (texto ?? "").Trim() })))
        {
            plantillas.Renovar();
            Correcto("Plantilla guardada. Los próximos mensajes ya salen con este texto.");
            return Redirect("/Mensajes/Plantillas?ver=" + Uri.EscapeDataString(clave) + "#" + clave);
        }
        plantillas.Renovar();
        ViewData["Editar"] = clave;
        ViewData["TextoEnviado"] = texto;
        return View(ListarPlantillas(await plantillas.Todas(), clave));
    }

    [HttpPost, Authorize(Policy = "clientes.administrar")]
    public async Task<IActionResult> Restaurar(string clave)
    {
        if (await Intentar(() => api.Pedir<PlantillaDto>(HttpMethod.Delete, $"mensajes/plantillas/{Uri.EscapeDataString(clave)}")))
            Correcto("La plantilla volvió a su texto original.");
        plantillas.Renovar();
        return Redirect("/Mensajes/Plantillas#" + clave);
    }
}

/// <summary>Registro de un mensaje enviado desde cualquier pantalla: la página lo llama al abrir WhatsApp. El repartidor y
/// cobranza también avisan, por eso basta con iniciar sesión (el comprador no).</summary>
[Authorize]
public class MensajeEnviadoController(ClientesApi api) : Controller
{
    [HttpPost("/Mensajes/Enviado")]
    public async Task<IActionResult> Enviado([FromBody] MensajeEnviadoForm m)
    {
        if (User.IsInRole("COMPRADOR"))
            return Forbid();
        try
        {
            await api.Post<object>("mensajes/enviados", new { m.Clave, m.Referencia, m.ClienteId });
            return NoContent();
        }
        catch (ApiException e) { return StatusCode(e.Estado is >= 400 and < 600 ? e.Estado : 502); }
    }
}

/// <summary>«Cómo va tu negocio»: para quien maneja dinero (dueño, finanzas, ventas).</summary>
[Authorize(Policy = "saldos.consultar")]
public class NegocioController(CobranzaApi api) : GestionControllerBase
{
    public async Task<IActionResult> Index(string? mes, int dias = 30)
    {
        dias = dias is 7 or 30 or 90 or 365 ? dias : 30;
        try
        {
            return View(await api.Get<NegocioDto>($"negocio?dias={dias}" + (string.IsNullOrWhiteSpace(mes) ? "" : "&mes=" + Uri.EscapeDataString(mes))));
        }
        catch (ApiException e) when (e.Estado == 400)
        {
            TempData["Error"] = "Elige uno de los últimos 12 meses.";
            return RedirectToAction(nameof(Index), new { dias });
        }
    }
}
