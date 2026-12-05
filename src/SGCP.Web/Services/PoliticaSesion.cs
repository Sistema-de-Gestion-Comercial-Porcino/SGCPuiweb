namespace SGCP.Web.Services;

/// <summary>
/// Decide si la cookie de sesión exige https.
/// 05-12-2026 · Para poder correr la versión publicada (Production) en una red local sin
/// certificado. Sin la llave Sesion:SoloHttps, todo queda como antes: la cookie exige https.
/// Solo el valor "false" lo apaga; cualquier otro valor, o un error al escribirlo, la deja
/// protegida. Development no cambia: sigue sin exigir https, como hasta ahora.
/// Se descartó usar siempre SameAsRequest (sin llave): si el proxy dejara de avisar que el
/// pedido llegó por https, la cookie publicada perdería Secure sin que nada lo muestre.
/// </summary>
public static class PoliticaSesion
{
    public static bool SoloHttps(bool desarrollo, string? valor)
    {
        if (desarrollo) return false;
        return !string.Equals(valor?.Trim(), "false", StringComparison.OrdinalIgnoreCase);
    }
}
