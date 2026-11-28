using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GestionWifiC.Services;
using GestionWifiC.Services.Interfaces;

namespace GestionWifiC.ViewModels;

public partial class UsuarioConfigViewModel : ObservableObject
{
    private readonly IAuthService _authService;
    private readonly SessionService _session;

    [ObservableProperty] private string _nombreUsuario = string.Empty;
    [ObservableProperty] private string _nombreNegocio = string.Empty;
    [ObservableProperty] private bool _esAdmin;
    [ObservableProperty] private string _mensajeEstado = string.Empty;

    public UsuarioConfigViewModel(IAuthService authService, SessionService session)
    {
        _authService = authService;
        _session = session;
    }

    public void Cargar()
    {
        var u = _session.UsuarioActual;
        if (u == null) return;
        NombreUsuario = u.NombreUsuario;
        NombreNegocio = u.NombreNegocio;
        EsAdmin = u.EsAdmin;
        MensajeEstado = string.Empty;
    }

    [RelayCommand]
    private async Task GuardarPerfilAsync()
    {
        var u = _session.UsuarioActual;
        if (u == null) return;

        var res = await _authService.UpdateProfileAsync(u.Id, NombreNegocio);
        if (res.Exito)
            u.NombreNegocio = NombreNegocio.Trim();
        MensajeEstado = res.Mensaje;
    }

    public async Task<(bool Exito, string Mensaje)> CambiarPasswordAsync(string actual, string nueva, string confirmar)
    {
        var u = _session.UsuarioActual;
        if (u == null) return (false, "Sesión no activa.");
        if (nueva != confirmar) return (false, "La nueva contraseña y la confirmación no coinciden.");

        var res = await _authService.UpdatePasswordAsync(u.Id, actual, nueva);
        MensajeEstado = res.Mensaje;
        return res;
    }
}
