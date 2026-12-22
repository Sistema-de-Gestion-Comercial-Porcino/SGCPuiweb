using System.ComponentModel.DataAnnotations;
using SGCP.Web.Models.Dtos;
namespace SGCP.Web.Models.ViewModels;

// Sprint 3 · S3-P2. Todo [Range] sobre decimal lleva ParseLimitsInInvariantCulture y ConvertValueInInvariantCulture
// (Errores_encontrados_Sprint1.md, sección 1). Importes con dos decimales; pesos con tres.

/// <summary>Traducciones de estados para pantalla. Entrega y deuda se nombran por separado.</summary>
public static class Textos
{
    public static string Condicion(string c) => c switch
    {
        "CONTADO" => "Contado",
        "CREDITO_ACORDADO" => "Crédito acordado",
        "CREDITO_VIGENTE" => "Crédito vigente",
        "CREDITO_VENCIDO" => "Crédito vencido",
        "SIN_ACUERDO" => "Sin condición acordada",
        _ => c.Replace('_', ' ')
    };

    public static string Entrega(string e) => e switch
    {
        "PREPARADA" => "Preparada",
        "DESPACHADA" => "Despachada",
        "ENTREGADA" => "Entregada",
        "OBSERVADA" => "Observada",
        "CANCELADA" => "Cancelada",
        _ => e.Replace('_', ' ')
    };

    /// <summary>Estados internos de la API (pedidos, líneas, lotes, órdenes) en texto para personas.</summary>
    public static string Estado(string? e) => e switch
    {
        null or "" => "—",
        "CONFIRMADO" => "Confirmado",
        "CANCELADO" => "Cancelado",
        "PENDIENTE_ACUERDO" => "Pendiente de acuerdo",
        "CERRADO" => "Cerrado",
        "PENDIENTE" => "Pendiente",
        "PREPARADO" => "Preparado",
        "RESERVADO" => "Reservado",
        "POR_PRODUCIR" => "Por producir",
        "EN_PREPARACION" => "En preparación",
        "PLANIFICADA" => "Planificada",
        "EN_PROCESO" => "En proceso",
        "CONFIRMADA" => "Confirmada",
        "ANULADA" => "Anulada",
        "FAENEO" => "Faeneo",
        "FABRICACION" => "Fabricación",
        "APTO" => "Apto",
        "OBSERVADO" => "Observado",
        "RECHAZADO" => "Rechazado",
        "BORRADOR" => "Borrador",
        "PRESENTADA" => "Presentada",
        "ACEPTADA" => "Aceptada",
        "RECHAZADA" => "Rechazada",
        "VENCIDA" => "Vencida",
        "LOCAL" => "En el local",
        "WHATSAPP" => "WhatsApp",
        "PORTAL" => "Portal",
        _ => Condicion(e) is var c && c != e.Replace('_', ' ') ? c : Entrega(e) is var t && t != e.Replace('_', ' ') ? t
            : char.ToUpper(e[0]) + e[1..].ToLowerInvariant().Replace('_', ' ')
    };

    private static readonly Dictionary<string, string> Tildes = new()
    {
        ["SESION"] = "sesión", ["AUTOMATICA"] = "automática", ["AUTOMATICO"] = "automático", ["RECEPCION"] = "recepción",
        ["CONDICION"] = "condición", ["ATENCION"] = "atención", ["FISICA"] = "física", ["FRIO"] = "frío", ["CREDITO"] = "crédito",
        ["PRODUCCION"] = "producción", ["CONTRASEÑA"] = "contraseña", ["CLASIFICACION"] = "clasificación", ["ANULACION"] = "anulación",
        ["COTIZACION"] = "cotización", ["MOVIL"] = "móvil", ["UBICACION"] = "ubicación"
    };

    /// <summary>Acción de auditoría («REGISTRAR PAGO REC-003») en texto normal («Registrar pago REC-003»); los códigos no cambian.</summary>
    public static string Accion(string operacion)
    {
        var palabras = operacion.Replace('_', ' ').Split(' ');
        for (var i = 0; i < palabras.Length; i++)
        {
            var w = palabras[i];
            if (w.Length > 1 && w.All(char.IsLetter) && w == w.ToUpperInvariant())
                palabras[i] = Tildes.TryGetValue(w, out var t) ? t : w.ToLowerInvariant();
        }
        var texto = string.Join(' ', palabras);
        return texto.Length == 0 ? texto : char.ToUpper(texto[0]) + texto[1..];
    }

