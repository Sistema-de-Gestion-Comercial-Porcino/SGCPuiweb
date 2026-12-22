using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SGCP.Web.Models.Dtos;
using SGCP.Web.Models.ViewModels;
using SGCP.Web.Services;
namespace SGCP.Web.Controllers;

// Sprint 6 · Observaciones de la defensa: venta directa, «por producir», fidelidad, garantías y recordatorios de cobro.

/// <summary>Venta directa: cliente, productos y cómo paga en una sola pantalla. La API arma la cotización, la acepta,
/// confirma y reserva el pedido, y registra pago, garantía y condición en una sola operación.</summary>
[Authorize(Policy = "pedidos.administrar")]
public class VentasRapidasController(PedidosApi api) : GestionControllerBase
{
    public async Task<IActionResult> Index(Guid? clienteId)
    {
        var m = new VentaRapidaViewModel { ClienteId = clienteId };
        return View(await Completar(m));
    }

    [HttpPost]
    public async Task<IActionResult> Index(VentaRapidaViewModel m)
    {
        if (m.ClienteEsNuevo)
        {
            if (string.IsNullOrWhiteSpace(m.NuevoNombre))
                ModelState.AddModelError(nameof(m.NuevoNombre), "Escribe el nombre del cliente nuevo.");
            if (string.IsNullOrWhiteSpace(m.NuevoTelefono))
                ModelState.AddModelError(nameof(m.NuevoTelefono), "Escribe el teléfono del cliente nuevo: por ahí le llega su seguimiento.");
            if (string.IsNullOrWhiteSpace(m.NuevoTipo))
                ModelState.AddModelError(nameof(m.NuevoTipo), "Elige el tipo de cliente.");
        }
        else if (m.ClienteId is null)
            ModelState.AddModelError(nameof(m.ClienteId), "Elige el cliente o marca «Cliente nuevo».");
        if (m.LineasCargadas().Count == 0)
            ModelState.AddModelError(nameof(m.Lineas), "Agrega al menos un producto con su cantidad.");
        if (m.Modalidad == "CREDITO_ACORDADO" && m.Vencimiento is null)
            ModelState.AddModelError(nameof(m.Vencimiento), "El crédito necesita un vencimiento acordado.");
        if (m.Modalidad == "CREDITO_ACORDADO" && m.GarantiaImporte is > 0 && string.IsNullOrWhiteSpace(m.GarantiaDescripcion))
            ModelState.AddModelError(nameof(m.GarantiaDescripcion), "Describe la garantía: banco y número del cheque, bien prendado, etc.");
        VentaRapidaRealizadaDto? r = null;
        if (ModelState.IsValid && await Intentar(async () => r = await api.Post<VentaRapidaRealizadaDto>("ventas-rapidas", m.Peticion(User.HasClaim("permiso", "pagos.administrar")))))
        {
            Correcto((m.ClienteEsNuevo ? $"Cliente {m.NuevoNombre!.Trim()} registrado. " : "") + Mensaje(r!));
            // Venta de mostrador: se abre la nota de venta para imprimirla y que el cliente firme.
            return r!.NotaVentaId is Guid nota ? RedirectToAction("Detalle", "NotasVenta", new { id = nota })
                : RedirectToAction("Detalle", "Pedidos", new { id = r.PedidoId });
        }
        return View(await Completar(m));
    }

