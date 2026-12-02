using System.Security.Cryptography;
using System.Text;

namespace Hongdal.Branch.Infrastructure;

// 계좌 · 주민번호 · 이름 · 전화를 DB에 넣기 전에 잠근다. Mirror의 AesGcmIsmsPProtectedDataCryptoService와 같은 방식
//  (AES-256-GCM, 칸 이름을 부가 데이터로 → 다른 칸으로 옮겨 붙인 값은 풀리지 않음). 열쇠는 DB 밖(설정 · 비밀 저장소).
public sealed class FieldProtector
{
    public const string Prefix = "hbr:aes-256-gcm:v1:";
    private readonly byte[] key;

    public FieldProtector(byte[] key)
    {
        if (key.Length != 32) throw new ArgumentException("열쇠는 32바이트(AES-256)여야 합니다.", nameof(key));
        this.key = key;
    }

    public static FieldProtector FromBase64(string base64) => new(Convert.FromBase64String(base64));

    // 파일(서류 사진)용 — nonce(12) + tag(16) + cipher
    public byte[] ProtectBytes(string field, byte[] plain)
    {
        var nonce = RandomNumberGenerator.GetBytes(12);
        var cipher = new byte[plain.Length];
        var tag = new byte[16];
        using var aes = new AesGcm(key, 16);
        aes.Encrypt(nonce, plain, cipher, tag, Encoding.UTF8.GetBytes(field));
        return [.. nonce, .. tag, .. cipher];
    }

    public byte[] UnprotectBytes(string field, byte[] stored)
    {
        if (stored.Length < 28) throw new CryptographicException("잠긴 파일의 모양이 틀립니다.");
        var plain = new byte[stored.Length - 28];
        using var aes = new AesGcm(key, 16);
        aes.Decrypt(stored.AsSpan(0, 12), stored.AsSpan(28), stored.AsSpan(12, 16), plain, Encoding.UTF8.GetBytes(field));
        return plain;
    }

    public string? Protect(string field, string? value)
    {
        if (string.IsNullOrEmpty(value)) return value;
        var nonce = RandomNumberGenerator.GetBytes(12);
        var plain = Encoding.UTF8.GetBytes(value);
        var cipher = new byte[plain.Length];
        var tag = new byte[16];
        using var aes = new AesGcm(key, 16);
        aes.Encrypt(nonce, plain, cipher, tag, Encoding.UTF8.GetBytes(field));
        return Prefix + string.Join('.', Convert.ToBase64String(nonce), Convert.ToBase64String(tag), Convert.ToBase64String(cipher));
    }

    public string? Unprotect(string field, string? value)
    {
        if (string.IsNullOrEmpty(value)) return value;
        if (!value.StartsWith(Prefix, StringComparison.Ordinal)) throw new CryptographicException("잠긴 값이 아닙니다.");
        var parts = value[Prefix.Length..].Split('.');
        if (parts.Length != 3) throw new CryptographicException("잠긴 값의 모양이 틀립니다.");
        var nonce = Convert.FromBase64String(parts[0]);
        var tag = Convert.FromBase64String(parts[1]);
        var cipher = Convert.FromBase64String(parts[2]);
        var plain = new byte[cipher.Length];
        using var aes = new AesGcm(key, 16);
        aes.Decrypt(nonce, cipher, tag, plain, Encoding.UTF8.GetBytes(field));
        return Encoding.UTF8.GetString(plain);
    }
}
