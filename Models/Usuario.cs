using System.ComponentModel.DataAnnotations;

namespace CafeteriaWeb.Models;

public enum RolUsuario
{
    Alumno,
    Profesor,
    Administrativo,
    PersonalCafeteria,
    AdministradorSistema
}

/// <summary>
/// Usuario del sistema. El registro e inicio de sesión (RF-01, RF-02) se
/// desarrollan en el Sprint 3; el perfil (RF-03) en el Sprint 4.
/// </summary>
public class Usuario
{
    public int Id { get; set; }

    [Required, StringLength(20)]
    public string NumeroControl { get; set; } = string.Empty;

    [Required(ErrorMessage = "El nombre es obligatorio.")]
    [StringLength(100, ErrorMessage = "El nombre no puede pasar de 100 caracteres.")]
    public string Nombre { get; set; } = string.Empty;

    /// <summary>Hash de la contraseña. Nunca se guarda en texto plano.</summary>
    [Required]
    public string ContrasenaHash { get; set; } = string.Empty;

    public RolUsuario Rol { get; set; } = RolUsuario.Alumno;

    [StringLength(260)]
    public string? FotoUrl { get; set; }

    public bool RecibirNotificaciones { get; set; } = true;

    public DateTime CreadoEn { get; set; } = DateTime.UtcNow;

    public bool EsPersonal => Rol is RolUsuario.PersonalCafeteria or RolUsuario.AdministradorSistema;
}
