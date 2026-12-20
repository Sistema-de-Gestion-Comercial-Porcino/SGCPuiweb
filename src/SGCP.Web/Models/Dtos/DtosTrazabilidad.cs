namespace SGCP.Web.Models.Dtos;

/// <summary>Lo que ve quien escanea el QR del producto: nombre, presentación, precio de venta y si hay stock hoy.</summary>
public class ProductoPublicoDto
{
    /// <summary>Sprint 6 · La mejor oferta vigente, si tiene. El precio que se muestra sigue siendo el base.</summary>
    public OfertaVigenteDto? Oferta { get; set; }
    public Guid Id { get; set; }
    public string Codigo { get; set; } = "";
    public string Nombre { get; set; } = "";
    public string Clasificacion { get; set; } = "";
    public string Familia { get; set; } = "";
    public string Presentacion { get; set; } = "";
    public string UnidadVenta { get; set; } = "";
    public string Descripcion { get; set; } = "";
    public decimal? Precio { get; set; }
    public bool Disponible { get; set; }
    /// <summary>Fotos del producto, la portada primero; se sirven en /fotos/{id}.</summary>
    public List<Guid> Fotos { get; set; } = [];
    public Guid ClasificacionId { get; set; }
}

public class RefProductoDto { public Guid Id { get; set; } public string Codigo { get; set; } = ""; public string Nombre { get; set; } = ""; }
public class RefAnimalDto
{
    public Guid Id { get; set; }
    public string Identificacion { get; set; } = "";
    public string Procedencia { get; set; } = "";
    public string Proveedor { get; set; } = "";
    public DateTime FechaIngreso { get; set; }
    public string? UltimoControl { get; set; }
    public DateTime? FechaControl { get; set; }
}
public class RefOrdenDto
{
    public Guid Id { get; set; }
    public string Codigo { get; set; } = "";
    public string Tipo { get; set; } = "";
    public string Estado { get; set; } = "";
    public DateTime? Inicio { get; set; }
    public DateTime? Fin { get; set; }
    public RefAnimalDto? Animal { get; set; }
}
public class RefInsumoDto { public Guid LoteId { get; set; } public string Lote { get; set; } = ""; public Guid ProductoId { get; set; } public string Producto { get; set; } = ""; public decimal Cantidad { get; set; } public string Unidad { get; set; } = ""; }
public class RefLoteResultadoDto { public Guid LoteId { get; set; } public string Lote { get; set; } = ""; public string Producto { get; set; } = ""; }
public class RefUsoDto { public Guid OrdenId { get; set; } public string Orden { get; set; } = ""; public DateTime Fecha { get; set; } public decimal Cantidad { get; set; } public string Unidad { get; set; } = ""; public List<RefLoteResultadoDto> Resultados { get; set; } = []; }
public class RefPesajeDto { public Guid Id { get; set; } public DateTime Fecha { get; set; } public decimal Neto { get; set; } public string Unidad { get; set; } = ""; }
public class RefExistenciaDto { public Guid Id { get; set; } public Guid? CamaraId { get; set; } public string? Camara { get; set; } public string Ubicacion { get; set; } = ""; public decimal Fisico { get; set; } public decimal Reservado { get; set; } public DateTime? Ingreso { get; set; } }
public class RefReservaDto
{
    public Guid Id { get; set; }
    public decimal Cantidad { get; set; }
    public string Estado { get; set; } = "";
    public DateTime Fecha { get; set; }
    public Guid PedidoId { get; set; }
    public string Pedido { get; set; } = "";
    public string? Cliente { get; set; }
    public Guid? ClienteId { get; set; }
    public string? Entrega { get; set; }
    public Guid? NotaVentaId { get; set; }
    public string? NotaVenta { get; set; }
}
public class RefIncidenciaDto { public Guid Id { get; set; } public string Motivo { get; set; } = ""; public DateTime Fecha { get; set; } public bool Resuelta { get; set; } }
public class RefMovimientoDto { public DateTime Fecha { get; set; } public string Tipo { get; set; } = ""; public decimal Cantidad { get; set; } public string Motivo { get; set; } = ""; }

/// <summary>De dónde vino un lote y a dónde fue.</summary>
public class LoteTrazabilidadDto
{
    public Guid Id { get; set; }
    public string Codigo { get; set; } = "";
    public string Estado { get; set; } = "";
    public DateTime FechaProduccion { get; set; }
    public DateTime Vencimiento { get; set; }
    public string Unidad { get; set; } = "";
    public string Procedencia { get; set; } = "";
    public string ReferenciaExterna { get; set; } = "";
    public RefProductoDto Producto { get; set; } = new();
    public RefOrdenDto? Orden { get; set; }
    public List<RefInsumoDto> HechoCon { get; set; } = [];
    public List<RefUsoDto> UsadoEn { get; set; } = [];
    public List<RefPesajeDto> Pesajes { get; set; } = [];
    public List<RefExistenciaDto> Existencias { get; set; } = [];
    public List<RefReservaDto> Reservas { get; set; } = [];
    public List<RefIncidenciaDto> Incidencias { get; set; } = [];
    public List<RefMovimientoDto> Movimientos { get; set; } = [];
    public decimal Fisico { get; set; }
    public decimal Disponible { get; set; }
    public bool VeReservas { get; set; }
}

