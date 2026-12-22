namespace SGCP.Web.Models.Dtos;

/// <summary>Un registro en la papelera de SGCPapi (v5.3.4): qué es, cómo reconocerlo y quién, cuándo y por qué lo eliminó.</summary>
public class PapeleraElementoDto
{
    public string Tipo { get; set; } = "";
    public string Etiqueta { get; set; } = "";
    public Guid Id { get; set; }
    public string Codigo { get; set; } = "";
    public string Descripcion { get; set; } = "";
    public decimal? Importe { get; set; }
    public DateTime EliminadoEn { get; set; }
    public string EliminadoPor { get; set; } = "";
    public string Motivo { get; set; } = "";
    /// <summary>Falso si su titular borró la cuenta (API v6.1.20): sus datos ya no existen. Una API anterior no lo manda: se restaura como antes.</summary>
    public bool Restaurable { get; set; } = true;
}

public class TipoPapeleraDto
{
    public string Clave { get; set; } = "";
    public string Etiqueta { get; set; } = "";
}

/// <summary>Resultado de restaurar; el aviso dice lo que no cambió (sigue anulado, sigue inactivo).</summary>
public class RestauracionDto
{
    public string Tipo { get; set; } = "";
    public Guid Id { get; set; }
    public string Aviso { get; set; } = "";
}
