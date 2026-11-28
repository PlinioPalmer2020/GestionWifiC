namespace GestionWifiC.Services.Interfaces;

public record TxtImportSummary(
    bool Exito,
    string Mensaje,
    int DispositivosCreados,
    int DispositivosActualizados,
    int LineasOmitidas,
    string? WifiNombreDetectado,
    string? WifiPasswordDetectada);

public interface ITxtImportService
{
    Task<TxtImportSummary> ImportFromTxtAsync(int usuarioId, int modemId, string filePath, bool actualizarDatosWifiSiExisten);
}
