using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SGCP.Web.Models.Dtos;
using SGCP.Web.Models.ViewModels;
using SGCP.Web.Services;
namespace SGCP.Web.Controllers;

[Authorize(Policy = "pedidos.consultar")]
public class PedidosController(PedidosApi api, CobranzaApi cobranzaApi) : GestionControllerBase
{
    public async Task<IActionResult> Index(string? busqueda,
            string? filtro,
            string? entrega,
            int pagina = 1,
            int tamanoPagina = 20) => View(new ListaViewModel<PedidoDto>
            {
                Busqueda = busqueda ?? "",
                Filtro = filtro ?? "",
                Datos = await api.Get<Pagina<PedidoDto>>(Query("pedidos",
                            busqueda,
                            "estadoComercial",
                            filtro,
                            pagina,
                            tamanoPagina,
                            "estadoEntrega",
                            string.IsNullOrEmpty(entrega) ? null : entrega)),
                Extra = entrega ?? ""
            });
    public async Task<IActionResult> Detalle(Guid id)
    {
        var m = new FichaViewModel<PedidoDto>
        {
            Datos = await api.Get<PedidoDto>("pedidos/" + id),
            // RF-20: los cargos de producto y de servicio se muestran por separado, nunca sumados en una línea.
            Cargos = User.HasClaim("permiso", "cargos.administrar") ? await api.Todos<CargoDto>($"cargos?pedidoId={id}") : []
        };
        if (User.HasClaim("permiso", "fiscal.administrar"))
        {
            try
            { m.Fiscal = await api.Get<ComprobanteFiscalDto>($"pedidos/{id}/registro-fiscal"); }
            catch (ApiException e) when (e.Estado == 404) { }
        }
        // Trazabilidad: de qué lotes sale cada línea, para quien consulta inventario.
        if (User.HasClaim("permiso", "inventario.consultar") && !User.IsInRole("COMPRADOR"))
        {
            try
            { ViewBag.Lotes = await api.Get<List<LoteDePedidoDto>>($"trazabilidad/pedidos/{id}/lotes"); }
            catch (ApiException) { }
        }
        // Sprint 6 · Barra de estado y enlace de seguimiento (el mismo que ve el cliente sin iniciar sesión).
        if (m.Datos.CodigoSeguimiento is { } codigo)
        {
            try
            { ViewBag.Seguimiento = await api.Get<SeguimientoDto>("seguimiento/" + codigo); }
            catch (ApiException) { }
            if (User.HasClaim("permiso", "clientes.consultar"))
            {
                try
                { ViewBag.TelefonoCliente = (await api.Get<ClienteDto>("clientes/" + m.Datos.ClienteId)).Telefono; }
                catch (ApiException) { }
            }
        }
        // La nota se consulta solo con permiso para verla: un perfil sin saldos.consultar no ve el bloque.
        if (m.Datos.EstadoEntrega == "ENTREGADA" && (User.HasClaim("permiso", "saldos.consultar") || User.IsInRole("COMPRADOR")))
        {
            try
            { ViewBag.NotaVenta = await cobranzaApi.Get<NotaVentaDto>($"pedidos/{id}/nota-venta"); }
            catch (ApiException e) when (e.Estado == 404) { }
        }
        return View(m);
    }

    /// <summary>
    /// RF-11 condicional. No hay proveedor fiscal confirmado (Decisiones.md, 11/11/2026): se registra la operación
    /// SIN_PROVEEDOR con una referencia única, sin número fiscal. Repetirlo devuelve el mismo registro.
    /// </summary>
    [HttpPost, Authorize(Policy = "fiscal.administrar")]
    public async Task<IActionResult> RegistroFiscal(Guid id)
    {
        ComprobanteFiscalDto? r = null;
        if (await Intentar(async () => r = await api.Post<ComprobanteFiscalDto>($"pedidos/{id}/registro-fiscal")))
            Correcto($"Operación registrada sin comprobante fiscal. Referencia {r?.ReferenciaUnica}: la venta sigue su curso.");
        else
            TempData["Error"] = string.Join(" ", ModelState.Values.SelectMany(x => x.Errors).Select(x => x.ErrorMessage));
        return RedirectToAction(nameof(Detalle), new { id });
    }
    /// <summary>H-04 · Resolución comercial de la entrega observada (o despachada) del pedido.</summary>
    [Authorize(Policy = "cargos.administrar")]
    public async Task<IActionResult> Resolver(Guid id)
    {
        var p = await api.Get<PedidoDto>("pedidos/" + id);
        if (!EstadoPedido.PuedeResolver(p))
        {
            TempData["Error"] = "Este pedido no tiene una entrega observada ni despachada por resolver.";
            return RedirectToAction(nameof(Detalle), new { id });
        }
        return View(await CompletarResolucion(new ResolucionFormViewModel { PedidoId = id }, p));
    }

