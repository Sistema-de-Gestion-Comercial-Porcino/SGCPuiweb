using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SGCP.Web.Models.Dtos;
using SGCP.Web.Models.ViewModels;
using SGCP.Web.Services;
namespace SGCP.Web.Controllers;

/// <summary>
/// RF-17 · registro manual del control de frío, sobre un lote en cámara o sobre una entrega en transporte.
/// El sistema no mide: registra lo que el responsable leyó y evaluó. La API decide quién controla qué:
/// los lotes piden inventario.administrar y las entregas, que la entrega sea del usuario (o gestión global).
/// </summary>
[Authorize(Policy = "frio.administrar")]
public class FrioController(FrioApi api) : GestionControllerBase
{
    private bool PuedeLotes => User.HasClaim("permiso", "inventario.administrar");
    private bool PuedeEntregas => User.HasClaim("permiso", "entregas.administrar") || User.HasClaim("permiso", "entregas.repartir");

    public async Task<IActionResult> Index()
    {
        var f = this.Filtrar("Buscar por cámara, lote, ubicación o responsable…", fechas: true,
            selects: FiltrosLista.DeCodigos("evaluacion", "Evaluación", "Todas las evaluaciones", ["APTO", "OBSERVADO", "RECHAZADO"]));
        var datos = await api.Get<Pagina<ControlFrioDto>>($"controles-frio?{f.ParaApi()}{(f.Valor("evaluacion") is { } e ? "&evaluacion=" + e : "")}");
        var entregas = PuedeEntregas ? Texto(await api.Varios<EntregaDto>("entregas", datos.Elementos.Where(x => x.EntregaId is not null).Select(x => x.EntregaId!.Value))) : [];
        return View(new FrioListaViewModel
        {
            Datos = datos,
            // Rendimiento: solo los lotes de las lecturas de esta página.
            Lotes = User.HasClaim("permiso", "inventario.consultar")
                ? (await api.Varios<LoteDto>("lotes", datos.Elementos.Where(x => x.LoteId is not null).Select(x => x.LoteId!.Value))).ToDictionary(x => x.Id) : [],
            Entregas = entregas.ToDictionary(x => x.Entrega.Id, x => x.Texto),
            Productos = await Nombres.Productos(api),
            Nombres = await Nombres.Usuarios(api, User)
        });
    }

    public async Task<IActionResult> Registrar(Guid? loteId, Guid? entregaId) =>
        View(await Completar(new FrioFormViewModel
        {
            LoteId = loteId,
            EntregaId = entregaId,
            // Quien no controla lotes (ENTREGA) empieza directamente en «entrega en transporte».
            Objetivo = entregaId is not null || !PuedeLotes ? FrioFormViewModel.ObjetivoEntrega : FrioFormViewModel.ObjetivoLote
        }));

    [HttpPost]
    public async Task<IActionResult> Registrar(FrioFormViewModel m)
    {
        if (m.Objetivo is FrioFormViewModel.ObjetivoLote or FrioFormViewModel.ObjetivoCamara && !PuedeLotes)
            ModelState.AddModelError(nameof(m.Objetivo), "Tu perfil registra frío sobre entregas, no sobre lotes en cámara.");
        if (m.Objetivo == FrioFormViewModel.ObjetivoEntrega && !PuedeEntregas)
            ModelState.AddModelError(nameof(m.Objetivo), "Tu perfil registra frío sobre lotes en cámara, no sobre entregas.");
        var esEntrega = m.Objetivo == FrioFormViewModel.ObjetivoEntrega;
        // Un lote o una cámara completa se registran sobre una cámara de la lista; una entrega, sobre el lugar escrito.
        if (!esEntrega && m.CamaraId is null)
            ModelState.AddModelError(nameof(m.CamaraId), m.Objetivo == FrioFormViewModel.ObjetivoCamara ? "Elige la cámara controlada." : "Elige la cámara donde está el lote.");
        if (esEntrega && string.IsNullOrWhiteSpace(m.Ubicacion))
            ModelState.AddModelError(nameof(m.Ubicacion), "Indica dónde va el producto (vehículo, caja térmica).");
        if (ModelState.IsValid && await Intentar(async () => await api.Post<CreadoDto>("controles-frio", new
        {
            // Se manda uno u otro, nunca los dos: la API lo exige (REFERENCIA_FRIO_INVALIDA).
            // Lote, entrega o, sin ninguno de los dos, la cámara completa indicada en Ubicación.
            LoteId = m.Objetivo == FrioFormViewModel.ObjetivoLote ? m.LoteId : null,
            EntregaId = esEntrega ? m.EntregaId : null,
            InicioFalla = m.InicioFalla is DateTime inicio ? Hora.Utc(inicio) : (DateTime?)null,
            m.Temperatura,
            m.Evaluacion,
            // La cámara sale de la lista; el texto solo se escribe para una entrega en transporte.
            CamaraId = esEntrega ? null : m.CamaraId,
            Ubicacion = esEntrega ? m.Ubicacion?.Trim() : null,
            Fecha = Hora.Utc(m.Fecha),
            m.Observacion
        })))
        {
            Correcto(m.Evaluacion != "RECHAZADO" ? "Control de frío registrado con su responsable y evaluación."
                : m.Objetivo == FrioFormViewModel.ObjetivoCamara
                    ? $"Control registrado. Los lotes que estuvieron en {m.Camaras.FirstOrDefault(c => c.Id == m.CamaraId)?.Nombre ?? "la cámara"} desde el inicio de la falla quedaron en revisión (bloqueados) con su incidencia; lo que salió antes no se tocó."
                    : esEntrega ? "Control registrado. Al ser rechazado, los lotes reservados para ese pedido quedaron bloqueados."
                    : "Control registrado. El lote quedó bloqueado con su incidencia.");
            return RedirectToAction(nameof(Index));
        }
        return View(await Completar(m));
    }

