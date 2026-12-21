using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SGCP.Web.Models.Dtos;
using SGCP.Web.Services;
namespace SGCP.Web.Controllers;

public class CambiarClaveViewModel
{
    [Required(ErrorMessage = "Escribe tu contraseña actual."), MaxLength(128), Display(Name = "Contraseña actual")]
    public string Actual { get; set; } = "";
    [Required(ErrorMessage = "Escribe la nueva contraseña."), MinLength(10, ErrorMessage = "Usa al menos 10 caracteres."), MaxLength(128), Display(Name = "Nueva contraseña")]
    public string Nueva { get; set; } = "";
    [Compare(nameof(Nueva), ErrorMessage = "Las contraseñas deben coincidir."), Display(Name = "Repite la nueva contraseña")]
    public string Confirmacion { get; set; } = "";
}

public class EliminarCuentaViewModel
{
    [Required(ErrorMessage = "Escribe tu contraseña para confirmar."), MaxLength(128), Display(Name = "Tu contraseña")]
    public string Clave { get; set; } = "";
    [MaxLength(300), Display(Name = "¿Por qué te vas? (opcional)")]
    public string? Motivo { get; set; }
    [Range(typeof(bool), "true", "true", ErrorMessage = "Marca la casilla para confirmar que quieres eliminar tu cuenta.")]
    public bool Entiendo { get; set; }
}

public class MiCuentaViewModel
{
    public CuentaDto Cuenta { get; set; } = new();
    public CambiarClaveViewModel Clave { get; set; } = new();
}

/// <summary>
/// Sprint 6 · «Mi cuenta»: cada persona ve sus sesiones abiertas y las cierra, y cambia su contraseña. El comprador además
/// elige si quiere recibir ofertas por WhatsApp y puede eliminar su cuenta.
/// </summary>
[Authorize]
public class MiCuentaController(AutenticacionApi api) : GestionControllerBase
{
    public async Task<IActionResult> Index() => View(new MiCuentaViewModel { Cuenta = await api.Get<CuentaDto>("mi-cuenta") });

    [HttpPost]
    public async Task<IActionResult> CerrarSesiones(bool todas = false)
    {
        var r = await api.Post<SesionesCerradasDto>($"mi-cuenta/cerrar-sesiones?incluirActual={(todas ? "true" : "false")}");
        if (todas)
        {
            await HttpContext.SignOutAsync();
            TempData["Exito"] = "Cerraste tu sesión en todos los dispositivos.";
            return RedirectToAction("IniciarSesion", "Cuenta");
        }
        Correcto(r.Cerradas switch { 0 => "No había otras sesiones abiertas.", 1 => "Se cerró 1 sesión en otro dispositivo.", var n => $"Se cerraron {n} sesiones en otros dispositivos." });
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    public async Task<IActionResult> CerrarSesion(Guid id)
    {
        if (await Intentar(() => api.Pedir<SesionesCerradasDto>(HttpMethod.Delete, $"mi-cuenta/sesiones/{id}")))
            Correcto("Sesión cerrada.");
        else
            TempData["Error"] = "Esa sesión ya se había cerrado.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    public async Task<IActionResult> Clave([Bind(Prefix = "Clave")] CambiarClaveViewModel m)
    {
        SesionesCerradasDto? r = null;
        if (ModelState.IsValid && await Intentar(async () => r = await api.Put<SesionesCerradasDto>("mi-cuenta/clave", new { m.Actual, m.Nueva })))
        {
            Correcto("Contraseña cambiada." + (r!.Cerradas > 0 ? " Se cerró tu sesión en los demás dispositivos." : ""));
            return RedirectToAction(nameof(Index));
        }
        m.Actual = m.Nueva = m.Confirmacion = "";
        return View(nameof(Index), new MiCuentaViewModel { Cuenta = await api.Get<CuentaDto>("mi-cuenta"), Clave = m });
    }

    [HttpPost, Authorize(Roles = "COMPRADOR")]
    public async Task<IActionResult> Ofertas(bool recibeOfertas)
    {
        await api.Put<CuentaDto>("mi-cuenta/preferencias", new { recibeOfertas });
        Correcto(recibeOfertas ? "Listo: te escribiremos por WhatsApp cuando haya ofertas." : "Listo: ya no te enviaremos ofertas.");
        return RedirectToAction(nameof(Index));
    }

    [HttpGet, Authorize(Roles = "COMPRADOR")]
    public IActionResult Eliminar() => View(new EliminarCuentaViewModel());

    [HttpPost, Authorize(Roles = "COMPRADOR")]
    public async Task<IActionResult> Eliminar(EliminarCuentaViewModel m)
    {
        CuentaEliminadaDto? r = null;
        if (!ModelState.IsValid || !await Intentar(async () => r = await api.Post<CuentaEliminadaDto>("mi-cuenta/eliminar", new { m.Clave, m.Motivo })))
        {
            m.Clave = "";
            return View(m);
        }
        await HttpContext.SignOutAsync();
        TempData["Exito"] = r!.Mensaje;
        return RedirectToAction("CuentaEliminada", "Cuenta");
    }
}
