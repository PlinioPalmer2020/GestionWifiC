using System.Windows;
using System.Windows.Controls;
using GestionWifiC.ViewModels;

namespace GestionWifiC.Views.Pages;

public partial class UsuarioConfigView : UserControl
{
    public UsuarioConfigView()
    {
        InitializeComponent();
    }

    private async void BtnCambiarPassword_Click(object sender, RoutedEventArgs e)
    {
        if (DataContext is not UsuarioConfigViewModel vm) return;

        var (exito, _) = await vm.CambiarPasswordAsync(PwdActual.Password, PwdNueva.Password, PwdConfirmar.Password);
        if (exito)
        {
            PwdActual.Password = string.Empty;
            PwdNueva.Password = string.Empty;
            PwdConfirmar.Password = string.Empty;
        }
    }
}