    private async Task<FrioFormViewModel> Completar(FrioFormViewModel m)
    {
        m.PuedeLotes = PuedeLotes;
        m.PuedeEntregas = PuedeEntregas;
        // Sin inventario.administrar no se pide GET lotes: la API respondería 403 y la pantalla entera fallaría.
        m.Lotes = PuedeLotes ? (await api.Todos<LoteDto>("lotes")).OrderBy(x => x.Codigo).ToList() : [];
        m.Productos = await Nombres.Productos(api);
        // La lista ya no se arma con los textos de las existencias («Cámara 1» y «camara 1 » eran dos): sale de la API de cámaras.
        m.Camaras = PuedeLotes ? [.. (await api.Get<Pagina<CamaraDto>>("camaras?activa=true&tamanoPagina=100")).Elementos] : [];
        m.CamaraDeLote = PuedeLotes
            ? (await api.Todos<ExistenciaDto>("existencias")).Where(x => x.CamaraId is not null && x.CantidadFisica > 0)
                .GroupBy(x => x.LoteId).ToDictionary(g => g.Key, g => g.OrderByDescending(x => x.CantidadFisica).First().CamaraId!.Value)
            : [];
        m.Entregas = PuedeEntregas
            ? Texto(await api.Todos<EntregaDto>("entregas?estado=DESPACHADA")).OrderBy(x => x.Entrega.FechaPrevista)
                .Select(x => new KeyValuePair<Guid, string>(x.Entrega.Id, x.Texto)).ToList()
            : [];
        return m;
    }

    /// <summary>
    /// Entregas visibles para el usuario (la API ya filtra: gestión global ve todas; el responsable, las suyas) con un texto legible.
    /// Desde la API v5.1.8, GET entregas trae el código del pedido y el cliente, sin consultar pedidos.
    /// </summary>
    private static List<(EntregaDto Entrega, string Texto)> Texto(IEnumerable<EntregaDto> entregas) => entregas
        .Select(e => (e, string.IsNullOrEmpty(e.PedidoCodigo) ? $"Entrega prevista {Hora.Mostrar(e.FechaPrevista)}" : $"{e.PedidoCodigo} · {e.Cliente}")).ToList();

    /// <summary>Confirmación de la eliminación (solo con registros.eliminar).</summary>
    [HttpGet, Authorize(Policy = "registros.eliminar")]
    public async Task<IActionResult> Eliminar(Guid id)
    {
        var c = await api.Uno<ControlFrioDto>("controles-frio", id);
        if (c is null)
            return NotFound();
        return View("Confirmacion", ConfirmacionViewModel.ParaEliminar(id, $"el control de frío de {c.Ubicacion} ({Hora.Mostrar(c.Fecha)})", "/Frio",
            c.Evaluacion == "RECHAZADO" ? "Este control rechazó y bloqueó lotes: queda en la papelera y los lotes siguen bloqueados hasta que se revisen."
                : "Un control apto u observado no bloqueó nada y se borra definitivamente."));
    }
    /// <summary>Llama al DELETE de la API con el motivo y vuelve con el resultado: definitivo, a la papelera o el rechazo.</summary>
    [HttpPost, Authorize(Policy = "registros.eliminar")]
    public Task<IActionResult> Eliminar(ConfirmacionViewModel m) => EliminarRegistro(api, m, "controles-frio/" + m.Id, "/Frio");
}