    [HttpPost, Authorize(Policy = "cargos.administrar")]
    public async Task<IActionResult> Resolver(ResolucionFormViewModel m)
    {
        var p = await api.Get<PedidoDto>("pedidos/" + m.PedidoId);
        await CompletarResolucion(m, p);
        ModelState.Remove(nameof(m.Descripcion));
        if (m.ErrorDescuento() is { } excede)
            ModelState.AddModelError(nameof(m.Importe), excede);
        if (ModelState.IsValid && await Intentar(async () => await api.Post<object>($"entregas/{m.EntregaId}/resolucion", m.Peticion())))
        {
            Correcto("Resolución registrada: la entrega quedó resuelta y el saldo refleja lo acordado.");
            return RedirectToAction(nameof(Detalle), new { id = m.PedidoId });
        }
        return View(m);
    }

    private async Task<ResolucionFormViewModel> CompletarResolucion(ResolucionFormViewModel m, PedidoDto p)
    {
        m.EntregaId = p.EntregaId ?? Guid.Empty;
        m.VersionActual = p.VersionEntrega ?? 0;
        m.Descripcion = p.Codigo + " · " + p.Cliente;
        m.EstadoEntrega = p.EstadoEntrega ?? "";
        m.Observacion = p.ObservacionEntrega ?? "";
        var cargos = await api.Todos<CargoDto>($"cargos?pedidoId={p.Id}");
        m.Cargos = cargos.Where(c => c.Tipo == "PRODUCTO" && !c.Anulado).ToList();
        m.Saldo = (await api.Get<SaldosDto>($"saldos?pedidoId={p.Id}")).Total;
        return m;
    }

    [Authorize(Policy = "cargos.administrar")]
    public async Task<IActionResult> Servicio(Guid id)
    {
        var p = await api.Get<PedidoDto>("pedidos/" + id);
        return View(new ServicioFormViewModel { PedidoId = id, Codigo = p.Codigo + " · " + p.Cliente });
    }
    [HttpPost, Authorize(Policy = "cargos.administrar")]
    public async Task<IActionResult> Servicio(ServicioFormViewModel m)
    {
        if (ModelState.IsValid && await Intentar(async () => await api.Post<CreadoDto>("cargos", new
        {
            m.PedidoId,
            m.Concepto,
            m.Importe,
            m.AcuerdoServicio,
            PrestadoEn = Hora.Utc(m.PrestadoEn)
        })))
        {
            Correcto("Cargo de servicio registrado por separado del cargo de productos.");
            return RedirectToAction(nameof(Detalle), new { id = m.PedidoId });
        }
        return View(m);
    }
    [Authorize(Policy = "pedidos.administrar")]
    public async Task<IActionResult> Confirmar(Guid cotizacionId)
    {
        var c = await api.Get<CotizacionDto>("cotizaciones/" + cotizacionId);
        // M-01: se propone la condición habitual del cliente; quien confirma puede cambiarla.
        string? habitual = null;
        try
        { habitual = (await api.Get<ClienteDto>("clientes/" + c.ClienteId)).CondicionHabitual; }
        catch (ApiException e) when (e.Estado is 403 or 404) { }
        return View(new ConfirmarPedidoViewModel
        {
            CotizacionId = cotizacionId,
            Codigo = c.Codigo,
            Cliente = c.Cliente,
            Total = c.Total ?? 0,
            CondicionPago = ConfirmarPedidoViewModel.CondicionPropuesta(habitual)
        });
    }
    [HttpPost, Authorize(Policy = "pedidos.administrar")]
    public async Task<IActionResult> Confirmar(ConfirmarPedidoViewModel m)
    {
        PedidoConfirmadoDto? r = null;
        if (ModelState.IsValid
        && await Intentar(async () => r = await api.Post<PedidoConfirmadoDto>("pedidos", new
        {
            m.CotizacionId,
            FechaComprometida = Hora.Utc(m.FechaComprometida),
            m.CondicionPago
        })))
        {
            var texto = MensajeConfirmado(r!);
            // El contado elegido al confirmar queda también como condición acordada: sin ella Cobranza lo mostraba
            // «sin condición» y el pedido no se podía despachar aunque estuviera pagado.
            if (m.CondicionPago == "CONTADO" && !r!.CondicionRegistrada && User.HasClaim("permiso", "pagos.administrar"))
            {
                try { await api.Post<CreadoDto>($"pedidos/{r!.Id}/condiciones-pago", new { Modalidad = "CONTADO", ImporteAutorizado = 0m, Vencimiento = (DateTime?)null }); }
                catch (ApiException) { texto += " Registra la condición de contado en Cobranza antes de despachar."; }
            }
            else if (m.CondicionPago == "CREDITO_ACORDADO")
                texto += " Registra en Cobranza el crédito acordado (importe y vencimiento) antes de despachar.";
            Correcto(texto);
            return RedirectToAction(nameof(Detalle), new { id = r!.Id });
        }
        return View(m);
    }

