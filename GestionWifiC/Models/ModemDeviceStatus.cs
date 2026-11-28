namespace GestionWifiC.Models;

public class ModemConnectedDevice
{
    public string DireccionMac { get; set; } = string.Empty;
    public string IpAddress { get; set; } = string.Empty;
    public string HostName { get; set; } = string.Empty;
    public string Interfaz { get; set; } = "Wi-Fi";
    public bool EstaConectado { get; set; } = true;
}

public class ModemOperationResult
{
    public bool Exito { get; set; }
    public string Mensaje { get; set; } = string.Empty;

    public static ModemOperationResult Ok(string mensaje = "Operación completada.") =>
        new() { Exito = true, Mensaje = mensaje };

    public static ModemOperationResult Fail(string mensaje) =>
        new() { Exito = false, Mensaje = mensaje };
}

public class ModemSyncSnapshot
{
    public bool ConectadoAlModem { get; set; }
    public bool ModoSimulador { get; set; }
    public string Mensaje { get; set; } = string.Empty;
    public List<ModemConnectedDevice> DispositivosConectados { get; set; } = new();
    public HashSet<string> ListaBlancaMacs { get; set; } = new(StringComparer.OrdinalIgnoreCase);
}
