using System.Globalization;
using System.Text;
using Microsoft.AspNetCore.Http;

namespace SGCP.Web.Models.ViewModels;

/// <summary>Una opción de un filtro desplegable.</summary>
public record OpcionFiltro(string Valor, string Texto);

/// <summary>Un filtro desplegable de un listado (estado, tipo…). «Todos» es la opción vacía.</summary>
public class FiltroSelect
{
    public string Nombre { get; init; } = "";
    public string Etiqueta { get; init; } = "";
    public string Todos { get; init; } = "Todos";
    public List<OpcionFiltro> Opciones { get; init; } = [];
    public string? Valor { get; set; }
}

/// <summary>
/// Filtros de un listado: búsqueda, desplegables, fechas y registros por página, leídos de la URL.
/// Con <see cref="Prefijo"/> una página tiene varias listas (los pedidos y los lotes de un producto) y cada una se filtra y pagina sola.
/// </summary>
public class FiltroLista
{
    public static readonly int[] Tamanos = [10, 20, 50, 100];

    public string Prefijo { get; init; } = "";
    public string Placeholder { get; init; } = "Buscar…";
    public bool ConBusqueda { get; init; } = true;
    public bool ConFechas { get; init; }
    public string? Busqueda { get; set; }
    public DateOnly? Desde { get; set; }
    public DateOnly? Hasta { get; set; }
    public int Pagina { get; set; } = 1;
    public int TamanoPagina { get; set; } = 20;
    public List<FiltroSelect> Selects { get; init; } = [];
    /// <summary>Id de la sección: al filtrar o cambiar de página se vuelve a esa lista y no al principio de la página.</summary>
    public string Ancla { get; init; } = "";
    /// <summary>Parámetros de la URL que no son filtros de esta lista (el cliente elegido, el tipo de reporte, los filtros de otra lista).</summary>
    public Dictionary<string, string> Conservar { get; } = [];

    public string Nombre(string campo) => Prefijo + campo;
    public string? Valor(string nombre) => Selects.FirstOrDefault(x => x.Nombre == nombre)?.Valor;
    public bool Activo => !string.IsNullOrEmpty(Busqueda) || Desde.HasValue || Hasta.HasValue || Selects.Any(x => !string.IsNullOrEmpty(x.Valor));

    /// <summary>Lee los filtros de esta lista de la URL actual y guarda el resto de los parámetros para no perderlos.</summary>
    public static FiltroLista Leer(HttpRequest peticion, string placeholder = "Buscar…", string prefijo = "", bool fechas = false,
        bool busqueda = true, string ancla = "", params FiltroSelect[] selects)
    {
        var f = new FiltroLista { Prefijo = prefijo, Placeholder = placeholder, ConFechas = fechas, ConBusqueda = busqueda, Ancla = ancla, Selects = [.. selects] };
        string? Q(string campo) => peticion.Query.TryGetValue(prefijo + campo, out var v) && !string.IsNullOrWhiteSpace(v) ? v.ToString().Trim() : null;
        f.Busqueda = Q("busqueda");
        f.Desde = DateOnly.TryParse(Q("desde"), CultureInfo.InvariantCulture, out var d) ? d : null;
        f.Hasta = DateOnly.TryParse(Q("hasta"), CultureInfo.InvariantCulture, out var h) ? h : null;
        if (f.Desde > f.Hasta)
            (f.Desde, f.Hasta) = (f.Hasta, f.Desde);
        f.Pagina = int.TryParse(Q("pagina"), out var p) && p > 0 ? p : 1;
        f.TamanoPagina = int.TryParse(Q("tamanoPagina"), out var t) && Tamanos.Contains(t) ? t : 20;
        foreach (var s in f.Selects)
            s.Valor = Q(s.Nombre) is { } valor && s.Opciones.Any(o => o.Valor == valor) ? valor : null;
        var propios = new[] { "busqueda", "desde", "hasta", "pagina", "tamanoPagina" }.Concat(f.Selects.Select(x => x.Nombre)).Select(x => prefijo + x).ToHashSet();
        foreach (var (clave, valor) in peticion.Query)
            if (!propios.Contains(clave) && !string.IsNullOrEmpty(valor))
                f.Conservar[clave] = valor.ToString();
        return f;
    }

