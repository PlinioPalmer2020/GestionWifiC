using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GestionWifiC.Data;
using GestionWifiC.Models;
using GestionWifiC.Services;
using GestionWifiC.Services.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace GestionWifiC.ViewModels;

public class DispositivoItemViewModel
{
    public Dispositivo Entity { get; init; } = null!;
    public int Id => Entity.Id;
    public string Nombre => Entity.Nombre;
    public string DireccionMac => Entity.DireccionMac;
    public byte[]? Foto => Entity.Foto;
    public bool EsQuitado => Entity.EsQuitado;
    public bool EnListaBlancaModem => Entity.EnListaBlancaModem;
    public bool PendienteSincronizar => Entity.PendienteSincronizar;
    public string Notas => Entity.Notas;
    public string EstadoTexto => Entity.EsQuitado ? "Quitado" : "Activo";
    public string EstadoColor => Entity.EsQuitado ? "#DC2626" : "#16A34A";
    public string ModemSyncTexto => Entity.PendienteSincronizar
        ? "Pendiente Sync"
        : (Entity.EnListaBlancaModem ? "En Lista Blanca" : "Fuera del Módem");
    public string ModemSyncColor => Entity.PendienteSincronizar
        ? "#D97706"
        : (Entity.EnListaBlancaModem ? "#2563EB" : "#64748B");
}

public partial class DispositivosViewModel : ObservableObject
{
    private readonly IDbContextFactory<AppDbContext> _dbFactory;
    private readonly IModemService _modemService;
    private readonly SessionService _session;

    private List<Dispositivo> _todos = new();

    public ObservableCollection<DispositivoItemViewModel> Dispositivos { get; } = new();

    [ObservableProperty] private string _textoBusqueda = string.Empty;
    [ObservableProperty] private string _filtroEstado = "Todos";
    [ObservableProperty] private string _mensajeEstado = string.Empty;
    [ObservableProperty] private bool _estaOcupado;

    public string[] OpcionesFiltro { get; } = { "Todos", "Activos", "Quitados", "Pendientes Sync" };

    public DispositivosViewModel(IDbContextFactory<AppDbContext> dbFactory, IModemService modemService, SessionService session)
    {
        _dbFactory = dbFactory;
        _modemService = modemService;
        _session = session;
    }

    partial void OnTextoBusquedaChanged(string value) => AplicarFiltro();
    partial void OnFiltroEstadoChanged(string value) => AplicarFiltro();

    [RelayCommand]
    public async Task CargarAsync()
    {
        var modem = _session.ModemActivo;
        var user = _session.UsuarioActual;
        if (modem == null || user == null)
        {
            _todos.Clear();
            Dispositivos.Clear();
            return;
        }

        await using var db = await _dbFactory.CreateDbContextAsync();
        _todos = await db.Dispositivos
            .Where(d => d.ModemId == modem.Id && d.Modem.UsuarioId == user.Id)
            .OrderBy(d => d.EsQuitado)
            .ThenBy(d => d.Nombre)
            .ToListAsync();

        AplicarFiltro();
    }

    private void AplicarFiltro()
    {
        IEnumerable<Dispositivo> query = _todos;

        if (!string.IsNullOrWhiteSpace(TextoBusqueda))
        {
            var term = TextoBusqueda.Trim();
            query = query.Where(d =>
                d.Nombre.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                d.DireccionMac.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                d.Notas.Contains(term, StringComparison.OrdinalIgnoreCase));
        }

        query = FiltroEstado switch
        {
            "Activos" => query.Where(d => !d.EsQuitado),
            "Quitados" => query.Where(d => d.EsQuitado),
            "Pendientes Sync" => query.Where(d => d.PendienteSincronizar),
            _ => query
        };

        Dispositivos.Clear();
        foreach (var item in query)
            Dispositivos.Add(new DispositivoItemViewModel { Entity = item });
    }

    [RelayCommand]
    private async Task AlternarEstadoAsync(DispositivoItemViewModel? item)
    {
        if (item == null || _session.ModemActivo == null || _session.UsuarioActual == null)
            return;

        EstaOcupado = true;
        try
        {
            bool quitar = !item.EsQuitado;
            var modemRes = quitar
                ? await _modemService.RemoveFromWhitelistAsync(_session.ModemActivo, item.DireccionMac)
                : await _modemService.AddToWhitelistAsync(_session.ModemActivo, item.DireccionMac);

            await using var db = await _dbFactory.CreateDbContextAsync();
            var entity = await db.Dispositivos
                .FirstOrDefaultAsync(d => d.Id == item.Id && d.Modem.UsuarioId == _session.UsuarioActual.Id);

            if (entity != null)
            {
                entity.EsQuitado = quitar;
                entity.EnListaBlancaModem = quitar ? !modemRes.Exito && entity.EnListaBlancaModem : modemRes.Exito;
                entity.PendienteSincronizar = !modemRes.Exito;
                entity.FechaModificacion = DateTime.UtcNow;
                await db.SaveChangesAsync();
            }

            MensajeEstado = modemRes.Exito
                ? (quitar ? $"'{item.Nombre}' quitado del módem y de la app." : $"'{item.Nombre}' reactivado en el módem y en la app.")
                : $"Actualizado en la app (pendiente sincronizar con módem): {modemRes.Mensaje}";

            await CargarAsync();
        }
        finally
        {
            EstaOcupado = false;
        }
    }

    [RelayCommand]
    private async Task EliminarDefinitivoAsync(DispositivoItemViewModel? item)
    {
        if (item == null || _session.ModemActivo == null || _session.UsuarioActual == null)
            return;

        EstaOcupado = true;
        try
        {
            await _modemService.RemoveFromWhitelistAsync(_session.ModemActivo, item.DireccionMac);

            await using var db = await _dbFactory.CreateDbContextAsync();
            var entity = await db.Dispositivos
                .FirstOrDefaultAsync(d => d.Id == item.Id && d.Modem.UsuarioId == _session.UsuarioActual.Id);

            if (entity != null)
            {
                db.Dispositivos.Remove(entity);
                await db.SaveChangesAsync();
            }

            MensajeEstado = $"Dispositivo '{item.Nombre}' eliminado definitivamente.";
            await CargarAsync();
        }
        finally
        {
            EstaOcupado = false;
        }
    }
}
