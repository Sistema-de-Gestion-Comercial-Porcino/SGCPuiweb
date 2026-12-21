using System.Security.Claims;
namespace SGCP.Web.Models.ViewModels;

/// <summary>Una opción del menú lateral.</summary>
public record OpcionMenu(string Ruta, string Nombre, string Icono, bool Activa);

/// <summary>Un grupo del menú. <see cref="Paso"/>: número en el recorrido del pedido (null para Consultas y Administración).</summary>
public record SeccionMenu(int? Paso, string Titulo, IReadOnlyList<OpcionMenu> Opciones);

/// <summary>
/// Menú lateral ordenado como avanza un pedido: usuarios y clientes → catálogo y precios → venta → producción de lo que falta →
/// almacén → preparación y entrega → cobro; al final las consultas y la administración. Cada opción se muestra solo con su
/// permiso (los mismos de antes de ordenarlo); una sección sin opciones visibles no aparece y los pasos se numeran
/// según las secciones que ve cada perfil.
/// </summary>
public static class MenuPrincipal
{
    public static IReadOnlyList<SeccionMenu> Secciones(ClaimsPrincipal u, string? controlador, string? accion)
    {
        bool P(string permiso) => u.HasClaim("permiso", permiso);
        var comprador = u.IsInRole("COMPRADOR");
        // Almacén usa un controlador para tres opciones; se distingue por la acción.
        var almacen = accion switch { "Existencias" or "Movimientos" or "Lote" => "Existencias", "StockBajo" => "StockBajo", "Pedidos" or "Reservar" or "Liberar" => "Pedidos", _ => "Pesajes" };
        (string Ruta, string Nombre, string Icono, bool Ver, bool Activa) O(string ruta, string nombre, string icono, bool ver, params string[] controladores)
        {
            var activa = controladores.Contains(controlador) && (controlador != "Almacen" || ruta == "/Almacen/" + almacen);
            return (ruta, nombre, icono, ver, activa);
        }

        var grupos = new (bool Paso, string Titulo, (string Ruta, string Nombre, string Icono, bool Ver, bool Activa)[] Opciones)[]
        {
            (true, "USUARIOS Y CLIENTES", [
                O("/Usuarios", "Usuarios", "users", P("usuarios.consultar"), "Usuarios"),
                O("/Clientes", "Clientes", "client", P("clientes.consultar"), "Clientes", "TiposCliente"),
                O("/Fidelidad", "Clientes fidelizados", "client", P("clientes.consultar"), "Fidelidad"),
                O("/Avisos", "Lo que esperan", "alert", P("clientes.consultar") && !comprador, "Avisos"),
                O("/Atencion", "Atención a clientes", "users", P("clientes.consultar") && !comprador, "Atencion"),
                O("/Mensajes", "Por avisar", "chat", P("clientes.consultar") && !comprador, "Mensajes")]),
            (true, comprador ? "CATÁLOGO" : "CATÁLOGO Y PRECIOS", [
                O("/Productos", "Productos", "box", P("catalogo.consultar"), "Productos", "Clasificaciones"),
                O("/Precios", "Gestión de costos", "coins", P("costos.consultar"), "Precios"),
                O("/Promociones", "Ofertas y cupones", "coins", P("costos.consultar"), "Promociones")]),
            (true, comprador ? "MIS COMPRAS" : "VENTAS", [
                O("/VentasRapidas", "Venta directa", "cart", P("pedidos.administrar"), "VentasRapidas"),
                O("/Cotizaciones", comprador ? "Mis cotizaciones" : "Cotizaciones", "document", P("cotizaciones.consultar"), "Cotizaciones"),
                O("/Pedidos", comprador ? "Mis pedidos" : "Pedidos", "cart", P("pedidos.consultar"), "Pedidos"),
                O("/Avisos", "Mis avisos", "alert", comprador, "Avisos"),
                O("/Atencion", "Atención", "users", comprador, "Atencion")]),
            (true, "PRODUCCIÓN", [
                O("/PorProducir", "Por producir", "layers", P("produccion.consultar"), "PorProducir"),
                O("/Sanidad", "Sanidad", "shield", P("produccion.consultar"), "Sanidad"),
                O("/Produccion", "Producción", "factory", P("produccion.consultar"), "Produccion")]),
            (true, "ALMACÉN", [
                O("/Almacen/Pesajes", "Pesajes y entradas", "scale", P("inventario.administrar"), "Almacen"),
                O("/Almacen/Existencias", "Existencias", "layers", P("inventario.consultar"), "Almacen"),
                O("/Almacen/StockBajo", "Stock bajo", "alert", P("inventario.consultar"), "Almacen"),
                O("/Camaras", "Cámaras", "box", P("inventario.consultar"), "Camaras"),
                O("/Frio", "Control de frío", "snow", P("frio.administrar"), "Frio"),
                O("/Incidencias", "Incidencias", "alert", P("inventario.consultar"), "Incidencias")]),
            (true, "PREPARACIÓN Y ENTREGA", [
                O("/Almacen/Pedidos", "Pedidos por preparar", "cart", P("inventario.consultar") && P("operacion.consultar"), "Almacen"),
                O("/Entregas", "Entregas", "truck", P("entregas.atender"), "Entregas"),
                O("/Rutas", "Rutas", "route", P("entregas.administrar"), "Rutas"),
                O("/Transportes", "Transportes", "transport", P("entregas.administrar"), "Transportes"),
                O("/Recepciones/Conflictos", "Conflictos de recepción", "alert", P("entregas.revisar"), "Recepciones")]),
            (true, comprador ? "PAGOS" : "COBRO", [
                O("/NotasVenta", "Notas de venta", "document", P("saldos.consultar"), "NotasVenta"),
                O("/Cobranza", "Saldos y pagos", "wallet", P("saldos.consultar"), "Cobranza"),
                O("/Seguimientos", "Seguimiento de cobro", "wallet", P("saldos.consultar"), "Seguimientos"),
                O("/Recordatorios", "Recordatorios de cobro", "alert", P("saldos.consultar"), "Recordatorios"),
                O("/EstadoCuenta/Mio", "Mi estado de cuenta", "wallet", comprador, "EstadoCuenta")]),
            (false, "CONSULTAS", [
                O("/Negocio", "Cómo va tu negocio", "trend", P("saldos.consultar") && !comprador, "Negocio"),
                O("/Reportes", comprador ? "Mis reportes" : "Reportes", "report", P("reportes.consultar"), "Reportes")]),
            (false, "ADMINISTRACIÓN", [
                O("/Auditoria", "Auditoría", "report", P("auditoria.consultar"), "Auditoria"),
                O("/Papelera", "Papelera", "box", P("registros.eliminar"), "Papelera")]),
            (false, "MI CUENTA", [
                O("/MiCuenta", "Mi cuenta", "client", u.Identity?.IsAuthenticated == true, "MiCuenta")])
        };

        var secciones = new List<SeccionMenu>();
        var paso = 0;
        foreach (var g in grupos)
        {
            var visibles = g.Opciones.Where(x => x.Ver).Select(x => new OpcionMenu(x.Ruta, x.Nombre, x.Icono, x.Activa)).ToList();
            if (visibles.Count > 0)
                secciones.Add(new SeccionMenu(g.Paso ? ++paso : null, g.Titulo, visibles));
        }
        return secciones;
    }
}
