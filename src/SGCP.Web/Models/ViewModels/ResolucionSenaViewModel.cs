using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;
using SGCP.Web.Models.Dtos;

namespace SGCP.Web.Models.ViewModels;

public class ResolucionSenaViewModel : IValidatableObject
{
    public Guid Id { get; set; }
    public Guid PedidoId { get; set; }
    [Required(ErrorMessage = "Escribe el acuerdo con el cliente."), MaxLength(1000)]
    public string Motivo { get; set; } = "";
    public bool RegistrarDevolucion { get; set; }
    public decimal? ImporteDevuelto { get; set; }
    public DateTime? FechaDevolucion { get; set; } = Hora.Local(DateTime.UtcNow);
    [MaxLength(80)] public string? MedioDevolucion { get; set; }
    [MaxLength(80)] public string? ReferenciaDevolucion { get; set; }
    [BindNever, ValidateNever] public PedidoDto Pedido { get; set; } = new();
    [BindNever, ValidateNever] public PagoDto Pago { get; set; } = new();
    [BindNever, ValidateNever] public SenaDto Sena { get; set; } = new();

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (!RegistrarDevolucion) yield break;
        if (ImporteDevuelto is not > 0 || ImporteDevuelto > 9999999999.99m || decimal.Round(ImporteDevuelto.Value, 2) != ImporteDevuelto)
            yield return new("Indica un importe positivo con hasta dos decimales.", [nameof(ImporteDevuelto)]);
        if (FechaDevolucion is null)
            yield return new("Indica la fecha real de la devolución.", [nameof(FechaDevolucion)]);
        if (string.IsNullOrWhiteSpace(MedioDevolucion))
            yield return new("Indica el medio de la devolución.", [nameof(MedioDevolucion)]);
        if (string.IsNullOrWhiteSpace(ReferenciaDevolucion))
            yield return new("Indica el recibo o comprobante de la devolución.", [nameof(ReferenciaDevolucion)]);
    }
}
