using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Net.Http;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows.Forms;
using SoleipharmaWin.Database;
using SoleipharmaWin.Models;

namespace SoleipharmaWin.Services
{
    public class UpdateService
    {
        private static readonly HttpClient HttpCheck = CreateHttpClient(TimeSpan.FromSeconds(15));
        private static readonly HttpClient HttpDownload = CreateHttpClient(TimeSpan.FromMinutes(10));
        private static readonly JsonSerializerOptions JsonOpts = new() { PropertyNameCaseInsensitive = true };

        private static HttpClient CreateHttpClient(TimeSpan timeout)
        {
            var handler = new HttpClientHandler { AllowAutoRedirect = true };
            var client = new HttpClient(handler) { Timeout = timeout };
            client.DefaultRequestHeaders.UserAgent.ParseAdd("SoleipharmaWin/1.0");
            return client;
        }

        public static string GetCurrentVersionString()
        {
            var ver = (Assembly.GetEntryAssembly() ?? Assembly.GetExecutingAssembly()).GetName().Version;
            if (ver == null) return "1.0.0";
            return $"{ver.Major}.{ver.Minor}.{Math.Max(0, ver.Build)}";
        }

        public static Version GetCurrentVersion()
        {
            var ver = (Assembly.GetEntryAssembly() ?? Assembly.GetExecutingAssembly()).GetName().Version;
            return ver != null ? new Version(ver.Major, ver.Minor, Math.Max(0, ver.Build)) : new Version(1, 0, 0);
        }

        public static bool IsNativeWyUpdatePresent()
        {
            string baseDir = AppContext.BaseDirectory;
            return File.Exists(Path.Combine(baseDir, "wyUpdate.exe")) &&
                   File.Exists(Path.Combine(baseDir, "client.wyc"));
        }

        public static bool LaunchNativeWyUpdate()
        {
            string exe = Path.Combine(AppContext.BaseDirectory, "wyUpdate.exe");
            if (!File.Exists(exe)) return false;

            Process.Start(new ProcessStartInfo
            {
                FileName = exe,
                WorkingDirectory = AppContext.BaseDirectory,
                UseShellExecute = true
            });
            return true;
        }

