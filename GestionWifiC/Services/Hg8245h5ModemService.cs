using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.RegularExpressions;
using GestionWifiC.Helpers;
using GestionWifiC.Models;
using GestionWifiC.Services.Interfaces;
using HtmlAgilityPack;

namespace GestionWifiC.Services;

/// <summary>
/// HTTP/ASP scraper for Huawei EchoLife HG8245H5 (Claro) web interface (default 10.0.0.1).
/// </summary>
public partial class Hg8245h5ModemService
{
    private readonly IEncryptionService _encryption;

    public Hg8245h5ModemService(IEncryptionService encryption)
    {
        _encryption = encryption;
    }

    public async Task<ModemSyncSnapshot> SyncModemAsync(Modem modem, CancellationToken cancellationToken = default)
    {
        try
        {
            using var client = CreateHttpClient(modem, out var baseUrl);
            var (loggedIn, loginMsg) = await AuthenticateAsync(client, baseUrl, modem, cancellationToken);
            if (!loggedIn)
            {
                return new ModemSyncSnapshot
                {
                    ConectadoAlModem = false,
                    Mensaje = loginMsg
                };
            }

            var connected = await FetchConnectedDevicesAsync(client, baseUrl, cancellationToken);
            var (whitelist, _) = await FetchWhitelistAsync(client, baseUrl, cancellationToken);

            return new ModemSyncSnapshot
            {
                ConectadoAlModem = true,
                ModoSimulador = false,
                Mensaje = $"Conectado a {modem.ModemModelo} ({modem.ModemIp}). {connected.Count} conectados, {whitelist.Count} en lista blanca.",
                DispositivosConectados = connected,
                ListaBlancaMacs = whitelist.Keys.ToHashSet(StringComparer.OrdinalIgnoreCase)
            };
        }
        catch (TaskCanceledException)
        {
            return new ModemSyncSnapshot
            {
                ConectadoAlModem = false,
                Mensaje = $"Tiempo de espera agotado al conectar con {modem.ModemIp}. Verifica que estás en la red Wi-Fi del módem."
            };
        }
        catch (HttpRequestException ex)
        {
            return new ModemSyncSnapshot
            {
                ConectadoAlModem = false,
                Mensaje = $"No se pudo conectar al módem ({modem.ModemIp}): {ex.Message}"
            };
        }
        catch (Exception ex)
        {
            return new ModemSyncSnapshot
            {
                ConectadoAlModem = false,
                Mensaje = $"Error al leer datos del módem: {ex.Message}"
            };
        }
    }

    public async Task<ModemOperationResult> AddToWhitelistAsync(Modem modem, string macAddress, CancellationToken cancellationToken = default)
    {
        var normalized = MacAddressHelper.Normalize(macAddress);
        if (normalized == null)
            return ModemOperationResult.Fail("Dirección MAC inválida.");

        try
        {
            using var client = CreateHttpClient(modem, out var baseUrl);
            var (loggedIn, loginMsg) = await AuthenticateAsync(client, baseUrl, modem, cancellationToken);
            if (!loggedIn)
                return ModemOperationResult.Fail(loginMsg);

            var (whitelist, token) = await FetchWhitelistAsync(client, baseUrl, cancellationToken);
            if (whitelist.ContainsKey(normalized))
                return ModemOperationResult.Ok("El dispositivo ya estaba en la lista blanca del módem.");

            if (string.IsNullOrWhiteSpace(token))
                return ModemOperationResult.Fail("No se pudo obtener el token de seguridad (onttoken) del módem HG8245H5.");

            var form = new Dictionary<string, string>
            {
                ["x.SourceMACAddress"] = normalized,
                ["x.SSIDName"] = "SSID-1",
                ["x.X_HW_Token"] = token
            };

            var addUrl = $"{baseUrl}/html/bbsp/wlanmacfilter/add.cgi?x=InternetGatewayDevice.X_HW_Security.WLANMacFilter&RequestFile=html/bbsp/wlanmacfilter/wlanmacfilter.asp";
            using var response = await client.PostAsync(addUrl, new FormUrlEncodedContent(form), cancellationToken);
            if (!response.IsSuccessStatusCode)
                return ModemOperationResult.Fail($"El módem rechazó la adición (HTTP {(int)response.StatusCode}).");

            return ModemOperationResult.Ok($"MAC {normalized} agregada a la lista blanca del módem {modem.ModemIp}.");
        }
        catch (Exception ex)
        {
            return ModemOperationResult.Fail($"No se pudo agregar al módem ({modem.ModemIp}): {ex.Message}");
        }
    }

