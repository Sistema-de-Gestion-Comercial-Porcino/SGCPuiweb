using System.ComponentModel.DataAnnotations;
using System.Text;
using Microsoft.AspNetCore.Html;
using QRCoder;
using SGCP.Web.Models.Dtos;
namespace SGCP.Web.Models.ViewModels;

// Sprint 6 · Observaciones de la defensa.

public class LineaVentaRapidaViewModel
{
    public Guid? ProductoId { get; set; }
    public decimal? Cantidad { get; set; }
}

/// <summary>Venta directa: cliente, productos y cómo paga en una sola pantalla.</summary>
public class VentaRapidaViewModel
{
    public const int Filas = 6;
    public Guid? ClienteId { get; set; }
    /// <summary>Cliente que compra por primera vez: se registra en la misma venta, sin pasar antes por «Clientes».</summary>
    public bool ClienteEsNuevo { get; set; }
    [MaxLength(120, ErrorMessage = "El nombre tiene hasta 120 caracteres.")]
    public string? NuevoNombre { get; set; }
    [MaxLength(30, ErrorMessage = "El teléfono tiene hasta 30 caracteres.")]
    public string? NuevoTelefono { get; set; }
    public string? NuevoTipo { get; set; }
    public string NuevoTipoDocumento { get; set; } = "SIN_ESPECIFICAR";
    [MaxLength(40, ErrorMessage = "El documento tiene hasta 40 caracteres.")]
    public string? NuevoDocumento { get; set; }
    public string Canal { get; set; } = "LOCAL";
    /// <summary>Sprint 6 · Cupón que trae el cliente, opcional.</summary>
    [System.ComponentModel.DataAnnotations.StringLength(30)]
    public string? Cupon { get; set; }
    public string Modalidad { get; set; } = "CONTADO";
    public DateTime? FechaEntrega { get; set; }
    /// <summary>Venta de mostrador: el cliente se lleva el producto ahora; el pedido se entrega en el acto y sale la nota de venta.</summary>
    public bool SeLlevaAhora { get; set; } = true;
    /// <summary>Al contado, paga el total exacto (con el descuento por fidelización si corresponde); el sistema calcula el importe.</summary>
    public bool PagaTodo { get; set; } = true;
    public DateTime? Vencimiento { get; set; }
    [Range(0, 9999999999.99, ErrorMessage = "El pago no puede ser negativo.")]
    public decimal? PagoImporte { get; set; }
    public string PagoMedio { get; set; } = "Efectivo";
    [MaxLength(80, ErrorMessage = "El comprobante tiene hasta 80 caracteres.")]
    public string? PagoComprobante { get; set; }
    public string? GarantiaTipo { get; set; }
    [Range(0, 9999999999.99, ErrorMessage = "La garantía no puede ser negativa.")]
    public decimal? GarantiaImporte { get; set; }
    public string? GarantiaDescripcion { get; set; }
    public string? GarantiaReferencia { get; set; }
    public List<LineaVentaRapidaViewModel> Lineas { get; set; } = [];

    public List<ClienteDto> Clientes { get; set; } = [];
    public List<TipoClienteDto> Tipos { get; set; } = [];
    public List<ProductoDto> Productos { get; set; } = [];
    public Dictionary<Guid, DisponibilidadDto> Disponibilidad { get; set; } = [];
    public Dictionary<Guid, ClienteFielDto> Fieles { get; set; } = [];

    public void CompletarFilas()
    {
        while (Lineas.Count < Filas)
            Lineas.Add(new());
    }

    public List<LineaVentaRapidaViewModel> LineasCargadas() =>
        Lineas.Where(x => x.ProductoId is not null && x.Cantidad is > 0).ToList();

