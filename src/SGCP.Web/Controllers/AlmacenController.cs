using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SGCP.Web.Models.Dtos;
using SGCP.Web.Models.ViewModels;
using SGCP.Web.Services;
namespace SGCP.Web.Controllers;

/// <summary>
/// RF-04 · almacén. Pesaje y entrada física son dos pasos distintos y no se mezclan:
/// el pesaje no cambia el stock; la entrada física lo suma una sola vez por lote y producto.
/// </summary>
[Authorize(Policy = "inventario.consultar")]
public class AlmacenController(InventarioApi api) : GestionControllerBase
{
    /// <summary>
    /// Trazabilidad del lote, por identificador o por código: de dónde vino (producto, orden, animal, insumos) y a dónde fue
    /// (cámara, reservas, pedidos, entregas, notas de venta).
    /// </summary>
    [HttpGet("/Almacen/Lote/{lote}")]
    public async Task<IActionResult> Lote(string lote)
    {
        try
        {
            return View(await api.Get<LoteTrazabilidadDto>("trazabilidad/lotes/" + Uri.EscapeDataString(lote.Trim())));
        }
        catch (ApiException e) when (e.Estado == 404)
        {
            TempData["Error"] = $"No hay un lote con el código «{lote}».";
            return RedirectToAction(nameof(Existencias));
        }
    }

    /// <summary>Productos cuyo disponible bajó de su stock mínimo, los agotados primero.</summary>
    public async Task<IActionResult> StockBajo()
    {
        var f = this.Filtrar("Buscar por producto o código…",
            selects: new FiltroSelect { Nombre = "situacion", Etiqueta = "Situación", Todos = "Agotados y bajos", Opciones = [new("agotado", "Agotados"), new("bajo", "Bajos")] });
        var todos = await api.Get<List<ProductoStockBajoDto>>("inventario/stock-bajo");
        return View(f.Paginar(todos.Where(x => f.Coincide(x.Nombre, x.Codigo) && f.Es("situacion", x.Agotado ? "agotado" : "bajo")), todos.Count));
    }

    /// <summary>Fija o quita el stock mínimo desde la ficha del producto o desde «Stock bajo».</summary>
    [HttpPost]
    public async Task<IActionResult> StockMinimo(Guid productoId, decimal? minimo, string? volver)
    {
        if (!User.HasClaim("permiso", "catalogo.administrar") && !User.HasClaim("permiso", "inventario.administrar"))
            return Forbid();
        if (await Intentar(() => api.Put<object>($"productos/{productoId}/stock-minimo", new { stockMinimo = minimo })))
            Correcto(minimo is > 0 ? $"Stock mínimo guardado: {TextosSprint6.Cantidad(minimo.Value)}." : "Se quitó el stock mínimo: este producto ya no avisa.");
        else
            TempData["Error"] = ModelState.Values.SelectMany(x => x.Errors).Select(x => x.ErrorMessage).FirstOrDefault() ?? "No se pudo guardar el stock mínimo.";
        return Url.IsLocalUrl(volver) ? Redirect(volver) : RedirectToAction(nameof(StockBajo));
    }

    public async Task<IActionResult> Existencias(Guid? productoId, Guid? camaraId, int pagina = 1, int tamanoPagina = 20)
    {
        var ruta = $"existencias?pagina={pagina}&tamanoPagina={tamanoPagina}" + (productoId is null ? "" : "&productoId=" + productoId)
            + (camaraId is null ? "" : "&camaraId=" + camaraId);
        ViewData["Camaras"] = (await api.Get<Pagina<CamaraDto>>("camaras?tamanoPagina=100")).Elementos;
        ViewData["CamaraId"] = camaraId?.ToString() ?? "";
        ViewData["Nombres"] = await Nombres.Usuarios(api, User);
        return View(new ListaViewModel<ExistenciaDto>
        {
            Filtro = productoId?.ToString() ?? "",
            Datos = await api.Get<Pagina<ExistenciaDto>>(ruta),
            Opciones = (await api.Todos<ProductoDto>("productos")).OrderBy(x => x.Nombre)
                .Select(x => new OpcionDto { Id = x.Id, Nombre = x.Nombre }).ToList()
        });
    }

