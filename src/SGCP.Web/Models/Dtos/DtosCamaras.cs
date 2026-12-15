namespace SGCP.Web.Models.Dtos;

/// <summary>Una cámara con su ocupación resumida, como la devuelve GET camaras.</summary>
public class CamaraDto
{
    public Guid Id { get; set; }
    public string Codigo { get; set; } = "";
    public string Nombre { get; set; } = "";
    public string Tipo { get; set; } = "REFRIGERACION";
    public decimal CapacidadKg { get; set; }
    public decimal? TemperaturaMinima { get; set; }
    public decimal? TemperaturaMaxima { get; set; }
    public bool Activa { get; set; }
    public decimal KgOcupados { get; set; }
    public decimal KgLibres { get; set; }
    public decimal Porcentaje { get; set; }
    public decimal Unidades { get; set; }
    public int CantidadLotes { get; set; }

    /// <summary>«0 a 4 °C», o «Sin rango» en las de ambiente.</summary>
    public string Rango => TemperaturaMinima is null || TemperaturaMaxima is null ? "Sin rango"
        : $"{TemperaturaMinima:0.##} a {TemperaturaMaxima:0.##} °C";
    public string TipoTexto => Tipo switch { "CONGELACION" => "Congelación", "AMBIENTE" => "Ambiente", _ => "Refrigeración" };
}

/// <summary>Un lote guardado en una cámara.</summary>
public class LoteEnCamaraDto
{
    public Guid ExistenciaId { get; set; }
    public Guid LoteId { get; set; }
    public string Lote { get; set; } = "";
    public string Producto { get; set; } = "";
    public decimal Cantidad { get; set; }
    public string Unidad { get; set; } = "";
    public decimal Kg { get; set; }
    public string Estado { get; set; } = "";
    public DateTime Vencimiento { get; set; }
}

/// <summary>Ocupación detallada de una cámara (GET camaras/{id}/ocupacion).</summary>
public class OcupacionCamaraDto
{
    public Guid Id { get; set; }
    public string Codigo { get; set; } = "";
    public string Nombre { get; set; } = "";
    public decimal CapacidadKg { get; set; }
    public decimal KgOcupados { get; set; }
    public decimal KgLibres { get; set; }
    public decimal Porcentaje { get; set; }
    public decimal Unidades { get; set; }
    public int CantidadLotes { get; set; }
    public List<LoteEnCamaraDto> Lotes { get; set; } = [];
}
