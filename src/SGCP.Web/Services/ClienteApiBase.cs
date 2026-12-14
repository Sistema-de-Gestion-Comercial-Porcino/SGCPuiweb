using System.Net.Http.Headers;
using System.Security.Claims;
using System.Text.Json;
using SGCP.Web.Models.Dtos;
namespace SGCP.Web.Services;

public record DetalleErrorApi(string Campo, string? Valor, string Motivo);

public class ApiException(int estado,
        string codigo,
        string mensaje,
        IReadOnlyList<DetalleErrorApi>? detalles = null) : Exception(mensaje)
{
    public int Estado { get; } = estado;
    public string Codigo { get; } = codigo;
    public IReadOnlyList<DetalleErrorApi> Detalles { get; } = detalles ?? [];

    public static ApiException DesdeRespuesta(int estado, string texto, string mensajePorDefecto = "No se pudo completar la operación.")
    {
        string codigo = "ERROR", mensaje = mensajePorDefecto;
        List<DetalleErrorApi> detalles = [];
        try
        {
            using var j = JsonDocument.Parse(texto);
            var r = j.RootElement;
            if (r.ValueKind == JsonValueKind.Object)
            {
                if (r.TryGetProperty("codigo", out var c) && c.ValueKind == JsonValueKind.String) codigo = c.GetString() ?? codigo;
                if (r.TryGetProperty("mensaje", out var m) && m.ValueKind == JsonValueKind.String) mensaje = m.GetString() ?? mensaje;
                if (r.TryGetProperty("detalles", out var lista) && lista.ValueKind == JsonValueKind.Array)
                    foreach (var item in lista.EnumerateArray())
                    {
                        if (item.ValueKind != JsonValueKind.Object || !item.TryGetProperty("campo", out var campo) || campo.ValueKind != JsonValueKind.String) continue;
                        var motivo = item.TryGetProperty("motivo", out var mt) && mt.ValueKind == JsonValueKind.String ? mt.GetString() : null;
                        if (motivo is null && item.TryGetProperty("mensajes", out var mensajes) && mensajes.ValueKind == JsonValueKind.Array)
                            motivo = string.Join(" ", mensajes.EnumerateArray().Where(x => x.ValueKind == JsonValueKind.String).Select(x => x.GetString()));
                        string? valor = item.TryGetProperty("valor", out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
                        detalles.Add(new(campo.GetString() ?? "", valor, motivo ?? mensaje));
                    }
            }
        }
        catch (JsonException) { }
        return new(estado, codigo, mensaje, detalles);
    }
}
public class ClienteApiBase(HttpClient http, IHttpContextAccessor acceso)
{
    /// <summary>Para clientes que necesitan algo distinto de JSON, como descargar una evidencia.</summary>
    protected HttpClient Http => http;
    protected string? Token() => acceso.HttpContext?.User.FindFirstValue("jwt");
    public async Task<T> Pedir<T>(HttpMethod metodo, string ruta, object? cuerpo = null)
    {
        using var req = new HttpRequestMessage(metodo, ruta);
        var token = acceso.HttpContext?.User.FindFirstValue("jwt");
        if (!string.IsNullOrWhiteSpace(token))
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        if (cuerpo is not null)
            req.Content = JsonContent.Create(cuerpo);
        HttpResponseMessage res;
        try
        { res = await http.SendAsync(req); }
        catch (HttpRequestException)
        {
            throw new ApiException(503,
                "API_NO_DISPONIBLE",
                "No podemos conectar con el servidor. Revisa la conexión y vuelve a intentar.");
        }
        catch (TaskCanceledException)
        {
            throw new ApiException(503,
                "TIEMPO_AGOTADO",
                "El servidor tardó demasiado en responder. Vuelve a intentar.");
        }
        using (res)
        {
            var texto = await res.Content.ReadAsStringAsync();
            if (!res.IsSuccessStatusCode)
            {
                throw ApiException.DesdeRespuesta((int)res.StatusCode, texto);
            }
            return string.IsNullOrWhiteSpace(texto) ? default! : JsonSerializer.Deserialize<T>(texto, new JsonSerializerOptions(JsonSerializerDefaults.Web))!;
        }
    }
    /// <summary>Descarga un archivo de la API (PDF o Excel) con el token del usuario. Un rechazo se traduce igual que en Pedir.</summary>
    public async Task<(byte[] Contenido, string Tipo, string Nombre)> Descargar(string ruta, string nombrePorDefecto)
    {
        using var req = new HttpRequestMessage(HttpMethod.Get, ruta);
        var token = Token();
        if (!string.IsNullOrWhiteSpace(token))
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        HttpResponseMessage res;
        try
        { res = await http.SendAsync(req); }
        catch (HttpRequestException)
        { throw new ApiException(503, "API_NO_DISPONIBLE", "No podemos conectar con el servidor. Revisa la conexión y vuelve a intentar."); }
        catch (TaskCanceledException)
        { throw new ApiException(503, "TIEMPO_AGOTADO", "El servidor tardó demasiado en generar el archivo. Acota los filtros y vuelve a intentar."); }
        using (res)
        {
            if (!res.IsSuccessStatusCode)
            {
                throw ApiException.DesdeRespuesta((int)res.StatusCode, await res.Content.ReadAsStringAsync(), "No se pudo generar el archivo.");
            }
            var nombre = res.Content.Headers.ContentDisposition?.FileNameStar ?? res.Content.Headers.ContentDisposition?.FileName?.Trim('"') ?? nombrePorDefecto;
            return (await res.Content.ReadAsByteArrayAsync(), res.Content.Headers.ContentType?.MediaType ?? "application/octet-stream", nombre);
        }
    }
    public Task<T> Get<T>(string ruta) => Pedir<T>(HttpMethod.Get, ruta);
    public Task<T> Post<T>(string ruta, object? cuerpo = null) => Pedir<T>(HttpMethod.Post, ruta, cuerpo);
    public Task<T> Put<T>(string ruta, object cuerpo) => Pedir<T>(HttpMethod.Put, ruta, cuerpo);
    /// <summary>
    /// DELETE con el motivo en la consulta (<c>?motivo=</c>). La API borra el registro si nada lo referencia (FISICO)
    /// o lo manda a la papelera si tiene historial (LOGICO), y responde cuáles son esos vínculos.
    /// </summary>
    public Task<EliminacionDto> Eliminar(string ruta, string motivo) =>
        Pedir<EliminacionDto>(HttpMethod.Delete, ruta + (ruta.Contains('?') ? "&" : "?") + "motivo=" + Uri.EscapeDataString(motivo.Trim()));
    public async Task<List<T>> Todos<T>(string ruta)
    {
        List<T> datos = [];
        var pagina = 1;
        while (true)
        { var r = await Get<Pagina<T>>(ruta + (ruta.Contains('?') ? "&" : "?") + "tamanoPagina=100&pagina=" + pagina); datos.AddRange(r.Elementos); if (pagina++ >= r.TotalPaginas) break; }
        return datos;
    }
}
