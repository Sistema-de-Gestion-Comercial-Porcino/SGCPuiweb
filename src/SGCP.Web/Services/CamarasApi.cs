namespace SGCP.Web.Services;

/// <summary>Cámaras y lugares de almacén (api/v1/camaras).</summary>
public class CamarasApi(HttpClient http, IHttpContextAccessor acceso) : ClienteApiBase(http, acceso) { }
