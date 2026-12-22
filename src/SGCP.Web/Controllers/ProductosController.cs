using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SGCP.Web.Models.Dtos;
using SGCP.Web.Models.ViewModels;
using SGCP.Web.Services;
namespace SGCP.Web.Controllers;

[Authorize(Policy = "catalogo.consultar")]
public class ProductosController(CatalogoApi api, TiendaServicio tienda) : GestionControllerBase
{
    public async Task<IActionResult> Index(string? busqueda,
            string? filtro,
            string? extra,
            int pagina = 1,
            int tamanoPagina = 20) => View(new ListaViewModel<ProductoDto>
            {
                Busqueda = busqueda ?? "",
                Filtro = filtro ?? "",
                Extra = extra ?? "",
                Datos = await api.Get<Pagina<ProductoDto>>(Query("productos",
                            busqueda,
                            "familia",
                            filtro,
                            pagina,
                            tamanoPagina,
                            "activo",
                            extra))
            });
    public async Task<IActionResult> Detalle(Guid id)
    {
        var producto = api.Get<ProductoDto>("productos/" + id);
        // Lo que cada perfil ve de más (lotes, pedidos, órdenes) viene en una sola consulta; el comprador no la pide.
        var traza = User.IsInRole("COMPRADOR") ? Task.FromResult<ProductoTrazabilidadDto?>(null) : api.Get<ProductoTrazabilidadDto?>("trazabilidad/productos/" + id);
        var precios = User.HasClaim("permiso", "costos.consultar") ? api.Get<List<PrecioDto>>($"productos/{id}/precios") : Task.FromResult(new List<PrecioDto>());
        var fotos = api.Get<List<FotoProductoDto>>($"productos/{id}/fotos");
        await Task.WhenAll(producto, traza, precios, fotos);
        ViewData["Traza"] = traza.Result;
        ViewData["Fotos"] = fotos.Result ?? [];
        return View(new FichaViewModel<ProductoDto> { Datos = producto.Result, Precios = precios.Result });
    }

    /// <summary>Hoja de etiquetas con el QR del producto, para imprimir y pegar en el producto o en su estante.</summary>
    /// <param name="cantidad">Etiquetas por hoja, de 1 a 40.</param>
    /// <param name="precio">Si la etiqueta lleva el precio de venta vigente.</param>
    public async Task<IActionResult> Etiquetas(Guid id, int cantidad = 12, bool precio = true) =>
        View(new EtiquetasProductoViewModel { Producto = await api.Get<ProductoDto>("productos/" + id), Cantidad = Math.Clamp(cantidad, 1, 40),
            ConPrecio = precio && User.HasClaim("permiso", "precios.consultar") });
    [Authorize(Policy = "catalogo.administrar")]
    public async Task<IActionResult> Formulario(Guid? id)
    {
        var m = new ProductoFormViewModel();
        if (id is not null)
        {
            var dto = await api.Get<ProductoDto>("productos/" + id);
            m = Convertir<ProductoFormViewModel>(dto);
            m.VersionBase = dto.Version;
        }
        m.Clasificaciones = await api.Todos<ClasificacionDto>("clasificaciones?activo=true");
        return View(m);
    }
    [HttpPost, Authorize(Policy = "catalogo.administrar")]
    public async Task<IActionResult> Formulario(ProductoFormViewModel m)
    {
        string? codigo = null;
        if (ModelState.IsValid
        && await Intentar(async () =>
        {
            if (m.Id is null)
                m.Id = (await api.Post<ProductoDto>("productos",
            m)).Id;
            else
                await api.Put<object>("productos/" + m.Id,
            m);
        }, e => { codigo = e.Codigo; return e; }))
        {
            // Al crear, la ficha ya muestra el QR del producto listo para imprimir.
            Correcto("Producto guardado con su QR, listo para imprimir. Esta operación no crea existencias.");
            return RedirectToAction(nameof(Detalle), new { id = m.Id });
        }
        // Sprint 6: otra persona (o la app sin señal) cambió el producto mientras se editaba. Se muestra lo que hay ahora
        // y se toma su versión: si se vuelve a guardar, quedan los datos de este formulario, sabiendo lo que se reemplaza.
        if (codigo == "PRODUCTO_CAMBIADO" && m.Id is Guid id)
        {
            var actual = await api.Get<ProductoDto>("productos/" + id);
            ModelState.Remove(nameof(ProductoFormViewModel.VersionBase));
            m.VersionBase = actual.Version;
            ViewData["Actual"] = actual;
        }
        m.Clasificaciones = await api.Todos<ClasificacionDto>("clasificaciones?activo=true");
        return View(m);
    }
    [Authorize(Policy = "catalogo.administrar")]
    public async Task<IActionResult> Estado(Guid id, string valor)
    {
        var c = await api.Get<ProductoDto>("productos/" + id);
        return View("Confirmacion", new ConfirmacionViewModel
        {
            Id = id,
            Valor = valor,
            Titulo = "Cambiar estado de producto",
            Mensaje = c.Nombre + ". Se conserva su historial. Las operaciones pendientes pueden impedir desactivarlo.",
            Volver = "/Productos"
        });
    }
    [HttpPost, Authorize(Policy = "catalogo.administrar")] public async Task<IActionResult> Estado(ConfirmacionViewModel m) { if (!await Intentar(async () => await api.Post<object>($"productos/{m.Id}/estado", new { activo = m.Valor == "true" }))) return View("Confirmacion", m); Correcto("Estado del producto actualizado."); return RedirectToAction(nameof(Index)); }

