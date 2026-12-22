using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SGCP.Web.Models.Dtos;
using SGCP.Web.Models.ViewModels;
using SGCP.Web.Services;
namespace SGCP.Web.Controllers;

// Sprint 6 · Ofertas y cupones, «Avísame cuando vuelva» y solicitudes de atención.

public class PromocionFormViewModel
{
    public Guid? Id { get; set; }
    public string Tipo { get; set; } = "OFERTA";
    [Required(ErrorMessage = "Escribe un nombre para reconocerla."), StringLength(120, MinimumLength = 3)]
    public string Nombre { get; set; } = "";
    [StringLength(30)]
    public string? Codigo { get; set; }
    public Guid? ProductoId { get; set; }
    [Range(typeof(decimal), "1", "90", ParseLimitsInInvariantCulture = true, ConvertValueInInvariantCulture = true, ErrorMessage = "El descuento va de 1 % a 90 %.")]
    public decimal Porcentaje { get; set; } = 10;
    [Required(ErrorMessage = "Indica desde cuándo.")]
    public DateTime? Desde { get; set; }
    [Required(ErrorMessage = "Indica hasta cuándo.")]
    public DateTime? Hasta { get; set; }
    [Range(1, 100000, ErrorMessage = "El tope de usos va de 1 a 100 000.")]
    public int? UsosMaximos { get; set; }
    /// <summary>Sprint 6: la API avisa si el descuento deja productos en su costo o por debajo; se marca para crearlo igual.</summary>
    public bool ConfirmarMargenNoPositivo { get; set; }

    public object Peticion() => new
    {
        Tipo,
        Nombre = Nombre.Trim(),
        Codigo = Tipo == "CUPON" ? Codigo?.Trim().ToUpperInvariant() : null,
        ProductoId = Tipo == "OFERTA" ? ProductoId : null,
        Porcentaje,
        // Desde el inicio del primer día hasta el final del último, en hora de Bolivia.
        Desde = Hora.Utc(Desde!.Value.Date),
        Hasta = Hora.Utc(Hasta!.Value.Date.AddDays(1).AddSeconds(-1)),
        UsosMaximos = Tipo == "CUPON" ? UsosMaximos : null,
        ConfirmarMargenNoPositivo
    };
}

public class PromocionesViewModel
{
    public List<PromocionDto> Promociones { get; set; } = [];
    public int Vigentes { get; set; }
    public List<ProductoDto> Productos { get; set; } = [];
    public PromocionFormViewModel Nueva { get; set; } = new();
}

/// <summary>Ofertas de productos por fechas y cupones para todo el pedido. Las ve Ventas; las cambia quien administra costos.</summary>
[Authorize(Policy = "costos.consultar")]
public class PromocionesController(PreciosApi api, TiendaServicio tienda) : GestionControllerBase
{
    /// <summary>Con <paramref name="producto"/> (desde «Cómo va tu negocio», lo que no se mueve) el formulario llega con ese producto.</summary>
    public async Task<IActionResult> Index(Guid? editar, Guid? producto)
    {
        var m = await Completar(new PromocionesViewModel(), editar);
        if (editar is null && producto is Guid id && m.Productos.FirstOrDefault(x => x.Id == id) is { } p)
        {
            m.Nueva.Tipo = "OFERTA";
            m.Nueva.ProductoId = id;
            m.Nueva.Nombre = "Oferta de " + p.Nombre;
        }
        return View(m);
    }

    private async Task<PromocionesViewModel> Completar(PromocionesViewModel m, Guid? editar = null)
    {
        var promociones = api.Get<List<PromocionDto>>("promociones");
        var productos = api.Todos<ProductoDto>("productos?activo=true");
        await Task.WhenAll(promociones, productos);
        var todas = promociones.Result;
        m.Vigentes = todas.Count(x => x.Vigente);
        var f = this.Filtrar("Buscar por nombre, cupón o producto…",
            selects: [FiltrosLista.DeCodigos("tipo", "Tipo", "Ofertas y cupones", ["OFERTA", "CUPON"], x => x == "CUPON" ? "Cupones" : "Ofertas"),
                new FiltroSelect { Nombre = "estado", Etiqueta = "Estado", Todos = "Todos los estados", Opciones = [new("vigente", "Vigentes"), new("programada", "Programadas"), new("pausada", "Pausadas"), new("termino", "Terminadas")] }]);
        static string Estado(PromocionDto x) => x.Vigente ? "vigente" : !x.Activa ? "pausada" : x.Hasta < DateTime.UtcNow ? "termino" : "programada";
        m.Promociones = this.Paginar(f, todas.Where(x => f.Coincide(x.Nombre, x.Codigo, x.Producto) && f.Es("tipo", x.Tipo) && f.Es("estado", Estado(x))), todas.Count);
        m.Productos = productos.Result.OrderBy(x => x.Nombre).ToList();
        if (editar is Guid id && todas.FirstOrDefault(x => x.Id == id) is { } p)
            m.Nueva = new PromocionFormViewModel
            {
                Id = p.Id, Tipo = p.Tipo, Nombre = p.Nombre, Codigo = p.Codigo, ProductoId = p.ProductoId, Porcentaje = p.Porcentaje,
                Desde = Hora.Local(p.Desde).Date, Hasta = Hora.Local(p.Hasta).Date, UsosMaximos = p.UsosMaximos
            };
        else if (m.Nueva.Desde is null)
        {
            m.Nueva.Desde = Hora.Local(DateTime.UtcNow).Date;
            m.Nueva.Hasta = m.Nueva.Desde.Value.AddDays(7);
        }
        return m;
    }