    /// <summary>Cuerpo para POST ventas-rapidas. Las horas de la pantalla son de Bolivia. <paramref name="cobra"/>: el perfil registra pagos.</summary>
    public object Peticion(bool cobra = true)
    {
        var todo = cobra && Modalidad == "CONTADO" && PagaTodo;
        var medio = string.IsNullOrWhiteSpace(PagoMedio) ? "Efectivo" : PagoMedio.Trim();
        var comprobante = string.IsNullOrWhiteSpace(PagoComprobante) ? null : PagoComprobante.Trim();
        return new
        {
        ClienteId = ClienteEsNuevo ? null : ClienteId,
        ClienteNuevo = ClienteEsNuevo ? new
        {
            Nombre = NuevoNombre?.Trim() ?? "",
            Tipo = NuevoTipo ?? "",
            Telefono = NuevoTelefono?.Trim() ?? "",
            Direccion = "",
            IdentificacionFiscal = string.IsNullOrWhiteSpace(NuevoDocumento) ? "" : NuevoDocumento.Trim(),
            CondicionHabitual = "CONTADO",
            Observaciones = "Registrado en una venta directa",
            TipoDocumento = string.IsNullOrWhiteSpace(NuevoDocumento) ? "SIN_ESPECIFICAR" : NuevoTipoDocumento
        } : null,
        Canal,
        Cupon = string.IsNullOrWhiteSpace(Cupon) ? null : Cupon.Trim(),
        Modalidad,
        SeLlevaAhora,
        FechaEntrega = SeLlevaAhora ? null : FechaEntrega is DateTime f ? Hora.Utc(f) : (DateTime?)null,
        Vencimiento = Modalidad == "CREDITO_ACORDADO" && Vencimiento is DateTime v ? Hora.Utc(v) : (DateTime?)null,
        Pago = todo ? new { Importe = 0m, Medio = medio, Comprobante = comprobante, Todo = true }
            : cobra && PagoImporte is > 0 ? new { Importe = PagoImporte.Value, Medio = medio, Comprobante = comprobante, Todo = false } : null,
        Garantia = Modalidad == "CREDITO_ACORDADO" && GarantiaImporte is > 0
            ? new { Tipo = GarantiaTipo ?? "CHEQUE", Importe = GarantiaImporte.Value, Descripcion = GarantiaDescripcion?.Trim() ?? "", Referencia = GarantiaReferencia?.Trim() }
            : null,
        Lineas = LineasCargadas().Select(x => new { ProductoId = x.ProductoId!.Value, Cantidad = x.Cantidad!.Value }).ToList()
        };
    }
}

public class AjusteLineaViewModel
{
    public Guid DetallePedidoId { get; set; }
    public string Producto { get; set; } = "";
    public string Unidad { get; set; } = "";
    public decimal Actual { get; set; }
    public decimal Reservado { get; set; }
    [Range(0, 999999.999, ErrorMessage = "La cantidad no puede ser negativa.")]
    public decimal Cantidad { get; set; }
}

/// <summary>Ajuste de un pedido confirmado: cada línea baja a su nueva cantidad o sale del pedido (0).</summary>
public class AjustePedidoViewModel
{
    public Guid PedidoId { get; set; }
    public string Codigo { get; set; } = "";
    public string Cliente { get; set; } = "";
    [Required(ErrorMessage = "Escribe el motivo acordado con el cliente.")]
    public string Motivo { get; set; } = "";
    public List<AjusteLineaViewModel> Lineas { get; set; } = [];
}

public class GarantiasViewModel
{
    public PedidoDto Pedido { get; set; } = new();
    public decimal Saldo { get; set; }
    public List<GarantiaDto> Garantias { get; set; } = [];
    public GarantiaFormViewModel Nueva { get; set; } = new();
    public decimal Vigentes => Garantias.Where(x => x.Estado == "VIGENTE").Sum(x => x.Importe);
    /// <summary>La regla de la API: 30 % del crédito. Se muestra sobre el saldo, que es el crédito máximo.</summary>
    public decimal MinimaParaSaldo => Math.Round(Saldo * 0.30m, 2, MidpointRounding.AwayFromZero);
}

public class GarantiaFormViewModel
{
    public Guid PedidoId { get; set; }
    public string Tipo { get; set; } = "CHEQUE";
    [Required(ErrorMessage = "Indica el importe de la garantía."), Range(0.01, 9999999999.99, ErrorMessage = "La garantía debe ser mayor que cero.")]
    public decimal? Importe { get; set; }
    [Required(ErrorMessage = "Describe la garantía: banco y número del cheque, bien prendado, etc."), StringLength(300)]
    public string Descripcion { get; set; } = "";
    [StringLength(80)]
    public string? Referencia { get; set; }
}

public class FidelidadViewModel
{
    public FidelidadDto Regla { get; set; } = new();
    public List<ClienteFielDto> Clientes { get; set; } = [];
    public bool SoloElegibles { get; set; }
}

public static class TextosSprint6
{
    public static string Garantia(string tipo) => tipo switch
    {
        "DEPOSITO" => "Depósito",
        "CHEQUE" => "Cheque",
        "PAGARE" => "Pagaré",
        "PRENDA" => "Prenda",
        _ => tipo
    };

    public static string EstadoGarantia(string estado) => estado switch
    {
        "VIGENTE" => "Vigente",
        "DEVUELTA" => "Devuelta",
        "EJECUTADA" => "Ejecutada",
        _ => estado
    };

    /// <summary>Enlace de WhatsApp para un teléfono boliviano: 8 dígitos llevan el 591 delante.</summary>
    public static string? WhatsApp(string? telefono, string mensaje = "")
    {
        var digitos = new string((telefono ?? "").Where(char.IsDigit).ToArray());
        if (digitos.Length == 8)
            digitos = "591" + digitos;
        if (digitos.Length is < 10 or > 15)
            return null;
        return "https://wa.me/" + digitos + (mensaje.Length == 0 ? "" : "?text=" + Uri.EscapeDataString(mensaje));
    }

