using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SGCP.Web.Models.Dtos;
using SGCP.Web.Models.ViewModels;
using SGCP.Web.Services;
namespace SGCP.Web.Controllers;

/// <summary>RF-08 · transportes propios o externos. Se desactivan, nunca se borran.</summary>
[Authorize(Policy = "entregas.administrar")]
public class TransportesController(RepartoApi api) : GestionControllerBase
{
    public async Task<IActionResult> Index()
    {
        var f = this.Filtrar("Buscar por código, placa o transportista…", selects: FiltrosLista.SiNo("activo", "Estado", "Activos e inactivos", "Activos", "Inactivos"));
        return View(await api.Get<Pagina<TransporteDto>>($"transportes?{f.ParaApi()}{(f.Valor("activo") is { } a ? "&activo=" + a : "")}"));
    }

    public async Task<IActionResult> Formulario(Guid? id)
    {
        if (id is null)
            return View(new TransporteFormViewModel());
        var t = await api.Uno<TransporteDto>("transportes", id.Value);
        if (t is null)
            return NotFound();
        return View(new TransporteFormViewModel
        {
            Id = t.Id,
            Codigo = t.Codigo,
            Modalidad = t.Modalidad,
            Transportista = t.Transportista,
            Contacto = t.Contacto,
            Placa = t.Placa,
            DescripcionVehiculo = t.DescripcionVehiculo,
            Conservacion = t.Conservacion
        });
    }

    [HttpPost]
    public async Task<IActionResult> Formulario(TransporteFormViewModel m)
    {
        var cuerpo = new
        {
            Codigo = m.Codigo.Trim(),
            m.Modalidad,
            Transportista = m.Transportista.Trim(),
            Contacto = m.Contacto.Trim(),
            Placa = m.Placa.Trim(),
            DescripcionVehiculo = m.DescripcionVehiculo.Trim(),
            Conservacion = m.Conservacion.Trim()
        };
        if (ModelState.IsValid && await Intentar(async () =>
        {
            if (m.Id is null)
                await api.Post<CreadoDto>("transportes", cuerpo);
            else
                await api.Put<CreadoDto>($"transportes/{m.Id}", cuerpo);
        }))
        {
            Correcto(m.Id is null ? "Transporte registrado." : "Transporte actualizado.");
            return RedirectToAction(nameof(Index));
        }
        return View(m);
    }

    [HttpPost]
    public async Task<IActionResult> Estado(Guid id, bool activo)
    {
        if (await Intentar(async () => await api.Post<object>($"transportes/{id}/estado", new { Activo = activo })))
            Correcto(activo ? "Transporte activado." : "Transporte desactivado. Su historial se conserva.");
        else
            TempData["Error"] = string.Join(" ", ModelState.Values.SelectMany(x => x.Errors).Select(x => x.ErrorMessage));
        return RedirectToAction(nameof(Index));
    }

    /// <summary>Confirmación de la eliminación (solo con registros.eliminar).</summary>
    [HttpGet, Authorize(Policy = "registros.eliminar")]
    public async Task<IActionResult> Eliminar(Guid id)
    {
        var t = await api.Uno<TransporteDto>("transportes", id);
        if (t is null)
            return NotFound();
        return View("Confirmacion", ConfirmacionViewModel.ParaEliminar(id, $"el transporte {t.Codigo} ({t.Placa})", "/Transportes",
            "Un transporte que está en una ruta en reparto no se puede eliminar. Si ya tuvo rutas, queda inactivo en la papelera."));
    }
    /// <summary>Llama al DELETE de la API con el motivo y vuelve con el resultado: definitivo, a la papelera o el rechazo.</summary>
    [HttpPost, Authorize(Policy = "registros.eliminar")]
    public Task<IActionResult> Eliminar(ConfirmacionViewModel m) => EliminarRegistro(api, m, "transportes/" + m.Id, "/Transportes");
}