        public async Task<UpdateCheckResult> CheckForUpdatesAsync(string sourceUrl)
        {
            string currentStr = GetCurrentVersionString();
            var result = new UpdateCheckResult { CurrentVersion = currentStr };

            if (string.IsNullOrWhiteSpace(sourceUrl))
            {
                result.ErrorMessage = "No se ha configurado la URL o ruta del servidor de actualizaciones.";
                return result;
            }

            try
            {
                string json;
                string trimmed = sourceUrl.Trim();
                if (trimmed.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
                    trimmed.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
                {
                    if (trimmed.EndsWith("/updates_pos.json", StringComparison.OrdinalIgnoreCase))
                    {
                        json = await FetchPosManifestFromGitHubAsync(trimmed);
                    }
                    else
                    {
                        json = await HttpCheck.GetStringAsync(trimmed);
                    }
                }
                else
                {
                    if (!File.Exists(trimmed))
                    {
                        result.ErrorMessage = $"No se encontró el archivo de actualizaciones en:\n{trimmed}";
                        return result;
                    }
                    json = await File.ReadAllTextAsync(trimmed);
                }

                json = (json ?? string.Empty).TrimStart('\uFEFF').Trim();
                var manifest = JsonSerializer.Deserialize<UpdateManifest>(json, JsonOpts);
                if (manifest == null || string.IsNullOrWhiteSpace(manifest.LatestVersion))
                {
                    result.ErrorMessage = "El manifiesto de actualizaciones tiene un formato inválido.";
                    return result;
                }

                var currentVer = GetCurrentVersion();
                if (!Version.TryParse(NormalizeVersion(manifest.LatestVersion), out var latestVer))
                {
                    result.ErrorMessage = $"Versión remota inválida: {manifest.LatestVersion}";
                    return result;
                }

                result.NewVersion = manifest.LatestVersion;
                result.ReleaseDate = manifest.ReleaseDate;
                result.Notes = manifest.Notes;

                if (latestVer <= currentVer)
                {
                    result.UpdateAvailable = false;
                    return result;
                }

                result.UpdateAvailable = true;

                // Buscar actualización progresiva (incremental/delta) desde la versión actual
                var patch = manifest.ProgressivePatches?.Find(p =>
                    NormalizeVersion(p.FromVersion) == NormalizeVersion(currentStr));

                if (patch != null && !string.IsNullOrWhiteSpace(patch.PackageUrl))
                {
                    result.Mode = UpdateMode.Progressive;
                    result.PackageUrl = ResolvePackageUrl(trimmed, patch.PackageUrl);
                    result.ExpectedSha256 = patch.Sha256 ?? "";
                    result.PackageSizeBytes = patch.SizeBytes;
                    result.DeletedFiles = patch.DeletedFiles ?? new List<string>();
                }
                else if (!string.IsNullOrWhiteSpace(manifest.FullPackageUrl))
                {
                    result.Mode = UpdateMode.Full;
                    result.PackageUrl = ResolvePackageUrl(trimmed, manifest.FullPackageUrl);
                    result.ExpectedSha256 = manifest.FullPackageSha256 ?? "";
                    result.PackageSizeBytes = manifest.FullPackageSizeBytes;
                }
                else
                {
                    result.UpdateAvailable = false;
                    result.ErrorMessage = "Hay una nueva versión, pero no se especificó un paquete descargable.";
                }

                return result;
            }
            catch (Exception ex)
            {
                result.ErrorMessage = "No fue posible consultar actualizaciones: " + ex.Message;
                return result;
            }
        }

        public async Task<(bool success, string stagingDir, string message)> DownloadAndStageUpdateAsync(
            UpdateCheckResult update,
            IProgress<(int percent, string status)>? progress = null)
        {
            string updatesRoot = Path.Combine(AppConfig.ConfigDirectory, "Updates");
            string zipPath = Path.Combine(updatesRoot, "package.zip");
            string stagingDir = Path.Combine(updatesRoot, "staging");

            try
            {
                if (Directory.Exists(stagingDir)) Directory.Delete(stagingDir, true);
                Directory.CreateDirectory(updatesRoot);
                Directory.CreateDirectory(stagingDir);

                progress?.Report((5, $"Descargando actualización {(update.Mode == UpdateMode.Progressive ? "progresiva" : "total")} v{update.NewVersion}..."));

                if (update.PackageUrl.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
                    update.PackageUrl.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
                {
                    using var resp = await HttpDownload.GetAsync(update.PackageUrl, HttpCompletionOption.ResponseHeadersRead);
                    resp.EnsureSuccessStatusCode();

                    long totalBytes = resp.Content.Headers.ContentLength ?? update.PackageSizeBytes;
                    await using var netStream = await resp.Content.ReadAsStreamAsync();
                    await using var fs = new FileStream(zipPath, FileMode.Create, FileAccess.Write, FileShare.None);

                    byte[] buffer = new byte[65536];
                    long readTotal = 0;
                    int read;
                    while ((read = await netStream.ReadAsync(buffer)) > 0)
                    {
                        await fs.WriteAsync(buffer.AsMemory(0, read));
                        readTotal += read;
                        if (totalBytes > 0)
                        {
                            int pct = (int)Math.Min(75, 5 + (readTotal * 70 / totalBytes));
                            progress?.Report((pct, $"Descargando... {readTotal / 1024:N0} KB"));
                        }
                    }
                }
                else
                {
                    if (!File.Exists(update.PackageUrl))
                        return (false, "", $"No se encontró el paquete en:\n{update.PackageUrl}");
                    File.Copy(update.PackageUrl, zipPath, overwrite: true);
                    progress?.Report((75, "Paquete copiado desde repositorio local."));
                }

                if (!string.IsNullOrWhiteSpace(update.ExpectedSha256))
                {
                    progress?.Report((82, "Verificando integridad SHA-256..."));
                    string actualHash = ComputeSha256(zipPath);
                    if (!actualHash.Equals(update.ExpectedSha256.Trim(), StringComparison.OrdinalIgnoreCase))
                    {
                        return (false, "", "Error de integridad: el hash SHA-256 del paquete no coincide.");
                    }
                }

                progress?.Report((90, "Extrayendo archivos de actualización..."));
                ZipFile.ExtractToDirectory(zipPath, stagingDir, overwriteFiles: true);
                progress?.Report((100, "Paquete listo para instalar."));

                return (true, stagingDir, "Descarga y verificación completadas.");
            }
            catch (Exception ex)
            {
                return (false, "", "Error al descargar la actualización: " + ex.Message);
            }
        }

        public void ApplyAndRestart(string stagingDir, List<string>? deletedFiles = null)
        {
            string appDir = AppContext.BaseDirectory.TrimEnd('\\', '/');
            string exeName = AppConfig.AppFolderName.Equals("SoleipharmaPOS", StringComparison.OrdinalIgnoreCase)
                ? "SoleipharmaPOS.exe"
                : "SoleipharmaWin.exe";
            string exePath = Path.Combine(appDir, exeName);
            string updatesRoot = Path.Combine(AppConfig.ConfigDirectory, "Updates");
            string scriptPath = Path.Combine(updatesRoot, "apply_update.cmd");
            int pid = Environment.ProcessId;

            var sb = new StringBuilder();
            sb.AppendLine("@echo off");
            sb.AppendLine("chcp 65001 >nul");
            sb.AppendLine("echo Aplicando actualizacion de Soleipharma...");
            sb.AppendLine(":waitloop");
            sb.AppendLine($"tasklist /FI \"PID eq {pid}\" 2>NUL | find /I \"{pid}\" >NUL");
            sb.AppendLine("if \"%ERRORLEVEL%\"==\"0\" (");
            sb.AppendLine("    timeout /t 1 /nobreak >nul");
            sb.AppendLine("    goto waitloop");
            sb.AppendLine(")");

            if (deletedFiles != null)
            {
                foreach (var rel in deletedFiles)
                {
                    if (string.IsNullOrWhiteSpace(rel) || rel.Contains("..")) continue;
                    string target = Path.Combine(appDir, rel.Replace('/', '\\'));
                    sb.AppendLine($"if exist \"{target}\" del /f /q \"{target}\"");
                }
            }

            sb.AppendLine($"xcopy /E /Y /I /Q \"{stagingDir}\\*\" \"{appDir}\\\" >nul");
            sb.AppendLine($"rmdir /S /Q \"{stagingDir}\" >nul 2>&1");
            sb.AppendLine($"del /F /Q \"{Path.Combine(updatesRoot, "package.zip")}\" >nul 2>&1");
            sb.AppendLine($"start \"\" \"{exePath}\"");
            sb.AppendLine("del \"%~f0\"");

            File.WriteAllText(scriptPath, sb.ToString(), new UTF8Encoding(false));

            AuthService.Logout();

            Process.Start(new ProcessStartInfo
            {
                FileName = "cmd.exe",
                Arguments = $"/c \"{scriptPath}\"",
                WindowStyle = ProcessWindowStyle.Hidden,
                CreateNoWindow = true,
                UseShellExecute = false
            });

            Application.Exit();
            Environment.Exit(0);
        }

        private static async Task<string> FetchPosManifestFromGitHubAsync(string fallbackUrl)
        {
            try
            {
                string apiUrl = "https://api.github.com/repos/kmejiaruiz/soleipharmav2/releases?per_page=20";
                string releasesJson = await HttpCheck.GetStringAsync(apiUrl);
                using var doc = JsonDocument.Parse(releasesJson);
                if (doc.RootElement.ValueKind == JsonValueKind.Array)
                {
                    foreach (var rel in doc.RootElement.EnumerateArray())
                    {
                        if (rel.TryGetProperty("draft", out var d) && d.GetBoolean()) continue;
                        if (!rel.TryGetProperty("assets", out var assets) || assets.ValueKind != JsonValueKind.Array) continue;

                        foreach (var asset in assets.EnumerateArray())
                        {
                            string? name = asset.TryGetProperty("name", out var n) ? n.GetString() : null;
                            if (string.Equals(name, "updates_pos.json", StringComparison.OrdinalIgnoreCase) &&
                                asset.TryGetProperty("browser_download_url", out var urlProp))
                            {
                                string? dlUrl = urlProp.GetString();
                                if (!string.IsNullOrWhiteSpace(dlUrl))
                                    return await HttpCheck.GetStringAsync(dlUrl);
                            }
                        }
                    }
                }
            }
            catch { }

            return await HttpCheck.GetStringAsync(fallbackUrl);
        }

        private static string ResolvePackageUrl(string manifestUrl, string packageUrl)
        {
            if (packageUrl.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
                packageUrl.StartsWith("https://", StringComparison.OrdinalIgnoreCase) ||
                Path.IsPathRooted(packageUrl))
            {
                return packageUrl;
            }

            if (manifestUrl.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
                manifestUrl.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            {
                int idx = manifestUrl.LastIndexOf('/');
                string baseUri = idx >= 0 ? manifestUrl.Substring(0, idx + 1) : manifestUrl + "/";
                return baseUri + packageUrl.TrimStart('/');
            }

            string? dir = Path.GetDirectoryName(manifestUrl);
            return string.IsNullOrEmpty(dir) ? packageUrl : Path.Combine(dir, packageUrl);
        }

        private static string NormalizeVersion(string v)
        {
            string clean = (v ?? "").Trim().TrimStart('v', 'V');
            var parts = clean.Split('.');
            if (parts.Length == 2) return $"{parts[0]}.{parts[1]}.0";
            return clean;
        }

        private static string ComputeSha256(string filePath)
        {
            using var sha = SHA256.Create();
            using var fs = File.OpenRead(filePath);
            byte[] hash = sha.ComputeHash(fs);
            return Convert.ToHexString(hash).ToLowerInvariant();
        }
    }
}
