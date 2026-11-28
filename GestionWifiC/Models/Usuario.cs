using System.ComponentModel.DataAnnotations;

namespace GestionWifiC.Models;

public class Usuario
{
    public int Id { get; set; }

    [Required, MaxLength(80)]
    public string NombreUsuario { get; set; } = string.Empty;

    [Required]
    public string PasswordHash { get; set; } = string.Empty;

    public bool EsAdmin { get; set; }

    [MaxLength(120)]
    public string NombreNegocio { get; set; } = string.Empty;

    public DateTime FechaCreacion { get; set; } = DateTime.UtcNow;

    public ICollection<Modem> Modems { get; set; } = new List<Modem>();
}
