using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SGCP.Web.Models.Dtos;
using SGCP.Web.Models.ViewModels;
using SGCP.Web.Services;
namespace SGCP.Web.Controllers;

[Authorize(Policy = "usuarios.consultar")]
public class UsuariosController(UsuariosApi api) : GestionControllerBase
{
    public async Task<IActionResult> Index(string? busqueda,
            string? filtro,
            string? extra,
            int pagina = 1,
            int tamanoPagina = 20) => View(new ListaViewModel<UsuarioDto>
            {
                Busqueda = busqueda ?? "",
                Filtro = filtro ?? "",
                Extra = extra ?? "",
                Datos = await api.Get<Pagina<UsuarioDto>>(Query("usuarios",
                            busqueda,
                            "estado",
                            filtro,
                            pagina,
                            tamanoPagina,
                            "rol",
                            extra)),
                Opciones = await api.Get<List<OpcionDto>>("roles")
            });
    [Authorize(Policy = "usuarios.administrar")]
    public async Task<IActionResult> Formulario(Guid? id)
    {
        var m = new UsuarioFormViewModel();
        if (id is not null)
        {
            var u = await api.Get<UsuarioDto>("usuarios/" + id);
            if (!AccesoPerfiles.PuedeGestionar(User, u)) return Forbid();
            m = new()
            {
                Id = id,
                Nombre = u.Nombre,
                Login = u.Login,
                Correo = u.Correo,
                Telefono = u.Telefono,
                Roles = u.Roles.Select(x => x.Id).ToList()
            };
        }
        m.Disponibles = (await api.Get<List<OpcionDto>>("roles"))
            .Where(r => r.Nombre == "COMPRADOR" ? m.Roles.Contains(r.Id) :
                AccesoPerfiles.EsRaiz(User) ||
                (User.FindAll("rol").Select(x => AccesoPerfiles.Nivel(x.Value)).DefaultIfEmpty(0).Max() > AccesoPerfiles.Nivel(r.Nombre) &&
                 (r.Nombre != "FINANZAS" || User.IsInRole("PROPIETARIO")))).ToList();
        return View(m);
    }
    [HttpPost, Authorize(Policy = "usuarios.administrar")]
    public async Task<IActionResult> Formulario(UsuarioFormViewModel m)
    {
        if (m.Id is null && string.IsNullOrWhiteSpace(m.Clave))
            ModelState.AddModelError("Clave", "Define una contraseña inicial de al menos 10 caracteres.");
        if (!string.IsNullOrEmpty(m.Clave) && m.Clave.Length < 10)
            ModelState.AddModelError("Clave", "Usa al menos 10 caracteres.");
        if (ModelState.IsValid && await Intentar(async () =>
        {
            if (m.Id is null)
                await api.Post<object>("usuarios",
                new { m.Nombre, m.Login, m.Correo, m.Telefono, m.Clave, m.Roles });
            else
                await api.Put<object>("usuarios/" + m.Id,
                new { m.Nombre, m.Login, m.Correo, m.Telefono, m.Clave, m.Roles });
        }))
        { Correcto("Usuario guardado. Los cambios de permisos requieren iniciar sesión nuevamente."); return RedirectToAction(nameof(Index)); }
        m.Disponibles = (await api.Get<List<OpcionDto>>("roles"))
            .Where(r => r.Nombre == "COMPRADOR" ? m.Roles.Contains(r.Id) :
                AccesoPerfiles.EsRaiz(User) ||
                (User.FindAll("rol").Select(x => AccesoPerfiles.Nivel(x.Value)).DefaultIfEmpty(0).Max() > AccesoPerfiles.Nivel(r.Nombre) &&
                 (r.Nombre != "FINANZAS" || User.IsInRole("PROPIETARIO")))).ToList();
        return View(m);
    }
    [Authorize(Policy = "usuarios.administrar")]
    public async Task<IActionResult> Estado(Guid id, string valor)
    {
        var u = await api.Get<UsuarioDto>("usuarios/" + id);
        if (!AccesoPerfiles.PuedeGestionar(User, u)) return Forbid();
        return View("Confirmacion", new ConfirmacionViewModel
        {
            Id = id,
            Valor = valor,
            Titulo = valor == "ACTIVO" ? "Habilitar usuario" : "Desactivar usuario",
            Mensaje = u.Nombre + " · " + u.Login + ". Se cerrarán sus sesiones. Se conserva su historial y debe permanecer un superadmin habilitado.",
            Volver = "/Usuarios"
        });
    }
    [HttpPost, Authorize(Policy = "usuarios.administrar")] public async Task<IActionResult> Estado(ConfirmacionViewModel m) { if (!await Intentar(async () => await api.Post<object>($"usuarios/{m.Id}/estado", new { estado = m.Valor }))) return View("Confirmacion", m); Correcto("Estado de usuario actualizado."); return RedirectToAction(nameof(Index)); }

    /// <summary>Confirmación de la eliminación (solo con registros.eliminar).</summary>
    [HttpGet, Authorize(Policy = "registros.eliminar")]
    public async Task<IActionResult> Eliminar(Guid id)
    {
        var u = await api.Get<UsuarioDto>("usuarios/" + id);
        if (!AccesoPerfiles.PuedeGestionar(User, u)) return Forbid();
        return View("Confirmacion", ConfirmacionViewModel.ParaEliminar(id, $"la cuenta «{u.Login}» ({u.Nombre})", "/Usuarios",
            "Si nunca inició sesión ni tiene operaciones, se borra. Si no, queda deshabilitada y se cierran sus sesiones. No se elimina tu propia cuenta ni el último superadministrador."));
    }
    /// <summary>Llama al DELETE de la API con el motivo y vuelve con el resultado: definitivo, a la papelera o el rechazo.</summary>
    [HttpPost, Authorize(Policy = "registros.eliminar")]
    public Task<IActionResult> Eliminar(ConfirmacionViewModel m) => EliminarRegistro(api, m, "usuarios/" + m.Id, "/Usuarios");
}