    [Authorize(Policy = "inventario.administrar")]
    public async Task<IActionResult> Pesajes()
    {
        var f = this.Filtrar("Buscar por lote o producto…", fechas: true,
            selects: new FiltroSelect { Nombre = "entrada", Etiqueta = "Entrada física", Todos = "Con y sin entrada", Opciones = [new("pendiente", "Falta la entrada")] });
        // Rendimiento: solo los lotes y entradas de los pesajes de esta página, pedidos a la vez (antes, todos los de la historia).
        var datos = await api.Get<Pagina<PesajeDto>>($"pesajes?{f.ParaApi()}{(f.Valor("entrada") == "pendiente" ? "&sinEntrada=true" : "")}");
        var lotes = api.Varios<LoteDto>("lotes", datos.Elementos.Select(x => x.LoteId));
        var entradas = datos.Elementos.Count == 0 ? Task.FromResult(new List<EntradaInventarioDto>())
            : api.Todos<EntradaInventarioDto>("entradas-inventario?pesajeIds=" + string.Join(",", datos.Elementos.Select(x => x.Id)));
        var productos = Nombres.Productos(api);
        var nombres = Nombres.Usuarios(api, User);
        return View(new PesajeListaViewModel
        {
            Datos = datos,
            Lotes = (await lotes).ToDictionary(x => x.Id),
            Productos = await productos,
            Nombres = await nombres,
            ConEntrada = (await entradas).Where(x => !x.Anulada).Select(x => x.PesajeId).ToHashSet()
        });
    }

    [Authorize(Policy = "inventario.administrar")]
    public async Task<IActionResult> Pesar(Guid? loteId) => View(await Completar(new PesajeFormViewModel { LoteId = loteId }));

    [HttpPost, Authorize(Policy = "inventario.administrar")]
    public async Task<IActionResult> Pesar(PesajeFormViewModel m)
    {
        // Un lote por unidad envía solo la cantidad; uno en kg o g, bruto y tara. Nunca los tres.
        object cuerpo;
        string neto;
        if (m.PorUnidad)
        {
            if (m.Cantidad is not { } cantidad || cantidad <= 0 || cantidad != decimal.Truncate(cantidad))
                ModelState.AddModelError(nameof(m.Cantidad), "Escribe una cantidad entera mayor que cero (por ejemplo 5, no 5,5).");
            cuerpo = new { m.LoteId, m.Unidad, m.Observacion, m.Cantidad };
            neto = $"{m.Cantidad:0} {(m.Cantidad == 1 ? "unidad" : "unidades")}";
        }
        else
        {
            if (m.PesoBruto is null)
                ModelState.AddModelError(nameof(m.PesoBruto), "Escribe el peso bruto.");
            if (m.Tara is null)
                ModelState.AddModelError(nameof(m.Tara), "Escribe la tara (0 si no hay envase).");
            if (m.PesoBruto is not null && m.Tara is not null && m.Tara >= m.PesoBruto)
                ModelState.AddModelError(nameof(m.Tara), "La tara debe ser menor al peso bruto.");
            cuerpo = new { m.LoteId, m.PesoBruto, m.Tara, m.Unidad, m.Observacion };
            neto = $"neto {(m.PesoBruto - m.Tara)?.ToString("0.###")} {m.Unidad}";
        }
        if (ModelState.IsValid && await Intentar(async () => await api.Post<CreadoDto>("pesajes", cuerpo)))
        {
            Correcto($"Pesaje registrado: {neto}. La existencia todavía no cambió; falta confirmar la entrada física.");
            return RedirectToAction(nameof(Pesajes));
        }
        return View(await Completar(m));
    }

