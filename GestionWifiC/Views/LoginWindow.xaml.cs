using System.Windows;
using System.Windows.Input;
using GestionWifiC.Services;
using GestionWifiC.Services.Interfaces;
using Microsoft.Extensions.DependencyInjection;

namespace GestionWifiC.Views;

public partial class LoginWindow : Window
{
    private readonly IAuthService _authService;
    private readonly SessionService _session;

    public LoginWindow(IAuthService authService, SessionService session)
    {
        InitializeComponent();
        _authService = authService;
        _session = session;
        Loaded += (_, _) => TxtUsuario.Focus();
    }

    private async void BtnLogin_Click(object sender, RoutedEventArgs e)
    {
        await TryLoginAsync();
    }

    private async void PwdPassword_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
            await TryLoginAsync();
    }

    private async Task TryLoginAsync()
    {
        TxtError.Visibility = Visibility.Collapsed;
        BtnLogin.IsEnabled = false;

        try
        {
            var user = await _authService.LoginAsync(TxtUsuario.Text, PwdPassword.Password);
            if (user == null)
            {
                TxtError.Text = "Usuario o contraseña incorrectos.";
                TxtError.Visibility = Visibility.Visible;
                return;
            }

            _session.SetSession(user);
            DialogResult = true;
            Close();
        }
        catch (Exception ex)
        {
            TxtError.Text = $"Error al iniciar sesión: {ex.Message}";
            TxtError.Visibility = Visibility.Visible;
        }
        finally
        {
            BtnLogin.IsEnabled = true;
        }
    }

    private void BtnCrearUsuario_Click(object sender, RoutedEventArgs e)
    {
        var regWindow = App.Services.GetRequiredService<RegistroUsuarioWindow>();
        regWindow.Owner = this;
        if (regWindow.ShowDialog() == true && !string.IsNullOrWhiteSpace(regWindow.UsuarioCreado))
        {
            TxtUsuario.Text = regWindow.UsuarioCreado;
            PwdPassword.Password = string.Empty;
            PwdPassword.Focus();
            MessageBox.Show("Usuario creado correctamente. Ahora puedes iniciar sesión.", "Registro exitoso", MessageBoxButton.OK, MessageBoxImage.Information);
        }
    }
}
