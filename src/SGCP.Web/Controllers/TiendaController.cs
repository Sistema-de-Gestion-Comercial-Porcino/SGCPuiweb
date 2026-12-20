using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using SGCP.Web.Models;
using SGCP.Web.Models.Dtos;
using SGCP.Web.Services;
namespace SGCP.Web.Controllers;

/// <summary>Una categoría de la tienda con cuántos productos tiene.</summary>
public record CategoriaTienda(Guid Id, string Nombre, string Familia, int Productos);

public class TiendaViewModel
{
    public List<ProductoPublicoDto> Productos { get; set; } = [];
    public List<CategoriaTienda> Categorias { get; set; } = [];
    public NegocioOpciones Negocio { get; set; } = new();
    public string? Error { get; set; }

    public static async Task<TiendaViewModel> Crear(TiendaServicio tienda, NegocioOpciones negocio)
    {
        var m = new TiendaViewModel { Negocio = negocio };
        try
        {
            m.Productos = await tienda.Catalogo();
        }
        catch (ApiException e)
        {
            m.Error = e.Estado == 429 ? "Hay muchas visitas en este momento. Vuelve a cargar la página en un minuto." : "El catálogo no está disponible en este momento. Vuelve a intentar en unos minutos.";
        }
        m.Categorias = m.Productos.GroupBy(x => x.ClasificacionId)
            .Select(g => new CategoriaTienda(g.Key, g.First().Clasificacion, g.First().Familia, g.Count()))
            .OrderBy(x => x.Familia).ThenBy(x => x.Nombre).ToList();
        return m;
    }
}

/// <summary>
/// Sprint 6 · La tienda pública: portada con el catálogo (en «/» para quien no inició sesión, y en «/tienda» para todos),
/// las fotos de los productos, robots.txt y el mapa del sitio para los buscadores.
/// </summary>
[AllowAnonymous]
public class TiendaController(TiendaServicio tienda, IOptions<NegocioOpciones> negocio) : Controller
{
    [HttpGet("/tienda")]
    public async Task<IActionResult> Index() => View(await TiendaViewModel.Crear(tienda, negocio.Value));

    [HttpGet("/fotos/{id:guid}")]
    public async Task<IActionResult> Foto(Guid id)
    {
        var foto = await tienda.Foto(id);
        if (foto is null)
            return NotFound();
        Response.Headers.CacheControl = "public, max-age=31536000, immutable";
        return File(foto.Value.Datos, foto.Value.Tipo);
    }

    [HttpGet("/robots.txt")]
    public IActionResult Robots() => Content($"User-agent: *\nAllow: /$\nAllow: /tienda\nAllow: /p/\nAllow: /fotos/\nDisallow: /\nSitemap: {Base()}/sitemap.xml\n", "text/plain", Encoding.UTF8);

    [HttpGet("/sitemap.xml")]
    public async Task<IActionResult> Sitemap()
    {
        var m = await TiendaViewModel.Crear(tienda, negocio.Value);
        var xml = new StringBuilder("<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n<urlset xmlns=\"http://www.sitemaps.org/schemas/sitemap/0.9\">\n");
        xml.Append($"<url><loc>{Base()}/</loc></url>\n");
        foreach (var p in m.Productos)
            xml.Append($"<url><loc>{Base()}/p/{p.Id}</loc></url>\n");
        xml.Append("</urlset>\n");
        return Content(xml.ToString(), "application/xml", Encoding.UTF8);
    }

    private string Base() => $"{Request.Scheme}://{Request.Host}";
}
