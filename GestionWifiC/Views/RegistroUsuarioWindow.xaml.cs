using System.Windows;
using GestionWifiC.Services.Interfaces;

namespace GestionWifiC.Views;

public partial class RegistroUsuarioWindow : Window
{
    private readonly IAuthService _authService;

    public string? UsuarioCreado { get; private set; }

    public RegistroUsuarioWindow(IAuthService authService)
    {
        InitializeComponent();
        _authService = authService;
    }

    private async void BtnGuardar_Click(object sender, RoutedEventArgs e)
    {
        TxtError.Visibility = Visibility.Collapsed;

        if (PwdPass.Password != PwdConfirm.Password)
        {
            TxtError.Text = "Las contraseñas de la cuenta no coinciden.";
            TxtError.Visibility = Visibility.Visible;
            return;
        }

        BtnGuardar.IsEnabled = false;
        try
        {
            var req = new RegisterUserRequest(
                TxtUsuario.Text,
                PwdPass.Password,
                TxtNegocio.Text,
                TxtModemAlias.Text,
                TxtWifiSsid.Text,
                TxtWifiPass.Text,
                TxtModemIp.Text,
                TxtModemModelo.Text,
                TxtModemUsuario.Text,
                PwdModemPass.Password);

            var (exito, mensaje, usuario) = await _authService.RegisterAsync(req);
            if (!exito)
            {
                TxtError.Text = mensaje;
                TxtError.Visibility = Visibility.Visible;
                return;
            }

            UsuarioCreado = usuario?.NombreUsuario;
            DialogResult = true;
            Close();
        }
        finally
        {
            BtnGuardar.IsEnabled = true;
        }
    }

    private void BtnCancelar_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
        Close();
    }
}
