using System.ComponentModel.DataAnnotations;

namespace GestionWifiC.Models;

public class Modem
{
    public int Id { get; set; }

    public int UsuarioId { get; set; }
    public Usuario Usuario { get; set; } = null!;

    [Required, MaxLength(120)]
    public string NombreAlias { get; set; } = "Módem Principal";

    [MaxLength(100)]
    public string WifiNombreRed { get; set; } = string.Empty;

    public string WifiPasswordCifrada { get; set; } = string.Empty;

    [Required, MaxLength(60)]
    public string ModemIp { get; set; } = "10.0.0.1";

    [MaxLength(60)]
    public string ModemModelo { get; set; } = "HG8245H5";

    [MaxLength(80)]
    public string ModemUsuario { get; set; } = "root";

    public string ModemPasswordCifrada { get; set; } = string.Empty;

    public bool EsPredeterminado { get; set; }

    public DateTime FechaCreacion { get; set; } = DateTime.UtcNow;

    public ICollection<Dispositivo> Dispositivos { get; set; } = new List<Dispositivo>();

    public string EtiquetaDisplay => string.IsNullOrWhiteSpace(WifiNombreRed)
        ? $"{NombreAlias} ({ModemIp})"
        : $"{NombreAlias} — {WifiNombreRed} ({ModemIp})";
}