/// <summary>RF-08 · rutas: transporte, responsable y entregas a domicilio.</summary>
[Authorize(Policy = "entregas.administrar")]
public class RutasController(RepartoApi api) : GestionControllerBase
{
    public async Task<IActionResult> Index() => View(await Listar(this.Filtrar("Buscar por código, zona, transporte o responsable…", fechas: true,
        selects: FiltrosLista.DeCodigos("estado", "Estado", "Todos los estados", ["PLANIFICADA", "EN_REPARTO", "FINALIZADA"]))));

    private async Task<RutasViewModel> Listar(FiltroLista f) => new RutasViewModel
    {
        Datos = await api.Get<Pagina<RutaDto>>($"rutas?{f.ParaApi()}{(f.Valor("estado") is { } e ? "&estado=" + e : "")}"),
        Transportes = (await api.Todos<TransporteDto>("transportes")).ToDictionary(x => x.Id),
        Responsables = (await api.Get<List<ResponsableDto>>("responsables-entrega")).ToDictionary(x => x.Id, x => x.Nombre)
    };

    public async Task<IActionResult> Nueva() => View(await Completar(new RutaFormViewModel()));

    [HttpPost]
    public async Task<IActionResult> Nueva(RutaFormViewModel m)
    {
        if (ModelState.IsValid && await Intentar(async () => await api.Post<CreadoDto>("rutas", new
        {
            m.TransporteId,
            m.ResponsableId,
            Fecha = Hora.Utc(m.Fecha),
            Zona = m.Zona.Trim()
        })))
        {
            Correcto("Ruta planificada. Ahora prepara las entregas a domicilio en esta ruta.");
            return RedirectToAction(nameof(Index));
        }
        return View(await Completar(m));
    }

    /// <summary>El servidor exige entregas registradas y conflictos resueltos. Las capturas que siguen en un teléfono las bloquea la app Android.</summary>
    [HttpPost]
    public async Task<IActionResult> Finalizar(Guid id)
    {
        var error = await IntentarConCodigo(async () => await api.Post<object>($"rutas/{id}/finalizar"));
        if (error is null)
            Correcto("Ruta finalizada. No resuelve observaciones ni salda deudas.");
        else
            TempData["Error"] = error.Codigo == "RUTA_PENDIENTE"
                ? "La ruta todavía tiene entregas sin recepción sincronizada o conflictos sin revisar."
                : error.Message;
        return RedirectToAction(nameof(Index));
    }

    private async Task<RutaFormViewModel> Completar(RutaFormViewModel m)
    {
        m.Transportes = (await api.Todos<TransporteDto>("transportes")).Where(x => x.Activo).OrderBy(x => x.Codigo).ToList();
        m.Responsables = await api.Get<List<ResponsableDto>>("responsables-entrega");
        return m;
    }

    /// <summary>Confirmación de la eliminación (solo con registros.eliminar).</summary>
    [HttpGet, Authorize(Policy = "registros.eliminar")]
    public async Task<IActionResult> Eliminar(Guid id)
    {
        var r = await api.Uno<RutaDto>("rutas", id);
        if (r is null)
            return NotFound();
        return View("Confirmacion", ConfirmacionViewModel.ParaEliminar(id, $"la ruta {r.Codigo} ({r.Zona})", "/Rutas",
            "Una ruta en reparto, o con entregas preparadas, no se puede eliminar: reasigna primero esas entregas."));
    }
    /// <summary>Llama al DELETE de la API con el motivo y vuelve con el resultado: definitivo, a la papelera o el rechazo.</summary>
    [HttpPost, Authorize(Policy = "registros.eliminar")]
    public Task<IActionResult> Eliminar(ConfirmacionViewModel m) => EliminarRegistro(api, m, "rutas/" + m.Id, "/Rutas");
}

