using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SGCP.Web.Models.Dtos;
using SGCP.Web.Models.ViewModels;
using SGCP.Web.Services;
namespace SGCP.Web.Controllers;

[Authorize(Policy = "cotizaciones.consultar")]
public class CotizacionesController(CotizacionesApi api) : GestionControllerBase
{
    public async Task<IActionResult> Index(string? busqueda,
            string? filtro,
            int pagina = 1,
            int tamanoPagina = 20) => View(new ListaViewModel<CotizacionDto>
            {
                Busqueda = busqueda ?? "",
                Filtro = filtro ?? "",
                // H-11: «Pendiente de revisión» no es un estado de la API sino una solicitud sin preparar.
                Datos = await api.Get<Pagina<CotizacionDto>>(Query("cotizaciones",
                            busqueda,
                            "estado",
                            filtro == FiltroCotizacion.PendienteRevision ? null : filtro,
                            pagina,
                            tamanoPagina,
                            "pendienteRevision",
                            filtro == FiltroCotizacion.PendienteRevision ? "true" : null))
            });
    public async Task<IActionResult> Detalle(Guid id)
    {
        var c = await api.Get<CotizacionDto>("cotizaciones/" + id);
        if (c.PendienteRevision)
        {
            var productos = await api.Todos<ProductoDto>("productos?activo=true");
            foreach (var d in c.Detalles)
                d.PrecioReferencia = productos.SingleOrDefault(p => p.Id == d.ProductoId)?.PrecioVigente?.PrecioVenta;
        }
        return View(new FichaViewModel<CotizacionDto> { Datos = c });
    }
    [Authorize(Policy = "cotizaciones.solicitar"), Authorize(Roles = "COMPRADOR")]
    public async Task<IActionResult> Solicitar(Guid? id, Guid? productoId, string? seleccion)
    {
        var m = new SolicitudCotizacionViewModel();
        // Desde el QR del producto: la solicitud empieza con ese producto.
        if (id is null && productoId is not null)
            m.Detalles = [new DetalleSolicitudViewModel { ProductoId = productoId.Value, Cantidad = 1 }];
        // Desde «Mi selección» de la tienda: id:cantidad separados por comas.
        if (id is null && Request.Query.TryGetValue("cupon", out var cuponTienda))
            m.Cupon = cuponTienda.ToString();
        if (id is null && SeleccionTienda.Leer(seleccion) is { Count: > 0 } lineas)
            m.Detalles = lineas.Select(x => new DetalleSolicitudViewModel { ProductoId = x.ProductoId, Cantidad = x.Cantidad }).ToList();
        if (id is not null)
        {
            var c = await api.Get<CotizacionDto>("cotizaciones/" + id);
            if (!c.PendienteRevision)
            {
                TempData["Error"] = "Ventas ya preparó esta cotización. Revisa la propuesta y registra tu respuesta.";
                return RedirectToAction(nameof(Detalle), new { id });
            }
            m.Id = id;
            m.Cupon = c.Cupon;
            m.Detalles = c.Detalles.Select(x => new DetalleSolicitudViewModel { ProductoId = x.ProductoId, Cantidad = x.Cantidad }).ToList();
        }
        m.Productos = await api.Todos<ProductoDto>("productos?activo=true");
        return View(m);
    }

    [HttpPost, Authorize(Policy = "cotizaciones.solicitar"), Authorize(Roles = "COMPRADOR")]
    public async Task<IActionResult> Solicitar(SolicitudCotizacionViewModel m)
    {
        Guid id = Guid.Empty;
        if (ModelState.IsValid && await Intentar(async () =>
        {
            var cuerpo = new { detalles = m.Detalles.Select(x => new { x.ProductoId, x.Cantidad }), cupon = m.Cupon?.Trim() ?? "" };
            var r = m.Id is null ? await api.Post<CreadoDto>("cotizaciones/solicitudes", cuerpo)
                : await api.Put<CreadoDto>($"cotizaciones/{m.Id}/solicitud", cuerpo);
            id = r.Id;
        }))
        {
            Correcto("Solicitud enviada a Ventas. Podrás aceptar la cotización cuando te presenten los precios y condiciones.");
            return RedirectToAction(nameof(Detalle), new { id });
        }
        m.Productos = await api.Todos<ProductoDto>("productos?activo=true");
        m.Detalles ??= [];
        if (m.Detalles.Count == 0) m.Detalles.Add(new());
        return View(m);
    }

