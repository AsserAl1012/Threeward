using System.Buffers.Binary;
using System.Security.Cryptography;
using Org.BouncyCastle.Math.EC.Rfc7748;

namespace PassVault.Core.Sync;

/// <summary>
/// How two devices that hold the same secret key prove that to each other, and seal what they say after it:
/// the Noise handshake NNpsk0. It is a published one (noiseprotocol.org, revision 34), followed step by step
/// and tested against public values: tests/sync-vectors.json. The short names are the ones in its description.
/// </summary>
public sealed class Noise
{
    /// <summary>What a message grows by when it is sealed, and the length of a public key.</summary>
    public const int Tag = 16, KeySize = 32;

    private readonly byte[] _private, _public = new byte[KeySize];
    private byte[] _h, _ck;
    private byte[]? _theirPublic;
    private bool _said;
    private Cipher _handshake, _mine = null!, _theirs = null!;

    /// <param name="privateKey">For the tests only. Otherwise a new one for every connection.</param>
    public Noise(byte[] psk, byte[] prologue, byte[]? privateKey = null)
    {
        _private = privateKey ?? RandomNumberGenerator.GetBytes(KeySize);
        X25519.ScalarMultBase(_private, 0, _public, 0);

        _h = _ck = "Noise_NNpsk0_25519_AESGCM_SHA256"u8.ToArray();   // 32 bytes long, so it is not hashed
        MixHash(prologue);
        var keys = Hkdf(_ck, psk, 3);   // psk: MixKeyAndHash
        _ck = keys[..32];
        MixHash(keys[32..64]);
        _handshake = new Cipher(keys[64..]);
    }

    /// <summary>This side's message of the handshake, with something to say in it. The one who starts says it first.</summary>
    public byte[] Say(byte[] payload)
    {
        MixPublic(_public);
        _said = true;
        if (_theirPublic is not null) MixKey(Agree());
        var box = _handshake.Seal(payload, _h);
        MixHash(box);
        if (_theirPublic is not null) Split(started: false);
        return [.. _public, .. box];
    }

    /// <summary>The other side's message of the handshake. CryptographicException when it does not hold the same key.</summary>
    public byte[] Hear(byte[] message)
    {
        if (message.Length < KeySize + Tag) throw new CryptographicException("This is no handshake.");
        _theirPublic = message[..KeySize];
        MixPublic(_theirPublic);
        if (_said) MixKey(Agree());
        var box = message[KeySize..];
        var payload = _handshake.Open(box, _h);
        MixHash(box);
        if (_said) Split(started: true);
        return payload;
    }

    /// <summary>After the handshake. Every message has the next number in it, so none can be left out, repeated or moved.</summary>
    public byte[] Seal(byte[] message) => _mine.Seal(message, []);

    public byte[] Open(byte[] box) => _theirs.Open(box, []);

    private void MixHash(byte[] data) => _h = SHA256.HashData([.. _h, .. data]);

    private void MixPublic(byte[] key)   // e, in a handshake with a psk
    {
        MixHash(key);
        MixKey(key);
    }

    private void MixKey(byte[] input)
    {
        var keys = Hkdf(_ck, input, 2);
        _ck = keys[..32];
        _handshake = new Cipher(keys[32..]);
    }

    private byte[] Agree()   // ee
    {
        var shared = new byte[KeySize];
        bool usable = X25519.CalculateAgreement(_private, 0, _theirPublic!, 0, shared, 0);
        CryptographicOperations.ZeroMemory(_private);   // so nobody can open a recording of this later
        return usable ? shared : throw new CryptographicException("That is no usable public key.");
    }

    private void Split(bool started)
    {
        var keys = Hkdf(_ck, [], 2);
        Cipher starter = new(keys[..32]), other = new(keys[32..]);
        (_mine, _theirs) = started ? (starter, other) : (other, starter);
    }

    private static byte[] Hkdf(byte[] ck, byte[] input, int keys) => HKDF.DeriveKey(HashAlgorithmName.SHA256, input, 32 * keys, ck);

    /// <summary>One key, and the number of its next message.</summary>
    private sealed class Cipher(byte[] key)
    {
        private ulong _n;

        public byte[] Seal(byte[] plain, byte[] ad)
        {
            var box = new byte[plain.Length + Tag];
            using var aes = new AesGcm(key, Tag);
            aes.Encrypt(Next(), plain, box.AsSpan(0, plain.Length), box.AsSpan(plain.Length), ad);
            return box;
        }

        public byte[] Open(byte[] box, byte[] ad)
        {
            if (box.Length < Tag) throw new CryptographicException("This is too short to be a message.");
            var plain = new byte[box.Length - Tag];
            using var aes = new AesGcm(key, Tag);
            aes.Decrypt(Next(), box.AsSpan(0, plain.Length), box.AsSpan(plain.Length), plain, ad);
            return plain;
        }

        private byte[] Next()
        {
            var nonce = new byte[12];
            BinaryPrimitives.WriteUInt64BigEndian(nonce.AsSpan(4), _n++);
            return nonce;
        }
    }
}
