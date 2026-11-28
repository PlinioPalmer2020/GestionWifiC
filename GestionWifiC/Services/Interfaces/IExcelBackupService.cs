namespace GestionWifiC.Services.Interfaces;

public record ExcelImportSummary(
    bool Exito,
    string Mensaje,
    int ModemsCreados,
    int ModemsActualizados,
    int DispositivosCreados,
    int DispositivosActualizados,
    int Omitidos);

public interface IExcelBackupService
{
    Task ExportUserBackupAsync(int usuarioId, string filePath, bool incluirPasswords);
    Task<ExcelImportSummary> ImportUserBackupAsync(int usuarioId, string filePath);
}
