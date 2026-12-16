namespace SGCP.Web.Models.Dtos;

public class MovimientoEstadoCuentaDto
{
    public DateTime Fecha { get; set; }
    public string Documento { get; set; } = "";
    public string Concepto { get; set; } = "";
    public decimal Debe { get; set; }
    public decimal Haber { get; set; }
    public decimal Saldo { get; set; }
    public bool EsSaldoAnterior => Concepto == "Saldo anterior" && Documento == "—";
}

/// <summary>Pedido con saldo: vencimiento de la condición de pago y días de atraso.</summary>
public class PedidoEstadoCuentaDto
{
    public Guid PedidoId { get; set; }
    public string Pedido { get; set; } = "";
    public string? NotaVenta { get; set; }
    public decimal Saldo { get; set; }
    public DateTime? Vencimiento { get; set; }
    public bool Vencido { get; set; }
    public int DiasAtraso { get; set; }
}

public class EstadoCuentaDto
{
    public Guid ClienteId { get; set; }
    public string Cliente { get; set; } = "";
    public string DocumentoCliente { get; set; } = "";
    public DateOnly Desde { get; set; }
    public DateOnly Hasta { get; set; }
    public decimal SaldoAnterior { get; set; }
    public decimal TotalDebe { get; set; }
    public decimal TotalHaber { get; set; }
    public decimal Saldo { get; set; }
    public string SaldoEnLetras { get; set; } = "";
    public List<MovimientoEstadoCuentaDto> Movimientos { get; set; } = [];
    public List<PedidoEstadoCuentaDto> Pedidos { get; set; } = [];
}