    public async Task<ModemOperationResult> RemoveFromWhitelistAsync(Modem modem, string macAddress, CancellationToken cancellationToken = default)
    {
        var normalized = MacAddressHelper.Normalize(macAddress);
        if (normalized == null)
            return ModemOperationResult.Fail("Dirección MAC inválida.");

        try
        {
            using var client = CreateHttpClient(modem, out var baseUrl);
            var (loggedIn, loginMsg) = await AuthenticateAsync(client, baseUrl, modem, cancellationToken);
            if (!loggedIn)
                return ModemOperationResult.Fail(loginMsg);

            var (whitelist, token) = await FetchWhitelistAsync(client, baseUrl, cancellationToken);
            if (!whitelist.TryGetValue(normalized, out var domain) || string.IsNullOrWhiteSpace(domain))
                return ModemOperationResult.Ok("La MAC no figuraba en la lista blanca del módem.");

            if (string.IsNullOrWhiteSpace(token))
                return ModemOperationResult.Fail("No se pudo obtener el token de seguridad (onttoken) del módem HG8245H5.");

            var form = new Dictionary<string, string>
            {
                [domain] = string.Empty,
                ["x.X_HW_Token"] = token
            };

            var delUrl = $"{baseUrl}/html/bbsp/wlanmacfilter/del.cgi?RequestFile=html/bbsp/wlanmacfilter/wlanmacfilter.asp";
            using var response = await client.PostAsync(delUrl, new FormUrlEncodedContent(form), cancellationToken);
            if (!response.IsSuccessStatusCode)
                return ModemOperationResult.Fail($"El módem rechazó la eliminación (HTTP {(int)response.StatusCode}).");

            return ModemOperationResult.Ok($"MAC {normalized} eliminada de la lista blanca del módem {modem.ModemIp}.");
        }
        catch (Exception ex)
        {
            return ModemOperationResult.Fail($"No se pudo eliminar del módem ({modem.ModemIp}): {ex.Message}");
        }
    }

    private static HttpClient CreateHttpClient(Modem modem, out string baseUrl)
    {
        var ip = string.IsNullOrWhiteSpace(modem.ModemIp) ? "10.0.0.1" : modem.ModemIp.Trim();
        baseUrl = ip.StartsWith("http://", StringComparison.OrdinalIgnoreCase) || ip.StartsWith("https://", StringComparison.OrdinalIgnoreCase)
            ? ip.TrimEnd('/')
            : $"http://{ip}";

        var handler = new HttpClientHandler
        {
            UseCookies = true,
            CookieContainer = new CookieContainer(),
            AllowAutoRedirect = true,
            ServerCertificateCustomValidationCallback = HttpClientHandler.DangerousAcceptAnyServerCertificateValidator
        };

        return new HttpClient(handler)
        {
            Timeout = TimeSpan.FromSeconds(7)
        };
    }

