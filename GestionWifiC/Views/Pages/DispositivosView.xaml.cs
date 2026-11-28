using System.Windows;
using System.Windows.Controls;
using GestionWifiC.ViewModels;

namespace GestionWifiC.Views.Pages;

public partial class DispositivosView : UserControl
{
    public event Action? SolicitarNuevoDispositivo;
    public event Action<DispositivoItemViewModel>? SolicitarEditarDispositivo;

    public DispositivosView()
    {
        InitializeComponent();
    }

    private void BtnAgregar_Click(object sender, RoutedEventArgs e)
    {
        SolicitarNuevoDispositivo?.Invoke();
    }

    private void BtnEditar_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button btn && btn.Tag is DispositivoItemViewModel item)
            SolicitarEditarDispositivo?.Invoke(item);
    }

    private async void BtnEliminar_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button btn && btn.Tag is DispositivoItemViewModel item && DataContext is DispositivosViewModel vm)
        {
            var confirm = MessageBox.Show(
                $"¿Eliminar definitivamente '{item.Nombre}' ({item.DireccionMac}) de la base de datos y del módem?",
                "Confirmar eliminación",
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning);

            if (confirm == MessageBoxResult.Yes)
                await vm.EliminarDefinitivoCommand.ExecuteAsync(item);
        }
    }
}