/// <summary>
/// RF-07 · entregas. Esta pantalla muestra solo el estado de la entrega, nunca el saldo:
/// entrega y deuda son independientes (criterio del Sprint 3).
/// </summary>
[Authorize(Policy = "entregas.atender")]
public class EntregasController(RepartoApi api, PlantillasMensajes plantillas) : GestionControllerBase
{
    /// <summary>Reparto y administración gestionan rutas y entregas a domicilio; Ventas solo atiende retiros en el local.</summary>
    private bool Administra => User.HasClaim("permiso", "entregas.administrar");

    public async Task<IActionResult> Index()
    {
        var f = this.Filtrar("Buscar por pedido, cliente o quién recibió…", fechas: true, selects: [
            FiltrosLista.DeCodigos("estado", "Estado", "Todos los estados", ["PREPARADA", "DESPACHADA", "ENTREGADA", "OBSERVADA", "CANCELADA"]),
            FiltrosLista.DeCodigos("modalidad", "Modalidad", "Domicilio y retiro", ["DOMICILIO", "RETIRO_LOCAL"], x => x == "DOMICILIO" ? "A domicilio" : "Retiro en el local")]);
        // Rendimiento: solo los pedidos y rutas de las entregas de esta página (antes, todos los pedidos y rutas del sistema),
        // y las consultas van a la vez.
        var datos = await api.Get<Pagina<EntregaDto>>($"entregas?{f.ParaApi()}{(f.Valor("estado") is { } e ? "&estado=" + e : "")}{(f.Valor("modalidad") is { } m ? "&modalidad=" + m : "")}");
        var pedidos = Pedidos(datos.Elementos.Select(x => x.PedidoId));
        var responsables = api.Get<List<ResponsableDto>>("responsables-entrega");
        var rutas = Rutas(datos.Elementos.Where(x => x.RutaId is not null).Select(x => x.RutaId!.Value));
        return View(new EntregasViewModel
        {
            Datos = datos,
            Pedidos = await pedidos,
            Responsables = (await responsables).ToDictionary(x => x.Id, x => x.Nombre),
            Rutas = await rutas,
            UsuarioId = Guid.TryParse(User.FindFirstValue("sub"), out var id) ? id : null
        });
    }

    [Authorize(Policy = "pedidos.consultar")]
    public async Task<IActionResult> Preparar(Guid? pedidoId) => View(await Completar(new EntregaFormViewModel { PedidoId = pedidoId }));

    [HttpPost, Authorize(Policy = "pedidos.consultar")]
    public async Task<IActionResult> Preparar(EntregaFormViewModel m)
    {
        if (!Administra && m.Modalidad != "RETIRO_LOCAL")
            ModelState.AddModelError(nameof(m.Modalidad), "Desde Ventas solo se prepara el retiro en el local; la entrega a domicilio la prepara Reparto o Administración.");
        var domicilio = m.Modalidad == "DOMICILIO";
        if (domicilio && m.RutaId is null)
            ModelState.AddModelError(nameof(m.RutaId), "La entrega a domicilio necesita una ruta.");
        CreadoDto? creada = null;
        var error = ModelState.IsValid ? await IntentarConCodigo(async () => creada = await api.Post<CreadoDto>("entregas", new
        {
            m.PedidoId,
            RutaId = domicilio ? m.RutaId : null,
            m.ResponsableId,
            m.Modalidad,
            FechaPrevista = Hora.Utc(m.FechaPrevista),
            m.OrdenEnRuta
        })) : null;
        if (ModelState.IsValid && error is null)
        {
            Correcto("Entrega preparada. Despáchala cuando la condición de pago esté resuelta.");
            if (creada is not null)
                await PrepararAviso(creada.Id);
            return RedirectToAction(nameof(Index));
        }
        if (error is not null)
            ModelState.AddModelError("", error.Codigo switch
            {
                "PEDIDO_INCOMPLETO" => "Reserva toda la cantidad confirmada de cada producto antes de preparar la entrega.",
                "RUTA_INVALIDA" => "La ruta debe estar planificada y ser del mismo responsable.",
                "RESPONSABLE_INVALIDO" => error.Message,
                _ => error.Message
            });
        return View(await Completar(m));
    }

