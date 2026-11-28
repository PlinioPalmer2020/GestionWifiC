using System.Windows;
using System.Windows.Controls;
using GestionWifiC.ViewModels;

namespace GestionWifiC.Views.Pages;

public partial class ModemsView : UserControl
{
    public ModemsView()
    {
        InitializeComponent();
    }

    private void BtnCopiarWifi_Click(object sender, RoutedEventArgs e)
    {
        if (DataContext is ModemsViewModel vm && !string.IsNullOrEmpty(vm.WifiPassword))
        {
            Clipboard.SetText(vm.WifiPassword);
            vm.MensajeEstado = "Contraseña Wi-Fi copiada al portapapeles.";
        }
    }

    private async void BtnEliminar_Click(object sender, RoutedEventArgs e)
    {
        if (DataContext is ModemsViewModel vm && vm.EditId > 0)
        {
            var res = MessageBox.Show(
                $"¿Eliminar el módem '{vm.NombreAlias}' y todos sus dispositivos registrados?",
                "Confirmar eliminación",
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning);

            if (res == MessageBoxResult.Yes)
                await vm.EliminarModemCommand.ExecuteAsync(null);
        }
    }
}
