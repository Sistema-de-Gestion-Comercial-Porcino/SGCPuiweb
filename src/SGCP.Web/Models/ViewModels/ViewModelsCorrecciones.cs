using System.ComponentModel.DataAnnotations;
using SGCP.Web.Models.Dtos;
namespace SGCP.Web.Models.ViewModels;

// Correcciones de la prueba web del 1 dic 2026 (H-04, H-05, H-12).

/// <summary>H-04 · Resolución comercial de una entrega observada o de un pedido despachado. Reponer = pedido nuevo.</summary>
public class ResolucionFormViewModel : IValidatableObject
{
    public const string Aceptar = "ACEPTAR", Descontar = "DESCONTAR", AnularCargo = "ANULAR_CARGO";
    public Guid PedidoId { get; set; }
    public Guid EntregaId { get; set; }
    public int VersionActual { get; set; }
    public string Descripcion { get; set; } = "";
    public string EstadoEntrega { get; set; } = "";
    public string Observacion { get; set; } = "";
    public decimal Saldo { get; set; }
    [Required(ErrorMessage = "Elige qué se acordó con el cliente.")]
    public string Tipo { get; set; } = Aceptar;
    [Range(typeof(decimal), "0.01", "9999999.99", ParseLimitsInInvariantCulture = true, ConvertValueInInvariantCulture = true,
        ErrorMessage = "El descuento debe ser mayor a cero, con dos decimales.")]
    public decimal? Importe { get; set; }
    public Guid? CargoId { get; set; }
    [Required(ErrorMessage = "Escribe qué se acordó con el cliente y por qué."), MaxLength(1000)]
    public string Motivo { get; set; } = "";
    /// <summary>Cargos de producto vigentes del pedido, para «Anular el cargo de un producto».</summary>
    public List<CargoDto> Cargos { get; set; } = [];

    public IEnumerable<ValidationResult> Validate(ValidationContext contexto)
    {
        if (Tipo is not (Aceptar or Descontar or AnularCargo))
            yield return new("Elige qué se acordó con el cliente.", [nameof(Tipo)]);
        if (Tipo == Descontar && Importe is null)
            yield return new("Indica el importe a descontar.", [nameof(Importe)]);
        if (Tipo == Descontar && Importe > Saldo)
            yield return new($"El descuento no puede superar el saldo del pedido (Bs {Saldo:N2}).", [nameof(Importe)]);
        if (Tipo == AnularCargo && CargoId is null)
            yield return new("Elige el cargo del producto que se anula.", [nameof(CargoId)]);
    }

    /// <summary>Lo que se manda a la API: el importe solo al descontar y el cargo solo al anular.</summary>
    public object Peticion() => new
    {
        Tipo,
        Importe = Tipo == Descontar ? Importe : null,
        CargoId = Tipo == AnularCargo ? CargoId : null,
        Motivo = Motivo.Trim(),
        VersionActual
    };
}

public static class EstadoPedido
{
    /// <summary>H-05 · Qué mostrar del pedido: un cancelado o cerrado manda; si no, el estado de su entrega.</summary>
    public static string Texto(PedidoDto p) => p.EstadoComercial switch
    {
        "CANCELADO" => "Cancelado",
        "CERRADO" => "Cerrado",
        "PENDIENTE_ACUERDO" => "Pendiente de acuerdo",
        _ => p.EstadoEntrega switch
        {
            null => p.EstadoPreparacion == "PREPARADO" ? "Confirmado · preparado" : "Confirmado",
            "ENTREGADA" when !string.IsNullOrEmpty(p.ResolucionComercial) => "Entregado · resuelto",
            "ENTREGADA" => "Entregado",
            "OBSERVADA" => "Entrega observada",
            "DESPACHADA" => "Despachado",
            "PREPARADA" => "Entrega preparada",
            "CANCELADA" => "Entrega cancelada",
            var e => e.Replace('_', ' ')
        }
    };

    /// <summary>«Preparar entrega» solo si el pedido sigue confirmado y todavía no tiene entrega.</summary>
    public static bool PuedePrepararEntrega(PedidoDto p) => p.EstadoComercial == "CONFIRMADO" && p.EntregaId is null && p.EstadoEntrega is null;

    /// <summary>Cancelar solo antes de que la entrega salga; después corresponde la resolución comercial.</summary>
    public static bool PuedeCancelar(PedidoDto p) => p.EstadoComercial == "CONFIRMADO" && p.EstadoEntrega is null or "PREPARADA";

    /// <summary>H-04 · Entrega observada o pedido despachado sin recepción: se resuelve con un acuerdo comercial.</summary>
    public static bool PuedeResolver(PedidoDto p) => p.EstadoComercial == "CONFIRMADO" && p.EntregaId is not null && p.EstadoEntrega is "OBSERVADA" or "DESPACHADA";
}

/// <summary>H-14 (decisión del equipo) · quién abre la constancia desde Entregas: Ventas y Finanzas (saldos), el ADMINISTRADOR
/// y el repartidor responsable de esa entrega. La API vuelve a validarlo y a los dos últimos les quita el saldo.</summary>
public static class AccesoConstancia
{
    public static bool Puede(System.Security.Claims.ClaimsPrincipal usuario, Guid? usuarioId, EntregaDto entrega) =>
        usuario.HasClaim("permiso", "saldos.consultar") || usuario.IsInRole("ADMINISTRADOR") || entrega.ResponsableId == usuarioId;

    /// <summary>Una entrega resuelta por acuerdo comercial no tiene recepción conforme: no hay constancia que ofrecer.</summary>
    public static bool Disponible(EntregaDto entrega) => entrega.Estado == "ENTREGADA" && string.IsNullOrEmpty(entrega.ResolucionComercial);
}