    [HttpPost, Authorize(Policy = "costos.administrar")]
    public async Task<IActionResult> Index([Bind(Prefix = "Nueva")] PromocionFormViewModel m)
    {
        if (m.Tipo == "OFERTA" && m.ProductoId is null)
            ModelState.AddModelError("Nueva.ProductoId", "Elige el producto en oferta.");
        if (m.Tipo == "CUPON" && string.IsNullOrWhiteSpace(m.Codigo))
            ModelState.AddModelError("Nueva.Codigo", "Escribe el código que dirá el cliente.");
        string? codigo = null;
        if (ModelState.IsValid && await Intentar(async () =>
        {
            if (m.Id is Guid id)
                await api.Put<object>($"promociones/{id}", m.Peticion());
            else
                await api.Post<object>("promociones", m.Peticion());
        }, e => { codigo = e.Codigo; return e; }))
        {
            tienda.Renovar();
            Correcto(m.Tipo == "CUPON"
                ? $"Cupón {m.Codigo!.Trim().ToUpperInvariant()} guardado: {m.Porcentaje:0.##} % del pedido."
                : $"Oferta guardada: {m.Porcentaje:0.##} %. Ya se ve en la tienda.");
            return RedirectToAction(nameof(Index));
        }
        // Sprint 6: el descuento deja productos sin ganancia; aparece la casilla para confirmarlo.
        ViewData["ConfirmarMargen"] = codigo == "CONFIRMAR_MARGEN";
        return View(await Completar(new PromocionesViewModel { Nueva = m }));
    }

    [HttpPost, Authorize(Policy = "costos.administrar")]
    public async Task<IActionResult> Estado(Guid id, bool activa)
    {
        if (await Intentar(() => api.Post<object>($"promociones/{id}/estado", new { activa })))
        {
            tienda.Renovar();
            Correcto(activa ? "Promoción activada." : "Promoción pausada. Los pedidos ya confirmados conservan su descuento.");
        }
        return RedirectToAction(nameof(Index));
    }
}

/// <summary>
/// «Avísame cuando vuelva». El comprador lo pide desde la tienda y ve los suyos; Ventas ve lo que esperan los clientes,
/// con los que ya se pueden avisar primero, y los marca al avisar por WhatsApp.
/// </summary>
[Authorize]
public class AvisosController(ClientesApi api) : GestionControllerBase
{
    public async Task<IActionResult> Index(bool todos = false)
    {
        var estado = new FiltroSelect { Nombre = "estado", Etiqueta = "Estado", Todos = "Todos los estados",
            Opciones = [new("volvio", "Ya volvió, falta avisar"), new("espera", "Sigue sin haber"), new("avisado", "Ya avisado")] };
        static string Estado(AvisoDisponibilidadDto a) => a.AvisadoEn is not null ? "avisado" : a.DisponibleAhora ? "volvio" : "espera";
        if (User.IsInRole("COMPRADOR"))
        {
            var f0 = this.Filtrar("Buscar producto…", selects: estado);
            var mios = await api.Get<List<AvisoDisponibilidadDto>>("avisos-disponibilidad/mios");
            return View("Mios", this.Paginar(f0, mios.Where(x => f0.Coincide(x.Producto) && f0.Es("estado", Estado(x))), mios.Count));
        }
        if (!User.HasClaim("permiso", "clientes.consultar"))
            return Forbid();
        ViewData["Todos"] = todos;
        var f = this.Filtrar("Buscar por cliente, teléfono o producto…", fechas: true, selects: estado);
        var lista = await api.Get<List<AvisoDisponibilidadDto>>("avisos-disponibilidad?pendientes=" + (!todos).ToString().ToLowerInvariant());
        ViewData["Listos"] = lista.Count(x => x.AvisadoEn is null && x.DisponibleAhora);
        return View(this.Paginar(f, lista.Where(x => f.Coincide(x.Cliente, x.Telefono, x.Producto) && f.Es("estado", Estado(x)) && f.EnRango(x.CreadoEn)), lista.Count));
    }

    /// <summary>Desde la página del producto en la tienda. Sin cuenta de comprador, se inicia sesión y se vuelve.</summary>
    [HttpPost, AllowAnonymous]
    public async Task<IActionResult> Pedir(Guid productoId)
    {
        var volver = $"/p/{productoId}";
        if (User.Identity?.IsAuthenticated != true)
            return Redirect("/Cuenta/IniciarSesion?ReturnUrl=" + Uri.EscapeDataString(volver + "#avisame"));
        if (!User.IsInRole("COMPRADOR"))
        {
            TempData["Error"] = "«Avísame» es para la cuenta de un cliente.";
            return Redirect(volver);
        }
        if (await Intentar(() => api.Post<object>("avisos-disponibilidad", new { productoId })))
            Correcto("Listo: te avisaremos por WhatsApp cuando vuelva. Lo ves en «Mis avisos».");
        else
            TempData["Error"] = PrimerError("No pudimos guardar tu aviso.");
        return Redirect(volver);
    }

