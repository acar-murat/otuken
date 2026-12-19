using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace Otuken.Online
{
    /// <summary>Small named text files (stats, upload queue). Game: a folder under persistentDataPath.</summary>
    public interface ITextStore
    {
        string Read(string name);               // null when missing or unreadable
        void Write(string name, string text);
        void Delete(string name);
    }

    /// <summary>Holds the persisted account (refresh token). Game: <see cref="EncryptedFileSecretStore"/>.</summary>
    public interface ISecretStore
    {
        string Load();                          // null when missing, tampered or from another device
        void Save(string secret);
        void Clear();
    }

    public sealed class DirectoryTextStore : ITextStore
    {
        readonly string _dir;

        public DirectoryTextStore(string dir) { _dir = dir; }

        string PathOf(string name) => Path.Combine(_dir, name);

        public string Read(string name)
        {
            try { return File.Exists(PathOf(name)) ? File.ReadAllText(PathOf(name), Encoding.UTF8) : null; }
            catch (Exception) { return null; }
        }

        public void Write(string name, string text) => AtomicFile.Write(PathOf(name), Encoding.UTF8.GetBytes(text ?? ""));

        public void Delete(string name)
        {
            try { File.Delete(PathOf(name)); } catch (Exception) { }
        }
    }

    public sealed class MemoryTextStore : ITextStore
    {
        public readonly Dictionary<string, string> Files = new Dictionary<string, string>();
        public string Read(string name) => Files.TryGetValue(name, out var t) ? t : null;
        public void Write(string name, string text) => Files[name] = text;
        public void Delete(string name) => Files.Remove(name);
    }

    public sealed class MemorySecretStore : ISecretStore
    {
        public string Value;
        public string Load() => Value;
        public void Save(string secret) => Value = secret;
        public void Clear() => Value = null;
    }

    static class AtomicFile
    {
        /// <summary>Write to a temp file, then swap, so a crash mid-write never leaves half a file.</summary>
        public static void Write(string path, byte[] bytes)
        {
            var dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            var tmp = path + ".tmp";
            File.WriteAllBytes(tmp, bytes);
            if (File.Exists(path)) File.Delete(path);
            File.Move(tmp, path);
        }
    }

    /// <summary>
    /// The refresh token in an encrypted file under persistentDataPath (SPEC 13.2.5), instead of PlayerPrefs or a
    /// plain settings file.
    ///
    /// Format: "OTK1" | salt (16) | IV (16) | AES-256-CBC ciphertext | HMAC-SHA256 (32) over everything before it.
    /// Keys: PBKDF2-SHA256 (20 000 rounds) from a device secret (device id + app id) and the per-file salt.
    ///
    /// LIMITS: this is obfuscation bound to the device, not real secure storage. Anyone who can run code as the
    /// user on that device (or reads this source and knows the device id) can derive the key. It stops a copied
    /// file from working on another device, casual reading, and silent tampering (the MAC fails, the session is
    /// dropped). Platform stores (DPAPI / Keychain / Keystore, SPEC 19.7.11) need native plugins and remain open.
    /// </summary>
    public sealed class EncryptedFileSecretStore : ISecretStore
    {
        const int Rounds = 20000;
        static readonly byte[] Magic = { (byte)'O', (byte)'T', (byte)'K', (byte)'1' };

        readonly string _path;
        readonly string _deviceSecret;

        public EncryptedFileSecretStore(string path, string deviceSecret)
        {
            _path = path;
            _deviceSecret = string.IsNullOrEmpty(deviceSecret) ? "otuken" : deviceSecret;
        }

        public string Load()
        {
            try
            {
                if (!File.Exists(_path)) return null;
                return SecretBox.Open(File.ReadAllBytes(_path), _deviceSecret, Rounds);
            }
            catch (Exception) { return null; }
        }

        public void Save(string secret)
        {
            if (string.IsNullOrEmpty(secret)) { Clear(); return; }
            AtomicFile.Write(_path, SecretBox.Seal(secret, _deviceSecret, Rounds));
        }

        public void Clear()
        {
            try { if (File.Exists(_path)) File.Delete(_path); } catch (Exception) { }
        }

        public static class SecretBox
        {
            public static byte[] Seal(string plain, string password, int rounds)
            {
                var salt = Random(16);
                var iv = Random(16);
                DeriveKeys(password, salt, rounds, out var encKey, out var macKey);
                byte[] cipher;
                using (var aes = Aes.Create())
                {
                    aes.Key = encKey; aes.IV = iv; aes.Mode = CipherMode.CBC; aes.Padding = PaddingMode.PKCS7;
                    using var enc = aes.CreateEncryptor();
                    var p = Encoding.UTF8.GetBytes(plain);
                    cipher = enc.TransformFinalBlock(p, 0, p.Length);
                }
                var body = Concat(Magic, salt, iv, cipher);
                using var hmac = new HMACSHA256(macKey);
                return Concat(body, hmac.ComputeHash(body));
            }

            /// <summary>Null when the blob is not ours, was changed, or was sealed with another password.</summary>
            public static string Open(byte[] blob, string password, int rounds)
            {
                if (blob == null || blob.Length < 4 + 16 + 16 + 16 + 32) return null;
                for (int i = 0; i < 4; i++) if (blob[i] != Magic[i]) return null;
                var salt = Slice(blob, 4, 16);
                var iv = Slice(blob, 20, 16);
                int bodyLen = blob.Length - 32;
                DeriveKeys(password, salt, rounds, out var encKey, out var macKey);
                byte[] mac;
                using (var hmac = new HMACSHA256(macKey)) mac = hmac.ComputeHash(blob, 0, bodyLen);
                int diff = 0;
                for (int i = 0; i < 32; i++) diff |= mac[i] ^ blob[bodyLen + i];
                if (diff != 0) return null;
                using var aes = Aes.Create();
                aes.Key = encKey; aes.IV = iv; aes.Mode = CipherMode.CBC; aes.Padding = PaddingMode.PKCS7;
                using var dec = aes.CreateDecryptor();
                var plain = dec.TransformFinalBlock(blob, 36, bodyLen - 36);
                return Encoding.UTF8.GetString(plain);
            }

            static void DeriveKeys(string password, byte[] salt, int rounds, out byte[] encKey, out byte[] macKey)
            {
                using var kdf = new Rfc2898DeriveBytes(Encoding.UTF8.GetBytes(password), salt, rounds, HashAlgorithmName.SHA256);
                var k = kdf.GetBytes(64);
                encKey = Slice(k, 0, 32);
                macKey = Slice(k, 32, 32);
            }

            static byte[] Random(int n)
            {
                var b = new byte[n];
                using var rng = RandomNumberGenerator.Create();
                rng.GetBytes(b);
                return b;
            }

            static byte[] Slice(byte[] b, int at, int n)
            {
                var r = new byte[n];
                Buffer.BlockCopy(b, at, r, 0, n);
                return r;
            }

            static byte[] Concat(params byte[][] parts)
            {
                int len = 0;
                foreach (var p in parts) len += p.Length;
                var r = new byte[len];
                int at = 0;
                foreach (var p in parts) { Buffer.BlockCopy(p, 0, r, at, p.Length); at += p.Length; }
                return r;
            }
        }
    }
}