    /// <summary>
    /// Lista secundaria de una ficha (los pagos de un cliente, los lotes de una cámara…): se filtra y pagina en la web con su propio
    /// prefijo en la URL, para no mezclarse con las otras listas de la página, y vuelve a su lugar con el ancla.
    /// </summary>
    public static ListaPaginada<T> Sub<T>(HttpRequest peticion, string prefijo, IEnumerable<T>? registros, Func<T, IEnumerable<string?>> textos,
        string placeholder = "Buscar…", Func<T, DateTime?>? fecha = null, int tamano = 10, params (FiltroSelect Select, Func<T, string?> Valor)[] selects)
    {
        var todos = registros?.ToList() ?? [];
        var f = Leer(peticion, placeholder, prefijo, fecha is not null, true, "lista-" + prefijo, [.. selects.Select(x => x.Select)]);
        f.Compacta = true;
        if (!peticion.Query.ContainsKey(prefijo + "tamanoPagina"))
            f.TamanoPagina = tamano;
        f.TamanoInicial = tamano;
        return f.Paginar(todos.Where(x => f.Coincide([.. textos(x)]) && (fecha is null || f.EnRango(fecha(x)))
            && selects.All(s => f.Es(s.Select.Nombre, s.Valor(x)))), todos.Count);
    }

    /// <summary>Barra más chica para las listas secundarias de una ficha.</summary>
    public bool Compacta { get; set; }
    /// <summary>Registros por página con los que abre la lista (20 en las principales, 10 en las de una ficha).</summary>
    public int TamanoInicial { get; set; } = 20;

    /// <summary>¿Alguno de los textos contiene la búsqueda? Sin distinguir mayúsculas ni tildes. Sin búsqueda, todo coincide.</summary>
    public bool Coincide(params string?[] textos)
    {
        if (string.IsNullOrEmpty(Busqueda))
            return true;
        var buscado = Normalizar(Busqueda);
        return textos.Any(t => !string.IsNullOrEmpty(t) && Normalizar(t).Contains(buscado));
    }

    /// <summary>¿El registro pasa el desplegable? Sin valor elegido, sí.</summary>
    public bool Es(string nombre, string? valor) => Valor(nombre) is not { } elegido || string.Equals(elegido, valor, StringComparison.OrdinalIgnoreCase);

    /// <summary>¿La fecha (UTC) cae en el rango elegido, en días de Bolivia?</summary>
    public bool EnRango(DateTime? fechaUtc)
    {
        if (!Desde.HasValue && !Hasta.HasValue)
            return true;
        if (fechaUtc is null)
            return false;
        var dia = DateOnly.FromDateTime(DateTime.SpecifyKind(fechaUtc.Value, DateTimeKind.Utc).AddHours(-4));
        return (!Desde.HasValue || dia >= Desde) && (!Hasta.HasValue || dia <= Hasta);
    }

    public static string Normalizar(string texto)
    {
        var sb = new StringBuilder();
        foreach (var c in texto.Normalize(NormalizationForm.FormD))
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
                sb.Append(char.ToLowerInvariant(c));
        return sb.ToString();
    }

    /// <summary>Parámetros para la API: búsqueda, fechas, página y tamaño (los desplegables los agrega cada pantalla).</summary>
    public string ParaApi()
    {
        var partes = new List<string> { $"pagina={Pagina}", $"tamanoPagina={TamanoPagina}" };
        if (!string.IsNullOrEmpty(Busqueda)) partes.Add("busqueda=" + Uri.EscapeDataString(Busqueda));
        if (Desde is { } d) partes.Add("desde=" + d.ToString("yyyy-MM-dd"));
        if (Hasta is { } h) partes.Add("hasta=" + h.ToString("yyyy-MM-dd"));
        return string.Join('&', partes);
    }

