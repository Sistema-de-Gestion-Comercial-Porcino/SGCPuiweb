namespace SGCP.Web.Models.Dtos;

// Sprint 6 · Plantillas de WhatsApp, «Por avisar» y «Cómo va tu negocio».

public class PlantillaDto
{
    public string Clave { get; set; } = "";
    public string Nombre { get; set; } = "";
    public string Uso { get; set; } = "";
    public string Texto { get; set; } = "";
    public string Defecto { get; set; } = "";
    public List<string> Variables { get; set; } = [];
    public List<string> Obligatorias { get; set; } = [];
    public bool Personalizada { get; set; }
    public DateTime? ActualizadaEn { get; set; }
    public string Ejemplo { get; set; } = "";
}

public class PendienteMensajeDto
{
    public string Clave { get; set; } = "";
    public string Tipo { get; set; } = "";
    public string Referencia { get; set; } = "";
    public Guid? ClienteId { get; set; }
    public string Cliente { get; set; } = "";
    public string Telefono { get; set; } = "";
    public string Detalle { get; set; } = "";
    public DateTime Desde { get; set; }
    public string Mensaje { get; set; } = "";
    public string? EnlaceWhatsApp { get; set; }
    public DateTime? UltimoEnvio { get; set; }
    public string Ir { get; set; } = "";
}

public class NegocioDto
{
    public List<MesNegocioDto> Meses { get; set; } = [];
    public ResumenMesDto Resumen { get; set; } = new();
    public decimal PorCobrar { get; set; }
    public decimal PorCobrarVencido { get; set; }
    public int Dias { get; set; }
    public List<ProductoVendidoDto> MasVendidos { get; set; } = [];
    public List<ClienteDestacadoDto> MejoresClientes { get; set; } = [];
    public List<ProductoQuietoDto> SinMovimiento { get; set; } = [];
}

public class MesNegocioDto
{
    public string Mes { get; set; } = "";
    public string Nombre { get; set; } = "";
    public decimal Vendido { get; set; }
    public decimal Cobrado { get; set; }
    public int Pedidos { get; set; }
    public int Clientes { get; set; }
}

public class ResumenMesDto
{
    public string Mes { get; set; } = "";
    public string Nombre { get; set; } = "";
    public bool EnCurso { get; set; }
    public decimal Vendido { get; set; }
    public int Pedidos { get; set; }
    public decimal Cobrado { get; set; }
    public string Comparado { get; set; } = "";
    public decimal VendidoAnterior { get; set; }
    public decimal? Variacion { get; set; }
    public string Texto { get; set; } = "";
}

public class ProductoVendidoDto
{
    public Guid ProductoId { get; set; }
    public string Producto { get; set; } = "";
    public string Unidad { get; set; } = "";
    public decimal Cantidad { get; set; }
    public decimal Importe { get; set; }
    public int Pedidos { get; set; }
}

public class ClienteDestacadoDto
{
    public Guid ClienteId { get; set; }
    public string Cliente { get; set; } = "";
    public string Telefono { get; set; } = "";
    public decimal Importe { get; set; }
    public int Pedidos { get; set; }
    public DateTime UltimaCompra { get; set; }
}

public class ProductoQuietoDto
{
    public Guid ProductoId { get; set; }
    public string Producto { get; set; } = "";
    public string Unidad { get; set; } = "";
    public decimal Stock { get; set; }
    public DateTime? UltimaVenta { get; set; }
    public DateTime EnStockDesde { get; set; }
}