    [Authorize(Policy = "inventario.administrar")]
    public async Task<IActionResult> Entradas()
    {
        var f = this.Filtrar("Buscar por lote o producto…", fechas: true, selects: FiltrosLista.SiNo("anulada", "Estado", "Vigentes y anuladas", "Anuladas", "Vigentes"));
        var datos = await api.Get<Pagina<EntradaInventarioDto>>($"entradas-inventario?{f.ParaApi()}{(f.Valor("anulada") is { } a ? "&anulada=" + a : "")}");
        var lotes = api.Varios<LoteDto>("lotes", datos.Elementos.Select(x => x.LoteId));
        var productos = Nombres.Productos(api);
        var existencias = api.Todos<ExistenciaDto>("existencias");
        var nombres = Nombres.Usuarios(api, User);
        return View(new EntradaListaViewModel
        {
            Datos = datos,
            Lotes = (await lotes).ToDictionary(x => x.Id),
            Productos = await productos,
            Ubicaciones = (await existencias).ToDictionary(x => x.Id, x => x.Ubicacion),
            Nombres = await nombres
        });
    }

    [Authorize(Policy = "inventario.administrar")]
    public async Task<IActionResult> Entrada(Guid? pesajeId) => View(await Completar(new EntradaFormViewModel { PesajeId = pesajeId }));

    [HttpPost, Authorize(Policy = "inventario.administrar")]
    public async Task<IActionResult> Entrada(EntradaFormViewModel m)
    {
        if (!ModelState.IsValid)
            return View(await Completar(m));
        var error = await IntentarConCodigo(async () => await api.Post<CreadoDto>("entradas-inventario", new { m.PesajeId, m.CamaraId, Ubicacion = m.Ubicacion?.Trim() }));
        if (error is null)
        {
            Correcto("Entrada física confirmada. El stock del lote ya está disponible en Existencias.");
            return RedirectToAction(nameof(Existencias));
        }
        if (error.Codigo is "CAMARA_SIN_ESPACIO" or "CAMARA_INACTIVA" or "CAMARA_NO_ENCONTRADA")
        {
            // El error va junto a la cámara y debajo se listan las cámaras activas con lugar para este pesaje.
            ModelState.AddModelError(nameof(m.CamaraId), error.Message);
            await Completar(m);
            var pesaje = m.Pesajes.FirstOrDefault(x => x.Id == m.PesajeId);
            var kg = pesaje is null ? 0 : pesaje.Unidad switch { "kg" => pesaje.Neto, "g" => pesaje.Neto / 1000m, _ => 0m };
            m.Sugeridas = [.. m.Camaras.Where(c => c.Id != m.CamaraId && c.KgLibres >= kg).OrderByDescending(c => c.KgLibres)];
            return View(m);
        }
        ModelState.AddModelError("", error.Codigo == "ENTRADA_YA_REGISTRADA" ? await YaRegistrada(m.PesajeId!.Value) : error.Message);
        return View(await Completar(m));
    }

    [Authorize(Policy = "inventario.administrar")]
    public IActionResult Anular(Guid id) => View("Confirmacion", new ConfirmacionViewModel
    {
        Id = id,
        Accion = "Anular",
        Titulo = "Anular entrada física",
        Mensaje = "La entrada se conserva en el historial con su motivo. Solo se anula stock que no fue reservado, consumido ni despachado.",
        MotivoRequerido = true,
        Volver = "/Almacen/Entradas"
    });

    [HttpPost, Authorize(Policy = "inventario.administrar")]
    public async Task<IActionResult> Anular(ConfirmacionViewModel m)
    {
        if (string.IsNullOrWhiteSpace(m.Motivo))
            ModelState.AddModelError(nameof(m.Motivo), "Registra el motivo.");
        if (!ModelState.IsValid || !await Intentar(async () => await api.Post<object>($"entradas-inventario/{m.Id}/anular", new { m.Motivo })))
            return View("Confirmacion", m);
        Correcto("Entrada anulada; historial conservado.");
        return RedirectToAction(nameof(Entradas));
    }

