using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SGCP.Web.Models.Dtos;
using SGCP.Web.Models.ViewModels;
using SGCP.Web.Services;
namespace SGCP.Web.Controllers;

using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
public class CuentaController(AutenticacionApi api) : GestionControllerBase
{
    [HttpGet] public IActionResult IniciarSesion(string? returnUrl) => View(new AccesoViewModel { ReturnUrl = returnUrl });
    [HttpPost]
    public async Task<IActionResult> IniciarSesion(AccesoViewModel m)
    {
        if (!ModelState.IsValid)
            return View(m);
        try
        {
            await Entrar(m.Login, m.Clave);
            return !string.IsNullOrEmpty(m.ReturnUrl)
                && Url.IsLocalUrl(m.ReturnUrl) ? LocalRedirect(m.ReturnUrl) : RedirectToAction("Index", "Inicio");
        }
        catch (ApiException e) { ErroresFormulario.Agregar(ModelState, e); m.Clave = ""; ModelState.Remove(nameof(m.Clave)); return View(m); }
    }
    [HttpGet] public IActionResult Registro(string? returnUrl) => View(new RegistroViewModel { ReturnUrl = returnUrl });
    [HttpPost]
    public async Task<IActionResult> Registro(RegistroViewModel m)
    {
        if (!ModelState.IsValid)
            return View(m);
        if (!await Intentar(async () => await api.Post<object>("auth/registro-comprador", new
        {
            m.Nombre,
            m.Login,
            m.Correo,
            m.Clave,
            m.Telefono,
            m.RecibirOfertas
        })))
            return View(m);
        // Con la cuenta creada se abre la sesión y se vuelve a donde estaba (la solicitud de «Mi selección»): no se pide escribir todo otra vez.
        try { await Entrar(m.Login, m.Clave); }
        catch (ApiException) { return View("RegistroListo"); }
        Correcto("Tu cuenta está creada y ya iniciaste sesión.");
        return !string.IsNullOrEmpty(m.ReturnUrl) && Url.IsLocalUrl(m.ReturnUrl) ? LocalRedirect(m.ReturnUrl) : Redirect("/");
    }

    private async Task Entrar(string login, string clave)
    {
        var r = await api.Post<AccesoDto>("auth/login", new { Login = login, Clave = clave, Dispositivo = Request.Headers.UserAgent.ToString() });
        List<Claim> claims = [new("sub", r.Usuario.Id.ToString()),
                new("name", r.Usuario.Nombre),
                new("login", r.Usuario.Login),
                new("jwt", r.Token)];
        claims.AddRange(r.Usuario.Roles.Select(x => new Claim("rol", x)));
        claims.AddRange(r.Usuario.Permisos.Select(x => new Claim("permiso", x)));
        await HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme,
                new ClaimsPrincipal(new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme, "name", "rol")),
                new AuthenticationProperties { ExpiresUtc = r.Expira, IsPersistent = false });
    }
    /// <summary>Un cliente que la chanchería ya registró termina su registro con su teléfono y el código que recibió.</summary>
    [HttpGet] public IActionResult Activar(string? codigo) => View(new ActivarCuentaViewModel { Codigo = codigo ?? "" });
    [HttpPost]
    public async Task<IActionResult> Activar(ActivarCuentaViewModel m)
    {
        if (!ModelState.IsValid)
            return View(m);
        if (!await Intentar(async () => await api.Post<object>("auth/activar-cliente", new { m.Telefono, m.Codigo, m.Login, m.Correo, m.Clave, m.RecibirOfertas })))
        {
            m.Clave = m.Confirmacion = "";
            ModelState.Remove(nameof(m.Clave)); ModelState.Remove(nameof(m.Confirmacion));
            return View(m);
        }
        return View("RegistroListo");
    }
    [HttpGet] public IActionResult Recuperar() => View(new RecuperarViewModel());
    [HttpPost] public async Task<IActionResult> Recuperar(RecuperarViewModel m) { if (!ModelState.IsValid) return View(m); if (!await Intentar(async () => await api.Post<object>("auth/recuperar", new { m.Correo }))) return View(m); Correcto("Si tu cuenta está habilitada, recibirás un enlace válido durante 30 minutos."); return RedirectToAction(nameof(Recuperar)); }
    [HttpGet] public IActionResult Restablecer(string token) => View(new RestablecerViewModel { Token = token });
    [HttpPost] public async Task<IActionResult> Restablecer(RestablecerViewModel m) { if (!ModelState.IsValid) return View(m); if (!await Intentar(async () => await api.Post<object>("auth/restablecer", new { m.Token, m.Clave }))) return View(m); Correcto("Contraseña actualizada. Inicia sesión con tu nueva contraseña."); return RedirectToAction(nameof(IniciarSesion)); }
    [HttpPost, Authorize] public async Task<IActionResult> Salir() { try { await api.Post<object>("auth/cerrar-sesion"); } catch (ApiException) { } await HttpContext.SignOutAsync(); return RedirectToAction(nameof(IniciarSesion)); }
    /// <summary>Sprint 6 · Después de eliminar la cuenta.</summary>
    [HttpGet] public IActionResult CuentaEliminada() => View();
    public IActionResult SinPermiso() { Response.StatusCode = 403; return View(); }
    public IActionResult Error() => View("Fallo");
    /// <summary>Página de un código de error sin cuerpo (404, 400…), con el diseño de la web y un camino de vuelta.</summary>
    [AllowAnonymous, IgnoreAntiforgeryToken]
    public IActionResult Codigo(int id)
    {
        Response.StatusCode = id is >= 400 and <= 599 ? id : 404;
        ViewData["Codigo"] = Response.StatusCode;
        ViewData["Mensaje"] = Response.StatusCode == 404
            ? "No encontramos lo que buscas: el enlace está incompleto o el registro ya no existe."
            : "La solicitud no se pudo procesar. Vuelve a la pantalla anterior e inténtalo otra vez.";
        return View("Fallo");
    }
}