    [HttpPost]
    public async Task<IActionResult> Despachar(Guid id)
    {
        var error = await IntentarConCodigo(async () => await api.Post<object>($"entregas/{id}/despachar"));
        if (error is null)
        {
            Correcto("Entrega despachada. Ya aparece en la app del responsable para descargar.");
            await PrepararAviso(id);
        }
        else
            TempData["Error"] = error.Codigo switch
            {
                "CONDICION_PENDIENTE" => "Antes de despachar, registra la condición de pago acordada del pedido (Cobranza).",
                "PAGO_PENDIENTE" => "El pedido es al contado y todavía tiene saldo: el despacho al contado requiere el pago completo.",
                "CREDITO_NO_AUTORIZADO" => "El crédito no alcanza o ya venció. Revisa la condición de pago del pedido.",
                _ => error.Message
            };
        return RedirectToAction(nameof(Index));
    }

    /// <summary>
    /// Sprint 6 · «Avisar al cliente». Tras preparar, despachar o recibir, deja listo el enlace de WhatsApp con el mensaje del
    /// paso en que va el pedido y su enlace de seguimiento; el mensaje de éxito lo muestra como botón. Va al número del cliente
    /// si el perfil puede consultar clientes; si no (el repartidor), WhatsApp pide elegir el contacto. Si algo falla aquí,
    /// la operación ya quedó hecha y solo no aparece el botón.
    /// </summary>
    private async Task PrepararAviso(Guid entregaId)
    {
        try
        {
            var e = await api.Uno<EntregaDto>("entregas", entregaId);
            if (e?.CodigoSeguimiento is not { } codigo)
                return;
            var seguimiento = await api.Get<SeguimientoDto>("seguimiento/" + codigo);
            string? telefono = null;
            if (e.ClienteId is Guid cliente && User.HasClaim("permiso", "clientes.consultar"))
            {
                try
                { telefono = (await api.Get<ClienteDto>("clientes/" + cliente)).Telefono; }
                catch (ApiException) { }
            }
            var mensaje = TextosSprint6.MensajeSeguimiento(seguimiento, $"{Request.Scheme}://{Request.Host}/Seguimiento/{codigo}", await plantillas.Texto("PEDIDO_ESTADO"));
            TempData["AvisoWhatsApp"] = TextosSprint6.WhatsApp(telefono, mensaje) ?? "https://wa.me/?text=" + Uri.EscapeDataString(mensaje);
            // Al tocar el botón queda registrado: «Por avisar» ya no muestra este paso del pedido.
            if (e.Estado is "PREPARADA" or "DESPACHADA")
                TempData["AvisoRegistro"] = $"PEDIDO_ESTADO|{entregaId}:{e.Estado}|{e.ClienteId}";
            TempData["AvisoCliente"] = seguimiento.Cliente;
        }
        catch (Exception ex) when (ex is ApiException or HttpRequestException) { }
    }

    [Authorize(Policy = "entregas.administrar"), Authorize(Policy = "entregas.revisar")]
    public async Task<IActionResult> Reasignar(Guid id)
    {
        var e = await api.Uno<EntregaDto>("entregas", id);
        if (e is null)
            return NotFound();
        return View(await CompletarReasignar(new ReasignarFormViewModel
        {
            Id = e.Id,
            VersionActual = e.Version,
            ResponsableId = e.ResponsableId,
            RutaId = e.RutaId,
            // La entrega ya trae el código del pedido y el cliente: no hace falta pedir todos los pedidos.
            Descripcion = string.IsNullOrEmpty(e.PedidoCodigo) ? "Entrega" : $"{e.PedidoCodigo} · {e.Cliente}"
        }));
    }