    [HttpPost, Authorize(Roles = "COMPRADOR")]
    public async Task<IActionResult> Cancelar(Guid id)
    {
        if (await Intentar(() => api.Pedir<object>(HttpMethod.Delete, $"avisos-disponibilidad/{id}")))
            Correcto("Ya no te avisaremos de ese producto.");
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, Authorize(Policy = "clientes.administrar")]
    public async Task<IActionResult> Avisado(Guid id)
    {
        if (await Intentar(() => api.Post<object>($"avisos-disponibilidad/{id}/avisado")))
            Correcto("Marcado como avisado.");
        else
            TempData["Error"] = PrimerError("No se pudo marcar.");
        return RedirectToAction(nameof(Index));
    }

    private string PrimerError(string porDefecto) =>
        ModelState.Values.SelectMany(x => x.Errors).Select(x => x.ErrorMessage).FirstOrDefault() ?? porDefecto;
}

public class AtencionFormViewModel
{
    [Required(ErrorMessage = "Elige de qué se trata.")]
    public string Tema { get; set; } = "CONSULTA";
    [Required(ErrorMessage = "Cuéntanos qué necesitas."), StringLength(500, MinimumLength = 5, ErrorMessage = "Escribe de 5 a 500 letras.")]
    public string Mensaje { get; set; } = "";
    public bool PrefiereLlamada { get; set; }
}

public class AtencionViewModel
{
    public List<AtencionDto> Solicitudes { get; set; } = [];
    public AtencionFormViewModel Nueva { get; set; } = new();
    public bool Pendientes { get; set; } = true;
}

/// <summary>Solicitudes de atención: el comprador pide que lo atiendan; Ventas las atiende y anota qué se hizo.</summary>
[Authorize]
public class AtencionController(ClientesApi api) : GestionControllerBase
{
    public async Task<IActionResult> Index(bool pendientes = true)
    {
        var tema = FiltrosLista.DeCodigos("tema", "Tema", "Todos los temas", ["CONSULTA", "PEDIDO_GRANDE", "RECLAMO", "OTRO"], AtencionDto.NombreTema);
        if (User.IsInRole("COMPRADOR"))
        {
            var f0 = this.Filtrar("Buscar en tus mensajes…", selects: tema);
            var mias = await api.Get<List<AtencionDto>>("atenciones/mias");
            return View("Mia", new AtencionViewModel { Solicitudes = this.Paginar(f0, mias.Where(x => f0.Coincide(x.Mensaje, x.Respuesta) && f0.Es("tema", x.Tema)), mias.Count) });
        }
        if (!User.HasClaim("permiso", "clientes.consultar"))
            return Forbid();
        var f = this.Filtrar("Buscar por cliente, teléfono o mensaje…", fechas: true, selects: tema);
        var todas = await api.Get<List<AtencionDto>>("atenciones" + (pendientes ? "?estado=PENDIENTE" : ""));
        return View(new AtencionViewModel
        {
            Pendientes = pendientes,
            Solicitudes = this.Paginar(f, todas.Where(x => f.Coincide(x.Cliente, x.Telefono, x.Mensaje, x.Respuesta) && f.Es("tema", x.Tema) && f.EnRango(x.CreadaEn)), todas.Count)
        });
    }

    [HttpPost, Authorize(Roles = "COMPRADOR")]
    public async Task<IActionResult> Index([Bind(Prefix = "Nueva")] AtencionFormViewModel m)
    {
        if (ModelState.IsValid && await Intentar(() => api.Post<object>("atenciones", new { m.Tema, Mensaje = m.Mensaje.Trim(), m.PrefiereLlamada })))
        {
            Correcto(m.PrefiereLlamada ? "Recibimos tu solicitud: te llamaremos pronto." : "Recibimos tu solicitud: te escribiremos pronto por WhatsApp.");
            return RedirectToAction(nameof(Index));
        }
        return View("Mia", new AtencionViewModel { Nueva = m, Solicitudes = await api.Get<List<AtencionDto>>("atenciones/mias") });
    }

    [HttpPost, Authorize(Policy = "clientes.administrar")]
    public async Task<IActionResult> Atender(Guid id, string? respuesta)
    {
        if (await Intentar(() => api.Post<object>($"atenciones/{id}/atender", new { respuesta = respuesta?.Trim() ?? "" })))
            Correcto("Solicitud atendida. El cliente ve la respuesta en su cuenta.");
        else
            TempData["Error"] = ModelState.Values.SelectMany(x => x.Errors).Select(x => x.ErrorMessage).FirstOrDefault() ?? "No se pudo marcar como atendida.";
        return RedirectToAction(nameof(Index));
    }
}
