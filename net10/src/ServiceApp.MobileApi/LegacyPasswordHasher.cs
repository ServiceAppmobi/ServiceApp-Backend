using System.Security.Cryptography;
namespace ServiceApp.MobileApi;
// ASP.NET Identity (legacy) PasswordHasher: 0x00|salt16|subkey32,
// PBKDF2-HMAC-SHA1 1000 iterations. New hashes use SAME v2 format so legacy
// and .NET 10 verify each other during parallel run. Core v3 (0x01) verified too.
public static class LegacyPasswordHasher
{
    public static string Hash(string password)
    {
        var salt = RandomNumberGenerator.GetBytes(16);
        var subkey = Rfc2898DeriveBytes.Pbkdf2(password, salt, 1000, HashAlgorithmName.SHA1, 32);
        var bytes = new byte[49]; bytes[0] = 0;
        Buffer.BlockCopy(salt, 0, bytes, 1, 16);
        Buffer.BlockCopy(subkey, 0, bytes, 17, 32);
        return Convert.ToBase64String(bytes);
    }
    public static bool Verify(string? hashed, string password)
    {
        if (string.IsNullOrEmpty(hashed) || string.IsNullOrEmpty(password)) return false;
        byte[] bytes; try { bytes = Convert.FromBase64String(hashed); } catch { return false; }
        if (bytes.Length == 49 && bytes[0] == 0)
        {
            var actual = Rfc2898DeriveBytes.Pbkdf2(password, bytes[1..17], 1000, HashAlgorithmName.SHA1, 32);
            return CryptographicOperations.FixedTimeEquals(actual, bytes[17..49]);
        }
        if (bytes.Length > 13 && bytes[0] == 1)
        {
            var prf = Be32(bytes,1); var iter = Be32(bytes,5); var saltLen = Be32(bytes,9);
            if (iter <= 0 || iter > 10000000 || saltLen <= 0 || 13 + saltLen >= bytes.Length) return false;
            var algo = prf switch { 0 => HashAlgorithmName.SHA1, 1 => HashAlgorithmName.SHA256, 2 => HashAlgorithmName.SHA512, _ => default };
            if (algo == default) return false;
            var expected = bytes[(13+saltLen)..];
            var actual = Rfc2898DeriveBytes.Pbkdf2(password, bytes[13..(13+saltLen)], iter, algo, expected.Length);
            return CryptographicOperations.FixedTimeEquals(actual, expected);
        }
        return false;
    }
    private static int Be32(byte[] b,int o)=>(b[o]<<24)|(b[o+1]<<16)|(b[o+2]<<8)|b[o+3];
}
