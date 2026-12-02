using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding.Metadata;
namespace SGCP.Web.Models;

/// <summary>M-03 · Mensajes de validación por defecto en español («The Correo field is not a valid e-mail address.»
/// salía en inglés). Solo completa los atributos sin mensaje propio; los que ya lo tienen no cambian.</summary>
public class MensajesValidacion : IValidationMetadataProvider
{
    public static void Configurar(MvcOptions o)
    {
        o.ModelMetadataDetailsProviders.Add(new MensajesValidacion());
        var m = o.ModelBindingMessageProvider;
        m.SetValueMustNotBeNullAccessor(campo => $"Completa el campo {campo}.");
        m.SetMissingBindRequiredValueAccessor(campo => $"Falta el campo {campo}.");
        m.SetMissingKeyOrValueAccessor(() => "Falta un valor.");
        m.SetMissingRequestBodyRequiredValueAccessor(() => "Faltan los datos del formulario.");
        m.SetAttemptedValueIsInvalidAccessor((valor, campo) => $"«{valor}» no es un valor válido para {campo}.");
        m.SetNonPropertyAttemptedValueIsInvalidAccessor(valor => $"«{valor}» no es un valor válido.");
        m.SetUnknownValueIsInvalidAccessor(campo => $"El valor de {campo} no es válido.");
        m.SetNonPropertyUnknownValueIsInvalidAccessor(() => "El valor no es válido.");
        m.SetValueIsInvalidAccessor(valor => $"«{valor}» no es válido.");
        m.SetValueMustBeANumberAccessor(campo => $"El campo {campo} tiene que ser un número.");
        m.SetNonPropertyValueMustBeANumberAccessor(() => "El campo tiene que ser un número.");
    }

    public void CreateValidationMetadata(ValidationMetadataProviderContext contexto)
    {
        foreach (var atributo in contexto.ValidationMetadata.ValidatorMetadata.OfType<ValidationAttribute>())
            Traducir(atributo);
    }

    public static void Traducir(ValidationAttribute a)
    {
        // ErrorMessage devuelve el texto por defecto de .NET (en inglés) si nadie puso uno propio; los propios están en español.
        var porDefecto = string.IsNullOrEmpty(a.ErrorMessage) || a.ErrorMessage.Contains(" field", StringComparison.Ordinal)
            || a.ErrorMessage.Contains("field ", StringComparison.Ordinal) || a.ErrorMessage.Contains("do not match", StringComparison.Ordinal);
        if (!porDefecto || a.ErrorMessageResourceType is not null)
            return;
        var mensaje = a switch
        {
            RequiredAttribute => "Completa el campo {0}.",
            EmailAddressAttribute => "El campo {0} no es un correo válido.",
            PhoneAttribute => "El campo {0} no es un teléfono válido.",
            StringLengthAttribute => "El campo {0} admite hasta {1} caracteres.",
            MaxLengthAttribute => "El campo {0} admite hasta {1} caracteres.",
            MinLengthAttribute => "El campo {0} necesita al menos {1} caracteres.",
            RangeAttribute => "El campo {0} tiene que estar entre {1} y {2}.",
            RegularExpressionAttribute => "El campo {0} no tiene el formato esperado.",
            CompareAttribute => "Los campos {0} y {1} no coinciden.",
            _ => null
        };
        if (mensaje is not null)
            a.ErrorMessage = mensaje;
    }
}