    public static string Mensaje(VentaRapidaRealizadaDto r)
    {
        var partes = new List<string> { $"Venta {r.Pedido} registrada por Bs {r.Total:N2}" };
        if (r.DescuentoFidelidad > 0)
            partes.Add($"con {r.DescuentoFidelidad:0.##} % de descuento por fidelización");
        else if (r.Descuento is { Importe: > 0 } d)
            partes.Add($"con Bs {d.Importe:N2} de descuento ({d.Detalle})");
        if (r.Pagado > 0)
            partes.Add($"pagó Bs {r.Pagado:N2}");
        partes.Add(r.Modalidad == "CREDITO_ACORDADO" ? $"crédito por Bs {r.Saldo:N2}" : r.Saldo > 0 ? $"saldo al contado Bs {r.Saldo:N2}" : "sin saldo");
        if (r.NotaVenta is not null)
            return string.Join(" · ", partes) + $". El cliente se llevó el producto: nota de venta {r.NotaVenta} emitida.";
        var faltan = r.Lineas.Where(x => x.Falta > 0).Select(x => $"{x.Producto} {TextosSprint6.Cantidad(x.Falta)} {x.Unidad}").ToList();
        return string.Join(" · ", partes) + ". " + (faltan.Count == 0
            ? "Todo quedó reservado en cámara."
            : "Queda por producir: " + string.Join(", ", faltan) + "; se reserva solo cuando entre a la cámara.");
    }

    private async Task<VentaRapidaViewModel> Completar(VentaRapidaViewModel m)
    {
        m.CompletarFilas();
        // Las consultas van a la vez; disponibilidad y fieles son opcionales según el perfil.
        var clientes = api.Todos<ClienteDto>("clientes");
        var tipos = Opcional(api.Get<List<TipoClienteDto>>("tipos-cliente"));
        var productos = api.Todos<ProductoDto>("productos");
        var disponibilidad = Opcional(api.Get<List<DisponibilidadDto>>("disponibilidad"));
        var fieles = Opcional(api.Get<List<ClienteFielDto>>("clientes-fieles?soloElegibles=true"));
        await Task.WhenAll(clientes, tipos, productos, disponibilidad, fieles);
        m.Clientes = clientes.Result.Where(x => x.Activo).OrderBy(x => x.Nombre).ToList();
        m.Tipos = tipos.Result?.Where(x => x.Activo).ToList() ?? [];
        m.Productos = productos.Result.Where(x => x.Activo && x.PrecioVigente is not null).OrderBy(x => x.Nombre).ToList();
        if (disponibilidad.Result is { } d) m.Disponibilidad = d.ToDictionary(x => x.ProductoId);
        if (fieles.Result is { } f) m.Fieles = f.ToDictionary(x => x.ClienteId);
        return m;
    }

    private static async Task<T?> Opcional<T>(Task<T> consulta) where T : class
    {
        try { return await consulta; }
        catch (ApiException e) when (e.Estado is 403 or 404) { return null; }
    }
}

/// <summary>«Por producir»: lo que falta reservar de los pedidos confirmados, por producto, con sus pedidos.</summary>
[Authorize(Policy = "produccion.consultar")]
public class PorProducirController(ProduccionApi api) : GestionControllerBase
{
    public async Task<IActionResult> Index()
    {
        var f = this.Filtrar("Buscar por producto, pedido o cliente…");
        var todos = await api.Get<List<PorProducirDto>>("por-producir");
        return View(this.Paginar(f, todos.Where(x => f.Coincide([x.Producto, x.Codigo, .. x.Pedidos.SelectMany(p => new[] { p.Pedido, p.Cliente })])), todos.Count));
    }

    /// <summary>Reparte el stock libre entre los pedidos que esperan, del más urgente al menos urgente.</summary>
    [HttpPost, Authorize(Policy = "inventario.administrar")]
    public async Task<IActionResult> Reservar()
    {
        List<LineaReservadaDto> r = [];
        if (await Intentar(async () => r = await api.Post<List<LineaReservadaDto>>("por-producir/reservar")))
            Correcto(r.Count == 0
                ? "No había stock libre para los pedidos que esperan."
                : "Se reservó: " + string.Join(", ", r.Select(x => $"{x.Pedido} {x.Producto} {TextosSprint6.Cantidad(x.ReservadoAhora)} {x.Unidad}")) + ".");
        else
            TempData["Error"] = string.Join(" ", ModelState.Values.SelectMany(x => x.Errors).Select(x => x.ErrorMessage));
        return RedirectToAction(nameof(Index));
    }
}

