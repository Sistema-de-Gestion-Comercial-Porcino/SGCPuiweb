using Microsoft.Extensions.Caching.Memory;
using SGCP.Web.Models.Dtos;
namespace SGCP.Web.Services;

/// <summary>
/// Sprint 6 · El catálogo de la tienda pública. La web habla con la API desde una sola dirección, así que el catálogo se guarda
/// medio minuto (todas las visitas comparten la misma copia) y las fotos, que nunca cambian de contenido, hasta 64 MB en memoria.
/// </summary>
public class TiendaServicio(CatalogoApi api, IMemoryCache cache)
{
    private static readonly MemoryCache fotos = new(new MemoryCacheOptions { SizeLimit = 64 * 1024 * 1024 });

    public async Task<List<ProductoPublicoDto>> Catalogo() =>
        await cache.GetOrCreateAsync("tienda:catalogo", async e =>
        {
            e.AbsoluteExpirationRelativeToNow = TimeSpan.FromSeconds(30);
            return await api.Get<List<ProductoPublicoDto>>("catalogo-publico");
        }) ?? [];

    /// <summary>Olvida el catálogo guardado: después de cambiar fotos o precios, la tienda lo vuelve a leer.</summary>
    public void Renovar() => cache.Remove("tienda:catalogo");

    public async Task<(byte[] Datos, string Tipo)?> Foto(Guid id)
    {
        if (fotos.TryGetValue(id, out (byte[] Datos, string Tipo) guardada))
            return guardada;
        try
        {
            var (datos, tipo, _) = await api.Descargar("fotos/" + id, id + ".jpg");
            fotos.Set(id, (datos, tipo), new MemoryCacheEntryOptions { Size = datos.Length, SlidingExpiration = TimeSpan.FromHours(12) });
            return (datos, tipo);
        }
        catch (ApiException e) when (e.Estado == 404)
        {
            return null;
        }
    }
}
