using GestionWifiC.Models;

namespace GestionWifiC.Services.Interfaces;

public interface IModemService
{
    Task<ModemSyncSnapshot> SyncModemAsync(Modem modem, CancellationToken cancellationToken = default);
    Task<ModemOperationResult> AddToWhitelistAsync(Modem modem, string macAddress, CancellationToken cancellationToken = default);
    Task<ModemOperationResult> RemoveFromWhitelistAsync(Modem modem, string macAddress, CancellationToken cancellationToken = default);
}