/// <summary>Descuento por fidelidad: la regla y qué clientes la cumplen.</summary>
[Authorize(Policy = "clientes.consultar")]
public class FidelidadController(ClientesApi api) : GestionControllerBase
{
    public async Task<IActionResult> Index(bool soloElegibles = false)
    {
        var f = this.Filtrar("Buscar cliente o teléfono…", selects: FiltrosLista.SiNo("fidelizado", "Fidelización", "Todos los clientes", "Fidelizados", "Todavía no"));
        if (soloElegibles && f.Valor("fidelizado") is null)
            f.Selects[0].Valor = "true";
        var regla = api.Get<FidelidadDto>("fidelidad");
        var clientes = await api.Get<List<ClienteFielDto>>("clientes-fieles");
        return View(new FidelidadViewModel
        {
            Regla = await regla,
            Clientes = this.Paginar(f, clientes.Where(x => f.Coincide(x.Cliente, x.Telefono) && f.Es("fidelizado", x.Elegible ? "true" : "false")), clientes.Count),
            SoloElegibles = f.Valor("fidelizado") == "true"
        });
    }

    [HttpPost, Authorize(Policy = "costos.administrar")]
    public async Task<IActionResult> Index([Bind(Prefix = "Regla")] FidelidadDto regla)
    {
        if (await Intentar(async () => await api.Put<FidelidadDto>("fidelidad", new { regla.Activa, regla.MesesAntiguedad, regla.PedidosMinimos, regla.Porcentaje })))
        {
            Correcto(regla.Activa
                ? $"Regla guardada: {regla.Porcentaje:0.##} % para clientes con {regla.MesesAntiguedad} meses y {regla.PedidosMinimos} pedidos anteriores. Se aplica sola al confirmar."
                : "Descuento por fidelidad desactivado.");
            return RedirectToAction(nameof(Index));
        }
        var f2 = this.Filtrar("Buscar cliente o teléfono…");
        var todos = await api.Get<List<ClienteFielDto>>("clientes-fieles");
        return View(new FidelidadViewModel { Regla = regla, Clientes = this.Paginar(f2, todos, todos.Count) });
    }
}

/// <summary>Garantías del crédito de un pedido: registrar, devolver al pagar todo y ejecutar si el crédito venció.</summary>
[Authorize(Policy = "pagos.administrar")]
public class GarantiasController(CobranzaApi api) : GestionControllerBase
{
    public async Task<IActionResult> Index(Guid pedidoId) => View(await Completar(pedidoId, new GarantiaFormViewModel { PedidoId = pedidoId }));

    [HttpPost]
    public async Task<IActionResult> Index([Bind(Prefix = "Nueva")] GarantiaFormViewModel m)
    {
        if (ModelState.IsValid && await Intentar(async () => await api.Post<CreadoDto>($"pedidos/{m.PedidoId}/garantias", new
        {
            m.Tipo,
            Importe = m.Importe!.Value,
            Descripcion = m.Descripcion.Trim(),
            Referencia = m.Referencia?.Trim()
        })))
        {
            Correcto($"Garantía registrada ({TextosSprint6.Garantia(m.Tipo).ToLowerInvariant()} por Bs {m.Importe:N2}). Ya puedes acordar el crédito.");
            return RedirectToAction(nameof(Index), new { pedidoId = m.PedidoId });
        }
        return View(await Completar(m.PedidoId, m));
    }

    public async Task<IActionResult> Devolver(Guid id, Guid pedidoId) => await Confirmar(id, pedidoId, nameof(Devolver), "Devolver garantía",
        "La garantía vuelve al cliente. Solo se puede con el pedido pagado del todo o cancelado.");

    [HttpPost]
    public async Task<IActionResult> Devolver(ConfirmacionViewModel m) => await Cerrar(m, "devolver",
        "Garantía devuelta al cliente.");

