namespace SGCP.Web.Models.Dtos;

public class MovimientoEstadoCuentaDto
{
    public DateTime Fecha { get; set; }
    public string Documento { get; set; } = "";
    public string Concepto { get; set; } = "";
    public decimal Debe { get; set; }
    public decimal Haber { get; set; }
    public decimal Saldo { get; set; }
}

public class EstadoCuentaDto
{
    public string Cliente { get; set; } = "";
    public DateOnly Desde { get; set; }
    public DateOnly Hasta { get; set; }
    public decimal Saldo { get; set; }
    public List<MovimientoEstadoCuentaDto> Movimientos { get; set; } = [];
}