    // ---------- Sprint 5 · P1 · Reservas (CU11 «Reservar o liberar») ----------
    // Sin reserva completa la API no deja preparar ni despachar la entrega (PEDIDO_INCOMPLETO).

    /// <summary>Cola de pedidos confirmados que todavía no salieron, con lo reservado y lo que falta por detalle.</summary>
    // Producción también la consulta (sin reservar) para planificar el desposte.
    [Authorize(Policy = "operacion.consultar")]
    public async Task<IActionResult> Pedidos(string? estado, string? busqueda, bool? soloPendientes, int pagina = 1, int tamanoPagina = 10)
    {
        estado = estado is "pendientes" or "completos" or "todos" ? estado : soloPendientes == false ? "todos" : "pendientes";
        if (tamanoPagina is not (10 or 20 or 50 or 100)) tamanoPagina = 10;
        // Rendimiento: las reservas de los pedidos en curso, no las de toda la historia; las consultas van a la vez.
        var operativos = api.Todos<PedidoOperativoDto>("pedidos-operativos");
        var reservas = api.Todos<ReservaDto>("reservas?pedidosEnCurso=true");
        var existenciasTarea = api.Todos<ExistenciaDto>("existencias");
        var nombresTarea = Nombres.Usuarios(api, User);
        var pedidos = PedidoPorPreparar.Armar((await operativos).OrderBy(x => x.FechaComprometida), await reservas);
        IEnumerable<PedidoPorPreparar> filtrados = estado switch
        {
            "pendientes" => pedidos.Where(x => !x.Completo),
            "completos" => pedidos.Where(x => x.Completo),
            _ => pedidos
        };
        if (!string.IsNullOrWhiteSpace(busqueda))
            filtrados = filtrados.Where(x => x.Pedido.Codigo.Contains(busqueda.Trim(), StringComparison.OrdinalIgnoreCase)
                || x.Pedido.Cliente.Contains(busqueda.Trim(), StringComparison.OrdinalIgnoreCase));
        var lista = filtrados.ToList();
        var totalPaginas = Math.Max(1, (int)Math.Ceiling(lista.Count / (double)tamanoPagina));
        pagina = Math.Clamp(pagina, 1, totalPaginas);
        return View(new PedidosPorPrepararViewModel
        {
            Pedidos = lista.Skip((pagina - 1) * tamanoPagina).Take(tamanoPagina).ToList(),
            Existencias = (await existenciasTarea).ToDictionary(x => x.Id),
            Nombres = await nombresTarea,
            SoloPendientes = estado == "pendientes",
            Estado = estado,
            Busqueda = busqueda?.Trim() ?? "",
            Pagina = pagina,
            TamanoPagina = tamanoPagina,
            TotalPaginas = totalPaginas,
            TotalRegistros = lista.Count
        });
    }

    [Authorize(Policy = "inventario.administrar")]
    public async Task<IActionResult> Reservar(Guid pedidoId, Guid detalleId)
    {
        var m = await Completar(new ReservaFormViewModel { PedidoId = pedidoId, DetallePedidoId = detalleId });
        if (m is null)
            return NotFound();
        m.Cantidad = Math.Min(m.Falta, m.Existencias.FirstOrDefault()?.Disponible ?? m.Falta);
        return View(m);
    }

    [HttpPost, Authorize(Policy = "inventario.administrar")]
    public async Task<IActionResult> Reservar(ReservaFormViewModel m)
    {
        if (ModelState.IsValid && await Intentar(async () => await api.Post<CreadoDto>("reservas", new
        {
            m.DetallePedidoId,
            ExistenciaId = m.ExistenciaId!.Value,
            m.Cantidad
        })))
        {
            Correcto($"Reservados {m.Cantidad:0.###} {m.Unidad} de {m.Producto} para {m.Pedido}. Ya no figuran como disponibles en Existencias.");
            return Redirect($"/Almacen/Pedidos#pedido-{m.PedidoId}");
        }
        var completo = await Completar(m);
        return completo is null ? NotFound() : View(completo);
    }

