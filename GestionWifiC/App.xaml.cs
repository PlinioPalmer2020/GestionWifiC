using System.IO;
using System.Windows;
using GestionWifiC.Data;
using GestionWifiC.Services;
using GestionWifiC.Services.Interfaces;
using GestionWifiC.ViewModels;
using GestionWifiC.Views;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace GestionWifiC;

public partial class App : Application
{
    public static IServiceProvider Services { get; private set; } = null!;

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        var appDataDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "GestionWifiC");
        Directory.CreateDirectory(appDataDir);
        var dbPath = Path.Combine(appDataDir, "gestionwific.db");

        var services = new ServiceCollection();

        services.AddDbContextFactory<AppDbContext>(options =>
            options.UseSqlite($"Data Source={dbPath}"));

        services.AddSingleton<IEncryptionService, DpapiEncryptionService>();
        services.AddSingleton<SessionService>();
        services.AddSingleton<IAuthService, AuthService>();
        services.AddSingleton<Hg8245h5ModemService>();
        services.AddSingleton<MockModemService>();
        services.AddSingleton<IModemService, ModemServiceRouter>();
        services.AddSingleton<IExcelBackupService, ExcelBackupService>();
        services.AddSingleton<ITxtImportService, TxtImportService>();

        services.AddTransient<DashboardViewModel>();
        services.AddTransient<DispositivosViewModel>();
        services.AddTransient<ModemsViewModel>();
        services.AddTransient<BackupViewModel>();
        services.AddTransient<UsuarioConfigViewModel>();

        services.AddTransient<LoginWindow>();
        services.AddTransient<RegistroUsuarioWindow>();
        services.AddTransient<MainWindow>();

        Services = services.BuildServiceProvider();

        try
        {
            var auth = Services.GetRequiredService<IAuthService>();
            await auth.EnsureDatabaseAndSeedAsync();
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Error al inicializar la base de datos SQLite:\n{ex.Message}", "Error crítico", MessageBoxButton.OK, MessageBoxImage.Error);
            Shutdown();
            return;
        }

        ShowLoginFlow();
    }

    public void ShowLoginFlow()
    {
        var login = Services.GetRequiredService<LoginWindow>();
        var result = login.ShowDialog();
        if (result == true)
        {
            var main = Services.GetRequiredService<MainWindow>();
            MainWindow = main;
            main.Closed += (_, _) =>
            {
                if (Services.GetRequiredService<SessionService>().UsuarioActual == null)
                {
                    ShowLoginFlow();
                }
                else
                {
                    Shutdown();
                }
            };
            main.Show();
        }
        else
        {
            Shutdown();
        }
    }
}
