namespace SGCP.Web.Models.Dtos;

public class AplicacionReciboDto
{
    public Guid PedidoId { get; set; }
    public string Pedido { get; set; } = "";
    public string Concepto { get; set; } = "";
    public decimal Importe { get; set; }
}

public class ReciboDto
{
    public Guid Id { get; set; }
    public string Referencia { get; set; } = "";
    public DateTime Fecha { get; set; }
    public string Medio { get; set; } = "";
    public decimal Importe { get; set; }
    public string ImporteEnLetras { get; set; } = "";
    public string Tipo { get; set; } = "PAGO";
    public string NombreCliente { get; set; } = "";
    public bool Anulado { get; set; }
    public string? MotivoAnulacion { get; set; }
    public Guid? PedidoId { get; set; }
    public decimal? ImporteDevuelto { get; set; }
    public DateTime? FechaDevolucion { get; set; }
    public string? MedioDevolucion { get; set; }
    public string? ReferenciaDevolucion { get; set; }
    /// <summary>Código del pedido de la seña (PED-…), para no mostrar su identificador interno.</summary>
    public string? PedidoCodigo { get; set; }
    public string? Comprobante { get; set; }
    public decimal SaldoActualCliente { get; set; }
    public List<AplicacionReciboDto> Aplicaciones { get; set; } = [];
}
