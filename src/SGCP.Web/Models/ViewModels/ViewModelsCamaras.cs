using System.ComponentModel.DataAnnotations;
using SGCP.Web.Models.Dtos;
namespace SGCP.Web.Models.ViewModels;

/// <summary>Alta o edición de una cámara. Las temperaturas se piden salvo en AMBIENTE.</summary>
public class CamaraFormViewModel
{
    public Guid? Id { get; set; }
    [Required(ErrorMessage = "Escribe el código (por ejemplo CAM-003)."), MaxLength(20)]
    public string Codigo { get; set; } = "";
    [Required(ErrorMessage = "Escribe el nombre."), MaxLength(80)]
    public string Nombre { get; set; } = "";
    [Required]
    public string Tipo { get; set; } = "REFRIGERACION";
    [Range(typeof(decimal), "0.001", "9999999", ParseLimitsInInvariantCulture = true, ConvertValueInInvariantCulture = true,
        ErrorMessage = "La capacidad debe ser mayor que 0 kg.")]
    public decimal CapacidadKg { get; set; }
    [Range(typeof(decimal), "-100", "100", ParseLimitsInInvariantCulture = true, ConvertValueInInvariantCulture = true,
        ErrorMessage = "Usa una temperatura entre -100 y 100 °C.")]
    public decimal? TemperaturaMinima { get; set; }
    [Range(typeof(decimal), "-100", "100", ParseLimitsInInvariantCulture = true, ConvertValueInInvariantCulture = true,
        ErrorMessage = "Usa una temperatura entre -100 y 100 °C.")]
    public decimal? TemperaturaMaxima { get; set; }
}
