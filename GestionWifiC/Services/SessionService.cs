using GestionWifiC.Models;

namespace GestionWifiC.Services;

public class SessionService
{
    public Usuario? UsuarioActual { get; private set; }
    public Modem? ModemActivo { get; private set; }
    public bool UsarModoSimulador { get; set; }

    public event Action? ModemActivoChanged;

    public void SetSession(Usuario usuario)
    {
        UsuarioActual = usuario;
        ModemActivo = usuario.Modems
            .OrderByDescending(m => m.EsPredeterminado)
            .ThenBy(m => m.Id)
            .FirstOrDefault();
        ModemActivoChanged?.Invoke();
    }

    public void SetModemActivo(Modem? modem)
    {
        ModemActivo = modem;
        ModemActivoChanged?.Invoke();
    }

    public void Clear()
    {
        UsuarioActual = null;
        ModemActivo = null;
        ModemActivoChanged?.Invoke();
    }
}
