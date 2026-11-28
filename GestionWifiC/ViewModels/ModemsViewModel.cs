using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GestionWifiC.Data;
using GestionWifiC.Models;
using GestionWifiC.Services;
using GestionWifiC.Services.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace GestionWifiC.ViewModels;

public partial class ModemsViewModel : ObservableObject
{
    private readonly IDbContextFactory<AppDbContext> _dbFactory;
    private readonly IEncryptionService _encryption;
    private readonly SessionService _session;

    public ObservableCollection<Modem> Modems { get; } = new();

    [ObservableProperty] private Modem? _modemSeleccionado;
    [ObservableProperty] private int _editId;
    [ObservableProperty] private string _nombreAlias = string.Empty;
    [ObservableProperty] private string _wifiNombreRed = string.Empty;
    [ObservableProperty] private string _wifiPassword = string.Empty;
    [ObservableProperty] private string _modemIp = "10.0.0.1";
    [ObservableProperty] private string _modemModelo = "HG8245H5";
    [ObservableProperty] private string _modemUsuario = "root";
    [ObservableProperty] private string _modemPassword = string.Empty;
    [ObservableProperty] private bool _esPredeterminado;
    [ObservableProperty] private bool _mostrarPasswords;
    [ObservableProperty] private string _mensajeEstado = string.Empty;

    public event Action? ModemsActualizados;

    public ModemsViewModel(IDbContextFactory<AppDbContext> dbFactory, IEncryptionService encryption, SessionService session)
    {
        _dbFactory = dbFactory;
        _encryption = encryption;
        _session = session;
    }

    partial void OnModemSeleccionadoChanged(Modem? value)
    {
        if (value == null) return;
        EditId = value.Id;
        NombreAlias = value.NombreAlias;
        WifiNombreRed = value.WifiNombreRed;
        WifiPassword = _encryption.Decrypt(value.WifiPasswordCifrada);
        ModemIp = value.ModemIp;
        ModemModelo = value.ModemModelo;
        ModemUsuario = value.ModemUsuario;
        ModemPassword = _encryption.Decrypt(value.ModemPasswordCifrada);
        EsPredeterminado = value.EsPredeterminado;
        MensajeEstado = string.Empty;
    }

    [RelayCommand]
    public async Task CargarAsync()
    {
        var user = _session.UsuarioActual;
        if (user == null) return;

        await using var db = await _dbFactory.CreateDbContextAsync();
        var list = await db.Modems
            .Where(m => m.UsuarioId == user.Id)
            .OrderByDescending(m => m.EsPredeterminado)
            .ThenBy(m => m.Id)
            .ToListAsync();

        Modems.Clear();
        foreach (var m in list)
            Modems.Add(m);

        if (ModemSeleccionado == null || Modems.All(m => m.Id != ModemSeleccionado.Id))
            ModemSeleccionado = Modems.FirstOrDefault(m => m.Id == _session.ModemActivo?.Id) ?? Modems.FirstOrDefault();
    }

    [RelayCommand]
    private void NuevoModem()
    {
        ModemSeleccionado = null;
        EditId = 0;
        NombreAlias = string.Empty;
        WifiNombreRed = string.Empty;
        WifiPassword = string.Empty;
        ModemIp = "10.0.0.1";
        ModemModelo = "HG8245H5";
        ModemUsuario = "root";
        ModemPassword = string.Empty;
        EsPredeterminado = Modems.Count == 0;
        MensajeEstado = "Completa los datos para registrar un nuevo módem.";
    }

    [RelayCommand]
    private async Task GuardarModemAsync()
    {
        var user = _session.UsuarioActual;
        if (user == null) return;

        if (string.IsNullOrWhiteSpace(NombreAlias))
        {
            MensajeEstado = "Ingresa un nombre/alias para el módem.";
            return;
        }

        if (string.IsNullOrWhiteSpace(ModemIp))
        {
            MensajeEstado = "Ingresa la dirección IP del módem (ej. 10.0.0.1).";
            return;
        }

        await using var db = await _dbFactory.CreateDbContextAsync();

        if (EsPredeterminado)
        {
            var otros = await db.Modems.Where(m => m.UsuarioId == user.Id && m.Id != EditId).ToListAsync();
            foreach (var o in otros) o.EsPredeterminado = false;
        }

        Modem entity;
        if (EditId > 0)
        {
            entity = await db.Modems.FirstOrDefaultAsync(m => m.Id == EditId && m.UsuarioId == user.Id)
                ?? throw new InvalidOperationException("Módem no encontrado.");
        }
        else
        {
            entity = new Modem { UsuarioId = user.Id, FechaCreacion = DateTime.UtcNow };
            db.Modems.Add(entity);
        }

        entity.NombreAlias = NombreAlias.Trim();
        entity.WifiNombreRed = WifiNombreRed.Trim();
        entity.WifiPasswordCifrada = _encryption.Encrypt(WifiPassword);
        entity.ModemIp = ModemIp.Trim();
        entity.ModemModelo = string.IsNullOrWhiteSpace(ModemModelo) ? "HG8245H5" : ModemModelo.Trim();
        entity.ModemUsuario = string.IsNullOrWhiteSpace(ModemUsuario) ? "root" : ModemUsuario.Trim();
        entity.ModemPasswordCifrada = _encryption.Encrypt(ModemPassword);
        entity.EsPredeterminado = EsPredeterminado;

        await db.SaveChangesAsync();

        MensajeEstado = EditId > 0 ? "Módem actualizado correctamente." : "Nuevo módem registrado correctamente.";
        await CargarAsync();
        ModemSeleccionado = Modems.FirstOrDefault(m => m.Id == entity.Id);
        ModemsActualizados?.Invoke();
    }

    [RelayCommand]
    private async Task EliminarModemAsync()
    {
        var user = _session.UsuarioActual;
        if (user == null || EditId <= 0) return;

        if (Modems.Count <= 1)
        {
            MensajeEstado = "Debes conservar al menos un módem asociado a tu usuario.";
            return;
        }

        await using var db = await _dbFactory.CreateDbContextAsync();
        var entity = await db.Modems.FirstOrDefaultAsync(m => m.Id == EditId && m.UsuarioId == user.Id);
        if (entity != null)
        {
            db.Modems.Remove(entity);
            await db.SaveChangesAsync();
        }

        MensajeEstado = "Módem eliminado junto con sus dispositivos asociados.";
        await CargarAsync();
        ModemsActualizados?.Invoke();
    }
}
