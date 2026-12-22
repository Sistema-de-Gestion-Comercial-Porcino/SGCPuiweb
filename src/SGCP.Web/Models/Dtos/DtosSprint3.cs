namespace SGCP.Web.Models.Dtos;

// Sprint 3 · S3-P2. Contratos de SGCPapi para cobranza, transporte, rutas, entregas y recepción.

/// <summary>Una fila de `GET saldos`: el saldo se calcula en la API (cargos menos pagos aplicados), no se guarda.</summary>
public class SaldoCargoDto
{
    public Guid CargoId { get; set; }
    public Guid PedidoId { get; set; }
    public Guid ClienteId { get; set; }
    public string Tipo { get; set; } = "";
    public string Concepto { get; set; } = "";
    public decimal Importe { get; set; }
    public decimal Aplicado { get; set; }
    public decimal Saldo { get; set; }
    /// <summary>SIN_ACUERDO, CONTADO, CREDITO_VIGENTE o CREDITO_VENCIDO.</summary>
    public string Condicion { get; set; } = "";
    public DateTime? Vencimiento { get; set; }
    /// <summary>Sprint 6 (API v6.1.19): parte cubierta por los descuentos del pedido. En el cargo del descuento, lo ya usado (negativo).</summary>
    public decimal Descontado { get; set; }
}

public class SaldosDto
{
    public List<SaldoCargoDto> Cargos { get; set; } = [];
    public decimal Total { get; set; }
}

public class CondicionPagoDto
{
    public Guid Id { get; set; }
    public Guid PedidoId { get; set; }
    public string Modalidad { get; set; } = "";
    public decimal ImporteAutorizado { get; set; }
    public DateTime FechaAcuerdo { get; set; }
    public DateTime? Vencimiento { get; set; }
    public Guid ResponsableId { get; set; }
    public bool Activa { get; set; }
}

public class PagoDto
{
    public Guid Id { get; set; }
    public Guid ClienteId { get; set; }
    /// <summary>Número del recibo (REC-…), puesto por el sistema desde el Sprint 6.</summary>
    public string ReferenciaUnica { get; set; } = "";
    /// <summary>Número de la transferencia, del QR o del cheque, si lo hay.</summary>
    public string? Comprobante { get; set; }
    public decimal Importe { get; set; }
    public DateTime Fecha { get; set; }
    public string Medio { get; set; } = "";
    /// <summary>PAGO o SENA.</summary>
    public string Tipo { get; set; } = "";
    public Guid ResponsableId { get; set; }
    public bool Anulado { get; set; }
    public string MotivoAnulacion { get; set; } = "";
    /// <summary>H-09 (API v5.1.22): estado de la seña de este pago (REGISTRADA, APLICADA o RESUELTA); null si es un pago.</summary>
    public string? EstadoSena { get; set; }
    public decimal? ImporteDevuelto { get; set; }

    /// <summary>H-09 · El mismo estado que muestra la pantalla de señas.</summary>
    public string EstadoTexto => Anulado ? "Anulado" : Tipo != "SENA" ? "Vigente" : EstadoSena switch
    {
        "RESUELTA" => ImporteDevuelto is > 0 ? "Con devolución registrada" : "Con acuerdo de resolución",
        "APLICADA" => "Aplicada",
        "REGISTRADA" => "Registrada",
        _ => "Vigente"
    };
}

public class SenaDto
{
    public Guid Id { get; set; }
    public Guid PagoId { get; set; }
    public Guid PedidoId { get; set; }
    public string AcuerdoResolucion { get; set; } = "";
    public DateTime? ResueltaEn { get; set; }
    public decimal? ImporteDevuelto { get; set; }
    public DateTime? FechaDevolucion { get; set; }
    public string? MedioDevolucion { get; set; }
    public string? ReferenciaDevolucion { get; set; }
    public string? ResponsableDevolucion { get; set; }
    // H-08 (API v5.1.22): REGISTRADA, APLICADA, RESUELTA o PAGO_ANULADO, y el cargo al que se aplicó.
    public string? Estado { get; set; }
    public string? AplicadaA { get; set; }

    /// <summary>Situación para la pantalla, en el mismo orden que la API: anulado, acuerdo, aplicada, registrada.</summary>
    public string Situacion(PagoDto? pago) =>
        Estado == "PAGO_ANULADO" || pago?.Anulado == true ? "Pago anulado"
        : Estado == "RESUELTA" || ResueltaEn is not null ? ImporteDevuelto is > 0 ? "Con devolución registrada" : "Con acuerdo de resolución"
        : Estado == "APLICADA" ? "Aplicada a " + (string.IsNullOrEmpty(AplicadaA) ? "un cargo" : AplicadaA)
        : "Registrada";

    /// <summary>Solo una seña registrada (sin aplicar, sin acuerdo y con su pago vigente) ofrece «Aplicar».</summary>
    public bool PuedeAplicar(PagoDto? pago) => Situacion(pago) == "Registrada";
}

public class TransporteDto
{
    public Guid Id { get; set; }
    public string Codigo { get; set; } = "";
    public string Modalidad { get; set; } = "";
    public string Transportista { get; set; } = "";
    public string Contacto { get; set; } = "";
    public string Placa { get; set; } = "";
    public string DescripcionVehiculo { get; set; } = "";
    public string Conservacion { get; set; } = "";
    public bool Activo { get; set; }
}

