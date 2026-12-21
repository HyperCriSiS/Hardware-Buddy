// SPDX-License-Identifier: MPL-2.0

using System.Diagnostics;
using System.IO.Compression;
using System.Net.Http.Headers;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace LibreHardwareMonitor.Avalonia.UI.Services;

/// <summary>
/// A newer release of the app with the zip file for this processor architecture.
/// </summary>
/// <param name="Version">The version, such as 0.9.7-pre130.</param>
/// <param name="Url">The download address of the zip file.</param>
/// <param name="SignatureUrl">The download address of the signature of the zip file.</param>
public sealed record AppRelease(string Version, string Url, string SignatureUrl);

/// <summary>
/// Finds newer releases on GitHub, downloads and checks them, and lets the new version copy itself over this one.
/// A download counts only with a valid signature of the release key, whose private half GitHub never serves.
/// </summary>
[SupportedOSPlatform("windows")]
public static partial class AppUpdater
{
    private const string ReleasesUrl = "https://api.github.com/repos/HyperCriSiS/Hardware-Buddy/releases?per_page=100";
    private const string ApplyArgument = "--apply-update";
    private const string ExeName = "LibreHardwareMonitor.Avalonia.exe";
    private const string FolderPrefix = "LibreHardwareMonitor.Update.";

    /// <summary>
    /// The argument that starts the app minimized, for example after an update while the window was hidden.
    /// </summary>
    public const string MinimizedArgument = "--minimized";

    /// <summary>
    /// Gets the version of this copy, such as 0.9.7-pre124, without the commit the build adds.
    /// </summary>
    public static string CurrentVersion { get; } =
        (typeof(AppUpdater).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "0.0.0").Split('+')[0];

    /// <summary>
    /// Looks for the newest release that is newer than this copy and has a zip file for this processor architecture.
    /// </summary>
    /// <param name="includePreReleases">Whether pre-releases count.</param>
    /// <returns>The release, or null if this copy is up to date.</returns>
    public static async Task<AppRelease> FindNewerAsync(bool includePreReleases)
    {
        using HttpClient client = CreateClient();
        using HttpResponseMessage response = await client.GetAsync(GetReleasesUrl());
        response.EnsureSuccessStatusCode();
        using JsonDocument document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());

        AppRelease newest = null;
        foreach (JsonElement release in document.RootElement.EnumerateArray())
        {
            if (release.GetProperty("draft").GetBoolean())
                continue;

            // Every master build is signed, so a pre-release is told by its signed version, not by the flag on GitHub.
            string version = release.GetProperty("tag_name").GetString()?.TrimStart('v');
            if (!includePreReleases && version?.Contains("-pre", StringComparison.Ordinal) != false)
                continue;

            if (CompareVersions(version, newest?.Version ?? CurrentVersion) <= 0)
                continue;

            // A release without a signature is not installed.
            string name = ZipName(version);
            string url = null, signatureUrl = null;
            foreach (JsonElement asset in release.GetProperty("assets").EnumerateArray())
            {
                string assetName = asset.GetProperty("name").GetString();
                if (assetName == name)
                    url = asset.GetProperty("browser_download_url").GetString();
                else if (assetName == name + ".sig")
                    signatureUrl = asset.GetProperty("browser_download_url").GetString();
            }

            if (url != null && signatureUrl != null)
                newest = new AppRelease(version, url, signatureUrl);
        }

