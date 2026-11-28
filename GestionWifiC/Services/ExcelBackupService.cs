using ClosedXML.Excel;
using GestionWifiC.Data;
using GestionWifiC.Helpers;
using GestionWifiC.Models;
using GestionWifiC.Services.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace GestionWifiC.Services;

public class ExcelBackupService : IExcelBackupService
{
    private readonly IDbContextFactory<AppDbContext> _dbFactory;
    private readonly IEncryptionService _encryption;

    public ExcelBackupService(IDbContextFactory<AppDbContext> dbFactory, IEncryptionService encryption)
    {
        _dbFactory = dbFactory;
        _encryption = encryption;
    }

    public async Task ExportUserBackupAsync(int usuarioId, string filePath, bool incluirPasswords)
    {
        await using var db = await _dbFactory.CreateDbContextAsync();
        var user = await db.Usuarios
            .Include(u => u.Modems)
                .ThenInclude(m => m.Dispositivos)
            .FirstOrDefaultAsync(u => u.Id == usuarioId)
            ?? throw new InvalidOperationException("Usuario no encontrado.");

        using var wb = new XLWorkbook();

        // Sheet 1: Usuario
        var wsUser = wb.Worksheets.Add("Usuario");
        wsUser.Cell(1, 1).Value = "NombreUsuario";
        wsUser.Cell(1, 2).Value = "NombreNegocio";
        wsUser.Cell(1, 3).Value = "FechaExportacion";
        wsUser.Row(1).Style.Font.Bold = true;

        wsUser.Cell(2, 1).Value = user.NombreUsuario;
        wsUser.Cell(2, 2).Value = user.NombreNegocio;
        wsUser.Cell(2, 3).Value = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
        wsUser.Columns().AdjustToContents();

        // Sheet 2: Modems
        var wsModems = wb.Worksheets.Add("Modems");
        var modemHeaders = new[] { "NombreAlias", "WifiNombreRed", "WifiPassword", "ModemIp", "ModemModelo", "ModemUsuario", "ModemPassword", "EsPredeterminado" };
        for (int i = 0; i < modemHeaders.Length; i++)
            wsModems.Cell(1, i + 1).Value = modemHeaders[i];
        wsModems.Row(1).Style.Font.Bold = true;

        int row = 2;
        foreach (var m in user.Modems.OrderBy(x => x.Id))
        {
            wsModems.Cell(row, 1).Value = m.NombreAlias;
            wsModems.Cell(row, 2).Value = m.WifiNombreRed;
            wsModems.Cell(row, 3).Value = incluirPasswords ? _encryption.Decrypt(m.WifiPasswordCifrada) : string.Empty;
            wsModems.Cell(row, 4).Value = m.ModemIp;
            wsModems.Cell(row, 5).Value = m.ModemModelo;
            wsModems.Cell(row, 6).Value = m.ModemUsuario;
            wsModems.Cell(row, 7).Value = incluirPasswords ? _encryption.Decrypt(m.ModemPasswordCifrada) : string.Empty;
            wsModems.Cell(row, 8).Value = m.EsPredeterminado ? "SI" : "NO";
            row++;
        }
        wsModems.Columns().AdjustToContents();

        // Sheet 3: Dispositivos
        var wsDev = wb.Worksheets.Add("Dispositivos");
        var devHeaders = new[] { "ModemAlias", "Nombre", "DireccionMac", "Estado", "EnListaBlancaModem", "Notas", "FechaRegistro", "FotoNombre", "FotoBase64" };
        for (int i = 0; i < devHeaders.Length; i++)
            wsDev.Cell(1, i + 1).Value = devHeaders[i];
        wsDev.Row(1).Style.Font.Bold = true;

        row = 2;
        foreach (var m in user.Modems.OrderBy(x => x.Id))
        {
            foreach (var d in m.Dispositivos.OrderBy(x => x.Nombre))
            {
                wsDev.Cell(row, 1).Value = m.NombreAlias;
                wsDev.Cell(row, 2).Value = d.Nombre;
                wsDev.Cell(row, 3).Value = d.DireccionMac;
                wsDev.Cell(row, 4).Value = d.EsQuitado ? "Quitado" : "Activo";
                wsDev.Cell(row, 5).Value = d.EnListaBlancaModem ? "SI" : "NO";
                wsDev.Cell(row, 6).Value = d.Notas;
                wsDev.Cell(row, 7).Value = d.FechaRegistro.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss");
                wsDev.Cell(row, 8).Value = d.FotoNombre ?? string.Empty;
                wsDev.Cell(row, 9).Value = d.Foto != null && d.Foto.Length > 0 ? Convert.ToBase64String(d.Foto) : string.Empty;
                row++;
            }
        }
        wsDev.Columns(1, 8).AdjustToContents();

        wb.SaveAs(filePath);
    }