    /// <summary>Módulo de auditoría (nombre de la entidad) en texto para personas.</summary>
    public static string Modulo(string entidad) => entidad switch
    {
        "Animal" => "Animales", "Camara" => "Cámaras", "ClasificacionProducto" => "Clasificaciones", "Cliente" => "Clientes",
        "CondicionPago" => "Condición de pago", "ControlFrio" => "Control de frío", "Cotizacion" => "Cotizaciones",
        "EntradaInventario" => "Entradas a cámara", "Entrega" => "Entregas", "Garantia" => "Garantías", "Incidencia" => "Incidencias",
        "InsumoProduccion" => "Insumos de producción", "Lote" => "Lotes", "NotaVenta" => "Notas de venta", "OrdenProduccion" => "Órdenes de producción",
        "Pago" => "Pagos", "Pedido" => "Pedidos", "Pesaje" => "Pesajes", "PlantillaMensaje" => "Plantillas de mensajes", "PrecioProducto" => "Precios",
        "Producto" => "Productos", "Promocion" => "Ofertas y cupones", "Recepcion" => "Recepciones", "Reporte" => "Reportes", "Reserva" => "Reservas",
        "Ruta" => "Rutas", "Sesion" => "Sesiones", "SolicitudAtencion" => "Atención a clientes", "Transporte" => "Transportes", "Usuario" => "Usuarios",
        "Cargo" => "Cargos", "Sena" => "Señas", "Seguimiento" => "Seguimiento de cobro", "TipoCliente" => "Tipos de cliente", "Fidelidad" => "Clientes fidelizados",
        _ => entidad
    };

    /// <summary>«unidad» en plural cuando corresponde; kg y g no cambian.</summary>
    public static string Unidad(decimal cantidad, string unidad) => unidad == "unidad" && cantidad != 1 ? "unidades" : unidad;

    /// <summary>Observada no es un error: la entrega ocurrió con reparos. Por eso no usa el color de peligro.</summary>
    public static string ClaseEntrega(string e) => e switch
    {
        "ENTREGADA" => "",
        "OBSERVADA" => "aviso",
        "CANCELADA" => "muted-badge",
        _ => "muted-badge"
    };
}

public class SaldosViewModel
{
    public List<ClienteDto> Clientes { get; set; } = [];
    public Guid? ClienteId { get; set; }
    public ClienteDto? Cliente { get; set; }
    public SaldosDto Saldos { get; set; } = new();
    public List<PagoDto> Pagos { get; set; } = [];
    public Dictionary<Guid, PedidoDto> Pedidos { get; set; } = [];
    public bool PuedeRegistrar { get; set; }

    public decimal Por(Func<SaldoCargoDto, bool> filtro) => Saldos.Cargos.Where(filtro).Sum(x => x.Saldo);
}

public class CondicionFormViewModel
{
    public Guid PedidoId { get; set; }
    [Required(ErrorMessage = "Elige la modalidad acordada.")]
    public string Modalidad { get; set; } = "CONTADO";
    [Range(typeof(decimal), "0", "9999999999.99", ParseLimitsInInvariantCulture = true, ConvertValueInInvariantCulture = true,
        ErrorMessage = "Indica un importe entre 0 y 9.999.999.999,99.")]
    public decimal ImporteAutorizado { get; set; }
    [DataType(DataType.DateTime)]
    public DateTime? Vencimiento { get; set; }
    public PedidoDto? Pedido { get; set; }
    /// <summary>Saldo del pedido con servicios y ajustes: es el tope del crédito que valida la API.</summary>
    public decimal? Saldo { get; set; }
    public List<CondicionPagoDto> Historial { get; set; } = [];
}

public class AplicacionFila
{
    public Guid CargoId { get; set; }
    public string Pedido { get; set; } = "";
    public string Concepto { get; set; } = "";
    public string Tipo { get; set; } = "";
    public decimal Saldo { get; set; }
    [Range(typeof(decimal), "0", "9999999999.99", ParseLimitsInInvariantCulture = true, ConvertValueInInvariantCulture = true,
        ErrorMessage = "El importe aplicado no puede ser negativo.")]
    public decimal? Importe { get; set; }
}

