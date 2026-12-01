using SGCP.Web.Models.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SGCP.Web.Models.Dtos;
using SGCP.Web.Services;
namespace SGCP.Web.Controllers;

[Authorize(Policy = "auditoria.consultar")]
public class AuditoriaController(UsuariosApi api) : Controller
{
    public async Task<IActionResult> Index(AuditoriaFiltroViewModel m)
    {
        if (m.Desde is not null && m.Hasta is not null && m.Hasta < m.Desde)
            ModelState.AddModelError(nameof(m.Hasta), "La fecha «hasta» no puede ser anterior a «desde».");
        else
            m.Datos = await api.Get<Pagina<AuditoriaDto>>(m.Consulta());
        try
        { m.Modulos = await api.Get<List<string>>("auditoria/modulos"); }
        catch (ApiException e) when (e.Estado == 404) { } // API anterior sin la lista de módulos
        return View(m);
    }
}
public class AuditoriaDto
{
    public DateTime Fecha { get; set; }
    public string Operacion { get; set; } = "";
    public string Entidad { get; set; } = "";
    public string Usuario { get; set; } = "";
    public string NombreUsuario { get; set; } = "";
}
