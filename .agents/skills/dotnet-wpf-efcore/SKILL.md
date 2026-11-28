---
name: dotnet-wpf-efcore
description: Conventions and best practices for building WPF (.NET 10) desktop applications with Entity Framework Core, SQLite, MVVM (CommunityToolkit.Mvvm), Windows DPAPI encryption, and ClosedXML.
---

# .NET 10 + WPF + Entity Framework Core (SQLite) Skill

## Architecture & Patterns
- **MVVM:** Use `CommunityToolkit.Mvvm` (`ObservableObject`, `[ObservableProperty]`, `[RelayCommand]`). Keep code-behind (`*.xaml.cs`) minimal (window lifecycle, `PasswordBox` binding bridge, and dialogs only).
- **Dependency Injection:** Configure `ServiceCollection` in `App.xaml.cs` and resolve windows/ViewModels via DI.
- **Database Access:** Use `IDbContextFactory<AppDbContext>` (or scoped `AppDbContext` per operation) with `Microsoft.EntityFrameworkCore.Sqlite` so background/async operations never collide on a single `DbContext` instance.
- **SQLite Location:** Store the SQLite database in `%LocalAppData%\GestionWifiC\gestionwific.db` (or configurable path) and ensure the directory exists before calling `Database.EnsureCreated()` / `Database.Migrate()`.

## Data Modeling & Validation
- Always enforce relational integrity and cascade delete where appropriate:
  - `Usuario` (1) -> `Modem` (1..N)
  - `Modem` (1) -> `Dispositivo` (0..N)
- Always normalize MAC addresses to uppercase colon-separated format `AA:BB:CC:DD:EE:FF` before saving or comparing.
- Enforce a unique composite index on `(ModemId, DireccionMac)`.
- Strictly filter all queries by the authenticated `UsuarioId` to guarantee multi-user data isolation.

## Security
- Never store plaintext passwords in SQLite.
- Hash application login passwords using `Rfc2898DeriveBytes.Pbkdf2` (SHA-256, random 16-byte salt, 100,000+ iterations) with constant-time comparison (`CryptographicOperations.FixedTimeEquals`).
- Encrypt reversible secrets (Wi-Fi password, Modem password) using Windows DPAPI (`System.Security.Cryptography.ProtectedData`, `DataProtectionScope.CurrentUser`).

## WPF UI Guidelines
- Never block the UI thread; use `async`/`await` for all database, HTTP scraping, and Excel I/O operations.
- Resize/compress optional device photos (e.g., max 256x256 JPEG) before storing as `byte[]` in SQLite so the database and Excel backups stay fast and lightweight.
- Use clean, modern styling with clear status badges (Active / Whitelisted / Unknown / Removed / Pending Sync) and responsive layouts.
