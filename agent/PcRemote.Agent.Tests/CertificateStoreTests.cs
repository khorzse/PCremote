using PcRemote.Agent.Pairing;

namespace PcRemote.Agent.Tests;

public sealed class CertificateStoreTests : IDisposable
{
    private readonly TempDirectory _dir = new();

    public void Dispose() => _dir.Dispose();

    [Fact]
    public void FirstCallCreatesFiles_SecondCallReloadsSameCertificate()
    {
        using var first = CertificateStore.LoadOrCreate(_dir.Path);
        Assert.True(File.Exists(Path.Combine(_dir.Path, "agent.pfx")));
        Assert.True(File.Exists(Path.Combine(_dir.Path, "agent.key")));

        using var second = CertificateStore.LoadOrCreate(_dir.Path);
        Assert.Equal(CertificateStore.Fingerprint(first), CertificateStore.Fingerprint(second));
    }

    [Fact]
    public void Certificate_HasPrivateKeyAndExpectedSubject()
    {
        using var cert = CertificateStore.LoadOrCreate(_dir.Path);
        Assert.True(cert.HasPrivateKey);
        Assert.Equal("CN=PcRemote Agent", cert.Subject);
        Assert.True(cert.NotAfter > DateTime.Now.AddYears(9));
    }

    [Fact]
    public void Fingerprint_Is64LowercaseHexDigits()
    {
        using var cert = CertificateStore.LoadOrCreate(_dir.Path);
        Assert.Matches("^[0-9a-f]{64}$", CertificateStore.Fingerprint(cert));
    }

    [Fact]
    public void KeyFile_DoesNotContainPlainPassword()
    {
        using var _ = CertificateStore.LoadOrCreate(_dir.Path);
        Assert.NotEqual(32, File.ReadAllBytes(Path.Combine(_dir.Path, "agent.key")).Length);
    }
}