    [Authorize(Policy = "inventario.administrar")]
    public IActionResult Liberar(Guid id, Guid pedidoId) => View("Confirmacion", new ConfirmacionViewModel
    {
        Id = id,
        Valor = pedidoId.ToString(),
        Accion = "Liberar",
        Titulo = "Liberar reserva",
        Mensaje = "La cantidad vuelve a estar disponible y el pedido queda pendiente de preparación. La reserva se conserva en el historial con su motivo.",
        MotivoRequerido = true,
        Volver = $"/Almacen/Pedidos#pedido-{pedidoId}"
    });

    [HttpPost, Authorize(Policy = "inventario.administrar")]
    public async Task<IActionResult> Liberar(ConfirmacionViewModel m)
    {
        if (string.IsNullOrWhiteSpace(m.Motivo))
            ModelState.AddModelError(nameof(m.Motivo), "Registra el motivo.");
        if (!ModelState.IsValid || !await Intentar(async () => await api.Post<object>($"reservas/{m.Id}/liberar", new { m.Motivo })))
            return View("Confirmacion", m);
        Correcto("Reserva liberada; la cantidad volvió a estar disponible.");
        return Redirect($"/Almacen/Pedidos?soloPendientes=true#pedido-{m.Valor}");
    }

    private async Task<ReservaFormViewModel?> Completar(ReservaFormViewModel m)
    {
        var pedido = await api.Uno<PedidoOperativoDto>("pedidos-operativos", m.PedidoId);
        var detalle = pedido?.Detalles.FirstOrDefault(x => x.Id == m.DetallePedidoId);
        if (pedido is null || detalle is null)
            return null;
        m.Pedido = pedido.Codigo;
        m.Cliente = pedido.Cliente;
        m.Producto = detalle.Producto;
        m.Unidad = detalle.Unidad;
        m.Confirmada = detalle.CantidadConfirmada;
        var reservas = (await api.Todos<ReservaDto>($"reservas?detallePedidoId={detalle.Id}")).Where(x => x.Estado != "LIBERADA").ToList();
        m.Reservado = reservas.Sum(x => x.Cantidad);
        // La API admite una sola reserva activa por detalle y existencia (IX_Reservas_DetalleActivo_ExistenciaId):
        // un lote que ya tiene reserva activa para este producto no se ofrece de nuevo.
        var conReserva = reservas.Where(x => x.Estado == "ACTIVA").Select(x => x.ExistenciaId).ToHashSet();
        var aptas = (await api.Todos<ExistenciaDto>($"existencias?productoId={detalle.ProductoId}"))
            .Where(x => x.Estado == "APTO" && x.Disponible > 0 && x.Vencimiento > DateTime.UtcNow)
            .OrderBy(x => x.Vencimiento).ToList();
        m.LotesYaReservados = aptas.Where(x => conReserva.Contains(x.Id)).Select(x => x.Lote).ToList();
        m.Existencias = aptas.Where(x => !conReserva.Contains(x.Id)).ToList();
        return m;
    }

    // ---------- Sprint 5 · P1 · Movimientos de stock (RNF-06) ----------

    public async Task<IActionResult> Movimientos(Guid id)
    {
        var f = this.Filtrar("Buscar por tipo, motivo o responsable…", fechas: true);
        var existencia = await api.Uno<ExistenciaDto>("existencias", id);
        if (existencia is null)
            return NotFound();
        return View(new MovimientosViewModel
        {
            Existencia = existencia,
            Datos = await api.Get<Pagina<MovimientoStockDto>>($"movimientos-stock?existenciaId={id}&{f.ParaApi()}"),
            Nombres = await Nombres.Usuarios(api, User)
        });
    }

