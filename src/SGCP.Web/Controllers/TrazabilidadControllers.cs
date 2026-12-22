using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SGCP.Web.Models.Dtos;
using SGCP.Web.Services;
namespace SGCP.Web.Controllers;

/// <summary>
/// Sprint 6 · QR del producto. La etiqueta impresa apunta a /p/{id}. Quien la escanea sin sesión, o el comprador, ve el producto
/// como en un catálogo (nombre, presentación, precio y si hay hoy). El personal con acceso al catálogo va a la ficha del producto,
/// donde cada perfil ve su parte: editar, precios, lotes, pedidos u órdenes según sus permisos.
/// </summary>
[AllowAnonymous]
public class ProductoPublicoController(CatalogoApi api, TiendaServicio tienda, Microsoft.Extensions.Options.IOptions<SGCP.Web.Models.NegocioOpciones> negocio) : Controller
{
    [HttpGet("/p/{id:guid}")]
    public async Task<IActionResult> Ver(Guid id, string? vista)
    {
        // vista=cliente: el personal ve la página como la ve el cliente, sin ir a la ficha.
        if (vista != "cliente" && User.Identity?.IsAuthenticated == true && !User.IsInRole("COMPRADOR") && User.HasClaim("permiso", "catalogo.consultar"))
            return Redirect("/Productos/Detalle/" + id);
        try
        {
            // La copia del catálogo de la tienda alcanza para la ficha y sus relacionados; un producto recién creado se pide directo.
            List<ProductoPublicoDto> catalogo = [];
            try { catalogo = await tienda.Catalogo(); } catch (ApiException) { }
            var producto = catalogo.FirstOrDefault(x => x.Id == id) ?? await api.Get<ProductoPublicoDto>("catalogo-publico/" + id);
            var relacionados = catalogo.Where(x => x.Id != id && x.ClasificacionId == producto.ClasificacionId)
                .Concat(catalogo.Where(x => x.Id != id && x.ClasificacionId != producto.ClasificacionId && x.Familia == producto.Familia))
                .Take(4).ToList();
            return View(new ProductoPaginaViewModel { Producto = producto, Relacionados = relacionados, Negocio = negocio.Value });
        }
        catch (ApiException e) when (e.Estado is 400 or 404 or 429 or 503)
        {
            Response.StatusCode = e.Estado;
            ViewData["Error"] = e.Estado == 429 ? "Hiciste muchas consultas seguidas. Espera un minuto y vuelve a intentar." : e.Message;
            ViewData["Negocio"] = negocio.Value;
            return View("NoDisponible");
        }
    }
}

public class ProductoPaginaViewModel
{
    public ProductoPublicoDto Producto { get; set; } = new();
    public List<ProductoPublicoDto> Relacionados { get; set; } = [];
    public SGCP.Web.Models.NegocioOpciones Negocio { get; set; } = new();
}

/// <summary>
/// Sprint 6 · Buscador de la barra superior: un código (PED-005, DEMO-L1, NV-000010, COT-003, el código de seguimiento) abre su
/// ficha directo; un nombre lista lo que coincide. La API solo devuelve lo que el perfil puede consultar.
/// </summary>
[Authorize]
public class BuscarController(PedidosApi api) : Controller
{
    [HttpGet("/Buscar")]
    public async Task<IActionResult> Index(string? q)
    {
        var texto = (q ?? "").Trim();
        ViewData["Q"] = texto;
        if (texto.Length < 2)
            return View(new List<ResultadoBusquedaDto>());
        var resultados = await api.Get<List<ResultadoBusquedaDto>>("buscar?q=" + Uri.EscapeDataString(texto));
        var exactos = resultados.Where(x => string.Equals(x.Codigo, texto, StringComparison.OrdinalIgnoreCase)).ToList();
        if (exactos.Count == 1)
            return Redirect(exactos[0].Enlace);
        if (resultados.Count == 1)
            return Redirect(resultados[0].Enlace);
        return View(resultados);
    }
}