    private async Task<(bool Success, string Message)> AuthenticateAsync(HttpClient client, string baseUrl, Modem modem, CancellationToken ct)
    {
        var password = _encryption.Decrypt(modem.ModemPasswordCifrada);
        var username = string.IsNullOrWhiteSpace(modem.ModemUsuario) ? "root" : modem.ModemUsuario.Trim();

        // Step 1: Visit root to initialize session cookie
        using (var initResp = await client.GetAsync($"{baseUrl}/", ct))
        {
            if (!initResp.IsSuccessStatusCode)
                return (false, $"El módem devolvió HTTP {(int)initResp.StatusCode} en {baseUrl}.");
        }

        // Step 2: Obtain Huawei anti-CSRF rand token
        string randToken = string.Empty;
        try
        {
            using var tokenResp = await client.PostAsync($"{baseUrl}/asp/GetRandCount.asp", new StringContent(string.Empty), ct);
            if (tokenResp.IsSuccessStatusCode)
            {
                randToken = (await tokenResp.Content.ReadAsStringAsync(ct)).Trim().Trim('\uFEFF');
            }
        }
        catch
        {
            // Some firmware builds omit GetRandCount.asp
        }

        // Step 3: Post credentials to login.cgi (Huawei HG8245H5 expects Base64 password)
        var encodedPassword = Convert.ToBase64String(Encoding.UTF8.GetBytes(password));
        var form = new Dictionary<string, string>
        {
            ["UserName"] = username,
            ["PassWord"] = encodedPassword,
            ["Language"] = "english",
            ["x.X_HW_Token"] = randToken
        };

        using var loginResp = await client.PostAsync($"{baseUrl}/login.cgi", new FormUrlEncodedContent(form), ct);
        var body = await loginResp.Content.ReadAsStringAsync(ct);

        if (!loginResp.IsSuccessStatusCode ||
            body.Contains("ErrCode", StringComparison.OrdinalIgnoreCase) ||
            body.Contains("login.asp", StringComparison.OrdinalIgnoreCase) && !body.Contains("index.asp", StringComparison.OrdinalIgnoreCase))
        {
            return (false, "Credenciales del módem rechazadas o sesión bloqueada. Verifica el usuario y contraseña del módem.");
        }

        return (true, "Autenticado.");
    }

    private static async Task<List<ModemConnectedDevice>> FetchConnectedDevicesAsync(HttpClient client, string baseUrl, CancellationToken ct)
    {
        var paths = new[]
        {
            "/html/bbsp/userdevinfo/userdevinfo.asp",
            "/html/AllUsers/html/bbsp/userdevinfo/userdevinfo.asp",
            "/html/bbsp/userdevinfo/userdevinfo1.asp"
        };

        string? html = null;
        foreach (var path in paths)
        {
            using var resp = await client.GetAsync($"{baseUrl}{path}", ct);
            if (resp.IsSuccessStatusCode)
            {
                var content = await resp.Content.ReadAsStringAsync(ct);
                if (content.Contains("USERDevice", StringComparison.OrdinalIgnoreCase) ||
                    content.Contains("MacAddr", StringComparison.OrdinalIgnoreCase))
                {
                    html = content;
                    break;
                }
            }
        }

        var devices = new List<ModemConnectedDevice>();
        if (string.IsNullOrWhiteSpace(html))
            return devices;

        // Parse Huawei JS constructor: new USERDevice("domain","IpAddr","MacAddr","Port","IpType","DevType","DevStatus","PortType",...,"HostName")
        foreach (Match match in UserDeviceRegex().Matches(html))
        {
            var args = ParseJsArgs(match.Groups[1].Value);
            if (args.Count < 4)
                continue;

            var ip = args.ElementAtOrDefault(1) ?? string.Empty;
            var mac = MacAddressHelper.Normalize(args.ElementAtOrDefault(2));
            if (mac == null)
                continue;

            var status = args.ElementAtOrDefault(6) ?? "Online";
            var isOnline = !status.Equals("Offline", StringComparison.OrdinalIgnoreCase);
            var portType = args.ElementAtOrDefault(7) ?? "WIFI";
            var hostName = args.LastOrDefault(a => !string.IsNullOrWhiteSpace(a) && a != ip && !a.Equals(mac, StringComparison.OrdinalIgnoreCase) && !a.StartsWith("InternetGatewayDevice", StringComparison.OrdinalIgnoreCase)) ?? string.Empty;

            if (isOnline && devices.All(d => !d.DireccionMac.Equals(mac, StringComparison.OrdinalIgnoreCase)))
            {
                devices.Add(new ModemConnectedDevice
                {
                    DireccionMac = mac,
                    IpAddress = ip,
                    HostName = hostName,
                    Interfaz = portType.Contains("WIFI", StringComparison.OrdinalIgnoreCase) ? "Wi-Fi" : portType,
                    EstaConectado = true
                });
            }
        }

        // Fallback: scan HTML table rows if JS array wasn't matched
        if (devices.Count == 0)
        {
            var doc = new HtmlDocument();
            doc.LoadHtml(html);
            var rows = doc.DocumentNode.SelectNodes("//tr");
            if (rows != null)
            {
                foreach (var row in rows)
                {
                    var text = row.InnerText;
                    var macMatch = MacInTextRegex().Match(text);
                    if (macMatch.Success)
                    {
                        var mac = MacAddressHelper.Normalize(macMatch.Value);
                        if (mac != null && devices.All(d => !d.DireccionMac.Equals(mac, StringComparison.OrdinalIgnoreCase)))
                        {
                            var ipMatch = IpInTextRegex().Match(text);
                            devices.Add(new ModemConnectedDevice
                            {
                                DireccionMac = mac,
                                IpAddress = ipMatch.Success ? ipMatch.Value : string.Empty,
                                HostName = string.Empty,
                                Interfaz = "Wi-Fi",
                                EstaConectado = true
                            });
                        }
                    }
                }
            }
        }

        return devices;
    }

