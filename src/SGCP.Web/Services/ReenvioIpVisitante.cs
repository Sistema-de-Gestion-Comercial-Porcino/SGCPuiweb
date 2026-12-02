namespace SGCP.Web.Services;

/// <summary>
/// 30-11-2026 · Le pasa a la API la IP del visitante en <c>X-Forwarded-For</c>.
/// La web le habla a la API desde el servidor: sin esto la API ve a todos los que entran
/// por la web con la misma IP (la de este contenedor), y su tope de 40 intentos por minuto
/// en /auth sería uno solo para todos los usuarios de la web. La IP sale de
/// <c>Connection.RemoteIpAddress</c>, que <c>UseForwardedHeaders</c> ya corrigió con lo que
/// mandó el proxy; una cabecera que el visitante inventa no llega hasta acá.
/// </summary>
public class ReenvioIpVisitante(IHttpContextAccessor acceso) : DelegatingHandler
{
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage req, CancellationToken ct)
    {
        var ip = acceso.HttpContext?.Connection.RemoteIpAddress;
        if (ip is not null)
        {
            req.Headers.Remove("X-Forwarded-For");
            req.Headers.TryAddWithoutValidation("X-Forwarded-For", (ip.IsIPv4MappedToIPv6 ? ip.MapToIPv4() : ip).ToString());
        }
        return base.SendAsync(req, ct);
    }
}
