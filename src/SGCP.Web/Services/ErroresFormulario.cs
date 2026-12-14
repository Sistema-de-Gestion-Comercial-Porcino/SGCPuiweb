using Microsoft.AspNetCore.Mvc.ModelBinding;
using System.Text.RegularExpressions;

namespace SGCP.Web.Services;

public static class ErroresFormulario
{
    public static ApiException ReordenarAplicaciones(ApiException error, IReadOnlyList<int> indicesOriginales) =>
        new(error.Estado, error.Codigo, error.Message, error.Detalles.Select(d =>
        {
            var coincidencia = Regex.Match(d.Campo, @"^Aplicaciones\[(\d+)\](.*)$", RegexOptions.IgnoreCase);
            return coincidencia.Success && int.TryParse(coincidencia.Groups[1].Value, out var i) && i < indicesOriginales.Count
                ? d with { Campo = $"Aplicaciones[{indicesOriginales[i]}]{coincidencia.Groups[2].Value}" } : d;
        }).ToArray());

    public static string Campo(string campo)
    {
        campo = Regex.Replace(campo.Trim().TrimStart('$', '.'), @"^(p|peticion|modelo)\.", "", RegexOptions.IgnoreCase);
        return string.Join(".", campo.Split('.').Select(x => x.Length == 0 ? x : char.ToUpperInvariant(x[0]) + x[1..]));
    }

    public static void Agregar(ModelStateDictionary estado, ApiException error, bool incluirResumen = true)
    {
        if (incluirResumen) estado.AddModelError("", error.Message);
        foreach (var detalle in error.Detalles.Where(x => !string.IsNullOrWhiteSpace(x.Campo)))
        {
            var campo = Campo(detalle.Campo);
            // Bind(Prefix="Nueva") y otros modelos anidados conservan su prefijo en la vista.
            campo = estado.Keys.FirstOrDefault(x => x.Equals(campo, StringComparison.OrdinalIgnoreCase))
                ?? estado.Keys.FirstOrDefault(x => x.EndsWith("." + campo, StringComparison.OrdinalIgnoreCase))
                ?? campo;
            if (!estado.TryGetValue(campo, out var entrada) || !entrada.Errors.Any(x => x.ErrorMessage == detalle.Motivo))
                estado.AddModelError(campo, detalle.Motivo);
        }
    }
}