    /// <summary>Confirmación de la eliminación (solo con registros.eliminar).</summary>
    [HttpGet, Authorize(Policy = "registros.eliminar")]
    public async Task<IActionResult> Eliminar(Guid id)
    {
        var p = await api.Get<ProductoDto>("productos/" + id);
        return View("Confirmacion", ConfirmacionViewModel.ParaEliminar(id, $"el producto «{p.Nombre}»", "/Productos",
            "Un producto con existencia física o en pedidos abiertos no se puede eliminar."));
    }
    /// <summary>Llama al DELETE de la API con el motivo y vuelve con el resultado: definitivo, a la papelera o el rechazo.</summary>
    [HttpPost, Authorize(Policy = "registros.eliminar")]
    public Task<IActionResult> Eliminar(ConfirmacionViewModel m) => EliminarRegistro(api, m, "productos/" + m.Id, "/Productos");

    /// <summary>Sprint 6 · Sube las fotos elegidas (la página ya las reduce a 1600 px). Responde JSON si la llamó la página y, si no, vuelve a la ficha.</summary>
    [HttpPost, Authorize(Policy = "catalogo.administrar"), RequestSizeLimit(24_000_000)]
    public async Task<IActionResult> SubirFotos(Guid id, List<IFormFile> archivos)
    {
        var errores = new List<string>();
        var subidas = 0;
        foreach (var archivo in archivos.Take(6))
        {
            using var memoria = new MemoryStream();
            await archivo.CopyToAsync(memoria);
            try
            {
                await api.SubirArchivo<FotoProductoDto>($"productos/{id}/fotos", memoria.ToArray(), Path.GetFileName(archivo.FileName), string.IsNullOrWhiteSpace(archivo.ContentType) ? "application/octet-stream" : archivo.ContentType);
                subidas++;
            }
            catch (ApiException e) { errores.Add($"{archivo.FileName}: {e.Message}"); }
        }
        if (archivos.Count == 0) errores.Add("Elige una o más fotos.");
        if (archivos.Count > 6) errores.Add("Se suben hasta 6 fotos por producto.");
        if (subidas > 0) tienda.Renovar();
        var mensaje = subidas == 0 ? "" : subidas == 1 ? "Foto subida. Ya se ve en la tienda." : $"{subidas} fotos subidas. Ya se ven en la tienda.";
        if (Request.Headers.Accept.ToString().Contains("application/json"))
        {
            if (subidas > 0) Correcto(mensaje);
            if (errores.Count > 0) TempData["Error"] = string.Join(" ", errores);
            return Json(new { subidas, errores });
        }
        if (subidas > 0) Correcto(mensaje);
        if (errores.Count > 0) TempData["Error"] = string.Join(" ", errores);
        return Redirect($"/Productos/Detalle/{id}#fotos");
    }

    /// <summary>Quita una foto del producto.</summary>
    [HttpPost, Authorize(Policy = "catalogo.administrar")]
    public async Task<IActionResult> QuitarFoto(Guid id, Guid fotoId)
    {
        if (await Intentar(() => api.Pedir<object>(HttpMethod.Delete, $"productos/{id}/fotos/{fotoId}")))
        {
            tienda.Renovar();
            Correcto("Foto quitada.");
        }
        else TempData["Error"] = ModelState.Values.SelectMany(x => x.Errors).Select(x => x.ErrorMessage).FirstOrDefault() ?? "No se pudo quitar la foto.";
        return Redirect($"/Productos/Detalle/{id}#fotos");
    }

    /// <summary>Pone una foto de portada: es la que sale en la tienda y en el enlace compartido.</summary>
    [HttpPost, Authorize(Policy = "catalogo.administrar")]
    public async Task<IActionResult> PortadaFoto(Guid id, Guid fotoId)
    {
        if (await Intentar(async () =>
        {
            var actuales = await api.Get<List<FotoProductoDto>>($"productos/{id}/fotos");
            var ids = actuales.Select(x => x.Id).Where(x => x != fotoId).Prepend(fotoId).ToList();
            await api.Put<object>($"productos/{id}/fotos/orden", new { ids });
        }))
        {
            tienda.Renovar();
            Correcto("Portada cambiada.");
        }
        else TempData["Error"] = ModelState.Values.SelectMany(x => x.Errors).Select(x => x.ErrorMessage).FirstOrDefault() ?? "No se pudo cambiar la portada.";
        return Redirect($"/Productos/Detalle/{id}#fotos");
    }
}