public class RutaDto
{
    public Guid Id { get; set; }
    public string Codigo { get; set; } = "";
    public Guid TransporteId { get; set; }
    public Guid ResponsableId { get; set; }
    public DateTime Fecha { get; set; }
    public string Zona { get; set; } = "";
    public string Estado { get; set; } = "";
    public DateTime? SalidaReal { get; set; }
    public DateTime? RetornoReal { get; set; }
}

public class EntregaDto
{
    public Guid Id { get; set; }
    public Guid PedidoId { get; set; }
    public Guid? RutaId { get; set; }
    public Guid ResponsableId { get; set; }
    public string Modalidad { get; set; } = "";
    public string Estado { get; set; } = "";
    public int Version { get; set; }
    public DateTime FechaPrevista { get; set; }
    public DateTime? FechaReal { get; set; }
    public DateTime? FechaConfirmacion { get; set; }
    public string Receptor { get; set; } = "";
    public string ObservacionRecepcion { get; set; } = "";
    public int OrdenEnRuta { get; set; }
    // API v5.1.8: el repartidor identifica sus entregas sin consultar pedidos.
    public string PedidoCodigo { get; set; } = "";
    public string Cliente { get; set; } = "";
    // Sprint 6 (API v6.1.12): para avisar al cliente por WhatsApp en qué paso va su pedido.
    public string? CodigoSeguimiento { get; set; }
    public Guid? ClienteId { get; set; }
    // H-10 (API v5.1.22): código y zona de la ruta, para quien no consulta rutas (el repartidor).
    public string? RutaCodigo { get; set; }
    public string? RutaZona { get; set; }
    // H-04 (API v5.1.22): resolución comercial de una entrega observada.
    public string ResolucionComercial { get; set; } = "";

    /// <summary>Texto de la ruta: la ruta leída de la API de rutas o, si no hay permiso para leerla, la que trae la entrega.</summary>
    public string RutaTexto(RutaDto? ruta)
    {
        if (Modalidad == "RETIRO_LOCAL")
            return "En el local";
        var codigo = ruta?.Codigo ?? RutaCodigo;
        var zona = ruta?.Zona ?? RutaZona;
        return string.IsNullOrEmpty(codigo) ? "Sin ruta" : "Ruta " + codigo + (string.IsNullOrEmpty(zona) ? "" : " · " + zona);
    }
}

public class ResponsableDto
{
    public Guid Id { get; set; }
    public string Nombre { get; set; } = "";
    /// <summary>ENTREGA (repartidor) o VENTAS (vendedor, solo para retiro en el local).</summary>
    public string Rol { get; set; } = "";
}

public class RecepcionDto
{
    public Guid Id { get; set; }
    public Guid EntregaId { get; set; }
    public Guid ClaveUnica { get; set; }
    public int VersionBase { get; set; }
    public Guid AutorId { get; set; }
    public DateTime FechaReal { get; set; }
    public DateTime FechaSincronizacion { get; set; }
    public decimal PesoRecibido { get; set; }
    public string Unidad { get; set; } = "";
    public bool Conforme { get; set; }
    public string Receptor { get; set; } = "";
    public string Observacion { get; set; } = "";
    public string Estado { get; set; } = "";
    public string MotivoConflicto { get; set; } = "";
    public string Resolucion { get; set; } = "";
    // Solo en GET recepciones/conflictos (API v4.1.1): estado actual de la entrega, para revisar sin entregas.administrar.
    public int? VersionEntrega { get; set; }
    public string? EstadoEntrega { get; set; }
    public Guid? PedidoId { get; set; }
    public string? Pedido { get; set; }
}

/// <summary>Versión y estado actuales de la entrega, tal como los devuelve GET recepciones/{id}.</summary>
public class EntregaActualDto
{
    public Guid Id { get; set; }
    public int Version { get; set; }
    public string Estado { get; set; } = "";
    public Guid PedidoId { get; set; }
}

public class EvidenciaResumenDto
{
    public Guid Id { get; set; }
    public string Tipo { get; set; } = "";
    public string Sha256 { get; set; } = "";
}

public class RecepcionDetalleDto
{
    public RecepcionDto Recepcion { get; set; } = new();
    public EntregaActualDto? Entrega { get; set; }
    public List<EvidenciaResumenDto> Evidencias { get; set; } = [];
}

public class ResultadoSincronizacionDto
{
    public Guid ClaveUnica { get; set; }
    public Guid RecepcionId { get; set; }
    public string Estado { get; set; } = "";
    public bool Duplicada { get; set; }
}

public class SincronizacionDto
{
    public List<ResultadoSincronizacionDto> Resultados { get; set; } = [];
}

/// <summary>GET mis-entregas: entregas despachadas a domicilio del responsable autenticado, con su pedido y cliente.</summary>
public class MisEntregasDto
{
    public List<EntregaAsignadaDto> Entregas { get; set; } = [];
}
public class EntregaAsignadaDto
{
    public Guid Id { get; set; }
    public string Pedido { get; set; } = "";
    public string Cliente { get; set; } = "";
    public DateTime FechaPrevista { get; set; }
}
