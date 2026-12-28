// SPDX-License-Identifier: LGPL-3.0-or-later
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Osme.Host;

namespace Osme.Tests;

/// <summary>The certificate the installation makes for itself (change 0-2-1, decisions 5 and 16).</summary>
public sealed class InstallationCertificateTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "osme-cert-" + Guid.NewGuid().ToString("N"));
    private readonly TestClock _clock = new() { Now = DateTimeOffset.UtcNow };
    private readonly CapturingLogger _log = new();

    private string FilePath => Path.Combine(_folder, InstallationCertificate.FileName);

    private InstallationCertificate Start()
    {
        var certificate = new InstallationCertificate(_folder, _clock, _log);
        certificate.Ensure();
        return certificate;
    }

    public void Dispose()
    {
        if (Directory.Exists(_folder)) Directory.Delete(_folder, recursive: true);
    }

    [Fact]
    public void The_first_start_makes_the_certificate_in_the_data_folder_which_it_creates()
    {
        Assert.False(Directory.Exists(_folder));

        var certificate = Start().Current;

        Assert.Equal("osme-certificate.pfx", InstallationCertificate.FileName);
        Assert.True(File.Exists(FilePath));
        Assert.True(certificate.HasPrivateKey);
    }

    [Fact]
    public void It_is_ECDSA_P256_for_the_name_of_the_machine_and_localhost_and_for_no_address()
    {
        var certificate = Start().Current;

        using var key = certificate.GetECDsaPublicKey();
        Assert.NotNull(key);
        Assert.Equal(256, key.KeySize);
        Assert.Equal(ECCurve.NamedCurves.nistP256.Oid.Value, key.ExportParameters(false).Curve.Oid.Value);

        var names = certificate.Extensions.OfType<X509SubjectAlternativeNameExtension>().Single();
        Assert.Equal(
            new[] { Environment.MachineName, "localhost" }.Order(StringComparer.OrdinalIgnoreCase),
            names.EnumerateDnsNames().Order(StringComparer.OrdinalIgnoreCase));
        Assert.Empty(names.EnumerateIPAddresses());

        // For serving, and not for signing other certificates.
        Assert.Contains("1.3.6.1.5.5.7.3.1", certificate.Extensions.OfType<X509EnhancedKeyUsageExtension>().Single()
            .EnhancedKeyUsages.Cast<Oid>().Select(o => o.Value));
        Assert.False(certificate.Extensions.OfType<X509BasicConstraintsExtension>().Single().CertificateAuthority);
    }

    [Fact]
    public void To_be_trusted_it_is_given_without_its_key_and_is_the_one_in_use()
    {
        var certificate = Start().Current;

        var given = InstallationCertificate.ToTrust(_folder).Split(' ');

        Assert.Equal(certificate.Thumbprint, given[0]);
        using var read = X509CertificateLoader.LoadCertificate(Convert.FromBase64String(given[1]));
        Assert.Equal(certificate.Thumbprint, read.Thumbprint);
        Assert.False(read.HasPrivateKey);
    }

    [Theory]
    [InlineData("one that signs others")]
    [InlineData("one for another place")]
    [InlineData("one for anything")]
    [InlineData("one that says nothing")]
    public void One_that_could_pass_for_something_else_is_not_given_to_be_trusted(string which)
    {
        // Whoever took over the server could write it in its folder, and the installer runs as an administrator.
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var request = new CertificateRequest($"CN={Environment.MachineName}", key, HashAlgorithmName.SHA256);
        var names = new SubjectAlternativeNameBuilder();
        names.AddDnsName(Environment.MachineName);
        names.AddDnsName("localhost");
        if (which == "one for another place") names.AddDnsName("bank.example");
        if (which != "one that says nothing")
        {
            request.CertificateExtensions.Add(names.Build());
            request.CertificateExtensions.Add(new X509BasicConstraintsExtension(which == "one that signs others", false, 0, critical: true));
            request.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.DigitalSignature, critical: true));
            if (which != "one for anything")
                request.CertificateExtensions.Add(new X509EnhancedKeyUsageExtension([new Oid("1.3.6.1.5.5.7.3.1")], critical: false));
        }
        using var made = request.CreateSelfSigned(_clock.Now.AddDays(-1), _clock.Now.AddYears(2));
        Directory.CreateDirectory(_folder);
        File.WriteAllBytes(FilePath, made.Export(X509ContentType.Pkcs12));

        Assert.Throws<InvalidOperationException>(() => InstallationCertificate.ToTrust(_folder));
    }

    [Fact]
    public void It_lasts_two_years()
    {
        var certificate = Start().Current;

        Assert.InRange(certificate.NotBefore.ToUniversalTime(), _clock.Now.UtcDateTime.AddDays(-2), _clock.Now.UtcDateTime);
        Assert.InRange(
            certificate.NotAfter.ToUniversalTime(),
            _clock.Now.UtcDateTime.AddYears(2).AddMinutes(-1), _clock.Now.UtcDateTime.AddYears(2).AddMinutes(1));
    }

    [Fact]
    public void A_second_start_keeps_the_same_certificate()
    {
        var first = Start().Current.Thumbprint;
        _clock.Advance(TimeSpan.FromDays(200));

        var second = Start().Current.Thumbprint;

        Assert.Equal(first, second);
    }

    [Fact]
    public void With_more_than_thirty_days_left_it_is_kept_and_with_less_it_is_made_anew()
    {
        var first = Start().Current;
        var daysOfLife = (first.NotAfter.ToUniversalTime() - _clock.Now.UtcDateTime).TotalDays;

        _clock.Advance(TimeSpan.FromDays(daysOfLife - 31));
        Assert.Equal(first.Thumbprint, Start().Current.Thumbprint);

        _clock.Advance(TimeSpan.FromDays(2));
        var renewed = Start().Current;

        Assert.NotEqual(first.Thumbprint, renewed.Thumbprint);
        Assert.True(renewed.NotAfter.ToUniversalTime() > _clock.Now.UtcDateTime.AddDays(700));
        // The new one is the one that stays on disk.
        Assert.Equal(renewed.Thumbprint, Start().Current.Thumbprint);
    }

    /// <summary>
    /// Runs the daily check while the clock moves, then stops it and waits for it to end: a tick
    /// that had come due is attended before the stop is seen, so nothing here waits for real time.
    /// </summary>
    private async Task CheckWhileAsync(InstallationCertificate certificate, TimeSpan time)
    {
        using var stopping = new CancellationTokenSource();
        var checking = certificate.CheckDailyAsync(stopping.Token);
        _clock.Advance(time);
        await stopping.CancelAsync();
        await checking.WaitAsync(TimeSpan.FromSeconds(30));
    }

    [Fact]
    public async Task The_daily_check_swaps_the_certificate_without_restarting()
    {
        var certificate = Start();
        var first = certificate.Current.Thumbprint;

        // A day goes by with the certificate far from its end: the check runs and keeps it.
        await CheckWhileAsync(certificate, TimeSpan.FromDays(1));
        Assert.Equal(first, certificate.Current.Thumbprint);

        _clock.Advance(TimeSpan.FromDays(719)); // 720 of 730: ten days left, and nobody has looked

        // The check does not look when it starts, nor before a whole day has gone by.
        await CheckWhileAsync(certificate, TimeSpan.FromHours(24) - TimeSpan.FromSeconds(1));
        Assert.Equal(first, certificate.Current.Thumbprint);

        await CheckWhileAsync(certificate, TimeSpan.FromHours(24));

        Assert.NotEqual(first, certificate.Current.Thumbprint);
        Assert.Equal(certificate.Current.Thumbprint, Start().Current.Thumbprint);
    }

    [Fact]
    public async Task A_check_that_fails_leaves_the_certificate_in_use_and_the_next_day_tries_again()
    {
        var certificate = Start();
        var first = certificate.Current.Thumbprint;
        _clock.Advance(TimeSpan.FromDays(720));

        // The data folder cannot be written: a file stands where the new certificate is written aside.
        Directory.CreateDirectory(FilePath + ".new");
        File.WriteAllText(Path.Combine(FilePath + ".new", "in the way"), "");
        await CheckWhileAsync(certificate, TimeSpan.FromHours(24));

        Assert.Equal(first, certificate.Current.Thumbprint);
        Assert.Contains(_log.Entries, e => e.Level == Microsoft.Extensions.Logging.LogLevel.Error && e.Message.Contains("could not be renewed"));

        Directory.Delete(FilePath + ".new", recursive: true);
        await CheckWhileAsync(certificate, TimeSpan.FromHours(24));

        Assert.NotEqual(first, certificate.Current.Thumbprint);
    }

    [Fact]
    public void The_file_can_only_be_read_by_whoever_runs_the_server()
    {
        Start();

        if (OperatingSystem.IsWindows())
        {
            var security = new FileInfo(FilePath).GetAccessControl();
            Assert.True(security.AreAccessRulesProtected); // nothing inherited from the folder
            // A loop, not a lambda: the compiler only sees the Windows check around plain statements.
            var allowed = new List<string>();
            foreach (System.Security.AccessControl.FileSystemAccessRule rule in
                     security.GetAccessRules(true, true, typeof(System.Security.Principal.SecurityIdentifier)))
                allowed.Add(rule.IdentityReference.Value);
            allowed.Sort(StringComparer.Ordinal);
            var expected = new[]
            {
                System.Security.Principal.WindowsIdentity.GetCurrent().User!.Value,
                new System.Security.Principal.SecurityIdentifier(System.Security.Principal.WellKnownSidType.LocalSystemSid, null).Value,
                new System.Security.Principal.SecurityIdentifier(System.Security.Principal.WellKnownSidType.BuiltinAdministratorsSid, null).Value,
            }.Distinct().Order(StringComparer.Ordinal).ToList();
            Assert.Equal(expected, allowed);
        }
        else
        {
            Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite, File.GetUnixFileMode(FilePath));
        }
    }

    [Fact]
    public void A_renewed_certificate_keeps_the_restricted_permissions()
    {
        Start();
        _clock.Advance(TimeSpan.FromDays(725));
        Start();

        if (OperatingSystem.IsWindows())
            Assert.True(new FileInfo(FilePath).GetAccessControl().AreAccessRulesProtected);
        else
            Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite, File.GetUnixFileMode(FilePath));
    }

    [Fact]
    public void The_file_carries_the_key_and_has_no_password()
    {
        Start();

        using var loaded = X509CertificateLoader.LoadPkcs12FromFile(FilePath, password: null);

        Assert.True(loaded.HasPrivateKey);
        using var key = loaded.GetECDsaPrivateKey();
        Assert.NotNull(key);
    }

    [Fact]
    public void A_file_that_is_not_a_certificate_stops_the_start_instead_of_being_replaced()
    {
        Directory.CreateDirectory(_folder);
        File.WriteAllText(FilePath, "not a certificate");

        var failure = Assert.Throws<InvalidOperationException>(() => Start());

        Assert.Contains(FilePath, failure.Message);
        Assert.Equal("not a certificate", File.ReadAllText(FilePath));
    }
}
