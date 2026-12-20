using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SGCP.Web.Models.Dtos;
using SGCP.Web.Models.ViewModels;
using SGCP.Web.Services;
namespace SGCP.Web.Controllers;

[Authorize(Policy = "catalogo.consultar")]
public class ProductosController(CatalogoApi api) : GestionControllerBase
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
        await Task.WhenAll(producto, traza, precios);
        ViewData["Traza"] = traza.Result;
        return View(new FichaViewModel<ProductoDto> { Datos = producto.Result, Precios = precios.Result });
    }

    /// <summary>Hoja de etiquetas con el QR del producto, para imprimir y pegar en el producto o en su estante.</summary>
    /// <param name="cantidad">Etiquetas por hoja, de 1 a 40.</param>
    /// <param name="precio">Si la etiqueta lleva el precio de venta vigente.</param>
    public async Task<IActionResult> Etiquetas(Guid id, int cantidad = 12, bool precio = true) =>
        View(new EtiquetasProductoViewModel { Producto = await api.Get<ProductoDto>("productos/" + id), Cantidad = Math.Clamp(cantidad, 1, 40),
            ConPrecio = precio && User.HasClaim("permiso", "precios.consultar") });
    [Authorize(Policy = "catalogo.administrar")] public async Task<IActionResult> Formulario(Guid? id) { var m = id is null ? new ProductoFormViewModel() : Convertir<ProductoFormViewModel>(await api.Get<ProductoDto>("productos/" + id)); m.Clasificaciones = await api.Todos<ClasificacionDto>("clasificaciones?activo=true"); return View(m); }
    [HttpPost, Authorize(Policy = "catalogo.administrar")]
    public async Task<IActionResult> Formulario(ProductoFormViewModel m)
    {
        if (ModelState.IsValid
        && await Intentar(async () =>
        {
            if (m.Id is null)
                m.Id = (await api.Post<ProductoDto>("productos",
            m)).Id;
            else
                await api.Put<object>("productos/" + m.Id,
            m);
        }))
        {
            // Al crear, la ficha ya muestra el QR del producto listo para imprimir.
            Correcto("Producto guardado con su QR, listo para imprimir. Esta operación no crea existencias.");
            return RedirectToAction(nameof(Detalle), new { id = m.Id });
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
}