    [HttpPost, Authorize(Policy = "entregas.administrar"), Authorize(Policy = "entregas.revisar")]
    public async Task<IActionResult> Reasignar(ReasignarFormViewModel m)
    {
        if (ModelState.IsValid && await Intentar(async () => await api.Post<object>($"entregas/{m.Id}/reasignar", new
        {
            m.ResponsableId,
            m.RutaId,
            m.VersionActual,
            Motivo = m.Motivo.Trim()
        })))
        {
            Correcto("Entrega reasignada. Las capturas hechas sobre la versión anterior quedarán en conflicto para revisión.");
            return RedirectToAction(nameof(Index));
        }
        return View(await CompletarReasignar(m));
    }

    /// <summary>Carga manual de la recepción (retiro en el local o respaldo del teléfono), con el contrato de sincronización.</summary>
    public async Task<IActionResult> Recepcion(Guid id)
    {
        var e = await api.Uno<EntregaDto>("entregas", id);
        if (e is null)
            return NotFound();
        return View(new RecepcionFormViewModel
        {
            EntregaId = e.Id,
            VersionBase = e.Version,
            // La entrega ya trae el código del pedido y el cliente: no hace falta pedir todos los pedidos.
            Descripcion = string.IsNullOrEmpty(e.PedidoCodigo) ? "Entrega" : $"{e.PedidoCodigo} · {e.Cliente}"
        });
    }

    [HttpPost, RequestSizeLimit(4_000_000)]
    public async Task<IActionResult> Recepcion(RecepcionFormViewModel m)
    {
        if (m.Fotos.Count is < 1 or > 3)
            ModelState.AddModelError(nameof(m.Fotos), "Adjunta de 1 a 3 fotos de evidencia.");
        if (decimal.Round(m.PesoRecibido, 3) != m.PesoRecibido)
            ModelState.AddModelError(nameof(m.PesoRecibido), "El peso admite hasta tres decimales.");
        var evidencias = new List<object>();
        foreach (var f in m.Fotos)
        {
            var tipo = f.ContentType is "image/png" ? "image/png" : f.ContentType is "image/jpeg" ? "image/jpeg" : null;
            if (tipo is null || f.Length > 524288)
            { ModelState.AddModelError(nameof(m.Fotos), "Cada foto debe ser JPEG o PNG de hasta 512 KiB."); break; }
            using var copia = new MemoryStream();
            await f.CopyToAsync(copia);
            evidencias.Add(new { Tipo = tipo, ContenidoBase64 = Convert.ToBase64String(copia.ToArray()) });
        }
        var autor = User.FindFirstValue("sub");
        if (ModelState.IsValid)
        {
            SincronizacionDto? r = null;
            if (await Intentar(async () => r = await api.Post<SincronizacionDto>("recepciones/sincronizar", new
            {
                Recepciones = new[] { new
                {
                    m.ClaveUnica,
                    m.EntregaId,
                    m.VersionBase,
                    AutorId = autor,
                    FechaReal = Hora.Utc(m.FechaReal),
                    m.PesoRecibido,
                    m.Unidad,
                    m.Conforme,
                    Receptor = m.Receptor.Trim(),
                    Observacion = m.Observacion?.Trim() ?? "",
                    Evidencias = evidencias
                } }
            })))
            {
                var estado = r?.Resultados.FirstOrDefault()?.Estado;
                Correcto(estado == "CONFLICTO"
                    ? "La recepción quedó en conflicto: la entrega cambió. Una persona autorizada debe revisarla."
                    : m.Conforme ? "Recepción confirmada: la entrega quedó ENTREGADA. El saldo del cliente no cambia."
                    : "Recepción confirmada con observaciones: la entrega quedó OBSERVADA. No es un rechazo.");
                if (estado != "CONFLICTO")
                    await PrepararAviso(m.EntregaId);
                return RedirectToAction(nameof(Index));
            }
        }
        m.Fotos = [];
        return View(m);
    }

