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
    public Task<T> Pedir<T>(HttpMethod metodo, string ruta, object? cuerpo = null) =>
        PedirContenido<T>(metodo, ruta, cuerpo is null ? null : JsonContent.Create(cuerpo));

    /// <summary>Sprint 6 · Sube un archivo (por ejemplo, la foto de un producto) como multipart/form-data, campo <c>archivo</c>.</summary>
    public Task<T> SubirArchivo<T>(string ruta, byte[] datos, string nombre, string tipo)
    {
        var contenido = new MultipartFormDataContent();
        var archivo = new ByteArrayContent(datos);
        archivo.Headers.ContentType = new MediaTypeHeaderValue(tipo);
        contenido.Add(archivo, "archivo", nombre);
        return PedirContenido<T>(HttpMethod.Post, ruta, contenido);
    }

    private async Task<T> PedirContenido<T>(HttpMethod metodo, string ruta, HttpContent? contenido)
    {
        using var req = new HttpRequestMessage(metodo, ruta);
        var token = acceso.HttpContext?.User.FindFirstValue("jwt");
        if (!string.IsNullOrWhiteSpace(token))
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        req.Content = contenido;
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
    /// <summary>Todas las páginas de una lista. Rendimiento (Sprint 6): la primera dice cuántas hay y el resto se pide a la vez,
    /// no una tras otra. Para buscar un registro usa <see cref="Uno{T}"/>; para unos pocos, el filtro <c>ids</c>.</summary>
    public async Task<List<T>> Todos<T>(string ruta)
    {
        string Pagina(int n) => ruta + (ruta.Contains('?') ? "&" : "?") + "tamanoPagina=100&pagina=" + n;
        var primera = await Get<Pagina<T>>(Pagina(1));
        List<T> datos = [.. primera.Elementos];
        if (primera.TotalPaginas > 1)
        {
            var resto = new List<Task<Pagina<T>>>();
            for (var n = 2; n <= primera.TotalPaginas; n++)
            {
                resto.Add(Get<Pagina<T>>(Pagina(n)));
                if (resto.Count == 4) { foreach (var p in await Task.WhenAll(resto)) datos.AddRange(p.Elementos); resto.Clear(); }
            }
            foreach (var p in await Task.WhenAll(resto)) datos.AddRange(p.Elementos);
        }
        return datos;
    }

    /// <summary>Un registro por su id usando el filtro <c>?id=</c> de la lista (la API no tiene GET por id para todo).
    /// Antes se traía la lista completa para buscarlo.</summary>
    public async Task<T?> Uno<T>(string ruta, Guid id) where T : class =>
        (await Get<Pagina<T>>(ruta + (ruta.Contains('?') ? "&" : "?") + "id=" + id + "&tamanoPagina=10")).Elementos.FirstOrDefault();

    /// <summary>Solo los registros con esos ids (filtro <c>?ids=</c>), en tandas de 100.</summary>
    public async Task<List<T>> Varios<T>(string ruta, IEnumerable<Guid> ids)
    {
        var lista = ids.Distinct().ToList();
        List<T> datos = [];
        foreach (var tanda in lista.Chunk(100))
            datos.AddRange((await Get<Pagina<T>>(ruta + (ruta.Contains('?') ? "&" : "?") + "ids=" + string.Join(",", tanda) + "&tamanoPagina=100")).Elementos);
        return datos;
    }
}
