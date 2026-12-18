namespace SGCP.Web.Models.Dtos;

/// <summary>Tipo del catálogo «Tipos de cliente», con lo que compró cada segmento en los últimos 12 meses.</summary>
public class TipoClienteDto
{
    public Guid Id { get; set; }
    public string Nombre { get; set; } = "";
    public string Descripcion { get; set; } = "";
    public bool Activo { get; set; }
    public int Clientes { get; set; }
    public int ClientesActivos { get; set; }
    public int PedidosUltimoAnio { get; set; }
    public decimal VendidoUltimoAnio { get; set; }
    /// <summary>Porcentaje de lo vendido en 12 meses que corresponde a este tipo.</summary>
    public decimal Participacion { get; set; }
}

/// <summary>Código de un solo uso para que un cliente registrado por el personal active su cuenta del portal.</summary>
public class InvitacionPortalDto
{
    public Guid ClienteId { get; set; }
    public string Cliente { get; set; } = "";
    public string Telefono { get; set; } = "";
    public string Codigo { get; set; } = "";
    public DateTime ExpiraEn { get; set; }
}