    /// <summary>La lista de la página actual, con su paginación.</summary>
    public ListaPaginada<T> Paginar<T>(IEnumerable<T> filtrados, int totalSinFiltro)
    {
        var lista = filtrados.ToList();
        var paginas = Math.Max(1, (int)Math.Ceiling(lista.Count / (double)TamanoPagina));
        var pagina = Math.Min(Pagina, paginas);
        return new ListaPaginada<T>([.. lista.Skip((pagina - 1) * TamanoPagina).Take(TamanoPagina)], this,
            new PaginacionLista(Prefijo, pagina, paginas, lista.Count, Ancla), totalSinFiltro);
    }

    /// <summary>Paginación de una lista que ya pagina la API.</summary>
    public PaginacionLista Paginacion(int pagina, int totalPaginas, int totalRegistros) => new(Prefijo, pagina, totalPaginas, totalRegistros, Ancla);
}

/// <summary>Página, total y el parámetro de la URL de una lista (con prefijo si la página tiene varias).</summary>
public record PaginacionLista(string Prefijo, int Pagina, int TotalPaginas, int TotalRegistros, string Ancla = "");

/// <summary>Los registros de la página actual de una lista filtrada en la web, y si había algo antes de filtrar.</summary>
public record ListaPaginada<T>(List<T> Elementos, FiltroLista Filtro, PaginacionLista Paginacion, int TotalSinFiltro)
{
    public bool HayRegistros => TotalSinFiltro > 0;
    public bool SinResultados => TotalSinFiltro > 0 && Paginacion.TotalRegistros == 0;
}

public static class FiltrosLista
{
    /// <summary>Lee los filtros de la lista principal de la pantalla y los deja en ViewData["Filtro"] para la barra común.</summary>
    public static FiltroLista Filtrar(this Microsoft.AspNetCore.Mvc.Controller c, string placeholder = "Buscar…", bool fechas = false, bool busqueda = true,
        params FiltroSelect[] selects)
    {
        var f = FiltroLista.Leer(c.Request, placeholder, "", fechas, busqueda, "", selects);
        c.ViewData["Filtro"] = f;
        return f;
    }

    /// <summary>
    /// Filtra y pagina en la web una lista que la API entrega completa (listas cortas: avisos, promociones, garantías…).
    /// Devuelve solo los registros de la página y deja la paginación en ViewData para la vista.
    /// </summary>
    public static List<T> Paginar<T>(this Microsoft.AspNetCore.Mvc.Controller c, FiltroLista f, IEnumerable<T> filtrados, int totalSinFiltro)
    {
        var r = f.Paginar(filtrados, totalSinFiltro);
        c.ViewData["PaginacionLista"] = r.Paginacion;
        c.ViewData["SinResultados"] = r.SinResultados;
        return r.Elementos;
    }

    /// <summary>Desplegable con los valores de un enum de la API, con su texto en castellano.</summary>
    public static FiltroSelect DeEnum<TEnum>(string nombre, string etiqueta, string todos, Func<string, string>? texto = null) where TEnum : struct, Enum =>
        new() { Nombre = nombre, Etiqueta = etiqueta, Todos = todos, Opciones = [.. Enum.GetNames<TEnum>().Select(x => new OpcionFiltro(x, (texto ?? Reportes.Texto)(x)))] };

    /// <summary>Desplegable con códigos de la API, con su texto en castellano.</summary>
    public static FiltroSelect DeCodigos(string nombre, string etiqueta, string todos, IEnumerable<string> codigos, Func<string, string>? texto = null) =>
        new() { Nombre = nombre, Etiqueta = etiqueta, Todos = todos, Opciones = [.. codigos.Distinct().Select(x => new OpcionFiltro(x, (texto ?? Reportes.Texto)(x)))] };

    /// <summary>Desplegable de sí/no (activo/inactivo, resuelta/pendiente…).</summary>
    public static FiltroSelect SiNo(string nombre, string etiqueta, string todos, string si, string no) =>
        new() { Nombre = nombre, Etiqueta = etiqueta, Todos = todos, Opciones = [new("true", si), new("false", no)] };
}
