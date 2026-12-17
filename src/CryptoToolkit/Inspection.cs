using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text.Json;

namespace CryptoToolkit.Desktop;

public static class Inspection
{
    public static Workbench View(Tool tool) => new(tool, ["JWT header and claims", "X.509 certificate (PEM or Base64 DER)"],
        (op,text,_,_)=>Decode(op.StartsWith("JWT"),text.Trim()),
        "Inspection only. Tokens are unverified and certificates are not checked against trust stores. Never paste a private key.");

    public static string Decode(bool jwt,string text)
    {
        if (text.Length > 131072) throw new UserError("Input exceeds 128 Ki characters.");
        if (jwt)
        {
            if (text.Split('.') is not [var header,var claims,_]) throw new UserError("Expected a three-part JWT.");
            static string Json(string s)
            {
                if (!s.All(c=>char.IsAsciiLetterOrDigit(c)||c is '-' or '_')) throw new FormatException();
                var bytes=Convert.FromBase64String(s.Replace('-','+').Replace('_','/').PadRight((s.Length+3)/4*4,'='));
                using var doc=JsonDocument.Parse(bytes,new() { MaxDepth=16, AllowDuplicateProperties=false });
                if (doc.RootElement.ValueKind!=JsonValueKind.Object) throw new FormatException();
                return JsonSerializer.Serialize(doc.RootElement,new JsonSerializerOptions { WriteIndented=true });
            }
            return $"UNVERIFIED HEADER\n{Json(header)}\n\nUNVERIFIED CLAIMS\n{Json(claims)}";
        }
        using var cert=text.StartsWith("-----BEGIN CERTIFICATE-----",StringComparison.Ordinal)
            ? X509Certificate2.CreateFromPem(text) : X509CertificateLoader.LoadCertificate(Convert.FromBase64String(text));
        return $"INSPECTION ONLY · CHAIN AND IDENTITY UNVERIFIED\nSubject    {cert.Subject}\nIssuer     {cert.Issuer}\nSerial     {cert.SerialNumber}\nFrom       {cert.NotBefore:u}\nUntil      {cert.NotAfter:u}\nAlgorithm  {cert.SignatureAlgorithm.FriendlyName}\nSHA-256    {cert.GetCertHashString(HashAlgorithmName.SHA256)}";
    }
}
