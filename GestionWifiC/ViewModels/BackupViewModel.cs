using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GestionWifiC.Services;
using GestionWifiC.Services.Interfaces;
using Microsoft.Win32;

namespace GestionWifiC.ViewModels;

public partial class BackupViewModel : ObservableObject
{
    private readonly IExcelBackupService _excelService;
    private readonly ITxtImportService _txtService;
    private readonly SessionService _session;

    [ObservableProperty] private bool _incluirPasswordsEnExcel = true;
    [ObservableProperty] private bool _actualizarWifiDesdeTxt = true;
    [ObservableProperty] private string _mensajeEstado = string.Empty;
    [ObservableProperty] private bool _estaOcupado;

    public event Action? DatosImportados;

    public BackupViewModel(IExcelBackupService excelService, ITxtImportService txtService, SessionService session)
    {
        _excelService = excelService;
        _txtService = txtService;
        _session = session;
    }

    [RelayCommand]
    private async Task ExportarExcelAsync()
    {
        var user = _session.UsuarioActual;
        if (user == null) return;

        var dialog = new SaveFileDialog
        {
            Title = "Exportar Respaldo de Usuario a Excel",
            Filter = "Archivo Excel (*.xlsx)|*.xlsx",
            FileName = $"Backup_Wifi_{user.NombreUsuario}_{DateTime.Now:yyyyMMdd_HHmm}.xlsx"
        };

        if (dialog.ShowDialog() != true) return;

        EstaOcupado = true;
        try
        {
            await _excelService.ExportUserBackupAsync(user.Id, dialog.FileName, IncluirPasswordsEnExcel);
            MensajeEstado = $"Respaldo exportado correctamente en: {dialog.FileName}";
        }
        catch (Exception ex)
        {
            MensajeEstado = $"Error al exportar: {ex.Message}";
        }
        finally
        {
            EstaOcupado = false;
        }
    }

    [RelayCommand]
    private async Task ImportarExcelAsync()
    {
        var user = _session.UsuarioActual;
        if (user == null) return;

        var dialog = new OpenFileDialog
        {
            Title = "Importar Respaldo desde Excel",
            Filter = "Archivo Excel (*.xlsx)|*.xlsx"
        };

        if (dialog.ShowDialog() != true) return;

        EstaOcupado = true;
        try
        {
            var summary = await _excelService.ImportUserBackupAsync(user.Id, dialog.FileName);
            MensajeEstado = summary.Mensaje;
            if (summary.Exito)
                DatosImportados?.Invoke();
        }
        finally
        {
            EstaOcupado = false;
        }
    }

    [RelayCommand]
    private async Task ImportarTxtAsync()
    {
        var user = _session.UsuarioActual;
        var modem = _session.ModemActivo;
        if (user == null || modem == null)
        {
            MensajeEstado = "Selecciona un módem activo antes de importar el archivo TXT.";
            return;
        }

        var dialog = new OpenFileDialog
        {
            Title = "Seleccionar archivo TXT con direcciones MAC",
            Filter = "Archivos de texto (*.txt)|*.txt|Todos los archivos (*.*)|*.*"
        };

        if (dialog.ShowDialog() != true) return;

        EstaOcupado = true;
        try
        {
            var summary = await _txtService.ImportFromTxtAsync(user.Id, modem.Id, dialog.FileName, ActualizarWifiDesdeTxt);
            MensajeEstado = summary.Mensaje;
            if (summary.Exito)
                DatosImportados?.Invoke();
        }
        finally
        {
            EstaOcupado = false;
        }
    }
}