    // ---------- Sprint 5 · P2 · S-2 · Rechazar lote y recibir lote externo ----------

    /// <summary>Rechazo de calidad sin pasar por frío. Lo decide Producción (POST lotes/{id}/rechazar, produccion.administrar).</summary>
    [Authorize(Policy = "produccion.administrar")]
    public async Task<IActionResult> RechazarLote(Guid id)
    {
        var lote = await api.Uno<LoteDto>("lotes", id);
        if (lote is null)
            return NotFound();
        if (lote.Estado != "APTO")
        {
            TempData["Error"] = $"El lote {lote.Codigo} ya está {lote.Estado.ToLowerInvariant()}: no se vuelve a rechazar.";
            return RedirectToAction(nameof(Existencias));
        }
        return View("Confirmacion", new ConfirmacionViewModel
        {
            Id = id,
            Valor = lote.Codigo,
            Accion = nameof(RechazarLote),
            Titulo = $"Rechazar lote {lote.Codigo}",
            Mensaje = "El lote quedará bloqueado. Lo ya consumido no se devuelve y los derivados que lo usaron también se bloquean. " +
                "Sus reservas activas se liberan y esos pedidos quedan bloqueados en preparación. Queda una incidencia con este motivo.",
            MotivoRequerido = true,
            Volver = "/Almacen/Existencias"
        });
    }

    [HttpPost, Authorize(Policy = "produccion.administrar")]
    public async Task<IActionResult> RechazarLote(ConfirmacionViewModel m)
    {
        if (string.IsNullOrWhiteSpace(m.Motivo))
            ModelState.AddModelError(nameof(m.Motivo), "Registra el motivo del rechazo.");
        if (!ModelState.IsValid || !await Intentar(async () => await api.Post<object>($"lotes/{m.Id}/rechazar", new { Motivo = m.Motivo.Trim() })))
            return View("Confirmacion", m);
        Correcto($"Lote {m.Valor} rechazado y bloqueado. La incidencia quedó registrada en Incidencias.");
        return RedirectToAction(nameof(Existencias));
    }

    [Authorize(Policy = "inventario.administrar")]
    public async Task<IActionResult> RecibirLote() => View(await Completar(new LoteExternoFormViewModel
    {
        FechaProduccion = Hora.Local(DateTime.UtcNow).Date
    }));

    [HttpPost, Authorize(Policy = "inventario.administrar")]
    public async Task<IActionResult> RecibirLote(LoteExternoFormViewModel m)
    {
        CreadoDto? creado = null;
        if (ModelState.IsValid && await Intentar(async () => creado = await api.Post<CreadoDto>("lotes/externos", new
        {
            m.ProductoId,
            Referencia = m.Referencia.Trim(),
            Procedencia = m.Procedencia.Trim(),
            FechaProduccion = m.ProduccionUtc(),
            Vencimiento = m.VencimientoUtc()
        })))
        {
            // El lote nace sin cantidad: el siguiente paso es pesarlo, así que se abre el pesaje con el lote elegido.
            var codigo = (await api.Uno<LoteDto>("lotes", creado!.Id))?.Codigo ?? "nuevo";
            Correcto($"Lote {codigo} recibido. Todavía no suma stock: pésalo y confirma su entrada física.");
            return RedirectToAction(nameof(Pesar), new { loteId = creado!.Id });
        }
        return View(await Completar(m));
    }

    private async Task<LoteExternoFormViewModel> Completar(LoteExternoFormViewModel m)
    {
        m.Productos = (await api.Todos<ProductoDto>("productos")).Where(x => x.Activo).OrderBy(x => x.Nombre).ToList();
        return m;
    }

