using System.ComponentModel.DataAnnotations;

namespace CafeteriaWeb.Validation;

/// <summary>
/// Regla del RF-02: la contraseña debe tener al menos una minúscula,
/// una mayúscula, un número y un símbolo (mínimo 8 caracteres).
/// </summary>
[AttributeUsage(AttributeTargets.Property | AttributeTargets.Field | AttributeTargets.Parameter)]
public sealed class ContrasenaSeguraAttribute : ValidationAttribute
{
    public const int LongitudMinima = 8;

    protected override ValidationResult? IsValid(object? value, ValidationContext validationContext)
    {
        var texto = value as string ?? string.Empty;
        var faltantes = ReglasFaltantes(texto);
        return faltantes.Count == 0
            ? ValidationResult.Success
            : new ValidationResult("La contraseña debe incluir " + string.Join(", ", faltantes) + ".",
                validationContext.MemberName is null ? null : new[] { validationContext.MemberName });
    }

    public static List<string> ReglasFaltantes(string texto)
    {
        var faltantes = new List<string>();
        if (texto.Length < LongitudMinima) faltantes.Add($"al menos {LongitudMinima} caracteres");
        if (!texto.Any(char.IsLower)) faltantes.Add("una minúscula");
        if (!texto.Any(char.IsUpper)) faltantes.Add("una mayúscula");
        if (!texto.Any(char.IsDigit)) faltantes.Add("un número");
        if (!texto.Any(c => !char.IsLetterOrDigit(c))) faltantes.Add("un símbolo");
        return faltantes;
    }
}
