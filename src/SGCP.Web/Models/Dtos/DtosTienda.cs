namespace SGCP.Web.Models.Dtos;

// Sprint 6 · Promociones, «Avísame cuando vuelva» y solicitudes de atención.

/// <summary>El único descuento que quedó en el pedido: NINGUNO, FIDELIDAD, OFERTAS o CUPON.</summary>
public class DescuentoPedidoDto
{
    public string Tipo { get; set; } = "NINGUNO";
    public decimal Importe { get; set; }
    public string Detalle { get; set; } = "";
}

public class OfertaVigenteDto
{
    public decimal Porcentaje { get; set; }
    public DateTime Hasta { get; set; }
    public string Nombre { get; set; } = "";
}

public class PromocionDto
{
    public Guid Id { get; set; }
    public string Tipo { get; set; } = "OFERTA";
    public string Nombre { get; set; } = "";
    public string? Codigo { get; set; }
    public Guid? ProductoId { get; set; }
    public string? Producto { get; set; }
    public decimal Porcentaje { get; set; }
    public DateTime Desde { get; set; }
    public DateTime Hasta { get; set; }
    public int? UsosMaximos { get; set; }
    public int Usos { get; set; }
    public bool Activa { get; set; }
    public bool Vigente { get; set; }
}

public class AvisoDisponibilidadDto
{
    public Guid Id { get; set; }
    public Guid ProductoId { get; set; }
    public string Producto { get; set; } = "";
    public string Unidad { get; set; } = "";
    public Guid ClienteId { get; set; }
    public string Cliente { get; set; } = "";
    public string Telefono { get; set; } = "";
    public DateTime CreadoEn { get; set; }
    public DateTime? AvisadoEn { get; set; }
    public bool Cancelado { get; set; }
    public bool DisponibleAhora { get; set; }
}

public class AtencionDto
{
    public Guid Id { get; set; }
    public Guid ClienteId { get; set; }
    public string Cliente { get; set; } = "";
    public string Telefono { get; set; } = "";
    public string Tema { get; set; } = "";
    public string Mensaje { get; set; } = "";
    public bool PrefiereLlamada { get; set; }
    public string Estado { get; set; } = "";
    public DateTime CreadaEn { get; set; }
    public DateTime? AtendidaEn { get; set; }
    public string? AtendidaPor { get; set; }
    public string Respuesta { get; set; } = "";

    public static string NombreTema(string tema) => tema switch
    {
        "CONSULTA" => "Consulta",
        "PEDIDO_GRANDE" => "Pedido grande",
        "RECLAMO" => "Reclamo",
        _ => "Otro"
    };
}
