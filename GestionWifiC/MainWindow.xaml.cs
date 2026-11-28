using System.Windows;
using System.Windows.Controls;
using GestionWifiC.Data;
using GestionWifiC.Models;
using GestionWifiC.Services;
using GestionWifiC.Services.Interfaces;
using GestionWifiC.ViewModels;
using GestionWifiC.Views;
using GestionWifiC.Views.Pages;
using Microsoft.EntityFrameworkCore;

namespace GestionWifiC;

public partial class MainWindow : Window
{
    private readonly IDbContextFactory<AppDbContext> _dbFactory;
    private readonly IModemService _modemService;
    private readonly SessionService _session;

    private readonly DashboardViewModel _dashboardVm;
    private readonly DispositivosViewModel _dispositivosVm;
    private readonly ModemsViewModel _modemsVm;
    private readonly BackupViewModel _backupVm;
    private readonly UsuarioConfigViewModel _usuarioConfigVm;

    private readonly DashboardView _dashboardView;
    private readonly DispositivosView _dispositivosView;
    private readonly ModemsView _modemsView;
    private readonly BackupView _backupView;
    private readonly UsuarioConfigView _usuarioConfigView;

    private bool _suppressModemSelectionEvent;

    public MainWindow(
        IDbContextFactory<AppDbContext> dbFactory,
        IModemService modemService,
        SessionService session,
        DashboardViewModel dashboardVm,
        DispositivosViewModel dispositivosVm,
        ModemsViewModel modemsVm,
        BackupViewModel backupVm,
        UsuarioConfigViewModel usuarioConfigVm)
    {
        InitializeComponent();

        _dbFactory = dbFactory;
        _modemService = modemService;
        _session = session;
        _dashboardVm = dashboardVm;
        _dispositivosVm = dispositivosVm;
        _modemsVm = modemsVm;
        _backupVm = backupVm;
        _usuarioConfigVm = usuarioConfigVm;

        _dashboardView = new DashboardView { DataContext = _dashboardVm };
        _dispositivosView = new DispositivosView { DataContext = _dispositivosVm };
        _modemsView = new ModemsView { DataContext = _modemsVm };
        _backupView = new BackupView { DataContext = _backupVm };
        _usuarioConfigView = new UsuarioConfigView { DataContext = _usuarioConfigVm };

        _dashboardVm.SolicitarRegistroRapido += (nombre, mac) => AbrirDialogoDispositivo(null, nombre, mac);
        _dispositivosView.SolicitarNuevoDispositivo += () => AbrirDialogoDispositivo(null, null, null);
        _dispositivosView.SolicitarEditarDispositivo += item => AbrirDialogoDispositivo(item.Entity, null, null);
        _modemsVm.ModemsActualizados += async () => await RecargarModemsUsuarioAsync();
        _backupVm.DatosImportados += async () =>
        {
            await RecargarModemsUsuarioAsync();
            await RefrescarVistaActualAsync();
        };

        Loaded += MainWindow_Loaded;
    }

    private async void MainWindow_Loaded(object sender, RoutedEventArgs e)
    {
        var user = _session.UsuarioActual;
        if (user == null)
        {
            Close();
            return;
        }

        TxtUsuarioActivo.Text = string.IsNullOrWhiteSpace(user.NombreNegocio)
            ? $"@{user.NombreUsuario}"
            : $"{user.NombreNegocio} (@{user.NombreUsuario})";

        await RecargarModemsUsuarioAsync();
        PageHost.Content = _dashboardView;
        await _dashboardVm.SincronizarAsync();
    }

    private async Task RecargarModemsUsuarioAsync()
    {
        var user = _session.UsuarioActual;
        if (user == null) return;

        await using var db = await _dbFactory.CreateDbContextAsync();
        var modems = await db.Modems
            .Where(m => m.UsuarioId == user.Id)
            .OrderByDescending(m => m.EsPredeterminado)
            .ThenBy(m => m.Id)
            .ToListAsync();

        _suppressModemSelectionEvent = true;
        CmbModemActivo.ItemsSource = modems;

        var currentId = _session.ModemActivo?.Id;
        var selected = modems.FirstOrDefault(m => m.Id == currentId) ?? modems.FirstOrDefault();
        _session.SetModemActivo(selected);
        CmbModemActivo.SelectedItem = selected;
        _suppressModemSelectionEvent = false;
    }

    private async void CmbModemActivo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_suppressModemSelectionEvent) return;
        if (CmbModemActivo.SelectedItem is Modem modem)
        {
            _session.SetModemActivo(modem);
            await RefrescarVistaActualAsync();
        }
    }

    private async void ChkSimulador_Changed(object sender, RoutedEventArgs e)
    {
        _session.UsarModoSimulador = ChkSimulador.IsChecked == true;
        if (PageHost.Content == _dashboardView)
            await _dashboardVm.SincronizarAsync();
    }

    private async void BtnAgregarDispositivoGlobal_Click(object sender, RoutedEventArgs e)
    {
        await AbrirDialogoDispositivoAsync(null, null, null);
    }

    private async void AbrirDialogoDispositivo(Dispositivo? editar, string? nombreSugerido, string? macSugerida)
    {
        await AbrirDialogoDispositivoAsync(editar, nombreSugerido, macSugerida);
    }

    private async Task AbrirDialogoDispositivoAsync(Dispositivo? editar, string? nombreSugerido, string? macSugerida)
    {
        if (_session.ModemActivo == null)
        {
            MessageBox.Show("Primero registra o selecciona un módem en 'Mis Módems'.", "Sin módem activo", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        var dlg = new AgregarDispositivoWindow(_dbFactory, _modemService, _session, editar, nombreSugerido, macSugerida)
        {
            Owner = this
        };

        if (dlg.ShowDialog() == true)
        {
            if (!string.IsNullOrWhiteSpace(dlg.ResultadoMensaje))
            {
                _dashboardVm.MensajeAccion = dlg.ResultadoMensaje;
                _dispositivosVm.MensajeEstado = dlg.ResultadoMensaje;
            }
            await RefrescarVistaActualAsync();
        }
    }

    private async Task RefrescarVistaActualAsync()
    {
        if (PageHost.Content == _dashboardView)
            await _dashboardVm.SincronizarAsync();
        else if (PageHost.Content == _dispositivosView)
            await _dispositivosVm.CargarAsync();
        else if (PageHost.Content == _modemsView)
            await _modemsVm.CargarAsync();
        else if (PageHost.Content == _usuarioConfigView)
            _usuarioConfigVm.Cargar();
    }

    private async void NavDashboard_Click(object sender, RoutedEventArgs e)
    {
        PageHost.Content = _dashboardView;
        await _dashboardVm.SincronizarAsync();
    }

    private async void NavDispositivos_Click(object sender, RoutedEventArgs e)
    {
        PageHost.Content = _dispositivosView;
        await _dispositivosVm.CargarAsync();
    }

    private async void NavModems_Click(object sender, RoutedEventArgs e)
    {
        PageHost.Content = _modemsView;
        await _modemsVm.CargarAsync();
    }

    private void NavBackup_Click(object sender, RoutedEventArgs e)
    {
        _backupVm.MensajeEstado = string.Empty;
        PageHost.Content = _backupView;
    }

    private void NavCuenta_Click(object sender, RoutedEventArgs e)
    {
        _usuarioConfigVm.Cargar();
        PageHost.Content = _usuarioConfigView;
    }

    private void BtnCerrarSesion_Click(object sender, RoutedEventArgs e)
    {
        _session.Clear();
        Close();
    }
}