    // ENTRADA_YA_REGISTRADA: en lugar de un error rojo sin datos, se dice cuándo y quién la registró.
    private async Task<string> YaRegistrada(Guid pesajeId)
    {
        var pesaje = await api.Uno<PesajeDto>("pesajes", pesajeId);
        var previa = pesaje is null ? null : (await api.Todos<EntradaInventarioDto>("entradas-inventario"))
            .FirstOrDefault(x => !x.Anulada && x.LoteId == pesaje.LoteId && x.ProductoId == pesaje.ProductoId);
        if (previa is null)
            return "Este lote y producto ya tienen una entrada física registrada.";
        var nombres = await Nombres.Usuarios(api, User);
        return $"Este lote ya tiene su entrada física: la registró {Nombres.Responsable(nombres, previa.ResponsableId)} el {Hora.Mostrar(previa.Fecha)} " +
            $"con {previa.Cantidad.ToString("0.###")} {pesaje!.Unidad}. No se vuelve a sumar al stock.";
    }

    private async Task<PesajeFormViewModel> Completar(PesajeFormViewModel m)
    {
        // Rendimiento: la API devuelve solo los lotes aptos sin pesar (antes, todos los lotes y todos los pesajes).
        m.Lotes = (await api.Todos<LoteDto>("lotes?estado=APTO&sinPesaje=true")).OrderBy(x => x.Codigo).ToList();
        if (m.LoteId is { } elegido && m.Lotes.All(x => x.Id != elegido) && await api.Uno<LoteDto>("lotes", elegido) is { Estado: "APTO" } lote)
            m.Lotes.Insert(0, lote);
        m.Productos = await Nombres.Productos(api);
        return m;
    }

    private async Task<EntradaFormViewModel> Completar(EntradaFormViewModel m)
    {
        // Rendimiento: solo los pesajes que esperan su entrada y sus lotes (antes, todas las entradas, pesajes y lotes).
        m.Pesajes = (await api.Todos<PesajeDto>("pesajes?sinEntrada=true")).OrderByDescending(x => x.Fecha).ToList();
        if (m.PesajeId is { } elegido && m.Pesajes.All(x => x.Id != elegido) && await api.Uno<PesajeDto>("pesajes", elegido) is { } pesaje)
            m.Pesajes.Insert(0, pesaje);
        m.Lotes = (await api.Varios<LoteDto>("lotes", m.Pesajes.Select(x => x.LoteId))).ToDictionary(x => x.Id);
        m.Productos = await Nombres.Productos(api);
        m.Camaras = [.. (await api.Get<Pagina<CamaraDto>>("camaras?activa=true&tamanoPagina=100")).Elementos];
        return m;
    }

    /// <summary>Confirmación de la eliminación de un lote (solo con registros.eliminar).</summary>
    [HttpGet, Authorize(Policy = "registros.eliminar")]
    public async Task<IActionResult> EliminarLote(Guid id)
    {
        var lote = await api.Uno<LoteDto>("lotes", id);
        if (lote is null)
            return NotFound();
        var m = ConfirmacionViewModel.ParaEliminar(id, $"el lote {lote.Codigo}", "/Almacen/Existencias",
            "Un lote con stock o con reservas activas no se puede eliminar. Si ya tuvo existencia (ahora en cero), queda en la papelera con su trazabilidad.");
        m.Accion = nameof(EliminarLote);
        return View("Confirmacion", m);
    }
    /// <summary>Llama al DELETE del lote en la API y vuelve a Existencias con el resultado.</summary>
    [HttpPost, Authorize(Policy = "registros.eliminar")]
    public Task<IActionResult> EliminarLote(ConfirmacionViewModel m) => EliminarRegistro(api, m, "lotes/" + m.Id, "/Almacen/Existencias");