    /// <summary>Sprint 6: el pedido se reserva solo al confirmar; el mensaje dice qué quedó en cámara y qué falta producir.</summary>
    public static string MensajeConfirmado(PedidoConfirmadoDto r)
    {
        var faltan = r.Lineas.Where(x => x.Falta > 0).Select(x => $"{x.Producto} {TextosSprint6.Cantidad(x.Falta)} {x.Unidad}").ToList();
        var texto = $"Pedido {r.Codigo} confirmado y reservado automáticamente. ";
        texto += faltan.Count == 0 ? "Todo quedó reservado en cámara." : "Queda por producir: " + string.Join(", ", faltan) + "; se reserva solo cuando entre a la cámara.";
        if (r.DescuentoFidelidad > 0)
            texto += $" Cliente fidelizado: {r.DescuentoFidelidad:0.##} % de descuento.";
        else if (r.Descuento is { Importe: > 0 } d)
            texto += $" {d.Detalle}: Bs {d.Importe:N2} de descuento.";
        return texto;
    }

    // ---------- Sprint 6 · Ajuste del pedido confirmado ----------

    [Authorize(Policy = "pedidos.administrar")]
    public async Task<IActionResult> Ajustar(Guid id)
    {
        var p = await api.Get<PedidoDto>("pedidos/" + id);
        if (p.EstadoComercial != "CONFIRMADO" || p.EntregaId is not null)
        {
            TempData["Error"] = "Solo se ajusta un pedido confirmado que todavía no se preparó para entregar.";
            return RedirectToAction(nameof(Detalle), new { id });
        }
        return View(Armar(p, new AjustePedidoViewModel()));
    }

    [HttpPost, Authorize(Policy = "pedidos.administrar")]
    public async Task<IActionResult> Ajustar(AjustePedidoViewModel m)
    {
        var p = await api.Get<PedidoDto>("pedidos/" + m.PedidoId);
        var cambios = m.Lineas.Where(x => p.Detalles.Any(d => d.Id == x.DetallePedidoId && d.Estado != "CANCELADO" && d.CantidadConfirmada != x.Cantidad)).ToList();
        if (cambios.Count == 0)
            ModelState.AddModelError(nameof(m.Lineas), "Cambia al menos una cantidad; 0 quita el producto del pedido.");
        AjusteRealizadoDto? r = null;
        if (ModelState.IsValid && await Intentar(async () => r = await api.Post<AjusteRealizadoDto>($"pedidos/{m.PedidoId}/ajustar", new
        {
            Motivo = m.Motivo.Trim(),
            Lineas = cambios.Select(x => new { x.DetallePedidoId, x.Cantidad }).ToList()
        })))
        {
            Correcto($"Pedido ajustado: {r!.LineasAjustadas} línea(s); productos por Bs {r.TotalProductos:N2}. Se liberó y volvió a reservar lo necesario.");
            return RedirectToAction(nameof(Detalle), new { id = m.PedidoId });
        }
        return View(Armar(p, m));
    }

