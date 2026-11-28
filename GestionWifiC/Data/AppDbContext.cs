using GestionWifiC.Models;
using Microsoft.EntityFrameworkCore;

namespace GestionWifiC.Data;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options)
    {
    }

    public DbSet<Usuario> Usuarios => Set<Usuario>();
    public DbSet<Modem> Modems => Set<Modem>();
    public DbSet<Dispositivo> Dispositivos => Set<Dispositivo>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<Usuario>(entity =>
        {
            entity.HasKey(u => u.Id);
            entity.HasIndex(u => u.NombreUsuario).IsUnique();
            entity.Property(u => u.NombreUsuario).HasMaxLength(80).IsRequired();
            entity.Property(u => u.PasswordHash).IsRequired();
            entity.Property(u => u.NombreNegocio).HasMaxLength(120);
        });

        modelBuilder.Entity<Modem>(entity =>
        {
            entity.HasKey(m => m.Id);
            entity.Property(m => m.NombreAlias).HasMaxLength(120).IsRequired();
            entity.Property(m => m.ModemIp).HasMaxLength(60).IsRequired();
            entity.Property(m => m.ModemModelo).HasMaxLength(60);
            entity.Property(m => m.WifiNombreRed).HasMaxLength(100);
            entity.Property(m => m.ModemUsuario).HasMaxLength(80);

            entity.HasOne(m => m.Usuario)
                .WithMany(u => u.Modems)
                .HasForeignKey(m => m.UsuarioId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<Dispositivo>(entity =>
        {
            entity.HasKey(d => d.Id);
            entity.HasIndex(d => new { d.ModemId, d.DireccionMac }).IsUnique();
            entity.Property(d => d.Nombre).HasMaxLength(120).IsRequired();
            entity.Property(d => d.DireccionMac).HasMaxLength(17).IsRequired();
            entity.Property(d => d.Notas).HasMaxLength(400);

            entity.HasOne(d => d.Modem)
                .WithMany(m => m.Dispositivos)
                .HasForeignKey(d => d.ModemId)
                .OnDelete(DeleteBehavior.Cascade);
        });
    }
}