    public static string Cantidad(decimal valor) => valor.ToString("0.###");

    /// <summary>El código de seguimiento en grupos de cuatro (7KQ2-MX9P-RDTA-4HZW), más fácil de dictar y copiar.
    /// Los primeros, de 10 caracteres, en dos grupos de cinco.</summary>
    public static string CodigoSeguimiento(string? codigo) => codigo switch
    {
        null => "",
        { Length: 10 } => codigo[..5] + "-" + codigo[5..],
        _ => string.Join("-", codigo.Chunk(4).Select(x => new string(x)))
    };

    /// <summary>Código del lote como enlace a su trazabilidad, si el perfil consulta inventario; si no, solo el texto.</summary>
    public static IHtmlContent EnlaceLote(System.Security.Claims.ClaimsPrincipal usuario, Guid? id, string? codigo)
    {
        var texto = System.Net.WebUtility.HtmlEncode(string.IsNullOrWhiteSpace(codigo) ? "—" : codigo);
        return id is Guid lote && lote != Guid.Empty && !string.IsNullOrWhiteSpace(codigo) && usuario.HasClaim("permiso", "inventario.consultar")
            ? new HtmlString($"<a class=\"enlace-lote\" href=\"/Almacen/Lote/{lote}\">{texto}</a>") : new HtmlString(texto);
    }

    /// <summary>Código QR del texto dado, como SVG dentro de la página: se imprime nítido y no pide otra descarga.
    /// Cada fila de módulos negros va en un solo trazo para que el SVG quede liviano.</summary>
    public static IHtmlContent Qr(string texto, string titulo)
    {
        using var generador = new QRCodeGenerator();
        using var datos = generador.CreateQrCode(texto, QRCodeGenerator.ECCLevel.M);
        var filas = datos.ModuleMatrix;
        var lado = filas.Count;
        var trazo = new StringBuilder();
        for (var y = 0; y < lado; y++)
            for (var x = 0; x < lado; x++)
            {
                if (!filas[y][x])
                    continue;
                var inicio = x;
                while (x + 1 < lado && filas[y][x + 1])
                    x++;
                trazo.Append('M').Append(inicio).Append(',').Append(y).Append('h').Append(x - inicio + 1).Append("v1h-").Append(x - inicio + 1).Append('z');
            }
        var svg = $"<svg class=\"qr\" xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 {lado} {lado}\" role=\"img\" shape-rendering=\"crispEdges\"><title>{System.Net.WebUtility.HtmlEncode(titulo)}</title><rect width=\"{lado}\" height=\"{lado}\" fill=\"#fff\"/><path fill=\"#000\" d=\"{trazo}\"/></svg>";
        return new HtmlString(svg);
    }

    /// <summary>Mensaje de WhatsApp con el enlace de seguimiento; dice en qué paso va el pedido.</summary>
    /// <summary>Texto de fábrica del aviso del pedido (el negocio lo cambia en «Plantillas de mensajes»).</summary>
    public const string PlantillaSeguimiento = "Hola {cliente}, tu pedido {pedido} {estado} Puedes seguirlo aquí: {enlace} (código {codigo}).";

    public static string MensajeSeguimiento(SeguimientoDto s, string enlace, string? plantilla = null)
    {
        var actual = s.Pasos.LastOrDefault(x => x.Estado != "PENDIENTE")?.Clave;
        var estado = actual switch
        {
            "ENTREGADO" when s.Pasos.Last().Estado == "AVISO" => "se entregó con una observación; la estamos revisando contigo",
            "ENTREGADO" => "ya fue entregado. ¡Gracias por tu compra!",
            "EN_CAMINO" => "ya va en camino",
            "PREPARADO" => "está listo y sale pronto a reparto",
            "LISTO" => "está listo: puedes pasar a recogerlo por el local",
            "CANCELADO" => "fue cancelado. Si tienes dudas, respóndenos por aquí",
            _ => "está confirmado y lo estamos preparando"
        };
        if (!estado.EndsWith('!'))
            estado += ".";
        return SGCP.Web.Services.PlantillasMensajes.Aplicar(string.IsNullOrWhiteSpace(plantilla) ? PlantillaSeguimiento : plantilla, new Dictionary<string, string>
        {
            ["cliente"] = s.Cliente, ["pedido"] = s.Pedido, ["estado"] = estado, ["enlace"] = enlace, ["codigo"] = CodigoSeguimiento(s.CodigoSeguimiento)
        });
    }
}

/// <summary>Hoja de etiquetas con el QR del producto.</summary>
public class EtiquetasProductoViewModel
{
    public ProductoDto Producto { get; set; } = new();
    public int Cantidad { get; set; } = 12;
    public bool ConPrecio { get; set; }
}
