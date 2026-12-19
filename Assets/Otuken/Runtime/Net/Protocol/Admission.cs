using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;

namespace Otuken.Net
{
    /// <summary>What a client says right after the host's challenge (SPEC 11.3.2).</summary>
    public struct HelloData
    {
        public int Protocol;
        public Platform Platform;
        public string Name;
        public string Hero;
        public string Uid;
        public string Group;
        public byte[] Proof;        // HMAC answer to the challenge; empty when no password was typed

        public void Write(ByteWriter w)
        {
            w.U8((byte)MsgType.Hello);
            w.VarU((uint)Protocol);
            w.U8((byte)Platform);
            w.Str(Name, 64);
            w.Str(Hero, 32);
            w.Str(Uid, 64);
            w.Str(Group, 64);
            w.Block(Proof);
        }

        public static HelloData Read(ref ByteReader r) => new HelloData
        {
            Protocol = (int)r.VarU(),
            Platform = (Platform)r.U8(),
            Name = Names.Clean(r.Str(64), NetConst.NameMax),
            Hero = r.Str(32),
            Uid = Names.Clean(r.Str(64), NetConst.UidMax),
            Group = Names.Clean(r.Str(64), NetConst.GroupMax),
            Proof = r.Block(64),
        };
    }

    /// <summary>The host's first message to a new connection: protocol, per-room salt and a fresh nonce.</summary>
    public struct ChallengeData
    {
        public int Protocol;
        public bool Locked;
        public byte[] Salt;
        public byte[] Nonce;

        public void Write(ByteWriter w)
        {
            w.U8((byte)MsgType.Challenge);
            w.VarU((uint)Protocol);
            w.Bool(Locked);
            w.Block(Salt);
            w.Block(Nonce);
        }

        public static ChallengeData Read(ref ByteReader r) => new ChallengeData
        {
            Protocol = (int)r.VarU(), Locked = r.Bool(), Salt = r.Block(64), Nonce = r.Block(64),
        };
    }

    /// <summary>
    /// Password check without sending the password (SPEC 11.3.3 [FIX], Unity: challenge-response HMAC). Key =
    /// SHA-256(room salt || password); proof = HMAC-SHA-256(key, nonce). The nonce is new for every connection, so a
    /// recorded proof cannot be replayed.
    /// </summary>
    public static class PasswordProof
    {
        public static byte[] RandomBytes(int n)
        {
            var b = new byte[n];
            using (var rng = RandomNumberGenerator.Create()) rng.GetBytes(b);
            return b;
        }

        public static byte[] Key(byte[] salt, string password)
        {
            var pw = Encoding.UTF8.GetBytes(password ?? "");
            var buf = new byte[(salt?.Length ?? 0) + pw.Length];
            if (salt != null) Buffer.BlockCopy(salt, 0, buf, 0, salt.Length);
            Buffer.BlockCopy(pw, 0, buf, salt?.Length ?? 0, pw.Length);
            using (var sha = SHA256.Create()) return sha.ComputeHash(buf);
        }

        public static byte[] Answer(byte[] key, byte[] nonce)
        {
            using (var h = new HMACSHA256(key)) return h.ComputeHash(nonce ?? Array.Empty<byte>());
        }

        public static byte[] Answer(byte[] salt, string password, byte[] nonce) =>
            string.IsNullOrEmpty(password) ? Array.Empty<byte>() : Answer(Key(salt, password), nonce);

        /// <summary>Constant-time comparison.</summary>
        public static bool Matches(byte[] expected, byte[] given)
        {
            if (expected == null || given == null || expected.Length != given.Length) return false;
            int diff = 0;
            for (int i = 0; i < expected.Length; i++) diff |= expected[i] ^ given[i];
            return diff == 0;
        }
    }

    /// <summary>The host's view of the room when a hello arrives.</summary>
    public struct RoomGate
    {
        public Platform Platform;
        public byte[] PasswordKey;      // null when the room has no password
        public byte[] Nonce;            // the nonce sent to this connection
        public bool InMatch;
        public bool JoinInProgress;     // a bot seat can be taken over mid-match
        public int Players;
    }

    public static class Admission
    {
        /// <summary>
        /// Null when admitted, else the loc key of the refusal. Order (SPEC 11.3.2): protocol, platform, password,
        /// match in progress, room full.
        /// </summary>
        public static string Check(in HelloData h, in RoomGate room)
        {
            if (h.Protocol != NetConst.Protocol) return NetLoc.RefusedProtocol;
            if (h.Platform != room.Platform) return NetLoc.RefusedPlatform;
            if (room.PasswordKey != null && !PasswordProof.Matches(PasswordProof.Answer(room.PasswordKey, room.Nonce), h.Proof))
                return NetLoc.RefusedPassword;
            if (room.InMatch && !room.JoinInProgress) return NetLoc.RefusedInProgress;
            if (room.Players >= NetConst.MaxPlayers) return NetLoc.RefusedFull;
            return null;
        }
    }

    public static class Names
    {
        /// <summary>Strips control characters and cuts to <paramref name="max"/> characters (SPEC 11.3.4).</summary>
        public static string Clean(string s, int max)
        {
            if (string.IsNullOrEmpty(s)) return "";
            var sb = new StringBuilder(Math.Min(s.Length, max));
            foreach (char c in s)
            {
                if (char.IsControl(c)) continue;
                if (sb.Length >= max) break;
                sb.Append(c);
            }
            return sb.ToString().Trim();
        }
    }

    public static class TeamAssign
    {
        /// <summary>
        /// SPEC 11.3.4: back to your group's team if it has room, else the smaller team (team 0 on a tie).
        /// <paramref name="teams"/> and <paramref name="groups"/> describe the players already in the room.
        /// </summary>
        public static int For(string group, IReadOnlyList<int> teams, IReadOnlyList<string> groups, int teamSize = 5)
        {
            int a = 0, b = 0;
            for (int i = 0; i < teams.Count; i++) if (teams[i] == 0) a++; else b++;
            if (!string.IsNullOrEmpty(group))
            {
                for (int i = 0; i < teams.Count; i++)
                {
                    if (groups[i] != group) continue;
                    int t = teams[i];
                    if ((t == 0 ? a : b) < teamSize) return t;
                    break;
                }
            }
            return b < a ? 1 : 0;
        }
    }
}