public class LoteDeProductoDto
{
    public Guid Id { get; set; }
    public string Codigo { get; set; } = "";
    public string Estado { get; set; } = "";
    public DateTime FechaProduccion { get; set; }
    public DateTime Vencimiento { get; set; }
    public string Unidad { get; set; } = "";
    public decimal Fisico { get; set; }
    public decimal Disponible { get; set; }
    public string Camaras { get; set; } = "";
}
public class PedidoDeProductoDto { public Guid PedidoId { get; set; } public string Pedido { get; set; } = ""; public string Cliente { get; set; } = ""; public DateTime Fecha { get; set; } public string Estado { get; set; } = ""; public decimal Cantidad { get; set; } public string Unidad { get; set; } = ""; }
public class OrdenDeProductoDto { public Guid OrdenId { get; set; } public string Orden { get; set; } = ""; public string Estado { get; set; } = ""; public DateTime Fecha { get; set; } public Guid? LoteId { get; set; } public string? Lote { get; set; } public decimal? Cantidad { get; set; } }

/// <summary>Lo que cada perfil ve de un producto además de su ficha. Una lista nula: el perfil no tiene ese permiso.</summary>
public class ProductoTrazabilidadDto
{
    public Guid ProductoId { get; set; }
    public decimal? Fisico { get; set; }
    public decimal? Reservado { get; set; }
    public decimal? Disponible { get; set; }
    public List<LoteDeProductoDto>? Lotes { get; set; }
    public List<PedidoDeProductoDto>? Pedidos { get; set; }
    public List<OrdenDeProductoDto>? Ordenes { get; set; }
}

public class ResultadoBusquedaDto
{
    public string Tipo { get; set; } = "";
    public Guid Id { get; set; }
    public string Codigo { get; set; } = "";
    public string Titulo { get; set; } = "";
    public string Detalle { get; set; } = "";

    /// <summary>La ficha de la web que abre cada tipo de resultado.</summary>
    public string Enlace => Tipo switch
    {
        "PRODUCTO" => "/Productos/Detalle/" + Id,
        "LOTE" => "/Almacen/Lote/" + Id,
        "PEDIDO" => "/Pedidos/Detalle/" + Id,
        "COTIZACION" => "/Cotizaciones/Detalle/" + Id,
        "CLIENTE" => "/Clientes/Detalle/" + Id,
        "NOTA_VENTA" => "/NotasVenta/Detalle/" + Id,
        "ORDEN" => "/Produccion/Detalle/" + Id,
        "ANIMAL" => "/Sanidad/Detalle/" + Id,
        _ => "/"
    };

    public string Etiqueta => Tipo switch
    {
        "PRODUCTO" => "Producto",
        "LOTE" => "Lote",
        "PEDIDO" => "Pedido",
        "COTIZACION" => "Cotización",
        "CLIENTE" => "Cliente",
        "NOTA_VENTA" => "Nota de venta",
        "ORDEN" => "Orden de producción",
        "ANIMAL" => "Animal",
        _ => Tipo
    };
}

/// <summary>Un lote que cubre una línea del pedido (reservado o ya entregado).</summary>
public class LoteDePedidoDto
{
    public Guid DetallePedidoId { get; set; }
    public Guid LoteId { get; set; }
    public string Lote { get; set; } = "";
    public decimal Cantidad { get; set; }
    public string Estado { get; set; } = "";
}

/// <summary>Un producto bajo su stock mínimo (GET inventario/stock-bajo).</summary>
public class ProductoStockBajoDto
{
    public Guid ProductoId { get; set; }
    public string Codigo { get; set; } = "";
    public string Nombre { get; set; } = "";
    public string Unidad { get; set; } = "";
    public decimal Minimo { get; set; }
    public decimal Fisico { get; set; }
    public decimal Reservado { get; set; }
    public decimal Disponible { get; set; }
    public decimal Falta { get; set; }
    public decimal EnProduccion { get; set; }
    public bool Agotado { get; set; }
}

/// <summary>Sprint 6 · Foto de un producto; la imagen se sirve en /fotos/{Id}.</summary>
public record FotoProductoDto(Guid Id, int Orden, string Tipo, int Tamano);
