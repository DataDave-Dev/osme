// SPDX-License-Identifier: LGPL-3.0-or-later
using System.Security.AccessControl;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Security.Principal;

namespace Osme.Host;

/// <summary>
/// The certificate the installation makes for itself, so the server only speaks over an
/// encrypted connection without anyone installing or configuring anything (change 0-2-1,
/// decisions 5 and 16). Self-signed: each browser warns once and remembers it while it lasts.
/// </summary>
public sealed class InstallationCertificate(string dataPath, TimeProvider clock, ILogger logger)
{
    public const string FileName = "osme-certificate.pfx";

    /// <summary>
    /// The same certificate without its key: what the installer of Windows tells the machine to
    /// trust (change 0-5-1, decision 9).
    /// </summary>
    public const string PublicFileName = "osme-certificate.cer";

    private const int YearsOfLife = 2;
    private static readonly TimeSpan RenewBefore = TimeSpan.FromDays(30);
    private static readonly TimeSpan CheckEvery = TimeSpan.FromHours(24);

    private const string ServerAuthentication = "1.3.6.1.5.5.7.3.1";

    private readonly Lock _gate = new();
    private volatile X509Certificate2? _current;

    private string FilePath => Path.Combine(dataPath, FileName);

    /// <summary>The certificate to serve right now. Kestrel asks on every connection, so a renewal needs no restart.</summary>
    public X509Certificate2 Current => _current ?? throw new InvalidOperationException("Ensure() has not run yet.");

    /// <summary>
    /// Loads the certificate, making it when there is none, and makes a new one when the one
    /// there has less than thirty days left. A file that cannot be read stops the start: it is
    /// never replaced silently.
    /// </summary>
    public void Ensure()
    {
        lock (_gate)
        {
            var now = clock.GetUtcNow();
            var certificate = _current ?? Load();

            if (certificate is null)
            {
                certificate = Create(now);
                logger.LogInformation(
                    "Created the certificate of this installation, valid until {NotAfter:yyyy-MM-dd}, in {Path}",
                    certificate.NotAfter.ToUniversalTime(), FilePath);
            }
            else if (certificate.NotAfter.ToUniversalTime() - now.UtcDateTime < RenewBefore)
            {
                certificate = Create(now);
                logger.LogWarning(
                    "Renewed the certificate of this installation, valid until {NotAfter:yyyy-MM-dd}. Browsers will warn once more",
                    certificate.NotAfter.ToUniversalTime());
            }

            _current = certificate;
            WritePublicHalf(certificate);
        }
    }

    private void WritePublicHalf(X509Certificate2 certificate)
    {
        var path = Path.Combine(dataPath, PublicFileName);
        if (!File.Exists(path) || !File.ReadAllBytes(path).AsSpan().SequenceEqual(certificate.RawData))
            File.WriteAllBytes(path, certificate.RawData);
    }

    /// <summary>Looks at the certificate once a day while the server runs.</summary>
    public async Task CheckDailyAsync(CancellationToken stopping)
    {
        using var timer = new PeriodicTimer(CheckEvery, clock);
        try
        {
            while (await timer.WaitForNextTickAsync(stopping))
            {
                try
                {
                    Ensure();
                }
                catch (Exception failure) when (failure is IOException or CryptographicException or UnauthorizedAccessException)
                {
                    // The one in use keeps serving; tomorrow it is tried again.
                    logger.LogError(failure, "The certificate of this installation could not be renewed");
                }
            }
        }
        catch (OperationCanceledException)
        {
            // The server is stopping.
        }
    }

    private X509Certificate2? Load()
    {
        if (!File.Exists(FilePath)) return null;
        try
        {
            return X509CertificateLoader.LoadPkcs12FromFile(FilePath, password: null);
        }
        catch (CryptographicException failure)
        {
            throw new InvalidOperationException(
                $"{FilePath} is not a certificate this server can read. Delete it to have a new one made at the next start.", failure);
        }
    }

    private X509Certificate2 Create(DateTimeOffset now)
    {
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var request = new CertificateRequest($"CN={Environment.MachineName}", key, HashAlgorithmName.SHA256);

        // The name of the machine and localhost; no addresses, which change with the network.
        var names = new SubjectAlternativeNameBuilder();
        names.AddDnsName(Environment.MachineName);
        names.AddDnsName("localhost");
        request.CertificateExtensions.Add(names.Build());
        request.CertificateExtensions.Add(new X509BasicConstraintsExtension(false, false, 0, critical: true));
        request.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.DigitalSignature, critical: true));
        request.CertificateExtensions.Add(
            new X509EnhancedKeyUsageExtension([new Oid(ServerAuthentication)], critical: false));

        // One day back, so a device whose clock runs a little behind does not see it as not yet valid.
        using var made = request.CreateSelfSigned(now.AddDays(-1), now.AddYears(YearsOfLife));
        var pfx = made.Export(X509ContentType.Pkcs12);

        Directory.CreateDirectory(dataPath);
        // Written aside and moved over, so the file is never half a certificate nor readable by others.
        var aside = FilePath + ".new";
        File.Delete(aside);
        using (var file = CreateRestricted(aside))
            file.Write(pfx);
        File.Move(aside, FilePath, overwrite: true);

        return X509CertificateLoader.LoadPkcs12FromFile(FilePath, password: null);
    }

    /// <summary>A new file only whoever runs the server can read: it holds the private key.</summary>
    private static FileStream CreateRestricted(string path)
    {
        if (!OperatingSystem.IsWindows())
            return new FileStream(path, new FileStreamOptions
            {
                Mode = FileMode.CreateNew,
                Access = FileAccess.Write,
                UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite,
            });

        // No inheritance from the folder: only this account, SYSTEM and the administrators.
        var security = new FileSecurity();
        security.SetAccessRuleProtection(isProtected: true, preserveInheritance: false);
        foreach (var who in new[]
        {
            WindowsIdentity.GetCurrent().User!,
            new SecurityIdentifier(WellKnownSidType.LocalSystemSid, null),
            new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null),
        })
            security.AddAccessRule(new FileSystemAccessRule(who, FileSystemRights.FullControl, AccessControlType.Allow));

        return new FileInfo(path).Create(
            FileMode.CreateNew, FileSystemRights.Write, FileShare.None, bufferSize: 4096, FileOptions.None, security);
    }
}
