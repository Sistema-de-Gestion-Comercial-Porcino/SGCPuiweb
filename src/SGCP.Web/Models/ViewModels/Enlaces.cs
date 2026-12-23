using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Html;

namespace SGCP.Web.Models.ViewModels;

/// <summary>
/// Enlace a la ficha de un pedido o una cotización solo si quien mira puede abrirla; si no, el código como texto.
/// Así Producción y Almacén ven el pedido de una reserva, y Finanzas el origen de un pedido, sin llegar a «No tienes acceso».
/// </summary>
public static class Enlaces
{
    public static IHtmlContent Pedido(ClaimsPrincipal usuario, Guid? id, string? codigo, string clase = "") =>
        Ficha(usuario, "pedidos.consultar", id is null ? null : $"/Pedidos/Detalle/{id}", codigo, clase);

    public static IHtmlContent Cotizacion(ClaimsPrincipal usuario, Guid? id, string? codigo, string clase = "") =>
        Ficha(usuario, "cotizaciones.consultar", id is null ? null : $"/Cotizaciones/Detalle/{id}", codigo, clase);

    private static IHtmlContent Ficha(ClaimsPrincipal usuario, string permiso, string? ruta, string? texto, string clase)
    {
        var visible = HtmlEncoder.Default.Encode(string.IsNullOrEmpty(texto) ? "—" : texto);
        var atributo = string.IsNullOrEmpty(clase) ? "" : $" class=\"{HtmlEncoder.Default.Encode(clase)}\"";
        return new HtmlString(ruta is not null && usuario.HasClaim("permiso", permiso)
            ? $"<a{atributo} href=\"{ruta}\">{visible}</a>"
            : $"<span{atributo}>{visible}</span>");
    }
}
