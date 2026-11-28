using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GestionWifiC.Data;
using GestionWifiC.Models;
using GestionWifiC.Services;
using GestionWifiC.Services.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace GestionWifiC.ViewModels;

public class DashboardDeviceRow
{
    public int? DispositivoId { get; set; }
    public string Nombre { get; set; } = string.Empty;
    public string DireccionMac { get; set; } = string.Empty;
    public string IpAddress { get; set; } = string.Empty;
    public string Interfaz { get; set; } = "Wi-Fi";
    public byte[]? Foto { get; set; }
    public bool EstaRegistrado { get; set; }
    public bool EsQuitado { get; set; }
    public bool EnListaBlancaModem { get; set; }
    public string EstadoTexto { get; set; } = string.Empty;
    public string EstadoColor { get; set; } = "#64748B";
    public bool PuedeAutorizar => !EstaRegistrado || EsQuitado || !EnListaBlancaModem;
    public bool PuedeQuitar => (EstaRegistrado && !EsQuitado) || EnListaBlancaModem;
}

public partial class DashboardViewModel : ObservableObject
{
    private readonly IDbContextFactory<AppDbContext> _dbFactory;
    private readonly IModemService _modemService;
    private readonly SessionService _session;

    public ObservableCollection<DashboardDeviceRow> DispositivosConectados { get; } = new();

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(NoEstaCargando))]
    private bool _estaCargando;

    public bool NoEstaCargando => !EstaCargando;
    [ObservableProperty] private string _estadoConexion = "Sin sincronizar";
    [ObservableProperty] private bool _conectadoAlModem;
    [ObservableProperty] private string _wifiNombreRed = "Sin configurar";
    [ObservableProperty] private int _totalConectados;
    [ObservableProperty] private int _totalEnListaBlanca;
    [ObservableProperty] private int _totalDesconocidos;
    [ObservableProperty] private int _totalQuitados;
    [ObservableProperty] private string _mensajeAccion = string.Empty;

    public event Action<string, string>? SolicitarRegistroRapido;

    public DashboardViewModel(IDbContextFactory<AppDbContext> dbFactory, IModemService modemService, SessionService session)
    {
        _dbFactory = dbFactory;
        _modemService = modemService;
        _session = session;
    }

    [RelayCommand]
    public async Task SincronizarAsync()
    {
        var modem = _session.ModemActivo;
        var user = _session.UsuarioActual;
        if (modem == null || user == null)
        {
            EstadoConexion = "No hay un módem seleccionado.";
            DispositivosConectados.Clear();
            return;
        }

        EstaCargando = true;
        MensajeAccion = string.Empty;
        WifiNombreRed = string.IsNullOrWhiteSpace(modem.WifiNombreRed) ? "(Sin SSID)" : modem.WifiNombreRed;

        try
        {
            await using var db = await _dbFactory.CreateDbContextAsync();
            var dbDevices = await db.Dispositivos
                .Where(d => d.ModemId == modem.Id && d.Modem.UsuarioId == user.Id)
                .ToListAsync();

            var byMac = dbDevices.ToDictionary(d => d.DireccionMac, StringComparer.OrdinalIgnoreCase);

            var snapshot = await _modemService.SyncModemAsync(modem);
            ConectadoAlModem = snapshot.ConectadoAlModem;
            EstadoConexion = snapshot.Mensaje;

            // Update whitelist flag in DB when connected
            if (snapshot.ConectadoAlModem)
            {
                foreach (var d in dbDevices)
                {
                    d.EnListaBlancaModem = snapshot.ListaBlancaMacs.Contains(d.DireccionMac);
                    if (d.PendienteSincronizar && ((d.EsQuitado && !d.EnListaBlancaModem) || (!d.EsQuitado && d.EnListaBlancaModem)))
                        d.PendienteSincronizar = false;
                }
                await db.SaveChangesAsync();
            }

            DispositivosConectados.Clear();
            int desconocidos = 0;

            foreach (var live in snapshot.DispositivosConectados)
            {
                var inDb = byMac.TryGetValue(live.DireccionMac, out var reg);
                var inWhitelist = snapshot.ListaBlancaMacs.Contains(live.DireccionMac);

                string estado;
                string color;
                if (inDb && reg!.EsQuitado)
                {
                    estado = inWhitelist ? "Quitado (Aún en Módem)" : "Quitado";
                    color = "#DC2626";
                }
                else if (inDb && inWhitelist)
                {
                    estado = "En Lista Blanca";
                    color = "#16A34A";
                }
                else if (inDb && !inWhitelist)
                {
                    estado = "Registrado (Sin Lista Blanca)";
                    color = "#D97706";
                }
                else if (inWhitelist)
                {
                    estado = "En Módem (No Registrado)";
                    color = "#2563EB";
                    desconocidos++;
                }
                else
                {
                    estado = "Desconocido / No Autorizado";
                    color = "#DC2626";
                    desconocidos++;
                }

                DispositivosConectados.Add(new DashboardDeviceRow
                {
                    DispositivoId = reg?.Id,
                    Nombre = inDb ? reg!.Nombre : (string.IsNullOrWhiteSpace(live.HostName) ? "Desconocido" : $"{live.HostName} (Nuevo)"),
                    DireccionMac = live.DireccionMac,
                    IpAddress = live.IpAddress,
                    Interfaz = live.Interfaz,
                    Foto = reg?.Foto,
                    EstaRegistrado = inDb,
                    EsQuitado = reg?.EsQuitado ?? false,
                    EnListaBlancaModem = inWhitelist,
                    EstadoTexto = estado,
                    EstadoColor = color
                });
            }

            TotalConectados = snapshot.DispositivosConectados.Count;
            TotalEnListaBlanca = snapshot.ConectadoAlModem
                ? snapshot.ListaBlancaMacs.Count
                : dbDevices.Count(d => !d.EsQuitado && d.EnListaBlancaModem);
            TotalDesconocidos = desconocidos;
            TotalQuitados = dbDevices.Count(d => d.EsQuitado);
        }
        finally
        {
            EstaCargando = false;
        }
    }

    [RelayCommand]
    private async Task AutorizarRowAsync(DashboardDeviceRow? row)
    {
        if (row == null || _session.ModemActivo == null || _session.UsuarioActual == null)
            return;

        if (!row.EstaRegistrado)
        {
            var suggestedName = row.Nombre.Replace(" (Nuevo)", string.Empty);
            if (suggestedName == "Desconocido") suggestedName = string.Empty;
            SolicitarRegistroRapido?.Invoke(suggestedName, row.DireccionMac);
            return;
        }

        EstaCargando = true;
        try
        {
            var res = await _modemService.AddToWhitelistAsync(_session.ModemActivo, row.DireccionMac);
            await using var db = await _dbFactory.CreateDbContextAsync();
            var entity = await db.Dispositivos
                .FirstOrDefaultAsync(d => d.Id == row.DispositivoId && d.Modem.UsuarioId == _session.UsuarioActual.Id);
            if (entity != null)
            {
                entity.EsQuitado = false;
                entity.EnListaBlancaModem = res.Exito;
                entity.PendienteSincronizar = !res.Exito;
                entity.FechaModificacion = DateTime.UtcNow;
                await db.SaveChangesAsync();
            }

            MensajeAccion = res.Mensaje;
            await SincronizarAsync();
        }
        finally
        {
            EstaCargando = false;
        }
    }

    [RelayCommand]
    private async Task QuitarRowAsync(DashboardDeviceRow? row)
    {
        if (row == null || _session.ModemActivo == null || _session.UsuarioActual == null)
            return;

        EstaCargando = true;
        try
        {
            var res = await _modemService.RemoveFromWhitelistAsync(_session.ModemActivo, row.DireccionMac);
            if (row.DispositivoId.HasValue)
            {
                await using var db = await _dbFactory.CreateDbContextAsync();
                var entity = await db.Dispositivos
                    .FirstOrDefaultAsync(d => d.Id == row.DispositivoId && d.Modem.UsuarioId == _session.UsuarioActual.Id);
                if (entity != null)
                {
                    entity.EsQuitado = true;
                    entity.EnListaBlancaModem = !res.Exito && entity.EnListaBlancaModem;
                    entity.PendienteSincronizar = !res.Exito;
                    entity.FechaModificacion = DateTime.UtcNow;
                    await db.SaveChangesAsync();
                }
            }

            MensajeAccion = res.Exito
                ? $"Dispositivo {row.Nombre} desactivado en el módem y marcado como quitado."
                : $"Marcado como quitado en la app. Módem: {res.Mensaje}";

            await SincronizarAsync();
        }
        finally
        {
            EstaCargando = false;
        }
    }
}
