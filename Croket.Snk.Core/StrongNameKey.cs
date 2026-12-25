using System.Security.Cryptography;

namespace Croket.Snk;

/// <summary>A .snk file is a CryptoAPI PRIVATEKEYBLOB, or a public blob if it was made with sn -p.</summary>
public sealed class StrongNameKey
{
    const uint CALG_RSA_SIGN = 0x00002400;
    const uint CALG_SHA1 = 0x00008004;
    const uint MAGIC_RSA2 = 0x32415352;
    const uint MAGIC_RSA1 = 0x31415352;

    public byte[] PrivateBlob { get; }
    public byte[] PublicKeyBlob { get; }
    public byte[] PublicKeyToken { get; }
    public int BitLength { get; }
    public bool HasPrivate => PrivateBlob.Length > 0;

    StrongNameKey(byte[] priv, byte[] pub, int bits)
    { PrivateBlob = priv; PublicKeyBlob = pub; BitLength = bits; PublicKeyToken = TokenOf(pub); }

    public static byte[] TokenOf(byte[] publicKeyBlob)
    {
        var h = SHA1.HashData(publicKeyBlob);
        var t = new byte[8];
        for (int i = 0; i < 8; i++) t[i] = h[h.Length - 1 - i];
        return t;
    }

    public static StrongNameKey Create(int bits = 2048)
    {
        using var rsa = RSA.Create(bits);
        var p = rsa.ExportParameters(true);
        return new StrongNameKey(BuildPrivateBlob(p), BuildPublicKeyBlob(p.Modulus!, p.Exponent!), bits);
    }

    /// <summary>Writes the private key. Only its owner can read it on Unix, and an existing file is kept as a copy.</summary>
    /// <returns>The copy of the previous file, or null.</returns>
    public string? Save(string file) => Write(file, PrivateBlob);

    /// <summary>Writes the private key as PKCS#8, encrypted with AES-256. OpenSSL can read it too.</summary>
    public string? SaveEncrypted(string file, string password)
    {
        using var rsa = RSA.Create(ReadPrivateBlob(PrivateBlob));
        return Write(file, rsa.ExportEncryptedPkcs8PrivateKey(password, new PbeParameters(PbeEncryptionAlgorithm.Aes256Cbc, HashAlgorithmName.SHA256, 600_000)));
    }

    public static StrongNameKey LoadEncrypted(string file, string password)
    {
        using var rsa = RSA.Create();
        try { rsa.ImportEncryptedPkcs8PrivateKey(password, File.ReadAllBytes(file), out _); }
        catch (CryptographicException) { throw new InvalidDataException(Local.T($"La contraseña no es la de {file} o el archivo está dañado.", $"The password is not that of {file}, or the file is damaged.")); }
        var p = rsa.ExportParameters(true);
        return new StrongNameKey(BuildPrivateBlob(p), BuildPublicKeyBlob(p.Modulus!, p.Exponent!), rsa.KeySize);
    }

    static string? Write(string file, byte[] content)
    {
        string? copy = null;
        if (File.Exists(file))
        {
            copy = AssemblySigner.FreeName(file + ".bak");
            File.Move(file, copy);
        }
        var o = new FileStreamOptions { Mode = FileMode.CreateNew, Access = FileAccess.Write };
        if (!OperatingSystem.IsWindows()) o.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
        using var s = new FileStream(file, o);
        s.Write(content);
        return copy;
    }

    public static StrongNameKey Load(string file) => Parse(File.ReadAllBytes(file));

    public static StrongNameKey Parse(byte[] b)
    {
        if (b.Length >= 20 && b[0] == 0x07)                       // PRIVATEKEYBLOB
        {
            RSAParameters p;
            try { p = ReadPrivateBlob(b); using var check = RSA.Create(p); }
            catch (Exception e) when (e is ArgumentException or CryptographicException or OverflowException)
            { throw new InvalidDataException(Local.T("La clave privada está dañada.", "The private key is damaged.")); }
            return new StrongNameKey(b, BuildPublicKeyBlob(p.Modulus!, p.Exponent!), p.Modulus!.Length * 8);
        }
        if (b.Length > 32 && BitConverter.ToUInt32(b, 0) == CALG_RSA_SIGN) // public blob (sn -p)
        {
            int cb = BitConverter.ToInt32(b, 8);
            if (cb + 12 != b.Length) throw new InvalidDataException(Local.T("La clave pública está dañada.", "The public key is damaged."));
            return new StrongNameKey([], b, BitConverter.ToInt32(b, 24));
        }
        throw new InvalidDataException(Local.T("No es un archivo de clave .snk válido.", "It is not a valid .snk key file."));
    }

