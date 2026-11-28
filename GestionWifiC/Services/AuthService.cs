using System.Security.Cryptography;
using GestionWifiC.Data;
using GestionWifiC.Models;
using GestionWifiC.Services.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace GestionWifiC.Services;

public class AuthService : IAuthService
{
    private const int SaltSize = 16;
    private const int HashSize = 32;
    private const int Iterations = 100_000;

    private readonly IDbContextFactory<AppDbContext> _dbFactory;
    private readonly IEncryptionService _encryption;

    public AuthService(IDbContextFactory<AppDbContext> dbFactory, IEncryptionService encryption)
    {
        _dbFactory = dbFactory;
        _encryption = encryption;
    }

    public async Task EnsureDatabaseAndSeedAsync()
    {
        await using var db = await _dbFactory.CreateDbContextAsync();
        await db.Database.EnsureCreatedAsync();

        var hasAdmin = await db.Usuarios.AnyAsync(u => u.NombreUsuario == "admin");
        if (!hasAdmin)
        {
            var admin = new Usuario
            {
                NombreUsuario = "admin",
                PasswordHash = HashPassword("colmado"),
                EsAdmin = true,
                NombreNegocio = "Colmado Principal",
                FechaCreacion = DateTime.UtcNow,
                Modems = new List<Modem>
                {
                    new()
                    {
                        NombreAlias = "Módem Principal Claro",
                        WifiNombreRed = "ColmadoWiFi",
                        WifiPasswordCifrada = string.Empty,
                        ModemIp = "10.0.0.1",
                        ModemModelo = "HG8245H5",
                        ModemUsuario = "root",
                        ModemPasswordCifrada = _encryption.Encrypt("admin"),
                        EsPredeterminado = true,
                        FechaCreacion = DateTime.UtcNow
                    }
                }
            };

            db.Usuarios.Add(admin);
            await db.SaveChangesAsync();
        }
    }

    public async Task<Usuario?> LoginAsync(string nombreUsuario, string password)
    {
        if (string.IsNullOrWhiteSpace(nombreUsuario) || string.IsNullOrEmpty(password))
            return null;

        var normalized = nombreUsuario.Trim().ToLowerInvariant();
        await using var db = await _dbFactory.CreateDbContextAsync();

        var user = await db.Usuarios
            .Include(u => u.Modems.OrderByDescending(m => m.EsPredeterminado).ThenBy(m => m.Id))
            .FirstOrDefaultAsync(u => u.NombreUsuario.ToLower() == normalized);

        if (user == null)
            return null;

        return VerifyPassword(password, user.PasswordHash) ? user : null;
    }

    public async Task<(bool Exito, string Mensaje, Usuario? Usuario)> RegisterAsync(RegisterUserRequest request)
    {
        var username = request.NombreUsuario?.Trim() ?? string.Empty;
        if (username.Length < 3)
            return (false, "El nombre de usuario debe tener al menos 3 caracteres.", null);

        if (string.IsNullOrWhiteSpace(request.Password) || request.Password.Length < 4)
            return (false, "La contraseña debe tener al menos 4 caracteres.", null);

        await using var db = await _dbFactory.CreateDbContextAsync();
        var exists = await db.Usuarios.AnyAsync(u => u.NombreUsuario.ToLower() == username.ToLower());
        if (exists)
            return (false, $"El usuario '{username}' ya existe.", null);

        var modemIp = string.IsNullOrWhiteSpace(request.ModemIp) ? "10.0.0.1" : request.ModemIp.Trim();
        var modemModelo = string.IsNullOrWhiteSpace(request.ModemModelo) ? "HG8245H5" : request.ModemModelo.Trim();
        var modemAlias = string.IsNullOrWhiteSpace(request.ModemAlias) ? "Módem Principal" : request.ModemAlias.Trim();

        var usuario = new Usuario
        {
            NombreUsuario = username,
            PasswordHash = HashPassword(request.Password),
            EsAdmin = false,
            NombreNegocio = request.NombreNegocio?.Trim() ?? string.Empty,
            FechaCreacion = DateTime.UtcNow,
            Modems = new List<Modem>
            {
                new()
                {
                    NombreAlias = modemAlias,
                    WifiNombreRed = request.WifiNombreRed?.Trim() ?? string.Empty,
                    WifiPasswordCifrada = _encryption.Encrypt(request.WifiPassword ?? string.Empty),
                    ModemIp = modemIp,
                    ModemModelo = modemModelo,
                    ModemUsuario = string.IsNullOrWhiteSpace(request.ModemUsuario) ? "root" : request.ModemUsuario.Trim(),
                    ModemPasswordCifrada = _encryption.Encrypt(request.ModemPassword ?? string.Empty),
                    EsPredeterminado = true,
                    FechaCreacion = DateTime.UtcNow
                }
            }
        };

        db.Usuarios.Add(usuario);
        await db.SaveChangesAsync();

        return (true, "Usuario creado correctamente.", usuario);
    }

    public async Task<(bool Exito, string Mensaje)> UpdatePasswordAsync(int usuarioId, string currentPassword, string newPassword)
    {
        if (string.IsNullOrWhiteSpace(newPassword) || newPassword.Length < 4)
            return (false, "La nueva contraseña debe tener al menos 4 caracteres.");

        await using var db = await _dbFactory.CreateDbContextAsync();
        var user = await db.Usuarios.FirstOrDefaultAsync(u => u.Id == usuarioId);
        if (user == null)
            return (false, "Usuario no encontrado.");

        if (!VerifyPassword(currentPassword, user.PasswordHash))
            return (false, "La contraseña actual es incorrecta.");

        user.PasswordHash = HashPassword(newPassword);
        await db.SaveChangesAsync();
        return (true, "Contraseña actualizada correctamente.");
    }

    public async Task<(bool Exito, string Mensaje)> UpdateProfileAsync(int usuarioId, string nombreNegocio)
    {
        await using var db = await _dbFactory.CreateDbContextAsync();
        var user = await db.Usuarios.FirstOrDefaultAsync(u => u.Id == usuarioId);
        if (user == null)
            return (false, "Usuario no encontrado.");

        user.NombreNegocio = nombreNegocio?.Trim() ?? string.Empty;
        await db.SaveChangesAsync();
        return (true, "Perfil actualizado correctamente.");
    }

    private static string HashPassword(string password)
    {
        var salt = RandomNumberGenerator.GetBytes(SaltSize);
        var hash = Rfc2898DeriveBytes.Pbkdf2(password, salt, Iterations, HashAlgorithmName.SHA256, HashSize);
        return $"{Iterations}.{Convert.ToBase64String(salt)}.{Convert.ToBase64String(hash)}";
    }

    private static bool VerifyPassword(string password, string storedHash)
    {
        var parts = storedHash.Split('.');
        if (parts.Length != 3 || !int.TryParse(parts[0], out var iterations))
            return false;

        try
        {
            var salt = Convert.FromBase64String(parts[1]);
            var expectedHash = Convert.FromBase64String(parts[2]);
            var actualHash = Rfc2898DeriveBytes.Pbkdf2(password, salt, iterations, HashAlgorithmName.SHA256, expectedHash.Length);
            return CryptographicOperations.FixedTimeEquals(actualHash, expectedHash);
        }
        catch
        {
            return false;
        }
    }
}