        return newest;
    }

    /// <summary>
    /// Downloads the zip file of a release, checks its signature and unpacks it into a folder that admits only
    /// administrators.
    /// </summary>
    /// <param name="release">The release to download.</param>
    /// <returns>The program file of the unpacked version.</returns>
    /// <exception cref="InvalidDataException">The download does not match its signature or holds no program file.</exception>
    public static async Task<string> DownloadAsync(AppRelease release)
    {
        // The new version runs from here with administrator rights and loads libraries from its own folder, so other
        // programs of the user must not be able to place or change a file in it.
        string folder = PawnIoInstaller.CreateAdministratorFolder(Path.Combine(Path.GetTempPath(), FolderPrefix + Path.GetRandomFileName()));
        string zip = Path.Combine(folder, "update.zip");

        string signature;
        using (CancellationTokenSource timeout = new(TimeSpan.FromMinutes(10)))
        using (HttpClient client = CreateClient())
        {
            // A signature is a few hundred bytes; the zip below is streamed and not affected.
            client.MaxResponseContentBufferSize = 4096;
            await using (Stream download = await client.GetStreamAsync(release.Url, timeout.Token))
            await using (FileStream file = File.Create(zip))
            {
                await download.CopyToAsync(file, timeout.Token);
            }

            signature = await client.GetStringAsync(release.SignatureUrl, timeout.Token);
        }

        byte[] hash;
        await using (FileStream file = File.OpenRead(zip))
        {
            hash = await SHA256.HashDataAsync(file);
        }

        if (!IsSigned(ZipName(release.Version), hash, signature))
            throw new InvalidDataException("The download does not match the signature of the release.");

        string target = Path.Combine(folder, "new");
        ZipFile.ExtractToDirectory(zip, target);
        string exe = Path.Combine(target, ExeName);
        if (!File.Exists(exe))
            throw new InvalidDataException("The download holds no " + ExeName + ".");

        // A zip of another version would install it again at every check.
        if (FileVersionInfo.GetVersionInfo(exe).ProductVersion?.Split('+')[0] != release.Version)
            throw new InvalidDataException("The download holds another version than " + release.Version + ".");

        return exe;
    }

    /// <summary>
    /// Starts the downloaded version, which waits until this copy has ended, copies itself over it and starts it again.
    /// </summary>
    /// <param name="exe">The program file of the downloaded version.</param>
    /// <param name="minimized">Whether the updated app starts minimized.</param>
    /// <returns>True once the downloaded version runs and waits for this copy to end; false if it did not start, for
    /// example for want of its .NET runtime, so that this copy keeps running.</returns>
    public static bool StartApply(string exe, bool minimized)
    {
        using EventWaitHandle ready = new(false, EventResetMode.ManualReset, ReadyName(Environment.ProcessId));
        ProcessStartInfo start = new(exe) { UseShellExecute = false, WorkingDirectory = Path.GetDirectoryName(exe) };
        start.ArgumentList.Add(ApplyArgument);
        start.ArgumentList.Add(AppContext.BaseDirectory);
        start.ArgumentList.Add(Environment.ProcessId.ToString(System.Globalization.CultureInfo.InvariantCulture));
        if (minimized)
            start.ArgumentList.Add(MinimizedArgument);

        using Process process = Process.Start(start);
        for (int i = 0; process != null && i < 120; i++)
        {
            if (ready.WaitOne(250))
                return true;

            if (process.HasExited)
                return false;
        }

        return false;
    }

    /// <summary>
    /// Copies this downloaded version over the installed one when started for that, then starts the installed app.
    /// A failed copy puts the old files back.
    /// </summary>
    /// <param name="args">The command-line arguments.</param>
    /// <returns>True if the arguments asked for an update, so the process ends without showing a window.</returns>
    public static bool TryApply(string[] args)
    {
        if (args.Length < 3 || args[0] != ApplyArgument)
            return false;

        string installFolder = args[1];
        int.TryParse(args[2], System.Globalization.CultureInfo.InvariantCulture, out int oldId);
        try
        {
            // Tells the old copy that this version runs, so it can end.
            using EventWaitHandle ready = EventWaitHandle.OpenExisting(ReadyName(oldId));
            ready.Set();

            // Files in use cannot be replaced, and a second copy would only show the old one, so this waits for its end.
            using Process old = Process.GetProcessById(oldId);
            if (string.Equals(old.ProcessName, Path.GetFileNameWithoutExtension(ExeName), StringComparison.OrdinalIgnoreCase))
                old.WaitForExit();
        }
        catch (Exception exception) when (exception is ArgumentException or InvalidOperationException or WaitHandleCannotBeOpenedException)
        {
            // The old copy has ended already.
        }

        try
        {
            // Only a folder with the app in it is written to.
            if (File.Exists(Path.Combine(installFolder, ExeName)))
                CopyWithRollback(AppContext.BaseDirectory, installFolder, Path.Combine(AppContext.BaseDirectory, "..", "backup"));
        }
        finally
        {
            // The app starts again in any case, updated or as it was.
            ProcessStartInfo start = new(Path.Combine(installFolder, ExeName)) { UseShellExecute = false, WorkingDirectory = installFolder };
            if (args.Contains(MinimizedArgument))
                start.ArgumentList.Add(MinimizedArgument);

            try
            {
                using Process process = Process.Start(start);
            }
            catch (System.ComponentModel.Win32Exception)
            {
                // Without its program file there is nothing to start.
            }
        }

        return true;
    }

    /// <summary>
    /// The name of the event by which the downloaded version tells the copy with the given process ID that it runs.
    /// </summary>
    private static string ReadyName(int processId)
    {
        return @"Local\LibreHardwareMonitor.Avalonia.Update." + processId.ToString(System.Globalization.CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// Deletes the folders of earlier updates, which their own program kept in use until it ended. Only folders that
    /// admit nothing but administrators are deleted: in one that another program of the user made, that program could
    /// swap a subfolder for a link to a folder of the system while it is being deleted.
    /// </summary>
    public static void DeleteLeftovers()
    {
        try
        {
            foreach (string folder in Directory.EnumerateDirectories(Path.GetTempPath(), FolderPrefix + "*"))
            {
                try
                {
                    DirectoryInfo info = new(folder);
                    DirectorySecurity security = info.GetAccessControl();
                    if (info.Attributes.HasFlag(FileAttributes.ReparsePoint) || !security.AreAccessRulesProtected ||
                        security.GetOwner(typeof(SecurityIdentifier)) is not SecurityIdentifier owner || !owner.IsWellKnown(WellKnownSidType.BuiltinAdministratorsSid))
                        continue;

                    Directory.Delete(folder, true);
                }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
                {
                    // An update that is still being applied keeps its folder; the next start deletes it.
                }
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
        }
    }

    /// <summary>
    /// Checks the signature of a zip file. The signed text is the file name and the SHA-256 hash of the file, so a
    /// signed zip of one version or processor architecture cannot be offered as another.
    /// </summary>
    /// <param name="name">The file name, such as LibreHardwareMonitor-0.9.8-win-x64.zip.</param>
    /// <param name="sha256">The SHA-256 hash of the file.</param>
    /// <param name="signature">The ECDSA P-256 signature over SHA-256 of the signed text, DER encoded, in base64.</param>
    /// <returns>True if the release key signed this file under this name.</returns>
    public static bool IsSigned(string name, byte[] sha256, string signature)
    {
        byte[] raw;
        try
        {
            raw = Convert.FromBase64String(signature.Trim());
        }
        catch (FormatException)
        {
            return false;
        }

        using Stream stream = typeof(AppUpdater).Assembly.GetManifestResourceStream("update-signing-key.pub")!;
        using StreamReader reader = new(stream);
        using ECDsa key = ECDsa.Create();
        key.ImportFromPem(reader.ReadToEnd());
        byte[] text = System.Text.Encoding.ASCII.GetBytes(name + " " + Convert.ToHexStringLower(sha256));
        return key.VerifyData(text, raw, HashAlgorithmName.SHA256, DSASignatureFormat.Rfc3279DerSequence);
    }

    private static string ZipName(string version)
    {
        return $"LibreHardwareMonitor-{version}-win-{RuntimeInformation.ProcessArchitecture.ToString().ToLowerInvariant()}.zip";
    }

    /// <summary>
    /// Compares two versions such as 0.9.7-pre124 and 0.9.7. A release comes after its pre-releases, and pre-releases
    /// count by their number.
    /// </summary>
    /// <returns>Less than zero if the first is older, zero if equal or unreadable, more than zero if newer.</returns>
    public static int CompareVersions(string first, string second)
    {
        if (ParseVersion(first) is not { } a || ParseVersion(second) is not { } b)
            return 0;

        int result = a.Version.CompareTo(b.Version);
        return result != 0 ? result : a.PreRelease.CompareTo(b.PreRelease);
    }

    private static (Version Version, int PreRelease)? ParseVersion(string text)
    {
        Match match = VersionPattern().Match(text ?? string.Empty);
        if (!match.Success)
            return null;

        return (new Version(int.Parse(match.Groups[1].Value), int.Parse(match.Groups[2].Value), int.Parse(match.Groups[3].Value)),
                match.Groups[4].Success ? int.Parse(match.Groups[4].Value) : int.MaxValue);
    }

    [GeneratedRegex(@"^(\d+)\.(\d+)\.(\d+)(?:-pre(\d+))?$")]
    private static partial Regex VersionPattern();

    /// <summary>
    /// Copies every file of a folder over another, keeping the replaced files in a backup folder, and puts them back
    /// if a file cannot be written.
    /// </summary>
    private static void CopyWithRollback(string source, string target, string backup)
    {
        List<(string Target, string Backup)> done = [];
        try
        {
            foreach (string file in Directory.EnumerateFiles(source, "*", SearchOption.AllDirectories))
            {
                string relative = Path.GetRelativePath(source, file);
                string targetFile = Path.Combine(target, relative);
                string backupFile = null;
                if (File.Exists(targetFile))
                {
                    backupFile = Path.Combine(backup, relative);
                    Directory.CreateDirectory(Path.GetDirectoryName(backupFile)!);
                    File.Copy(targetFile, backupFile, true);
                }

                Directory.CreateDirectory(Path.GetDirectoryName(targetFile)!);
                done.Add((targetFile, backupFile));
                CopyWithRetry(file, targetFile);
            }
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            for (int i = done.Count - 1; i >= 0; i--)
            {
                try
                {
                    if (done[i].Backup is { } backupFile)
                        CopyWithRetry(backupFile, done[i].Target);
                    else
                        File.Delete(done[i].Target);
                }
                catch (Exception restoreException) when (restoreException is IOException or UnauthorizedAccessException)
                {
                    // The other files still go back.
                }
            }
        }
    }

    /// <summary>
    /// Copies a file, waiting a moment while a program such as a virus scanner still holds the target open.
    /// </summary>
    private static void CopyWithRetry(string source, string target)
    {
        for (int attempt = 1; ; attempt++)
        {
            try
            {
                File.Copy(source, target, true);
                return;
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException && attempt < 20)
            {
                Thread.Sleep(500);
            }
        }
    }

    private static HttpClient CreateClient()
    {
        HttpClient client = new() { Timeout = TimeSpan.FromMinutes(10) };
        client.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("HardwareBuddy", CurrentVersion));
        client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
        return client;
    }

    private static string GetReleasesUrl()
    {
#if UPDATE_TEST
        // Lets a build made with -p:UpdateTest=true test updates against a local copy of the release list. Other builds
        // ignore the variable, since any program of the user could set it for the app that runs as administrator.
        if (Environment.GetEnvironmentVariable("HARDWAREBUDDY_UPDATE_URL") is { Length: > 0 } url)
            return url;
#endif
        return ReleasesUrl;
    }
}
