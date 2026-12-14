// SPDX-License-Identifier: MPL-2.0

using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Security.AccessControl;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Security.Principal;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Win32;

namespace LibreHardwareMonitor.Avalonia.UI.Services;

/// <summary>
/// How an installation of PawnIO ended.
/// </summary>
internal enum PawnIoInstallResult
{
    Failed,
    Installed,
    RestartNeeded
}

/// <summary>
/// Downloads the official PawnIO setup, checks that namazso signed it and runs it.
/// </summary>
[SupportedOSPlatform("windows")]
internal static class PawnIoInstaller
{
    private const string SetupUrl = "https://github.com/namazso/PawnIO.Setup/releases/latest/download/PawnIO_setup.exe";
    private const string Signer = "namazso.eu";

    /// <summary>
    /// Installs or updates PawnIO. Call it while no device holds PawnIO open, since an open driver cannot be replaced.
    /// </summary>
    /// <returns>Whether PawnIO 2.0 or later is in use afterwards, needs a restart of Windows, or failed.</returns>
    public static async Task<PawnIoInstallResult> InstallAsync()
    {
        string folder = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
        try
        {
            // The setup runs with administrator rights and loads libraries from its own folder.
            CreateAdministratorFolder(folder);
            string path = Path.Combine(folder, "PawnIO_setup.exe");

            using (CancellationTokenSource timeout = new(TimeSpan.FromMinutes(2)))
            using (HttpClient client = new())
            await using (Stream download = await client.GetStreamAsync(SetupUrl, timeout.Token))
            await using (FileStream file = File.Create(path))
            {
                await download.CopyToAsync(file, timeout.Token);
            }

            // The open handle keeps other programs from changing the file between the check and the start.
            await using (FileStream locked = new(path, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                if (!IsSignedBy(path, Signer))
                    return PawnIoInstallResult.Failed;

                using Process setup = Process.Start(new ProcessStartInfo(path, "-install") { UseShellExecute = false });
                if (setup is null)
                    return PawnIoInstallResult.Failed;

                await setup.WaitForExitAsync();

                // 3010 and 1641 are the usual codes of a setup that needs Windows to restart.
                if (setup.ExitCode is 3010 or 1641)
                    return PawnIoInstallResult.RestartNeeded;
            }

            // The setup ends with 183 when the same version is installed already, so the installed version decides.
            return InstalledVersion() >= new Version(2, 0) ? PawnIoInstallResult.Installed : PawnIoInstallResult.Failed;
        }
        catch (Exception exception) when (exception is HttpRequestException or IOException or UnauthorizedAccessException or
                                              Win32Exception or OperationCanceledException or CryptographicException)
        {
            return PawnIoInstallResult.Failed;
        }
        finally
        {
            try
            {
                Directory.Delete(folder, true);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                // A leftover setup in the temp folder does no harm.
            }
        }
    }

    /// <summary>
    /// Creates a folder that admits only administrators, so that other programs of the user cannot place a library in
    /// it for a program that runs from there with administrator rights.
    /// </summary>
    /// <param name="folder">The folder to create, which must not exist yet.</param>
    /// <returns>The folder.</returns>
    internal static string CreateAdministratorFolder(string folder)
    {
        if (Directory.Exists(folder))
            throw new IOException("The folder exists already.");

        DirectorySecurity security = new();
        security.SetAccessRuleProtection(true, false);

        // The owner may always change the access rules, so it must not be the user, which Windows can be set to make it.
        security.SetOwner(new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null));
        foreach (WellKnownSidType sid in new[] { WellKnownSidType.BuiltinAdministratorsSid, WellKnownSidType.LocalSystemSid })
        {
            security.AddAccessRule(new FileSystemAccessRule(new SecurityIdentifier(sid, null), FileSystemRights.FullControl,
                InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit, PropagationFlags.None, AccessControlType.Allow));
        }

        security.CreateDirectory(folder);
        return folder;
    }

    /// <summary>
    /// Reads the installed PawnIO version again, since the library reads it only once at start.
    /// </summary>
    private static Version InstalledVersion()
    {
        using RegistryKey baseKey = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64);
        using RegistryKey key = baseKey.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\PawnIO");
        return Version.TryParse(key?.GetValue("DisplayVersion") as string, out Version version) ? version : null;
    }

    /// <summary>
    /// Checks that the file carries a valid Authenticode signature whose signer has the given name and whose certificates
    /// are not revoked.
    /// </summary>
    private static bool IsSignedBy(string path, string signer)
    {
        WinTrustFileInfo fileInfo = new() { Size = (uint)Marshal.SizeOf<WinTrustFileInfo>(), FilePath = path };
        IntPtr filePointer = Marshal.AllocHGlobal(Marshal.SizeOf<WinTrustFileInfo>());
        try
        {
            Marshal.StructureToPtr(fileInfo, filePointer, false);
            WinTrustData data = new()
            {
                Size = (uint)Marshal.SizeOf<WinTrustData>(),
                UiChoice = 2, // WTD_UI_NONE
                RevocationChecks = 1, // WTD_REVOKE_WHOLECHAIN: a revoked certificate of the signer or its issuer fails
                UnionChoice = 1, // WTD_CHOICE_FILE
                File = filePointer
            };

            Guid action = new("00AAC56B-CD44-11d0-8CC2-00C04FC295EE"); // WINTRUST_ACTION_GENERIC_VERIFY_V2
            if (WinVerifyTrust(IntPtr.Zero, ref action, ref data) != 0)
                return false;
        }
        finally
        {
            Marshal.DestroyStructure<WinTrustFileInfo>(filePointer);
            Marshal.FreeHGlobal(filePointer);
        }

        // The certificate loader that replaces this method reads no signer from a signed file.
#pragma warning disable SYSLIB0057
        using X509Certificate2 certificate = new(X509Certificate.CreateFromSignedFile(path));
#pragma warning restore SYSLIB0057
        return certificate.GetNameInfo(X509NameType.SimpleName, false) == signer;
    }

    [DllImport("wintrust.dll", ExactSpelling = true)]
    private static extern int WinVerifyTrust(IntPtr window, ref Guid action, ref WinTrustData data);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct WinTrustFileInfo
    {
        public uint Size;
        [MarshalAs(UnmanagedType.LPWStr)] public string FilePath;
        public IntPtr File;
        public IntPtr KnownSubject;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct WinTrustData
    {
        public uint Size;
        public IntPtr PolicyCallbackData;
        public IntPtr SipClientData;
        public uint UiChoice;
        public uint RevocationChecks;
        public uint UnionChoice;
        public IntPtr File;
        public uint StateAction;
        public IntPtr StateData;
        public IntPtr UrlReference;
        public uint ProviderFlags;
        public uint UiContext;
        public IntPtr SignatureSettings;
    }
}