    /// <summary>
    /// RF-14 · constancia en PDF. Solo existe con recepción conforme confirmada en el servidor. H-14: la abren Ventas y
    /// Finanzas, el ADMINISTRADOR y el repartidor de esa entrega; la API decide el acceso y quita el saldo a los dos últimos.
    /// </summary>
    public async Task<IActionResult> Constancia(Guid id)
    {
        try
        {
            var archivo = await api.Descargar($"entregas/{id}/constancia", "Constancia.pdf");
            Response.Headers.CacheControl = "no-store";
            return File(archivo.Contenido, "application/pdf", archivo.Nombre);
        }
        catch (ApiException e) when (e.Estado is not (401 or 403))
        {
            TempData["Error"] = e.Codigo switch
            {
                "RECEPCION_PENDIENTE" => "Todavía no hay constancia: la recepción no está confirmada en el servidor. Una captura que sigue en el teléfono no alcanza.",
                "RECEPCION_OBSERVADA" => "Esta entrega no tiene constancia definitiva: la recepción se registró con observaciones.",
                _ => e.Message
            };
            return RedirectToAction(nameof(Index));
        }
        catch (ApiException e) when (e.Estado == 403)
        {
            TempData["Error"] = "Solo el repartidor de esta entrega, Ventas, Finanzas o el Administrador abren su constancia.";
            return RedirectToAction(nameof(Index));
        }
    }

    private async Task<Dictionary<Guid, PedidoDto>> Pedidos(IEnumerable<Guid> ids) =>
        User.HasClaim("permiso", "pedidos.consultar") ? (await api.Varios<PedidoDto>("pedidos", ids)).ToDictionary(x => x.Id) : [];

    private async Task<EntregaFormViewModel> Completar(EntregaFormViewModel m)
    {
        // Rendimiento: la API devuelve solo los pedidos confirmados que todavía no tienen entrega (antes se traían todos los
        // pedidos y todas las entregas de la historia para cruzarlos aquí).
        m.Pedidos = (await api.Todos<PedidoDto>("pedidos?estadoComercial=CONFIRMADO&sinEntrega=true"))
            .OrderBy(x => x.FechaComprometida).ToList();
        if (!Administra)
            m.Modalidad = "RETIRO_LOCAL";
        m.PuedeDomicilio = Administra;
        m.Responsables = await api.Get<List<ResponsableDto>>("responsables-entrega" + (Administra ? "" : "?modalidad=RETIRO_LOCAL"));
        m.Rutas = Administra ? (await api.Todos<RutaDto>("rutas?estado=PLANIFICADA")).OrderBy(x => x.Fecha).ToList() : [];
        return m;
    }

    private async Task<Dictionary<Guid, RutaDto>> Rutas(IEnumerable<Guid> ids) =>
        Administra ? (await api.Varios<RutaDto>("rutas", ids)).ToDictionary(x => x.Id) : [];

    private async Task<ReasignarFormViewModel> CompletarReasignar(ReasignarFormViewModel m)
    {
        m.Responsables = await api.Get<List<ResponsableDto>>("responsables-entrega");
        m.Rutas = (await api.Todos<RutaDto>("rutas?estado=PLANIFICADA")).OrderBy(x => x.Fecha).ToList();
        return m;
    }

