namespace SGCP.Web.Models.Dtos;

public class NotaVentaLineaDto
{
    public Guid Id { get; set; }
    public int Orden { get; set; }
    public decimal Cantidad { get; set; }
    public string Unidad { get; set; } = "";
    public string Concepto { get; set; } = "";
    public decimal PrecioUnitario { get; set; }
    public decimal Subtotal { get; set; }
}

public class NotaVentaDto
{
    public Guid Id { get; set; }
    public int Numero { get; set; }
    public string Codigo { get; set; } = "";
    public Guid PedidoId { get; set; }
    public Guid ClienteId { get; set; }
    public string NombreCliente { get; set; } = "";
    public string? DocumentoCliente { get; set; }
    public string? DireccionCliente { get; set; }
    public DateTime Fecha { get; set; }
    public decimal Total { get; set; }
    public string ImporteEnLetras { get; set; } = "";
    public decimal Pagado { get; set; }
    public decimal Saldo { get; set; }
    /// <summary>Cómo se vendió (CONTADO o CREDITO_ACORDADO), copiado al emitir; vacío en notas anteriores al Sprint 6.</summary>
    public string? Condicion { get; set; }
    public DateTime? Vencimiento { get; set; }
    public decimal? PagadoAlEmitir { get; set; }
    public decimal? SaldoAlEmitir { get; set; }
    public bool Credito => Condicion == "CREDITO_ACORDADO";
    public bool Anulada { get; set; }
    public string? MotivoAnulacion { get; set; }
    public DateTime? AnuladaEn { get; set; }
    /// <summary>Código de seguimiento del pedido; la nota lo imprime como QR para que el cliente siga su pedido.</summary>
    public string? CodigoSeguimiento { get; set; }
    public List<NotaVentaLineaDto> Lineas { get; set; } = [];
}