    private async Task Cargar(CotizacionFormViewModel m) { m.Clientes = await api.Todos<ClienteDto>("clientes?activo=true"); m.Productos = await api.Todos<ProductoDto>("productos?activo=true"); }
    [Authorize(Policy = "cotizaciones.administrar")]
    public async Task<IActionResult> Formulario(Guid? id)
    {
        var m = new CotizacionFormViewModel();
        if (id is not null)
        {
            var c = await api.Get<CotizacionDto>("cotizaciones/" + id);
            m = new()
            {
                Id = id,
                ClienteId = c.ClienteId,
                Canal = c.Canal,
                VigenteHasta = Hora.Local(c.VigenteHasta ?? DateTime.UtcNow.AddDays(1)),
                Detalles = c.Detalles.Select(x => new DetalleFormViewModel
                {
                    ProductoId = x.ProductoId,
                    Cantidad = x.Cantidad,
                    Unidad = x.Unidad,
                    PrecioUnitario = x.PrecioUnitario ?? 0
                })
                    .ToList()
            };
        }
        await Cargar(m);
        if (id is not null)
            foreach (var d in m.Detalles.Where(x => x.PrecioUnitario == 0))
                d.PrecioUnitario = m.Productos.SingleOrDefault(x => x.Id == d.ProductoId)?.PrecioVigente?.PrecioVenta ?? 0;
        return View(m);
    }
    [HttpPost, Authorize(Policy = "cotizaciones.administrar")]
    public async Task<IActionResult> Formulario(CotizacionFormViewModel m)
    {
        Guid id = Guid.Empty;
        if (ModelState.IsValid && await Intentar(async () =>
        {
            var cuerpo = new
            {
                m.ClienteId,
                m.Canal,
                VigenteHasta = Hora.Utc(m.VigenteHasta),
                m.Detalles
            };
            var r = m.Id is null ? await api.Post<CreadoDto>("cotizaciones",
                cuerpo) : await api.Put<CreadoDto>("cotizaciones/" + m.Id,
                cuerpo);
            id = r.Id;
        }))
        { Correcto("Borrador guardado. Preséntalo para registrar la respuesta del cliente."); return RedirectToAction(nameof(Detalle), new { id }); }
        await Cargar(m);
        return View(m);
    }
    [HttpPost, Authorize(Policy = "cotizaciones.administrar")] public async Task<IActionResult> Presentar(Guid id) { try { await api.Post<object>($"cotizaciones/{id}/presentar"); Correcto("Cotización presentada."); } catch (ApiException e) when (e.Estado == 409) { TempData["Error"] = e.Message; } return RedirectToAction(nameof(Detalle), new { id }); }
    [Authorize(Policy = "cotizaciones.responder")]
    public async Task<IActionResult> Responder(Guid id, string valor)
    {
        var c = await api.Get<CotizacionDto>("cotizaciones/" + id);
        return View("Confirmacion", new ConfirmacionViewModel
        {
            Id = id,
            Valor = valor,
            Accion = "Responder",
            Titulo = valor == "aceptar" ? (User.IsInRole("COMPRADOR") ? "Aceptar cotización" : "Registrar aceptación") : "Registrar rechazo o cambios",
            Mensaje = c.Codigo + " · " + c.Cliente + ". La respuesta se conservará en el historial. Rechazar no crea un pedido.",
            MotivoRequerido = valor != "aceptar",
            Volver = "/Cotizaciones/Detalle/" + id
        });
    }
    [HttpPost, Authorize(Policy = "cotizaciones.responder")]
    public async Task<IActionResult> Responder(ConfirmacionViewModel m)
    {
        if (m.Valor != "aceptar"
        && string.IsNullOrWhiteSpace(m.Motivo))
            ModelState.AddModelError("Motivo",
            "Escribe el motivo.");
        if (!ModelState.IsValid
                                        || !await Intentar(async () => await api.Post<object>($"cotizaciones/{m.Id}/" + (m.Valor == "aceptar" ? "aceptar" : "rechazar"), new { m.Motivo })))
            return View("Confirmacion",
            m);
        Correcto("Respuesta registrada.");
        return RedirectToAction(nameof(Detalle),
            new { id = m.Id });
    }
    /// <summary>Sprint 6 · El comprador cancela su solicitud o cotización mientras no sea pedido.</summary>
    [Authorize(Policy = "cotizaciones.solicitar"), Authorize(Roles = "COMPRADOR")]
    public async Task<IActionResult> Cancelar(Guid id)
    {
        var c = await api.Get<CotizacionDto>("cotizaciones/" + id);
        return View("Confirmacion", new ConfirmacionViewModel
        {
            Id = id,
            Accion = "Cancelar",
            Titulo = c.PendienteRevision || c.Estado == "BORRADOR" ? "Cancelar solicitud" : "Cancelar cotización",
            Mensaje = c.Codigo + ". Ventas verá que la cancelaste y no se preparará ningún pedido. Si después la necesitas, puedes pedir otra.",
            MotivoOpcional = "¿Por qué la cancelas? (opcional)",
            Volver = "/Cotizaciones/Detalle/" + id
        });
    }
    [HttpPost, Authorize(Policy = "cotizaciones.solicitar"), Authorize(Roles = "COMPRADOR")]
    public async Task<IActionResult> Cancelar(ConfirmacionViewModel m)
    {
        if (!await Intentar(async () => await api.Post<object>($"cotizaciones/{m.Id}/cancelar-solicitud", new { Motivo = string.IsNullOrWhiteSpace(m.Motivo) ? null : m.Motivo.Trim() })))
            return View("Confirmacion", m);
        Correcto("Listo, la cancelaste.");
        return RedirectToAction(nameof(Detalle), new { id = m.Id });
    }
    [Authorize(Policy = "cotizaciones.administrar")]
    public IActionResult NuevaVersion(Guid id) => View("Confirmacion", new ConfirmacionViewModel
    {
        Id = id,
        Accion = "NuevaVersion",
        Titulo = "Preparar una nueva versión",
        Mensaje = "Se conserva la versión anterior. El nuevo borrador tendrá vigencia inicial de 24 horas, que podrás editar antes de presentarlo.",
        Volver = "/Cotizaciones/Detalle/" + id
    });
    [HttpPost, Authorize(Policy = "cotizaciones.administrar")]
    public async Task<IActionResult> NuevaVersion(ConfirmacionViewModel m)
    {
        Guid id = Guid.Empty;
        if (!await Intentar(async () => id = (await api.Post<CreadoDto>($"cotizaciones/{m.Id}/nueva-version", new { vigenteHasta = DateTime.UtcNow.AddDays(1) })).Id))
            return View("Confirmacion",
            m);
        return RedirectToAction(nameof(Formulario),
            new { id });
    }

