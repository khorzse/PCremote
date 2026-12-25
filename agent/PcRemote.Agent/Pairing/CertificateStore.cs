using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

namespace PcRemote.Agent.Pairing;

public static class CertificateStore
{
    private const string PfxFile = "agent.pfx";
    private const string KeyFile = "agent.key";

    public static X509Certificate2 LoadOrCreate(string directory)
    {
        Directory.CreateDirectory(directory);
        var pfxPath = Path.Combine(directory, PfxFile);
        var keyPath = Path.Combine(directory, KeyFile);

        if (File.Exists(pfxPath) && File.Exists(keyPath))
        {
            // A PFX jelszava véletlen, és a Windows DPAPI a jelenlegi felhasználóhoz köti. A fájlok átmásolása
            // önmagában nem elég a privát kulcs használatához.
            var passwordBytes = ProtectedData.Unprotect(File.ReadAllBytes(keyPath), null, DataProtectionScope.CurrentUser);
            return X509CertificateLoader.LoadPkcs12FromFile(pfxPath, Convert.ToBase64String(passwordBytes));
        }

        return Create(pfxPath, keyPath);
    }

    // Az ujjlenyomat a teljes DER-tanúsítvány SHA-256 kivonata, kisbetűs hexában, elválasztók nélkül. Ugyanez az alak
    // kerül a QR-kódba és a telefonos ellenőrzésbe.
    public static string Fingerprint(X509Certificate2 certificate) =>
        Convert.ToHexStringLower(SHA256.HashData(certificate.RawData));

    private static X509Certificate2 Create(string pfxPath, string keyPath)
    {
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var request = new CertificateRequest("CN=PcRemote Agent", key, HashAlgorithmName.SHA256);
        request.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.DigitalSignature, critical: true));
        request.CertificateExtensions.Add(new X509EnhancedKeyUsageExtension(
            new OidCollection { new Oid("1.3.6.1.5.5.7.3.1") }, critical: false));

        var now = DateTimeOffset.UtcNow;
        using var created = request.CreateSelfSigned(now.AddDays(-1), now.AddYears(10));

        var passwordBytes = RandomNumberGenerator.GetBytes(32);
        var password = Convert.ToBase64String(passwordBytes);
        var pfx = created.Export(X509ContentType.Pfx, password);
        File.WriteAllBytes(keyPath, ProtectedData.Protect(passwordBytes, null, DataProtectionScope.CurrentUser));
        File.WriteAllBytes(pfxPath, pfx);

        // A tanúsítvány P-256 ECDSA-kulccsal és szerverhitelesítési célra készül. Mentés után PFX-ből töltjük vissza,
        // mert ezt a Windowson futó TLS-réteg biztosan tudja használni.
        return X509CertificateLoader.LoadPkcs12(pfx, password);
    }
}