/// <summary>Sprint 6: el número del pago (REC-…) lo pone el sistema. Se escribe cuánto se recibió y el sistema lo reparte
/// entre lo que se debe, del más antiguo al más nuevo; repartirlo a mano es opcional.</summary>
public class PagoFormViewModel
{
    public Guid ClienteId { get; set; }
    public string Cliente { get; set; } = "";
    /// <summary>Si se entra desde un pedido, el pago va a ese pedido.</summary>
    public Guid? PedidoId { get; set; }
    public string? PedidoCodigo { get; set; }
    [Range(typeof(decimal), "0.01", "9999999999.99", ParseLimitsInInvariantCulture = true, ConvertValueInInvariantCulture = true,
        ErrorMessage = "El importe recibido debe ser mayor a cero.")]
    public decimal? ImporteRecibido { get; set; }
    [Required(ErrorMessage = "Elige el medio de pago."), MaxLength(80)]
    public string Medio { get; set; } = "Efectivo";
    [MaxLength(80, ErrorMessage = "El comprobante tiene hasta 80 caracteres.")]
    public string? Comprobante { get; set; }
    public DateTime Fecha { get; set; } = Hora.Local(DateTime.UtcNow);
    /// <summary>Se genera al abrir el formulario y viaja oculta: si el envío llega dos veces, la API registra un solo pago.</summary>
    public Guid ClaveOperacion { get; set; } = Guid.NewGuid();
    public List<AplicacionFila> Aplicaciones { get; set; } = [];
    /// <summary>Lo que se debe, con los descuentos ya restados: es el máximo que acepta la API.</summary>
    public decimal Deuda { get; set; }
}

public class SenasViewModel
{
    public PedidoDto Pedido { get; set; } = new();
    public List<SenaDto> Senas { get; set; } = [];
    public Dictionary<Guid, PagoDto> Pagos { get; set; } = [];
    public List<SaldoCargoDto> Cargos { get; set; } = [];
    public SenaFormViewModel Nueva { get; set; } = new();
}

public class SenaFormViewModel
{
    public Guid PedidoId { get; set; }
    /// <summary>Número de la transferencia, del QR o del cheque. Opcional: el número de recibo lo pone el sistema.</summary>
    [MaxLength(80, ErrorMessage = "El comprobante tiene hasta 80 caracteres.")]
    public string? Comprobante { get; set; }
    public Guid ClaveOperacion { get; set; } = Guid.NewGuid();
    [Range(typeof(decimal), "0.01", "9999999999.99", ParseLimitsInInvariantCulture = true, ConvertValueInInvariantCulture = true,
        ErrorMessage = "La seña debe ser mayor a cero.")]
    public decimal Importe { get; set; }
    [Required(ErrorMessage = "Escribe el medio."), MaxLength(80)]
    public string Medio { get; set; } = "Efectivo";
    public DateTime Fecha { get; set; } = Hora.Local(DateTime.UtcNow);
}

/// <summary>Anular un pago o resolver una seña: siempre con motivo, nunca un borrado.</summary>
public class MotivoFormViewModel
{
    public Guid Id { get; set; }
    public string Titulo { get; set; } = "";
    public string Explicacion { get; set; } = "";
    public string Volver { get; set; } = "/";
    [Required(ErrorMessage = "Escribe el motivo."), MaxLength(1000)]
    public string Motivo { get; set; } = "";
}

public class TransporteFormViewModel
{
    public Guid? Id { get; set; }
    [Required(ErrorMessage = "Escribe el código."), MaxLength(80)]
    public string Codigo { get; set; } = "";
    [Required]
    public string Modalidad { get; set; } = "PROPIO";
    [Required(ErrorMessage = "Escribe el transportista."), MaxLength(180)]
    public string Transportista { get; set; } = "";
    [Required(ErrorMessage = "Escribe el contacto."), MaxLength(100)]
    public string Contacto { get; set; } = "";
    [Required(ErrorMessage = "Escribe la placa."), MaxLength(40)]
    public string Placa { get; set; } = "";
    [Required(ErrorMessage = "Describe el vehículo."), MaxLength(300)]
    public string DescripcionVehiculo { get; set; } = "";
    [Required(ErrorMessage = "Describe las condiciones de conservación."), MaxLength(300)]
    public string Conservacion { get; set; } = "";
}

public class RutasViewModel
{
    public Pagina<RutaDto> Datos { get; set; } = new();
    public Dictionary<Guid, TransporteDto> Transportes { get; set; } = [];
    public Dictionary<Guid, string> Responsables { get; set; } = [];
}

public class RutaFormViewModel
{
    [Required(ErrorMessage = "Elige el transporte.")]
    public Guid? TransporteId { get; set; }
    [Required(ErrorMessage = "Elige el responsable de entrega.")]
    public Guid? ResponsableId { get; set; }
    public DateTime Fecha { get; set; } = Hora.Local(DateTime.UtcNow).AddHours(1);
    [Required(ErrorMessage = "Escribe la zona."), MaxLength(180)]
    public string Zona { get; set; } = "";
    public List<TransporteDto> Transportes { get; set; } = [];
    public List<ResponsableDto> Responsables { get; set; } = [];
}