    private static async Task<(Dictionary<string, string> MacToDomain, string OntToken)> FetchWhitelistAsync(HttpClient client, string baseUrl, CancellationToken ct)
    {
        var paths = new[]
        {
            "/html/bbsp/wlanmacfilter/wlanmacfilter.asp",
            "/html/AllUsers/html/bbsp/wlanmacfilter/wlanmacfilter.asp"
        };

        string? html = null;
        foreach (var path in paths)
        {
            using var resp = await client.GetAsync($"{baseUrl}{path}", ct);
            if (resp.IsSuccessStatusCode)
            {
                var content = await resp.Content.ReadAsStringAsync(ct);
                if (content.Contains("stMacFilter", StringComparison.OrdinalIgnoreCase) ||
                    content.Contains("onttoken", StringComparison.OrdinalIgnoreCase))
                {
                    html = content;
                    break;
                }
            }
        }

        var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var token = string.Empty;
        if (string.IsNullOrWhiteSpace(html))
            return (map, token);

        // Parse stMacFilter("domain","SSIDName","MACAddress")
        foreach (Match match in MacFilterRegex().Matches(html))
        {
            var args = ParseJsArgs(match.Groups[1].Value);
            if (args.Count < 3)
                continue;

            var domain = args[0];
            var mac = MacAddressHelper.Normalize(args[2]) ?? MacAddressHelper.Normalize(args[1]);
            if (mac != null)
                map[mac] = domain;
        }

        var tokenMatch = OntTokenRegex().Match(html);
        if (tokenMatch.Success)
            token = tokenMatch.Groups[1].Value;

        return (map, token);
    }

    private static List<string> ParseJsArgs(string rawArgs)
    {
        var result = new List<string>();
        foreach (Match m in JsStringArgRegex().Matches(rawArgs))
        {
            var val = m.Groups[1].Success ? m.Groups[1].Value : m.Groups[2].Value;
            result.Add(val.Trim());
        }
        return result;
    }

    [GeneratedRegex(@"new\s+USERDevice\s*\(([^)]+)\)", RegexOptions.IgnoreCase)]
    private static partial Regex UserDeviceRegex();

    [GeneratedRegex(@"new\s+stMacFilter\s*\(([^)]+)\)", RegexOptions.IgnoreCase)]
    private static partial Regex MacFilterRegex();

    [GeneratedRegex(@"id\s*=\s*[""']hwonttoken[""'][^>]*value\s*=\s*[""']([^""']+)[""']|name\s*=\s*[""']onttoken[""'][^>]*value\s*=\s*[""']([^""']+)[""']", RegexOptions.IgnoreCase)]
    private static partial Regex OntTokenRegex();

    [GeneratedRegex(@"""([^""]*)""|'([^']*)'")]
    private static partial Regex JsStringArgRegex();

    [GeneratedRegex(@"([0-9A-Fa-f]{2}[:-]){5}[0-9A-Fa-f]{2}")]
    private static partial Regex MacInTextRegex();

    [GeneratedRegex(@"\b(?:\d{1,3}\.){3}\d{1,3}\b")]
    private static partial Regex IpInTextRegex();
}
