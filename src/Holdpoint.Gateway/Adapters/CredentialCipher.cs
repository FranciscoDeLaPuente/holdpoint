using System.Security.Cryptography;
using System.Text;

namespace Holdpoint.Gateway.Adapters;

/// <summary>
/// Cifra y descifra la credencial de un servidor con AES-GCM (AD-10): nonce de 12 bytes, texto cifrado y etiqueta de 16.
/// La clave es el SHA-256 de HP_GATEWAY_CREDENTIAL_KEY.
/// </summary>
public sealed class CredentialCipher
{
    private const int NonceSize = 12;
    private const int TagSize = 16;
    private readonly byte[] _key;

    /// <summary>Crea el cifrador con la clave derivada del secreto.</summary>
    /// <param name="secret">Valor de <c>HP_GATEWAY_CREDENTIAL_KEY</c>; la clave AES es su SHA-256 (32 bytes).</param>
    public CredentialCipher(string secret) => _key = SHA256.HashData(Encoding.UTF8.GetBytes(secret));

    /// <summary>Cifra una credencial con un nonce aleatorio nuevo.</summary>
    /// <param name="credential">Credencial en claro.</param>
    /// <returns>Nonce (12 bytes), texto cifrado y etiqueta (16 bytes), en ese orden.</returns>
    public byte[] Encrypt(string credential)
    {
        var plain = Encoding.UTF8.GetBytes(credential);
        var result = new byte[NonceSize + plain.Length + TagSize];
        var nonce = result.AsSpan(0, NonceSize);
        RandomNumberGenerator.Fill(nonce);
        using var aes = new AesGcm(_key, TagSize);
        aes.Encrypt(nonce, plain, result.AsSpan(NonceSize, plain.Length), result.AsSpan(NonceSize + plain.Length, TagSize));
        return result;
    }

    /// <summary>Descifra una credencial guardada con <see cref="Encrypt"/>.</summary>
    /// <param name="encrypted">Nonce, texto cifrado y etiqueta.</param>
    /// <returns>La credencial en claro.</returns>
    /// <exception cref="CryptographicException">La clave no es la que la cifró, o los datos están dañados.</exception>
    public string Decrypt(byte[] encrypted)
    {
        var length = encrypted.Length - NonceSize - TagSize;
        if (length < 0)
        {
            throw new CryptographicException("The encrypted credential is too short.");
        }
        var plain = new byte[length];
        using var aes = new AesGcm(_key, TagSize);
        aes.Decrypt(
            encrypted.AsSpan(0, NonceSize), encrypted.AsSpan(NonceSize, length),
            encrypted.AsSpan(NonceSize + length, TagSize), plain);
        return Encoding.UTF8.GetString(plain);
    }
}
