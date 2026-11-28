using System.Collections.Concurrent;
using GestionWifiC.Data;
using GestionWifiC.Helpers;
using GestionWifiC.Models;
using Microsoft.EntityFrameworkCore;

namespace GestionWifiC.Services;

/// <summary>
/// Offline simulator for Huawei HG8245H5 so the app can be tested without being on the colmado Wi-Fi.
/// </summary>
public class MockModemService
{
    private readonly IDbContextFactory<AppDbContext> _dbFactory;
    private readonly ConcurrentDictionary<int, HashSet<string>> _whitelistsByModem = new();

    public MockModemService(IDbContextFactory<AppDbContext> dbFactory)
    {
        _dbFactory = dbFactory;
    }

    public async Task<ModemSyncSnapshot> SyncModemAsync(Modem modem, CancellationToken cancellationToken = default)
    {
        await Task.Delay(250, cancellationToken);

        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);
        var dbDevices = await db.Dispositivos
            .Where(d => d.ModemId == modem.Id)
            .OrderBy(d => d.Nombre)
            .ToListAsync(cancellationToken);

        var whitelist = _whitelistsByModem.GetOrAdd(modem.Id, _ =>
            dbDevices
                .Where(d => !d.EsQuitado)
                .Select(d => d.DireccionMac)
                .ToHashSet(StringComparer.OrdinalIgnoreCase));

        var connected = new List<ModemConnectedDevice>();
        int hostOctet = 10;

        foreach (var d in dbDevices.Where(x => !x.EsQuitado).Take(6))
        {
            connected.Add(new ModemConnectedDevice
            {
                DireccionMac = d.DireccionMac,
                IpAddress = $"10.0.0.{hostOctet++}",
                HostName = d.Nombre,
                Interfaz = "Wi-Fi 2.4G",
                EstaConectado = true
            });
        }

        // Add 2 simulated unknown/guest devices so the user can test one-click whitelist registration
        var sampleUnknowns = new[]
        {
            ("AA:BB:CC:11:22:33", "10.0.0.51", "Redmi-Note-Cliente"),
            ("DE:AD:BE:EF:44:55", "10.0.0.52", "iPhone-Visitante")
        };

        foreach (var (mac, ip, host) in sampleUnknowns)
        {
            if (connected.All(c => !c.DireccionMac.Equals(mac, StringComparison.OrdinalIgnoreCase)))
            {
                connected.Add(new ModemConnectedDevice
                {
                    DireccionMac = mac,
                    IpAddress = ip,
                    HostName = host,
                    Interfaz = "Wi-Fi 2.4G",
                    EstaConectado = true
                });
            }
        }

        return new ModemSyncSnapshot
        {
            ConectadoAlModem = true,
            ModoSimulador = true,
            Mensaje = $"[Modo Simulador] {modem.ModemModelo} ({modem.ModemIp}) — {connected.Count} conectados, {whitelist.Count} en lista blanca.",
            DispositivosConectados = connected,
            ListaBlancaMacs = new HashSet<string>(whitelist, StringComparer.OrdinalIgnoreCase)
        };
    }

    public Task<ModemOperationResult> AddToWhitelistAsync(Modem modem, string macAddress, CancellationToken cancellationToken = default)
    {
        var normalized = MacAddressHelper.Normalize(macAddress);
        if (normalized == null)
            return Task.FromResult(ModemOperationResult.Fail("Dirección MAC inválida."));

        var whitelist = _whitelistsByModem.GetOrAdd(modem.Id, _ => new HashSet<string>(StringComparer.OrdinalIgnoreCase));
        lock (whitelist)
        {
            whitelist.Add(normalized);
        }

        return Task.FromResult(ModemOperationResult.Ok($"[Simulador] MAC {normalized} agregada a la lista blanca de {modem.NombreAlias}."));
    }

    public Task<ModemOperationResult> RemoveFromWhitelistAsync(Modem modem, string macAddress, CancellationToken cancellationToken = default)
    {
        var normalized = MacAddressHelper.Normalize(macAddress);
        if (normalized == null)
            return Task.FromResult(ModemOperationResult.Fail("Dirección MAC inválida."));

        var whitelist = _whitelistsByModem.GetOrAdd(modem.Id, _ => new HashSet<string>(StringComparer.OrdinalIgnoreCase));
        lock (whitelist)
        {
            whitelist.Remove(normalized);
        }

        return Task.FromResult(ModemOperationResult.Ok($"[Simulador] MAC {normalized} eliminada de la lista blanca de {modem.NombreAlias}."));
    }
}
