using System.Diagnostics;
using System.Net;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;

namespace Engine.UI;

public sealed record UpdateInfo(Version Version, string DownloadUrl, string? HashUrl, string Notes, string PageUrl);

public static class Updater
{
    private const string Owner = "Ramos0405";
    private const string Repo = "ControllerEngine"; // el repositorio conserva su nombre: las versiones antiguas solo se fían de él
    private const string NewRepo = "CT3";           // por si algún día se renombra en GitHub

    private static readonly HttpClient Http = CreateClient();

    public static Version Current =>
        Normalize(Assembly.GetEntryAssembly()?.GetName().Version ?? new Version(0, 0, 0, 0));

    public static string CurrentText => Current.ToString(3);

    /// <summary>Devuelve la versión nueva si existe, o null si ya tienes la última.</summary>
    public static async Task<UpdateInfo?> CheckAsync(CancellationToken ct = default)
    {
        using var request = new HttpRequestMessage(
            HttpMethod.Get, $"https://api.github.com/repos/{Owner}/{Repo}/releases/latest");
        request.Headers.Accept.ParseAdd("application/vnd.github+json");

        using HttpResponseMessage response = await Http.SendAsync(request, ct);
        if (response.StatusCode == HttpStatusCode.NotFound) return null; // todavía no hay versiones publicadas
        response.EnsureSuccessStatusCode();

        using JsonDocument doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));
        JsonElement root = doc.RootElement;

        string tag = root.GetProperty("tag_name").GetString() ?? "";
        if (!Version.TryParse(tag.TrimStart('v', 'V'), out Version? parsed)) return null;

        Version latest = Normalize(parsed);
        if (latest <= Current) return null;

        string? setupUrl = null, hashUrl = null;
        foreach (JsonElement asset in root.GetProperty("assets").EnumerateArray())
        {
            string name = asset.GetProperty("name").GetString() ?? "";
            string url = asset.GetProperty("browser_download_url").GetString() ?? "";

            if (name.StartsWith("CT3-Setup-", StringComparison.OrdinalIgnoreCase))
            {
                if (name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) setupUrl = url;
                else if (name.EndsWith(".exe.sha256", StringComparison.OrdinalIgnoreCase)) hashUrl = url;
            }
        }
        if (setupUrl is null) return null;

        string notes = root.TryGetProperty("body", out JsonElement body) ? body.GetString() ?? "" : "";
        if (notes.Length > 400) notes = notes[..400] + "…";

        string page = root.GetProperty("html_url").GetString() ?? $"https://github.com/{Owner}/{Repo}/releases";
        return new UpdateInfo(latest, setupUrl, hashUrl, notes, page);
    }

    /// <summary>Descarga el instalador y comprueba su huella SHA-256. Si algo no cuadra, lo borra y lanza una excepción.</summary>
    public static async Task<string> DownloadAndVerifyAsync(
        UpdateInfo update, IProgress<double>? progress = null, CancellationToken ct = default)
    {
        if (!IsTrusted(update.DownloadUrl) || (update.HashUrl is not null && !IsTrusted(update.HashUrl)))
            throw new InvalidOperationException("La dirección de descarga no pertenece a este repositorio de GitHub.");
        if (update.HashUrl is null)
            throw new InvalidOperationException("La versión publicada no incluye su archivo .sha256, así que no se instalará.");

        string folder = Path.Combine(Path.GetTempPath(), "CT3Update");
        Directory.CreateDirectory(folder);
        string file = Path.Combine(folder, Path.GetFileName(new Uri(update.DownloadUrl).LocalPath));

        await DownloadAsync(update.DownloadUrl, file, progress, ct);

        string expected = (await Http.GetStringAsync(update.HashUrl, ct)).Trim().Split(' ', '\t')[0];

        string actual;
        await using (FileStream check = File.OpenRead(file))
            actual = Convert.ToHexString(await SHA256.HashDataAsync(check, ct));

        if (!actual.Equals(expected, StringComparison.OrdinalIgnoreCase))
        {
            File.Delete(file);
            throw new InvalidOperationException("La descarga no coincide con su huella SHA-256 (puede estar dañada). No se instalará.");
        }
        return file;
    }

    internal static async Task DownloadAsync(string url, string file, IProgress<double>? progress, CancellationToken ct)
    {
        using HttpResponseMessage response = await Http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, ct);
        response.EnsureSuccessStatusCode();
        long total = response.Content.Headers.ContentLength ?? 0;

        await using Stream source = await response.Content.ReadAsStreamAsync(ct);
        await using FileStream target = File.Create(file);

        var buffer = new byte[81920];
        long done = 0;
        int read;
        while ((read = await source.ReadAsync(buffer, ct)) > 0)
        {
            await target.WriteAsync(buffer.AsMemory(0, read), ct);
            done += read;
            if (total > 0) progress?.Report((double)done / total);
        }
    }

    /// <summary>Ejecuta el instalador en modo silencioso. El instalador cierra esta aplicación y la vuelve a abrir.</summary>
    public static void LaunchInstaller(string installerPath) =>
        Process.Start(new ProcessStartInfo(installerPath, "/SILENT /SUPPRESSMSGBOXES /NORESTART /UPDATE=1")
        {
            UseShellExecute = true,
        });

    public static void OpenInBrowser(string url)
    {
        if (!IsTrusted(url)) return;
        Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
    }

    private static bool IsTrusted(string url) =>
        url.StartsWith($"https://github.com/{Owner}/{Repo}/", StringComparison.OrdinalIgnoreCase) ||
        url.StartsWith($"https://github.com/{Owner}/{NewRepo}/", StringComparison.OrdinalIgnoreCase);

    private static Version Normalize(Version v) =>
        new(v.Major, v.Minor, Math.Max(0, v.Build), Math.Max(0, v.Revision));

    private static HttpClient CreateClient()
    {
        var client = new HttpClient { Timeout = TimeSpan.FromMinutes(10) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("CT3-Updater");
        return client;
    }
}