public class EntregasViewModel
{
    public Pagina<EntregaDto> Datos { get; set; } = new();
    public Dictionary<Guid, PedidoDto> Pedidos { get; set; } = [];
    public Dictionary<Guid, string> Responsables { get; set; } = [];
    public Dictionary<Guid, RutaDto> Rutas { get; set; } = [];
    public Guid? UsuarioId { get; set; }
}

public class EntregaFormViewModel
{
    [Required(ErrorMessage = "Elige el pedido.")]
    public Guid? PedidoId { get; set; }
    [Required]
    public string Modalidad { get; set; } = "DOMICILIO";
    [Required(ErrorMessage = "Elige el responsable.")]
    public Guid? ResponsableId { get; set; }
    public Guid? RutaId { get; set; }
    public DateTime FechaPrevista { get; set; } = Hora.Local(DateTime.UtcNow).AddHours(3);
    [Range(1, 999, ErrorMessage = "La posición en la ruta va de 1 a 999.")]
    public int OrdenEnRuta { get; set; } = 1;
    public List<PedidoDto> Pedidos { get; set; } = [];
    public List<ResponsableDto> Responsables { get; set; } = [];
    public List<RutaDto> Rutas { get; set; } = [];
    /// <summary>Falso para Ventas: solo prepara retiros en el local.</summary>
    public bool PuedeDomicilio { get; set; } = true;
}

public class ReasignarFormViewModel
{
    public Guid Id { get; set; }
    public int VersionActual { get; set; }
    [Required(ErrorMessage = "Elige el nuevo responsable.")]
    public Guid? ResponsableId { get; set; }
    public Guid? RutaId { get; set; }
    [Required(ErrorMessage = "Escribe el motivo."), MaxLength(1000)]
    public string Motivo { get; set; } = "";
    public string Descripcion { get; set; } = "";
    public List<ResponsableDto> Responsables { get; set; } = [];
    public List<RutaDto> Rutas { get; set; } = [];
}

/// <summary>Carga manual de la recepción desde la web (retiro en el local), con el mismo contrato que Android.</summary>
public class RecepcionFormViewModel : IValidatableObject
{
    public Guid EntregaId { get; set; }
    public int VersionBase { get; set; }
    /// <summary>Se genera al abrir el formulario: si se envía dos veces, la API devuelve la misma recepción.</summary>
    public Guid ClaveUnica { get; set; } = Guid.NewGuid();
    public string Descripcion { get; set; } = "";
    [Required(ErrorMessage = "Escribe quién recibe."), MaxLength(180)]
    public string Receptor { get; set; } = "";
    public DateTime FechaReal { get; set; } = Hora.Local(DateTime.UtcNow);
    [Range(typeof(decimal), "0.001", "999999999", ParseLimitsInInvariantCulture = true, ConvertValueInInvariantCulture = true,
        ErrorMessage = "Indica un peso positivo con hasta tres decimales.")]
    public decimal PesoRecibido { get; set; }
    [Required]
    public string Unidad { get; set; } = "kg";
    /// <summary>H-03: empieza desmarcada; quien registra la recepción la marca a propósito.</summary>
    public bool Conforme { get; set; }
    [MaxLength(1000)]
    public string Observacion { get; set; } = "";
    public List<IFormFile> Fotos { get; set; } = [];

    /// <summary>H-03: no conforme exige observación; conforme no admite observación (la API valida lo mismo).</summary>
    public IEnumerable<ValidationResult> Validate(ValidationContext contexto)
    {
        if (!Conforme && string.IsNullOrWhiteSpace(Observacion))
            yield return new("Si la recepción no es conforme, escribe la observación.", [nameof(Observacion)]);
        if (Conforme && !string.IsNullOrWhiteSpace(Observacion))
            yield return new("Una recepción conforme no lleva observaciones. Si hay algo que observar, desmarca «conforme».", [nameof(Observacion)]);
    }
}

public class ConflictosViewModel
{
    public Pagina<RecepcionDto> Datos { get; set; } = new();
    public Dictionary<Guid, PedidoDto> Pedidos { get; set; } = [];
}

public class RevisarFormViewModel
{
    public Guid Id { get; set; }
    public int VersionActual { get; set; }
    public bool Aplicar { get; set; }
    [Required(ErrorMessage = "Escribe el motivo de la revisión."), MaxLength(1000)]
    public string Motivo { get; set; } = "";
    public RecepcionDetalleDto? Detalle { get; set; }
    public EntregaActualDto? Entrega { get; set; }
    public PedidoDto? Pedido { get; set; }
}