    [Authorize(Policy = "pedidos.administrar")]
    public async Task<IActionResult> EntregarLoReservado(Guid id)
    {
        var p = await api.Get<PedidoDto>("pedidos/" + id);
        var lineas = p.Detalles.Where(x => x.Estado != "CANCELADO" && x.Falta > 0)
            .Select(x => x.Reservado == 0 ? $"{x.Producto}: sale del pedido" : $"{x.Producto}: de {TextosSprint6.Cantidad(x.CantidadConfirmada)} a {TextosSprint6.Cantidad(x.Reservado)} {x.Unidad}").ToList();
        return View("Confirmacion", new ConfirmacionViewModel
        {
            Id = id,
            Accion = nameof(EntregarLoReservado),
            Titulo = "Entregar solo lo reservado · " + p.Codigo,
            Mensaje = (lineas.Count == 0 ? "Todo el pedido ya está reservado." : string.Join("; ", lineas) + ".") +
                " El cargo baja a lo que se entrega y el pedido queda listo para preparar sin esperar la producción. Hazlo solo con el acuerdo del cliente.",
            MotivoRequerido = true,
            Volver = "/Pedidos/Detalle/" + id
        });
    }

    [HttpPost, Authorize(Policy = "pedidos.administrar")]
    public async Task<IActionResult> EntregarLoReservado(ConfirmacionViewModel m)
    {
        if (string.IsNullOrWhiteSpace(m.Motivo))
            ModelState.AddModelError(nameof(m.Motivo), "Escribe el acuerdo con el cliente.");
        AjusteRealizadoDto? r = null;
        if (!ModelState.IsValid || !await Intentar(async () => r = await api.Post<AjusteRealizadoDto>($"pedidos/{m.Id}/entregar-lo-reservado", new { Motivo = m.Motivo.Trim() })))
            return View("Confirmacion", m);
        Correcto($"Listo: el pedido se entrega con lo reservado (productos por Bs {r!.TotalProductos:N2}). Ya se puede preparar la entrega.");
        return RedirectToAction(nameof(Detalle), new { id = m.Id });
    }

    private static AjustePedidoViewModel Armar(PedidoDto p, AjustePedidoViewModel m)
    {
        var enviadas = m.Lineas.ToDictionary(x => x.DetallePedidoId, x => x.Cantidad);
        m.PedidoId = p.Id;
        m.Codigo = p.Codigo;
        m.Cliente = p.Cliente;
        m.Lineas = p.Detalles.Where(x => x.Estado != "CANCELADO").Select(x => new AjusteLineaViewModel
        {
            DetallePedidoId = x.Id,
            Producto = x.Producto,
            Unidad = x.Unidad,
            Actual = x.CantidadConfirmada,
            Reservado = x.Reservado,
            Cantidad = enviadas.TryGetValue(x.Id, out var c) ? c : x.CantidadConfirmada
        }).ToList();
        return m;
    }
    /// <summary>
    /// RF-20 · corrección de un cargo de servicio mal registrado. El cargo no se borra: queda en la tabla como anulado,
    /// con su motivo, y deja de sumar al saldo. La API rechaza anular un cargo con pagos aplicados (CARGO_CON_PAGOS).
    /// </summary>
    [Authorize(Policy = "cargos.administrar")]
    public async Task<IActionResult> AnularCargo(Guid id, Guid pedidoId)
    {
        var cargo = await api.Uno<CargoDto>($"cargos?pedidoId={pedidoId}", id);
        if (cargo is null)
            return NotFound();
        if (cargo.Tipo != "SERVICIO" || cargo.Anulado)
        {
            TempData["Error"] = cargo.Anulado ? "Ese cargo ya está anulado." : "Desde aquí solo se anulan cargos de servicio; el cargo de producto sigue al pedido.";
            return RedirectToAction(nameof(Detalle), new { id = pedidoId });
        }
        return View("Confirmacion", new ConfirmacionViewModel
        {
            Id = id,
            Valor = pedidoId.ToString(),
            Accion = nameof(AnularCargo),
            Titulo = $"Anular cargo: {cargo.Concepto} · Bs {cargo.Importe:N2}",
            Mensaje = "El cargo no se borra: queda en la tabla marcado como anulado, con el motivo, y deja de sumar al saldo del cliente. " +
                "Si ya tiene pagos aplicados no se puede anular.",
            MotivoRequerido = true,
            Volver = "/Pedidos/Detalle/" + pedidoId
        });
    }