    /// <summary>Confirmación de la eliminación (solo con registros.eliminar).</summary>
    [HttpGet, Authorize(Policy = "registros.eliminar")]
    public async Task<IActionResult> Eliminar(Guid id)
    {
        var c = await api.Get<CotizacionDto>("cotizaciones/" + id);
        return View("Confirmacion", ConfirmacionViewModel.ParaEliminar(id, $"la cotización {c.Codigo}", "/Cotizaciones",
            "Una cotización con un pedido vigente no se puede eliminar: cancela primero el pedido. Un borrador se borra con sus productos; una ya presentada o respondida queda en la papelera."));
    }
    /// <summary>Llama al DELETE de la API con el motivo y vuelve con el resultado: definitivo, a la papelera o el rechazo.</summary>
    [HttpPost, Authorize(Policy = "registros.eliminar")]
    public Task<IActionResult> Eliminar(ConfirmacionViewModel m) => EliminarRegistro(api, m, "cotizaciones/" + m.Id, "/Cotizaciones");
}

/// <summary>Sprint 6 · La selección de la tienda llega como «id:cantidad,id:cantidad». Lo que no se entiende se descarta.</summary>
public static class SeleccionTienda
{
    public static List<(Guid ProductoId, decimal Cantidad)> Leer(string? valor)
    {
        var lineas = new List<(Guid, decimal)>();
        foreach (var parte in (valor ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Take(30))
        {
            var datos = parte.Split(':');
            if (datos.Length == 2 && Guid.TryParse(datos[0], out var id)
                && decimal.TryParse(datos[1], System.Globalization.NumberStyles.Number, System.Globalization.CultureInfo.InvariantCulture, out var cantidad)
                && cantidad > 0 && cantidad <= 100000 && lineas.All(x => x.Item1 != id))
                lineas.Add((id, Math.Round(cantidad, 3)));
        }
        return lineas;
    }
}
