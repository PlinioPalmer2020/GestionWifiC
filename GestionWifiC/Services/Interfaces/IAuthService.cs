using GestionWifiC.Models;

namespace GestionWifiC.Services.Interfaces;

public record RegisterUserRequest(
    string NombreUsuario,
    string Password,
    string NombreNegocio,
    string ModemAlias,
    string WifiNombreRed,
    string WifiPassword,
    string ModemIp,
    string ModemModelo,
    string ModemUsuario,
    string ModemPassword);

public interface IAuthService
{
    Task EnsureDatabaseAndSeedAsync();
    Task<Usuario?> LoginAsync(string nombreUsuario, string password);
    Task<(bool Exito, string Mensaje, Usuario? Usuario)> RegisterAsync(RegisterUserRequest request);
    Task<(bool Exito, string Mensaje)> UpdatePasswordAsync(int usuarioId, string currentPassword, string newPassword);
    Task<(bool Exito, string Mensaje)> UpdateProfileAsync(int usuarioId, string nombreNegocio);
}
