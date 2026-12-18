using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SGCP.Web.Models.Dtos;
using SGCP.Web.Models.ViewModels;
using SGCP.Web.Services;
namespace SGCP.Web.Controllers;

[Authorize(Policy = "clientes.consultar")]
public class ClientesController(ClientesApi api) : GestionControllerBase
{
    public async Task<IActionResult> Index(string? busqueda,
            string? filtro,
            string? extra,
            int pagina = 1,
            int tamanoPagina = 20) => View(new ListaViewModel<ClienteDto>
            {
                Busqueda = busqueda ?? "",
                Filtro = filtro ?? "",
                Extra = extra ?? "",
                Datos = await api.Get<Pagina<ClienteDto>>(Query("clientes",
                            busqueda,
                            "activo",
                            filtro,
                            pagina,
                            tamanoPagina,
                            "tipo",
                            extra))
            });
    public async Task<IActionResult> Detalle(Guid id) => View(new FichaViewModel<ClienteDto> { Datos = await api.Get<ClienteDto>("clientes/" + id), Pedidos = User.HasClaim("permiso", "pedidos.consultar") ? (await api.Get<Pagina<PedidoDto>>("pedidos?clienteId=" + id)).Elementos : [] });
    [Authorize(Policy = "clientes.administrar")]
    public async Task<IActionResult> Formulario(Guid? id)
    {
        var m = id is null ? new ClienteFormViewModel() : Convertir<ClienteFormViewModel>(await api.Get<ClienteDto>("clientes/" + id));
        await CargarTipos(m);
        return View(m);
    }
    [HttpPost, Authorize(Policy = "clientes.administrar")]
    public async Task<IActionResult> Formulario(ClienteFormViewModel m)
    {
        Guid? creado = null;
        if (ModelState.IsValid && await Intentar(async () =>
        {
            if (m.Id is null)
                creado = (await api.Post<ClienteDto>("clientes", m)).Id;
            else
                await api.Put<object>("clientes/" + m.Id, m);
        }))
        {
            if (creado is Guid nuevo)
            {
                Correcto("Cliente registrado. Si quiere ver sus pedidos y saldo desde su celular, usa «Invitar al portal» y envíale el código.");
                return RedirectToAction(nameof(Detalle), new { id = nuevo });
            }
            Correcto("Ficha de cliente guardada.");
            return RedirectToAction(nameof(Detalle), new { id = m.Id });
        }
        await CargarTipos(m);
        return View(m);
    }

    /// <summary>Tipos activos del catálogo; si el cliente tiene uno desactivado, se conserva en la lista para no cambiárselo sin querer.</summary>
    private async Task CargarTipos(ClienteFormViewModel m)
    {
        var tipos = (await api.Get<List<TipoClienteDto>>("tipos-cliente")).OrderBy(x => x.Nombre).ToList();
        var opciones = tipos.Where(x => x.Activo || x.Nombre == m.Tipo).Select(x => x.Nombre).ToList();
        if (m.Id is null && !opciones.Contains(m.Tipo) && opciones.Count > 0)
            m.Tipo = opciones.Contains("Consumidor final") ? "Consumidor final" : opciones[0];
        ViewData["Tipos"] = opciones;
    }

    /// <summary>Genera un código de un solo uso para que el cliente active su cuenta del portal. El código se muestra una sola vez.</summary>
    [HttpPost, Authorize(Policy = "clientes.administrar")]
    public async Task<IActionResult> InvitarPortal(Guid id)
    {
        InvitacionPortalDto? r = null;
        if (!await Intentar(async () => r = await api.Post<InvitacionPortalDto>($"clientes/{id}/invitacion-portal")))
        {
            TempData["Error"] = string.Join(" ", ModelState.Values.SelectMany(x => x.Errors).Select(x => x.ErrorMessage).Distinct());
            return RedirectToAction(nameof(Detalle), new { id });
        }
        return View("Invitacion", r);
    }
    [Authorize(Policy = "clientes.administrar")]
    public async Task<IActionResult> Estado(Guid id, string valor)
    {
        var c = await api.Get<ClienteDto>("clientes/" + id);
        return View("Confirmacion", new ConfirmacionViewModel
        {
            Id = id,
            Valor = valor,
            Titulo = valor == "true" ? "Activar cliente" : "Desactivar cliente",
            Mensaje = c.Nombre + ". Se revisarán pedidos, cotizaciones y cuentas pendientes antes de desactivar. Su historial se conserva.",
            Volver = "/Clientes"
        });
    }
    [HttpPost, Authorize(Policy = "clientes.administrar")] public async Task<IActionResult> Estado(ConfirmacionViewModel m) { if (!await Intentar(async () => await api.Post<object>($"clientes/{m.Id}/" + (m.Valor == "true" ? "activar" : "desactivar")))) return View("Confirmacion", m); Correcto("Estado del cliente actualizado."); return RedirectToAction(nameof(Index)); }

    /// <summary>Confirmación de la eliminación (solo con registros.eliminar).</summary>
    [HttpGet, Authorize(Policy = "registros.eliminar")]
    public async Task<IActionResult> Eliminar(Guid id)
    {
        var c = await api.Get<ClienteDto>("clientes/" + id);
        return View("Confirmacion", ConfirmacionViewModel.ParaEliminar(id, $"el cliente «{c.Nombre}»", "/Clientes",
            "Un cliente con pedidos abiertos, cotizaciones pendientes o saldo no se puede eliminar. Si tiene historial, sus cuentas de comprador se deshabilitan."));
    }
    /// <summary>Llama al DELETE de la API con el motivo y vuelve con el resultado: definitivo, a la papelera o el rechazo.</summary>
    [HttpPost, Authorize(Policy = "registros.eliminar")]
    public Task<IActionResult> Eliminar(ConfirmacionViewModel m) => EliminarRegistro(api, m, "clientes/" + m.Id, "/Clientes");
}
