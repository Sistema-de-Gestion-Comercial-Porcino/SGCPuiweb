using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SGCP.Web.Models.Dtos;
using SGCP.Web.Models.ViewModels;
using SGCP.Web.Services;
namespace SGCP.Web.Controllers;

/// <summary>Cámaras y lugares de almacén (S-F): listado con ocupación, alta, edición, estado, eliminación y detalle.</summary>
[Authorize(Policy = "inventario.consultar")]
public class CamarasController(CamarasApi api) : GestionControllerBase
{
    /// <summary>Listado con búsqueda por código o nombre (la API no distingue mayúsculas ni tildes).</summary>
    public async Task<IActionResult> Index(string? busqueda, int pagina = 1, int tamanoPagina = 20) => View(new ListaViewModel<CamaraDto>
    {
        Busqueda = busqueda ?? "",
        Datos = await api.Get<Pagina<CamaraDto>>(Query("camaras", busqueda, null, null, pagina, tamanoPagina))
    });
}