    public async Task<IActionResult> Ejecutar(Guid id, Guid pedidoId) => await Confirmar(id, pedidoId, nameof(Ejecutar), "Ejecutar garantía",
        "Solo con el crédito vencido y saldo pendiente: se registra un pago por lo que cubre la garantía (hasta el saldo) y se aplica a los cargos del pedido.");

    [HttpPost]
    public async Task<IActionResult> Ejecutar(ConfirmacionViewModel m) => await Cerrar(m, "ejecutar",
        "Garantía ejecutada: su importe pasó a pago del pedido.");

    private async Task<IActionResult> Confirmar(Guid id, Guid pedidoId, string accion, string titulo, string mensaje)
    {
        var g = (await api.Get<List<GarantiaDto>>($"garantias?pedidoId={pedidoId}")).FirstOrDefault(x => x.Id == id);
        if (g is null)
            return NotFound();
        return View("Confirmacion", new ConfirmacionViewModel
        {
            Id = id,
            Valor = pedidoId.ToString(),
            Accion = accion,
            Titulo = $"{titulo}: {TextosSprint6.Garantia(g.Tipo)} Bs {g.Importe:N2} · {g.Pedido}",
            Mensaje = mensaje,
            MotivoRequerido = true,
            Volver = "/Garantias?pedidoId=" + pedidoId
        });
    }

    private async Task<IActionResult> Cerrar(ConfirmacionViewModel m, string accion, string exito)
    {
        if (string.IsNullOrWhiteSpace(m.Motivo))
            ModelState.AddModelError(nameof(m.Motivo), "Escribe el motivo.");
        if (!Guid.TryParse(m.Valor, out var pedidoId))
            return BadRequest();
        if (!ModelState.IsValid || !await Intentar(async () => await api.Post<object>($"garantias/{m.Id}/{accion}", new { Motivo = m.Motivo.Trim() })))
            return View("Confirmacion", m);
        Correcto(exito);
        return RedirectToAction(nameof(Index), new { pedidoId });
    }

    private async Task<GarantiasViewModel> Completar(Guid pedidoId, GarantiaFormViewModel nueva) => new()
    {
        Pedido = await api.Get<PedidoDto>($"pedidos/{pedidoId}"),
        Saldo = (await api.Get<SaldosDto>($"saldos?pedidoId={pedidoId}")).Total,
        Garantias = await api.Get<List<GarantiaDto>>($"garantias?pedidoId={pedidoId}"),
        Nueva = nueva
    };
}

/// <summary>Recordatorios de cobro: créditos vencidos o por vencer, con el mensaje de WhatsApp listo para enviar.</summary>
[Authorize(Policy = "saldos.consultar")]
public class RecordatoriosController(CobranzaApi api) : GestionControllerBase
{
    public async Task<IActionResult> Index()
    {
        var f = this.Filtrar("Buscar por cliente, teléfono o pedido…", selects: [
            new FiltroSelect { Nombre = "dias", Etiqueta = "Vencen en", Todos = "Vencen en 3 días", Opciones = [new("0", "Solo los vencidos"), new("7", "Vencen en 7 días"), new("15", "Vencen en 15 días"), new("30", "Vencen en 30 días")] },
            FiltrosLista.DeCodigos("estado", "Estado", "Vencidos y por vencer", ["VENCIDO", "POR_VENCER"], x => x == "VENCIDO" ? "Vencidos" : "Por vencer")]);
        ViewBag.Dias = int.TryParse(f.Valor("dias"), out var d) ? d : 3;
        var todos = await api.Get<List<RecordatorioCobroDto>>($"recordatorios-cobro?dias={ViewBag.Dias}");
        return View(this.Paginar(f, todos.Where(x => f.Coincide(x.Cliente, x.Telefono, x.Pedido) && f.Es("estado", x.Estado)), todos.Count));
    }
}
