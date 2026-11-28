using System.IO;
using System.Text.RegularExpressions;
using GestionWifiC.Data;
using GestionWifiC.Helpers;
using GestionWifiC.Models;
using GestionWifiC.Services.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace GestionWifiC.Services;

public partial class TxtImportService : ITxtImportService
{
    private readonly IDbContextFactory<AppDbContext> _dbFactory;
    private readonly IEncryptionService _encryption;

    public TxtImportService(IDbContextFactory<AppDbContext> dbFactory, IEncryptionService encryption)
    {
        _dbFactory = dbFactory;
        _encryption = encryption;
    }

    public async Task<TxtImportSummary> ImportFromTxtAsync(int usuarioId, int modemId, string filePath, bool actualizarDatosWifiSiExisten)
    {
        try
        {
            await using var db = await _dbFactory.CreateDbContextAsync();
            var modem = await db.Modems
                .Include(m => m.Dispositivos)
                .FirstOrDefaultAsync(m => m.Id == modemId && m.UsuarioId == usuarioId);

            if (modem == null)
                return new TxtImportSummary(false, "Módem no encontrado para el usuario actual.", 0, 0, 0, null, null);

            var lines = await File.ReadAllLinesAsync(filePath);
            int creados = 0, actualizados = 0, omitidas = 0;
            string? wifiNombre = null;
            string? wifiPassword = null;

            for (int i = 0; i < lines.Length; i++)
            {
                var rawLine = lines[i].Trim();
                if (string.IsNullOrWhiteSpace(rawLine))
                    continue;

                // First line format like: 48575443BFFBFE9E - Silverio2525. - ColmadoGleny
                if (i == 0 && !LooseMacRegex().IsMatch(rawLine) && rawLine.Contains(" - "))
                {
                    var parts = rawLine.Split(" - ", StringSplitOptions.TrimEntries);
                    if (parts.Length >= 3)
                    {
                        wifiPassword = parts[1];
                        wifiNombre = parts[2];
                        if (actualizarDatosWifiSiExisten)
                        {
                            modem.WifiNombreRed = wifiNombre;
                            modem.WifiPasswordCifrada = _encryption.Encrypt(wifiPassword);
                        }
                    }
                    continue;
                }

                // Try to locate a MAC address (standard or slightly malformed like EC:7C:B6:3E1F:04)
                var macMatch = LooseMacRegex().Match(rawLine);
                if (!macMatch.Success)
                {
                    omitidas++;
                    continue;
                }

                var mac = MacAddressHelper.Normalize(macMatch.Value);
                if (mac == null)
                {
                    omitidas++;
                    continue;
                }

                bool esQuitado = rawLine.StartsWith("//") ||
                                 rawLine.Contains("se daño", StringComparison.OrdinalIgnoreCase) ||
                                 rawLine.Contains("se dano", StringComparison.OrdinalIgnoreCase) ||
                                 rawLine.Contains("quitado", StringComparison.OrdinalIgnoreCase);

                var beforeMac = rawLine[..macMatch.Index].Trim();
                var afterMac = rawLine[(macMatch.Index + macMatch.Length)..].Trim();

                // Clean comment markers and separators from name
                var cleanName = beforeMac
                    .TrimStart('/', '-', ' ')
                    .TrimEnd('=', '-', ' ');

                if (string.IsNullOrWhiteSpace(cleanName) || cleanName.Equals("ip mac", StringComparison.OrdinalIgnoreCase))
                    cleanName = $"Dispositivo {mac[^5..]}";

                var notas = afterMac.TrimStart('-', '=', ' ').Trim();
                if (esQuitado && string.IsNullOrWhiteSpace(notas))
                    notas = "Importado como inactivo/comentado desde TXT";

                var existing = modem.Dispositivos.FirstOrDefault(d => d.DireccionMac.Equals(mac, StringComparison.OrdinalIgnoreCase));
                if (existing != null)
                {
                    // Keep active status if any entry is active, and append info
                    if (!esQuitado)
                        existing.EsQuitado = false;
                    if (!string.IsNullOrWhiteSpace(cleanName) && !existing.Nombre.Contains(cleanName, StringComparison.OrdinalIgnoreCase))
                        existing.Nombre = $"{existing.Nombre} / {cleanName}".Length <= 120
                            ? $"{existing.Nombre} / {cleanName}"
                            : existing.Nombre;
                    if (!string.IsNullOrWhiteSpace(notas) && !existing.Notas.Contains(notas, StringComparison.OrdinalIgnoreCase))
                        existing.Notas = string.IsNullOrWhiteSpace(existing.Notas) ? notas : $"{existing.Notas}; {notas}";
                    existing.FechaModificacion = DateTime.UtcNow;
                    actualizados++;
                }
                else
                {
                    modem.Dispositivos.Add(new Dispositivo
                    {
                        ModemId = modem.Id,
                        Nombre = cleanName.Length > 120 ? cleanName[..120] : cleanName,
                        DireccionMac = mac,
                        EsQuitado = esQuitado,
                        EnListaBlancaModem = !esQuitado,
                        Notas = notas.Length > 400 ? notas[..400] : notas,
                        FechaRegistro = DateTime.UtcNow,
                        FechaModificacion = DateTime.UtcNow
                    });
                    creados++;
                }
            }

            await db.SaveChangesAsync();

            return new TxtImportSummary(
                true,
                $"TXT importado en '{modem.NombreAlias}': {creados} nuevos, {actualizados} actualizados, {omitidas} líneas omitidas.",
                creados,
                actualizados,
                omitidas,
                wifiNombre,
                wifiPassword);
        }
        catch (Exception ex)
        {
            return new TxtImportSummary(false, $"Error al importar TXT: {ex.Message}", 0, 0, 0, null, null);
        }
    }

    // Matches standard AA:BB:CC:DD:EE:FF, AA-BB-..., or missing-colon typos like EC:7C:B6:3E1F:04
    [GeneratedRegex(@"(?:[0-9A-Fa-f]{2}[:-]){4,5}[0-9A-Fa-f]{2,4}(?:[:-][0-9A-Fa-f]{2})?")]
    private static partial Regex LooseMacRegex();
}
