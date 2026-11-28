using System.ComponentModel.DataAnnotations;

namespace GestionWifiC.Models;

public class Dispositivo
{
    public int Id { get; set; }

    public int ModemId { get; set; }
    public Modem Modem { get; set; } = null!;

    [Required, MaxLength(120)]
    public string Nombre { get; set; } = string.Empty;

    [Required, MaxLength(17)]
    public string DireccionMac { get; set; } = string.Empty;

    public byte[]? Foto { get; set; }

    [MaxLength(120)]
    public string? FotoNombre { get; set; }

    public bool EsQuitado { get; set; }

    public bool EnListaBlancaModem { get; set; }

    public bool PendienteSincronizar { get; set; }

    [MaxLength(400)]
    public string Notas { get; set; } = string.Empty;

    public DateTime FechaRegistro { get; set; } = DateTime.UtcNow;

    public DateTime FechaModificacion { get; set; } = DateTime.UtcNow;
}
