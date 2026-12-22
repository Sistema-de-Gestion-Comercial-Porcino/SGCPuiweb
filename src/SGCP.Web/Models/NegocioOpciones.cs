namespace SGCP.Web.Models;

/// <summary>
/// Sprint 6 · Los datos del negocio que muestra la tienda pública (sección <c>Negocio</c> de la configuración o variables
/// <c>Negocio__Nombre</c>, <c>Negocio__WhatsApp</c>…). Sin WhatsApp configurado, la tienda no ofrece consultar por WhatsApp:
/// el pedido se hace desde la cuenta del comprador.
/// </summary>
public class NegocioOpciones
{
    public string Nombre { get; set; } = "Carnes SGCP";
    public string Lema { get; set; } = "Carne de cerdo fresca y derivados, del corral a tu mesa.";
    public string Ciudad { get; set; } = "Santa Cruz de la Sierra";
    /// <summary>Número con código de país y sin signos, por ejemplo 59170000000.</summary>
    public string WhatsApp { get; set; } = "";
    public string Direccion { get; set; } = "";
    public string Horario { get; set; } = "Lunes a sábado, de 7:00 a 19:00";
    public string Nosotros { get; set; } = "Criamos, faenamos y preparamos carne de cerdo con control sanitario y cadena de frío. Cada lote se puede rastrear desde el animal hasta tu pedido.";

    public bool TieneWhatsApp => WhatsApp.Length >= 8 && WhatsApp.All(char.IsDigit);
    public string WhatsAppVisible => WhatsApp.StartsWith("591") && WhatsApp.Length == 11 ? WhatsApp[3..] : WhatsApp;
    public string EnlaceWhatsApp(string texto) => $"https://wa.me/{WhatsApp}?text={Uri.EscapeDataString(texto)}";
}