    /// <summary>Confirmación de la eliminación de un pesaje (solo con registros.eliminar).</summary>
    [HttpGet, Authorize(Policy = "registros.eliminar")]
    public async Task<IActionResult> EliminarPesaje(Guid id)
    {
        var pesaje = await api.Uno<PesajeDto>("pesajes", id);
        if (pesaje is null)
            return NotFound();
        var lote = await api.Uno<LoteDto>("lotes", pesaje.LoteId);
        var m = ConfirmacionViewModel.ParaEliminar(id, $"el pesaje de {pesaje.Neto:0.###} {pesaje.Unidad} del lote {lote?.Codigo ?? "—"}", "/Almacen/Pesajes",
            "Un pesaje con su entrada física vigente no se puede eliminar: anula primero la entrada. Sin entrada, se borra y el lote se puede volver a pesar.");
        m.Accion = nameof(EliminarPesaje);
        return View("Confirmacion", m);
    }
    /// <summary>Llama al DELETE del pesaje en la API y vuelve a Pesajes con el resultado.</summary>
    [HttpPost, Authorize(Policy = "registros.eliminar")]
    public Task<IActionResult> EliminarPesaje(ConfirmacionViewModel m) => EliminarRegistro(api, m, "pesajes/" + m.Id, "/Almacen/Pesajes");

    /// <summary>Confirmación de la eliminación de una entrada de inventario (solo con registros.eliminar).</summary>
    [HttpGet, Authorize(Policy = "registros.eliminar")]
    public async Task<IActionResult> EliminarEntrada(Guid id)
    {
        var entrada = await api.Uno<EntradaInventarioDto>("entradas-inventario", id);
        if (entrada is null)
            return NotFound();
        var lote = await api.Uno<LoteDto>("lotes", entrada.LoteId);
        var m = ConfirmacionViewModel.ParaEliminar(id, $"la entrada de {entrada.Cantidad:0.###} {lote?.Unidad} del lote {lote?.Codigo ?? "—"}", "/Almacen/Entradas",
            entrada.Anulada ? "La entrada ya está anulada; queda en la papelera porque su movimiento de stock la nombra."
                : "La entrada se anula con este motivo (su cantidad sale de la existencia) y queda en la papelera. No se puede si su stock ya se reservó, consumió o despachó.");
        m.Accion = nameof(EliminarEntrada);
        return View("Confirmacion", m);
    }
    /// <summary>Llama al DELETE de la entrada en la API y vuelve a Entradas con el resultado.</summary>
    [HttpPost, Authorize(Policy = "registros.eliminar")]
    public Task<IActionResult> EliminarEntrada(ConfirmacionViewModel m) => EliminarRegistro(api, m, "entradas-inventario/" + m.Id, "/Almacen/Entradas");

    /// <summary>Confirmación de la eliminación de una reserva. Valor lleva el pedido para volver a su fila.</summary>
    [HttpGet, Authorize(Policy = "registros.eliminar")]
    public async Task<IActionResult> EliminarReserva(Guid id, Guid pedidoId)
    {
        var reserva = await api.Uno<ReservaDto>("reservas", id);
        if (reserva is null)
            return NotFound();
        var m = ConfirmacionViewModel.ParaEliminar(id, $"la reserva de {reserva.Cantidad:0.###}", $"/Almacen/Pedidos#pedido-{pedidoId}",
            reserva.Estado == "ACTIVA" ? "La reserva se libera con este motivo (la cantidad vuelve a estar disponible y el pedido queda pendiente de preparación) y queda en la papelera."
                : "Una reserva ya despachada no se puede eliminar. Una liberada queda en la papelera.");
        m.Accion = nameof(EliminarReserva);
        m.Valor = pedidoId.ToString();
        return View("Confirmacion", m);
    }
    /// <summary>Llama al DELETE de la reserva en la API y vuelve al pedido en Pedidos por preparar.</summary>
    [HttpPost, Authorize(Policy = "registros.eliminar")]
    public Task<IActionResult> EliminarReserva(ConfirmacionViewModel m) => Guid.TryParse(m.Valor, out var pedido)
        ? EliminarRegistro(api, m, "reservas/" + m.Id, $"/Almacen/Pedidos#pedido-{pedido}")
        : Task.FromResult<IActionResult>(BadRequest());
}