    [HttpPost, Authorize(Policy = "cargos.administrar")]
    public async Task<IActionResult> AnularCargo(ConfirmacionViewModel m)
    {
        if (string.IsNullOrWhiteSpace(m.Motivo))
            ModelState.AddModelError(nameof(m.Motivo), "Registra el motivo de la anulación.");
        if (!Guid.TryParse(m.Valor, out var pedidoId))
            return BadRequest();
        if (!ModelState.IsValid || !await Intentar(async () => await api.Post<object>($"cargos/{m.Id}/anular", new { Motivo = m.Motivo.Trim() })))
            return View("Confirmacion", m);
        Correcto("Cargo anulado. Sigue visible en el pedido y ya no suma al saldo del cliente.");
        return RedirectToAction(nameof(Detalle), new { id = pedidoId });
    }

    [Authorize(Policy = "pedidos.administrar")]
    public async Task<IActionResult> Cancelar(Guid id)
    {
        var p = await api.Get<PedidoDto>("pedidos/" + id);
        return View("Confirmacion", new ConfirmacionViewModel
        {
            Id = id,
            Accion = "Cancelar",
            Titulo = "Cancelar pedido",
            Mensaje = p.Codigo + " · " + p.Cliente + ". Sus cargos quedan anulados y dejan de sumar al saldo del cliente; el pedido y sus importes permanecen en el historial.",
            MotivoRequerido = true,
            Volver = "/Pedidos/Detalle/" + id
        });
    }
    [HttpPost, Authorize(Policy = "pedidos.administrar")]
    public async Task<IActionResult> Cancelar(ConfirmacionViewModel m)
    {
        if (string.IsNullOrWhiteSpace(m.Motivo))
            ModelState.AddModelError("Motivo",
            "Registra el motivo.");
        if (!ModelState.IsValid
                        || !await Intentar(async () => await api.Post<object>($"pedidos/{m.Id}/cancelar", new { m.Motivo })))
            return View("Confirmacion",
            m);
        Correcto("Pedido cancelado: sus cargos quedaron anulados y ya no suman al saldo. Historial conservado.");
        return RedirectToAction(nameof(Detalle),
            new { id = m.Id });
    }

    /// <summary>Confirmación de la eliminación (solo con registros.eliminar).</summary>
    [HttpGet, Authorize(Policy = "registros.eliminar")]
    public async Task<IActionResult> Eliminar(Guid id)
    {
        var p = await api.Get<PedidoDto>("pedidos/" + id);
        return View("Confirmacion", ConfirmacionViewModel.ParaEliminar(id, $"el pedido {p.Codigo}", "/Pedidos",
            "Solo se elimina un pedido cancelado o cerrado: uno abierto se cancela primero, con su motivo. Queda en la papelera porque sus cargos, pagos y entrega lo nombran."));
    }
    /// <summary>Llama al DELETE de la API con el motivo y vuelve con el resultado: definitivo, a la papelera o el rechazo.</summary>
    [HttpPost, Authorize(Policy = "registros.eliminar")]
    public Task<IActionResult> Eliminar(ConfirmacionViewModel m) => EliminarRegistro(api, m, "pedidos/" + m.Id, "/Pedidos");

    /// <summary>Confirmación de la eliminación de un cargo. Valor lleva el pedido para volver a su ficha.</summary>
    [HttpGet, Authorize(Policy = "registros.eliminar")]
    public async Task<IActionResult> EliminarCargo(Guid id, Guid pedidoId)
    {
        var c = await api.Uno<CargoDto>($"cargos?pedidoId={pedidoId}", id);
        if (c is null)
            return NotFound();
        var m = ConfirmacionViewModel.ParaEliminar(id, $"el cargo «{c.Concepto}»", "/Pedidos/Detalle/" + pedidoId,
            c.Anulado ? "El cargo ya está anulado; queda en la papelera porque explica el saldo del pedido."
                : "El cargo se anula con este motivo (sale del saldo del pedido) y queda en la papelera. No se puede si tiene pagos aplicados o si es el producto de un pedido confirmado.");
        m.Accion = nameof(EliminarCargo);
        m.Valor = pedidoId.ToString();
        return View("Confirmacion", m);
    }
    /// <summary>Llama al DELETE del cargo en la API y vuelve a la ficha del pedido.</summary>
    [HttpPost, Authorize(Policy = "registros.eliminar")]
    public Task<IActionResult> EliminarCargo(ConfirmacionViewModel m) => Guid.TryParse(m.Valor, out var pedido)
        ? EliminarRegistro(api, m, "cargos/" + m.Id, "/Pedidos/Detalle/" + pedido)
        : Task.FromResult<IActionResult>(BadRequest());
}
