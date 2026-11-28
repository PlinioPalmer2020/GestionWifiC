using System.IO;
using System.Windows;
using System.Windows.Controls;
using GestionWifiC.Data;
using GestionWifiC.Helpers;
using GestionWifiC.Models;
using GestionWifiC.Services;
using GestionWifiC.Services.Interfaces;
using Microsoft.EntityFrameworkCore;
using Microsoft.Win32;

namespace GestionWifiC.Views;

public partial class AgregarDispositivoWindow : Window
{
    private readonly IDbContextFactory<AppDbContext> _dbFactory;
    private readonly IModemService _modemService;
    private readonly SessionService _session;

    private readonly int? _editingId;
    private byte[]? _fotoBytes;
    private string? _fotoNombre;

    public string ResultadoMensaje { get; private set; } = string.Empty;

    public AgregarDispositivoWindow(
        IDbContextFactory<AppDbContext> dbFactory,
        IModemService modemService,
        SessionService session,
        Dispositivo? dispositivoAEditar = null,
        string? nombreSugerido = null,
        string? macSugerida = null)
    {
        InitializeComponent();
        _dbFactory = dbFactory;
        _modemService = modemService;
        _session = session;

        if (dispositivoAEditar != null)
        {
            _editingId = dispositivoAEditar.Id;
            Title = "Editar Dispositivo";
            TxtTitulo.Text = "Editar Dispositivo";
            TxtNombre.Text = dispositivoAEditar.Nombre;
            TxtMac.Text = dispositivoAEditar.DireccionMac;
            TxtNotas.Text = dispositivoAEditar.Notas;
            _fotoBytes = dispositivoAEditar.Foto;
            _fotoNombre = dispositivoAEditar.FotoNombre;
            ImgPreview.Source = ImageHelper.BytesToImage(_fotoBytes);
            TxtFotoNombre.Text = string.IsNullOrWhiteSpace(_fotoNombre) ? "Sin foto seleccionada" : _fotoNombre;
            ChkAgregarModem.IsChecked = !dispositivoAEditar.EsQuitado && !dispositivoAEditar.EnListaBlancaModem;
        }
        else
        {
            if (!string.IsNullOrWhiteSpace(nombreSugerido))
                TxtNombre.Text = nombreSugerido;
            if (!string.IsNullOrWhiteSpace(macSugerida))
                TxtMac.Text = macSugerida;
        }

        if (_session.ModemActivo != null)
            TxtSubtitulo.Text = $"Módem activo: {_session.ModemActivo.NombreAlias} ({_session.ModemActivo.ModemIp})";

        Loaded += (_, _) => TxtNombre.Focus();
    }

    private void TxtMac_TextChanged(object sender, TextChangedEventArgs e)
    {
        var norm = MacAddressHelper.Normalize(TxtMac.Text);
        if (norm != null)
        {
            TxtMacPreview.Text = $"MAC válida: {norm}";
            TxtMacPreview.Foreground = (System.Windows.Media.Brush)FindResource("SuccessBrush");
        }
        else
        {
            TxtMacPreview.Text = "Formato: AA:BB:CC:DD:EE:FF (12 dígitos hexadecimales)";
            TxtMacPreview.Foreground = (System.Windows.Media.Brush)FindResource("MutedTextBrush");
        }
    }

    private void BtnSeleccionarFoto_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFileDialog
        {
            Title = "Seleccionar foto del dispositivo",
            Filter = "Imágenes (*.jpg;*.jpeg;*.png;*.bmp;*.webp)|*.jpg;*.jpeg;*.png;*.bmp;*.webp"
        };

        if (dlg.ShowDialog() != true) return;

        try
        {
            _fotoBytes = ImageHelper.LoadAndCompressImage(dlg.FileName);
            _fotoNombre = Path.GetFileName(dlg.FileName);
            ImgPreview.Source = ImageHelper.BytesToImage(_fotoBytes);
            TxtFotoNombre.Text = $"{_fotoNombre} ({_fotoBytes.Length / 1024} KB)";
        }
        catch (Exception ex)
        {
            MessageBox.Show($"No se pudo cargar la imagen: {ex.Message}", "Imagen inválida", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void BtnQuitarFoto_Click(object sender, RoutedEventArgs e)
    {
        _fotoBytes = null;
        _fotoNombre = null;
        ImgPreview.Source = null;
        TxtFotoNombre.Text = "Sin foto seleccionada";
    }

    private async void BtnGuardar_Click(object sender, RoutedEventArgs e)
    {
        TxtError.Visibility = Visibility.Collapsed;

        var modem = _session.ModemActivo;
        var user = _session.UsuarioActual;
        if (modem == null || user == null)
        {
            ShowError("No hay un módem activo seleccionado.");
            return;
        }

        var nombre = TxtNombre.Text.Trim();
        if (string.IsNullOrWhiteSpace(nombre))
        {
            ShowError("El nombre del dispositivo es obligatorio.");
            return;
        }

        var mac = MacAddressHelper.Normalize(TxtMac.Text);
        if (mac == null)
        {
            ShowError("La dirección MAC no es válida. Debe contener 12 caracteres hexadecimales (ej. AA:BB:CC:DD:EE:FF).");
            return;
        }

        BtnGuardar.IsEnabled = false;
        try
        {
            await using var db = await _dbFactory.CreateDbContextAsync();

            var duplicate = await db.Dispositivos.AnyAsync(d =>
                d.ModemId == modem.Id &&
                d.DireccionMac == mac &&
                (!_editingId.HasValue || d.Id != _editingId.Value));

            if (duplicate)
            {
                ShowError($"Ya existe un dispositivo registrado con la MAC {mac} en este módem.");
                return;
            }

            Dispositivo entity;
            if (_editingId.HasValue)
            {
                entity = await db.Dispositivos
                    .FirstOrDefaultAsync(d => d.Id == _editingId.Value && d.Modem.UsuarioId == user.Id)
                    ?? throw new InvalidOperationException("Dispositivo no encontrado.");
            }
            else
            {
                entity = new Dispositivo
                {
                    ModemId = modem.Id,
                    FechaRegistro = DateTime.UtcNow
                };
                db.Dispositivos.Add(entity);
            }

            entity.Nombre = nombre;
            entity.DireccionMac = mac;
            entity.Notas = TxtNotas.Text.Trim();
            entity.Foto = _fotoBytes;
            entity.FotoNombre = _fotoNombre;
            entity.FechaModificacion = DateTime.UtcNow;

            if (ChkAgregarModem.IsChecked == true)
            {
                entity.EsQuitado = false;
                var modemRes = await _modemService.AddToWhitelistAsync(modem, mac);
                entity.EnListaBlancaModem = modemRes.Exito;
                entity.PendienteSincronizar = !modemRes.Exito;
                ResultadoMensaje = modemRes.Exito
                    ? $"Dispositivo '{nombre}' guardado y agregado a la lista blanca del módem."
                    : $"Dispositivo '{nombre}' guardado en la app (pendiente sincronizar con módem: {modemRes.Mensaje}).";
            }
            else
            {
                ResultadoMensaje = $"Dispositivo '{nombre}' guardado en la base de datos.";
            }

            await db.SaveChangesAsync();
            DialogResult = true;
            Close();
        }
        catch (Exception ex)
        {
            ShowError($"Error al guardar: {ex.Message}");
        }
        finally
        {
            BtnGuardar.IsEnabled = true;
        }
    }

    private void ShowError(string message)
    {
        TxtError.Text = message;
        TxtError.Visibility = Visibility.Visible;
    }

    private void BtnCancelar_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
        Close();
    }
}
