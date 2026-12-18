namespace SGCP.Web.Models.Dtos;

// Sprint 6 · Observaciones de la defensa: reserva automática, «por producir», ajuste del pedido, garantía,
// fidelidad, venta rápida y recordatorios de cobro.

public class LineaReservadaDto
{
    public Guid DetallePedidoId { get; set; }
    public Guid PedidoId { get; set; }
    public string Pedido { get; set; } = "";
    public Guid ProductoId { get; set; }
    public string Producto { get; set; } = "";
    public string Unidad { get; set; } = "";
    public decimal Cantidad { get; set; }
    public decimal Reservado { get; set; }
    public decimal Falta { get; set; }
    public decimal ReservadoAhora { get; set; }
    public bool PesoAjustado { get; set; }
}

public class PedidoConfirmadoDto
{
    public Guid Id { get; set; }
    public string Codigo { get; set; } = "";
    public List<LineaReservadaDto> Lineas { get; set; } = [];
    public decimal DescuentoFidelidad { get; set; }
}

public class DisponibilidadDto
{
    public Guid ProductoId { get; set; }
    public string Codigo { get; set; } = "";
    public string Producto { get; set; } = "";
    public string Unidad { get; set; } = "";
    public decimal Fisico { get; set; }
    public decimal Reservado { get; set; }
    public decimal Disponible { get; set; }
    public decimal PorProducir { get; set; }
    public decimal EnProduccion { get; set; }
}

public class PedidoPorProducirDto
{
    public Guid PedidoId { get; set; }
    public string Pedido { get; set; } = "";
    public string Cliente { get; set; } = "";
    public DateTime FechaComprometida { get; set; }
    public Guid DetallePedidoId { get; set; }
    public decimal Cantidad { get; set; }
    public decimal Reservado { get; set; }
    public decimal Falta { get; set; }
}

public class PorProducirDto
{
    public Guid ProductoId { get; set; }
    public string Codigo { get; set; } = "";
    public string Producto { get; set; } = "";
    public string Unidad { get; set; } = "";
    public decimal Falta { get; set; }
    public decimal Disponible { get; set; }
    public decimal EnProduccion { get; set; }
    public decimal ParaProducir { get; set; }
    public List<PedidoPorProducirDto> Pedidos { get; set; } = [];
}

public class AjusteRealizadoDto
{
    public Guid Id { get; set; }
    public string Codigo { get; set; } = "";
    public int LineasAjustadas { get; set; }
    public decimal TotalProductos { get; set; }
}

public class GarantiaDto
{
    public Guid Id { get; set; }
    public Guid PedidoId { get; set; }
    public string Pedido { get; set; } = "";
    public Guid ClienteId { get; set; }
    public string Cliente { get; set; } = "";
    public string Tipo { get; set; } = "";
    public decimal Importe { get; set; }
    public string Descripcion { get; set; } = "";
    public string Referencia { get; set; } = "";
    public DateTime Fecha { get; set; }
    public string Estado { get; set; } = "";
    public DateTime? CerradaEn { get; set; }
    public string MotivoCierre { get; set; } = "";
    public Guid? PagoId { get; set; }
}

public class FidelidadDto
{
    public bool Activa { get; set; }
    public int MesesAntiguedad { get; set; }
    public int PedidosMinimos { get; set; }
    public decimal Porcentaje { get; set; }
    public DateTime? ActualizadaEn { get; set; }
}

public class ClienteFielDto
{
    public Guid ClienteId { get; set; }
    public string Cliente { get; set; } = "";
    public string Telefono { get; set; } = "";
    public DateTime ClienteDesde { get; set; }
    public int MesesAntiguedad { get; set; }
    public int Pedidos { get; set; }
    public decimal TotalComprado { get; set; }
    public bool Elegible { get; set; }
    public string Motivo { get; set; } = "";
}

public class RecordatorioCobroDto
{
    public Guid CondicionPagoId { get; set; }
    public Guid PedidoId { get; set; }
    public string Pedido { get; set; } = "";
    public Guid ClienteId { get; set; }
    public string Cliente { get; set; } = "";
    public string Telefono { get; set; } = "";
    public DateTime Vencimiento { get; set; }
    public decimal Saldo { get; set; }
    public string Estado { get; set; } = "";
    public int DiasVencido { get; set; }
    public string Mensaje { get; set; } = "";
    public string? EnlaceWhatsApp { get; set; }
}

public class VentaRapidaRealizadaDto
{
    public Guid PedidoId { get; set; }
    public string Pedido { get; set; } = "";
    public decimal Total { get; set; }
    public decimal DescuentoFidelidad { get; set; }
    public decimal Pagado { get; set; }
    public decimal Saldo { get; set; }
    public string Modalidad { get; set; } = "";
    public bool Completo { get; set; }
    public List<LineaReservadaDto> Lineas { get; set; } = [];
    public string? Recibo { get; set; }
    public Guid? NotaVentaId { get; set; }
    public string? NotaVenta { get; set; }
}

/// <summary>Respuesta de POST pagos: el número del pago lo pone el sistema.</summary>
public class PagoRegistradoDto
{
    public Guid Id { get; set; }
    public string Referencia { get; set; } = "";
    public decimal Importe { get; set; }
    public bool Repetido { get; set; }
}

public class SenaRegistradaDto
{
    public Guid Id { get; set; }
    public Guid PagoId { get; set; }
    public string Referencia { get; set; } = "";
    public bool Repetido { get; set; }
}