    /// <summary>Confirmación de la eliminación (solo con registros.eliminar).</summary>
    [HttpGet, Authorize(Policy = "registros.eliminar")]
    public async Task<IActionResult> Eliminar(Guid id)
    {
        var e = await api.Uno<EntregaDto>("entregas", id);
        if (e is null)
            return NotFound();
        return View("Confirmacion", ConfirmacionViewModel.ParaEliminar(id, $"la entrega del pedido {e.PedidoCodigo}", "/Entregas",
            e.Estado == "PREPARADA" ? "La entrega preparada se borra y el pedido queda sin entrega, con sus reservas, para prepararla otra vez."
                : "Una entrega despachada, u observada sin resolución, sigue en curso y no se puede eliminar. Una entregada, cancelada u observada ya resuelta queda en la papelera."));
    }
    /// <summary>Llama al DELETE de la API con el motivo y vuelve con el resultado: definitivo, a la papelera o el rechazo.</summary>
    [HttpPost, Authorize(Policy = "registros.eliminar")]
    public Task<IActionResult> Eliminar(ConfirmacionViewModel m) => EliminarRegistro(api, m, "entregas/" + m.Id, "/Entregas");
}

/// <summary>RNF-01 · revisión humana de los conflictos de sincronización. Nunca se resuelven solos.</summary>
[Authorize(Policy = "entregas.revisar")]
public class RecepcionesController(RepartoApi api) : GestionControllerBase
{
    public async Task<IActionResult> Conflictos()
    {
        var f = this.Filtrar("Buscar por pedido, cliente, repartidor o motivo…");
        // La API trae la versión, el estado y el código del pedido de cada entrega en conflicto: alcanza con entregas.revisar.
        var datos = await api.Get<Pagina<RecepcionDto>>($"recepciones/conflictos?{f.ParaApi()}");
        var ids = datos.Elementos.Where(x => x.PedidoId is not null).Select(x => x.PedidoId!.Value);
        return View(new ConflictosViewModel
        {
            Datos = datos,
            Pedidos = User.HasClaim("permiso", "pedidos.consultar") ? (await api.Varios<PedidoDto>("pedidos", ids)).ToDictionary(x => x.Id) : []
        });
    }

    public async Task<IActionResult> Revisar(Guid id) => View(await Completar(new RevisarFormViewModel { Id = id }));

    [HttpPost]
    public async Task<IActionResult> Revisar(RevisarFormViewModel m)
    {
        var error = ModelState.IsValid ? await IntentarConCodigo(async () => await api.Post<object>($"recepciones/{m.Id}/revisar", new
        {
            m.Aplicar,
            m.VersionActual,
            Motivo = m.Motivo.Trim()
        })) : null;
        if (ModelState.IsValid && error is null)
        {
            Correcto(m.Aplicar ? "Captura aplicada: la entrega toma el resultado de la recepción." : "Captura descartada. Se conserva con su evidencia y el motivo.");
            return RedirectToAction(nameof(Conflictos));
        }
        if (error is not null)
            ModelState.AddModelError("", error.Codigo switch
            {
                "VERSION_CONFLICTO" => "La entrega cambió mientras revisabas. Vuelve a abrir la revisión.",
                "RECEPCION_NO_APLICABLE" => "No se puede aplicar: la entrega ya tiene una recepción o no está despachada. Puedes descartarla.",
                _ => error.Message
            });
        return View(await Completar(m));
    }

    public async Task<IActionResult> Evidencia(Guid id, Guid evidenciaId)
    {
        var archivo = await api.Archivo($"recepciones/{id}/evidencias/{evidenciaId}");
        if (archivo is null)
            return NotFound();
        Response.Headers.CacheControl = "no-store";
        return File(archivo.Value.Contenido, archivo.Value.Tipo);
    }

    private async Task<RevisarFormViewModel> Completar(RevisarFormViewModel m)
    {
        m.Detalle = await api.Get<RecepcionDetalleDto>($"recepciones/{m.Id}");
        // Se relee en cada carga: si la entrega cambió mientras se revisaba, la API responde VERSION_CONFLICTO.
        m.Entrega = m.Detalle.Entrega;
        if (m.Entrega is not null)
            m.VersionActual = m.Entrega.Version;
        if (m.Entrega is not null && User.HasClaim("permiso", "pedidos.consultar"))
            m.Pedido = await api.Get<PedidoDto>($"pedidos/{m.Entrega.PedidoId}");
        return m;
    }
}
