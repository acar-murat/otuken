namespace Otuken.Online
{
    /// <summary>Account name rule (SPEC 13.3.3): 3–20 characters from A–Z, a–z, 0–9, _ and Turkish letters.</summary>
    public static class NameRule
    {
        public const int MinLength = 3;
        public const int MaxLength = 20;
        public const int MaxAvatar = 63;
        const string Turkish = "ÇĞİÖŞÜçğıöşü";

        public static bool IsValid(string name)
        {
            if (name == null || name.Length < MinLength || name.Length > MaxLength) return false;
            foreach (var c in name)
            {
                bool ok = (c >= 'A' && c <= 'Z') || (c >= 'a' && c <= 'z') || (c >= '0' && c <= '9') || c == '_'
                          || Turkish.IndexOf(c) >= 0;
                if (!ok) return false;
            }
            return true;
        }

        public static bool IsValidAvatar(int avatar) => avatar >= 0 && avatar <= MaxAvatar;
    }
}
