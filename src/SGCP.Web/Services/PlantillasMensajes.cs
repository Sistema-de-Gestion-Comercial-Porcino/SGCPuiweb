using System.Text.RegularExpressions;
using Microsoft.Extensions.Caching.Memory;
using SGCP.Web.Models.Dtos;
namespace SGCP.Web.Services;

/// <summary>
/// Sprint 6 · Plantillas de WhatsApp leídas de la API. Se guardan un minuto para toda la web (son del negocio, no de cada
/// usuario) y se renuevan al cambiarlas desde «Plantillas de mensajes».
/// </summary>
public partial class PlantillasMensajes(ClientesApi api, IMemoryCache cache)
{
    private const string Clave = "plantillas-mensaje";

    /// <summary>
    /// Las plantillas del negocio. Quien no es del personal (el comprador que comparte su seguimiento) no puede leerlas:
    /// recibe una lista vacía y el mensaje sale con el texto original, en vez de una página de error.
    /// </summary>
    public async Task<List<PlantillaDto>> Todas()
    {
        if (cache.TryGetValue(Clave, out List<PlantillaDto>? guardadas) && guardadas is not null)
            return guardadas;
        try
        {
            var leidas = await api.Get<List<PlantillaDto>>("mensajes/plantillas");
            cache.Set(Clave, leidas, TimeSpan.FromMinutes(1));
            return leidas;
        }
        catch (ApiException e) when (e.Estado is 401 or 403)
        {
            return [];
        }
    }

    public async Task<string> Texto(string clave) => (await Todas()).FirstOrDefault(x => x.Clave == clave)?.Texto ?? "";

    /// <summary>El mensaje con los datos del cliente en lugar de cada {variable}.</summary>
    public async Task<string> Mensaje(string clave, IReadOnlyDictionary<string, string> datos) => Aplicar(await Texto(clave), datos);

    public static string Aplicar(string texto, IReadOnlyDictionary<string, string> datos) =>
        Variable().Replace(texto, m => datos.TryGetValue(m.Groups[1].Value, out var v) ? v : m.Value);

    public void Renovar() => cache.Remove(Clave);

    [GeneratedRegex(@"\{([A-Za-z]+)\}")]
    private static partial Regex Variable();
}
