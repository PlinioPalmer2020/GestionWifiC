using GestionWifiC.Models;
using GestionWifiC.Services.Interfaces;

namespace GestionWifiC.Services;

public class ModemServiceRouter : IModemService
{
    private readonly SessionService _session;
    private readonly Hg8245h5ModemService _realModem;
    private readonly MockModemService _mockModem;

    public ModemServiceRouter(SessionService session, Hg8245h5ModemService realModem, MockModemService mockModem)
    {
        _session = session;
        _realModem = realModem;
        _mockModem = mockModem;
    }

    public Task<ModemSyncSnapshot> SyncModemAsync(Modem modem, CancellationToken cancellationToken = default) =>
        _session.UsarModoSimulador
            ? _mockModem.SyncModemAsync(modem, cancellationToken)
            : _realModem.SyncModemAsync(modem, cancellationToken);

    public Task<ModemOperationResult> AddToWhitelistAsync(Modem modem, string macAddress, CancellationToken cancellationToken = default) =>
        _session.UsarModoSimulador
            ? _mockModem.AddToWhitelistAsync(modem, macAddress, cancellationToken)
            : _realModem.AddToWhitelistAsync(modem, macAddress, cancellationToken);

    public Task<ModemOperationResult> RemoveFromWhitelistAsync(Modem modem, string macAddress, CancellationToken cancellationToken = default) =>
        _session.UsarModoSimulador
            ? _mockModem.RemoveFromWhitelistAsync(modem, macAddress, cancellationToken)
            : _realModem.RemoveFromWhitelistAsync(modem, macAddress, cancellationToken);
}
