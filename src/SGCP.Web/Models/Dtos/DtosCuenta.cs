namespace SGCP.Web.Models.Dtos;

// Sprint 6 · «Mi cuenta».
public class SesionCuentaDto
{
    public Guid Id { get; set; }
    public DateTime Inicio { get; set; }
    public DateTime Expira { get; set; }
    public string Dispositivo { get; set; } = "";
    public bool Actual { get; set; }
}

public class CuentaDto
{
    public Guid Id { get; set; }
    public string Nombre { get; set; } = "";
    public string Login { get; set; } = "";
    public string Correo { get; set; } = "";
    public string? Telefono { get; set; }
    public DateTime CreadoEn { get; set; }
    public DateTime? UltimoAcceso { get; set; }
    public bool Comprador { get; set; }
    public string? Cliente { get; set; }
    public bool RecibeOfertas { get; set; }
    public DateTime? RecibeOfertasDesde { get; set; }
    public List<SesionCuentaDto> Sesiones { get; set; } = [];
}

public class SesionesCerradasDto
{
    public int Cerradas { get; set; }
    public bool IncluyeActual { get; set; }
}

public class CuentaEliminadaDto
{
    public bool ClienteConservado { get; set; }
    public int SolicitudesCanceladas { get; set; }
    public string Mensaje { get; set; } = "";
}