    public async Task<ExcelImportSummary> ImportUserBackupAsync(int usuarioId, string filePath)
    {
        try
        {
            using var wb = new XLWorkbook(filePath);
            await using var db = await _dbFactory.CreateDbContextAsync();

            var user = await db.Usuarios
                .Include(u => u.Modems)
                    .ThenInclude(m => m.Dispositivos)
                .FirstOrDefaultAsync(u => u.Id == usuarioId);

            if (user == null)
                return new ExcelImportSummary(false, "Usuario no encontrado.", 0, 0, 0, 0, 0);

            int modemsCreados = 0, modemsActualizados = 0, dispCreados = 0, dispActualizados = 0, omitidos = 0;

            // Optional: Update business name if present in Usuario sheet
            if (wb.Worksheets.TryGetWorksheet("Usuario", out var wsUser))
            {
                var negocio = wsUser.Cell(2, 2).GetString().Trim();
                if (!string.IsNullOrWhiteSpace(negocio))
                    user.NombreNegocio = negocio;
            }

            var modemsByAlias = user.Modems.ToDictionary(m => m.NombreAlias, StringComparer.OrdinalIgnoreCase);

            // Import Modems
            if (wb.Worksheets.TryGetWorksheet("Modems", out var wsModems))
            {
                var lastRow = wsModems.LastRowUsed()?.RowNumber() ?? 1;
                for (int r = 2; r <= lastRow; r++)
                {
                    var alias = wsModems.Cell(r, 1).GetString().Trim();
                    if (string.IsNullOrWhiteSpace(alias))
                        continue;

                    var wifiSsid = wsModems.Cell(r, 2).GetString().Trim();
                    var wifiPass = wsModems.Cell(r, 3).GetString();
                    var modemIp = wsModems.Cell(r, 4).GetString().Trim();
                    var modemModelo = wsModems.Cell(r, 5).GetString().Trim();
                    var modemUser = wsModems.Cell(r, 6).GetString().Trim();
                    var modemPass = wsModems.Cell(r, 7).GetString();
                    var esPred = wsModems.Cell(r, 8).GetString().Trim().Equals("SI", StringComparison.OrdinalIgnoreCase);

                    if (modemsByAlias.TryGetValue(alias, out var existing))
                    {
                        existing.WifiNombreRed = wifiSsid;
                        if (!string.IsNullOrEmpty(wifiPass))
                            existing.WifiPasswordCifrada = _encryption.Encrypt(wifiPass);
                        if (!string.IsNullOrWhiteSpace(modemIp))
                            existing.ModemIp = modemIp;
                        if (!string.IsNullOrWhiteSpace(modemModelo))
                            existing.ModemModelo = modemModelo;
                        if (!string.IsNullOrWhiteSpace(modemUser))
                            existing.ModemUsuario = modemUser;
                        if (!string.IsNullOrEmpty(modemPass))
                            existing.ModemPasswordCifrada = _encryption.Encrypt(modemPass);
                        modemsActualizados++;
                    }
                    else
                    {
                        var nuevo = new Modem
                        {
                            UsuarioId = usuarioId,
                            NombreAlias = alias,
                            WifiNombreRed = wifiSsid,
                            WifiPasswordCifrada = string.IsNullOrEmpty(wifiPass) ? string.Empty : _encryption.Encrypt(wifiPass),
                            ModemIp = string.IsNullOrWhiteSpace(modemIp) ? "10.0.0.1" : modemIp,
                            ModemModelo = string.IsNullOrWhiteSpace(modemModelo) ? "HG8245H5" : modemModelo,
                            ModemUsuario = string.IsNullOrWhiteSpace(modemUser) ? "root" : modemUser,
                            ModemPasswordCifrada = string.IsNullOrEmpty(modemPass) ? string.Empty : _encryption.Encrypt(modemPass),
                            EsPredeterminado = esPred && user.Modems.Count == 0,
                            FechaCreacion = DateTime.UtcNow
                        };
                        user.Modems.Add(nuevo);
                        modemsByAlias[alias] = nuevo;
                        modemsCreados++;
                    }
                }
            }

            await db.SaveChangesAsync();

            // Import Dispositivos
            if (wb.Worksheets.TryGetWorksheet("Dispositivos", out var wsDev))
            {
                var defaultModem = user.Modems.OrderByDescending(m => m.EsPredeterminado).FirstOrDefault();
                var lastRow = wsDev.LastRowUsed()?.RowNumber() ?? 1;

                for (int r = 2; r <= lastRow; r++)
                {
                    var modemAlias = wsDev.Cell(r, 1).GetString().Trim();
                    var nombre = wsDev.Cell(r, 2).GetString().Trim();
                    var rawMac = wsDev.Cell(r, 3).GetString().Trim();
                    var estado = wsDev.Cell(r, 4).GetString().Trim();
                    var enLista = wsDev.Cell(r, 5).GetString().Trim().Equals("SI", StringComparison.OrdinalIgnoreCase);
                    var notas = wsDev.Cell(r, 6).GetString().Trim();
                    var fotoNombre = wsDev.Cell(r, 8).GetString().Trim();
                    var fotoBase64 = wsDev.Cell(r, 9).GetString().Trim();

                    var mac = MacAddressHelper.Normalize(rawMac);
                    if (mac == null)
                    {
                        omitidos++;
                        continue;
                    }

                    Modem? targetModem = null;
                    if (!string.IsNullOrWhiteSpace(modemAlias) && modemsByAlias.TryGetValue(modemAlias, out var found))
                        targetModem = found;
                    else
                        targetModem = defaultModem;

                    if (targetModem == null)
                    {
                        omitidos++;
                        continue;
                    }

                    byte[]? fotoBytes = null;
                    if (!string.IsNullOrWhiteSpace(fotoBase64))
                    {
                        try { fotoBytes = Convert.FromBase64String(fotoBase64); } catch { fotoBytes = null; }
                    }

                    var esQuitado = estado.Equals("Quitado", StringComparison.OrdinalIgnoreCase);
                    var existing = targetModem.Dispositivos.FirstOrDefault(d => d.DireccionMac.Equals(mac, StringComparison.OrdinalIgnoreCase));

                    if (existing != null)
                    {
                        if (!string.IsNullOrWhiteSpace(nombre))
                            existing.Nombre = nombre;
                        existing.EsQuitado = esQuitado;
                        existing.EnListaBlancaModem = enLista;
                        existing.Notas = notas;
                        if (fotoBytes != null)
                        {
                            existing.Foto = fotoBytes;
                            existing.FotoNombre = string.IsNullOrWhiteSpace(fotoNombre) ? "foto.jpg" : fotoNombre;
                        }
                        existing.FechaModificacion = DateTime.UtcNow;
                        dispActualizados++;
                    }
                    else
                    {
                        targetModem.Dispositivos.Add(new Dispositivo
                        {
                            ModemId = targetModem.Id,
                            Nombre = string.IsNullOrWhiteSpace(nombre) ? $"Dispositivo {mac[^5..]}" : nombre,
                            DireccionMac = mac,
                            EsQuitado = esQuitado,
                            EnListaBlancaModem = enLista,
                            Notas = notas,
                            Foto = fotoBytes,
                            FotoNombre = fotoBytes != null ? (string.IsNullOrWhiteSpace(fotoNombre) ? "foto.jpg" : fotoNombre) : null,
                            FechaRegistro = DateTime.UtcNow,
                            FechaModificacion = DateTime.UtcNow
                        });
                        dispCreados++;
                    }
                }
            }

            await db.SaveChangesAsync();

            return new ExcelImportSummary(
                true,
                $"Importación completada: {modemsCreados} módems nuevos, {modemsActualizados} actualizados; {dispCreados} dispositivos nuevos, {dispActualizados} actualizados, {omitidos} omitidos.",
                modemsCreados,
                modemsActualizados,
                dispCreados,
                dispActualizados,
                omitidos);
        }
        catch (Exception ex)
        {
            return new ExcelImportSummary(false, $"Error al importar Excel: {ex.Message}", 0, 0, 0, 0, 0);
        }
    }
}