    public bool MatchesCspPublic(byte[] cspPublicBlob) =>
        PublicKeyBlob.AsSpan(12).SequenceEqual(cspPublicBlob);   // without the strong name header

    static RSAParameters ReadPrivateBlob(byte[] b)
    {
        if (BitConverter.ToUInt32(b, 8) != MAGIC_RSA2) throw new InvalidDataException(Local.T("La clave privada está dañada.", "The private key is damaged."));
        int cb = BitConverter.ToInt32(b, 12) / 8, half = cb / 2, o = 20;
        byte[] Take(int n)
        {
            var s = new byte[n];
            Buffer.BlockCopy(b, o, s, 0, n);
            o += n; Array.Reverse(s);              // CryptoAPI is little endian; RSAParameters is big endian
            return s;
        }
        return new RSAParameters
        {
            Modulus = Take(cb),
            P = Take(half),
            Q = Take(half),
            DP = Take(half),
            DQ = Take(half),
            InverseQ = Take(half),
            D = Take(cb),
            Exponent = ToBigEndian(BitConverter.ToUInt32(b, 16))
        };
    }

    static byte[] BuildPrivateBlob(RSAParameters p)
    {
        int cb = p.Modulus!.Length, half = cb / 2;
        using var ms = new MemoryStream();
        using (var w = new BinaryWriter(ms))
        {
            w.Write((byte)0x07); w.Write((byte)0x02); w.Write((ushort)0); w.Write(CALG_RSA_SIGN);
            w.Write(MAGIC_RSA2); w.Write((uint)(cb * 8)); w.Write(ToUInt32(p.Exponent!));
            void Put(byte[]? v, int n)
            {
                var src = v ?? [];
                if (src.Length > n) throw new InvalidDataException(Local.T("La clave tiene un tamaño inesperado.", "The key has an unexpected size."));
                var buf = new byte[n];
                Array.Copy(src, 0, buf, n - src.Length, src.Length);
                Array.Reverse(buf); w.Write(buf);
            }
            Put(p.Modulus, cb); Put(p.P, half); Put(p.Q, half);
            Put(p.DP, half); Put(p.DQ, half); Put(p.InverseQ, half); Put(p.D, cb);
        }
        return ms.ToArray();
    }

    static byte[] BuildPublicKeyBlob(byte[] modulus, byte[] exponent)
    {
        using var inner = new MemoryStream();
        using (var w = new BinaryWriter(inner))
        {
            w.Write((byte)0x06); w.Write((byte)0x02); w.Write((ushort)0); w.Write(CALG_RSA_SIGN);
            w.Write(MAGIC_RSA1); w.Write((uint)(modulus.Length * 8)); w.Write(ToUInt32(exponent));
            var m = (byte[])modulus.Clone(); Array.Reverse(m); w.Write(m);
        }
        var ib = inner.ToArray();
        using var outer = new MemoryStream();
        using (var w = new BinaryWriter(outer))
        { w.Write(CALG_RSA_SIGN); w.Write(CALG_SHA1); w.Write((uint)ib.Length); w.Write(ib); }
        return outer.ToArray();
    }

    static uint ToUInt32(byte[] bigEndian)
    {
        uint v = 0;
        foreach (var b in bigEndian) v = (v << 8) | b;
        return v;
    }

    static byte[] ToBigEndian(uint v)
    {
        var l = new List<byte>(4);
        for (int i = 3; i >= 0; i--)
        {
            byte b = (byte)(v >> (i * 8));
            if (l.Count > 0 || b != 0) l.Add(b);
        }
        return l.Count == 0 ? [0] : [.. l];
    }
}