using System;
using System.IO;
using System.Text.RegularExpressions;

namespace Otuken.EditorTools
{
    /// <summary>
    /// Version and artifact names (docs/SPEC.md 17). VERSION holds SemVer MAJOR.MINOR.PATCH[-pre]. CI builds
    /// append build metadata "+&lt;run number&gt;" unless the build is the release tag unity-vX.Y.Z.
    /// Artifact names: otuken-&lt;semver&gt;[+&lt;build&gt;]-&lt;platform&gt;-&lt;arch|variant&gt;.&lt;ext&gt;
    /// (otuken-0.6.0+42-android-arm64.apk, otuken-0.6.0-windows-x64.zip, otuken-0.6.0-ios-unsigned.ipa).
    /// </summary>
    public static class BuildVersion
    {
        public const string VersionFile = "VERSION";
        public const string BuildsDir = "Builds";
        /// <summary>Written by every CI build; workflows read it to name the files they package.</summary>
        public const string VersionOut = "Builds/version.txt";

        public const string TagPrefix = "unity-v";

        /// <summary>SemVer from VERSION, e.g. "0.6.0" or "0.6.0-alpha.3".</summary>
        public static string SemVer()
        {
            string v = File.Exists(VersionFile) ? File.ReadAllText(VersionFile).Trim() : "0.0.0";
            if (!Regex.IsMatch(v, @"^\d+\.\d+\.\d+(-[0-9A-Za-z.]+)?$")) throw new Exception($"VERSION must look like 1.2.3 or 1.2.3-alpha.1, found '{v}'.");
            return v;
        }

        /// <summary>MAJOR.MINOR.PATCH without a pre-release suffix (PlayerSettings.bundleVersion, iOS short version).</summary>
        public static string Numeric() => SemVer().Split('-')[0];

        /// <summary>Android versionCode = (MAJOR*10000 + MINOR*100 + PATCH) * 1000 + build % 1000. 0.6.0 build 42 = 600042.</summary>
        public static int Code(int build)
        {
            var p = Numeric().Split('.');
            int major = int.Parse(p[0]), minor = int.Parse(p[1]), patch = int.Parse(p[2]);
            if (minor > 99 || patch > 99) throw new Exception("MINOR and PATCH must stay below 100 for the version code.");
            return Math.Max(1, (major * 10000 + minor * 100 + patch) * 1000 + Math.Abs(build) % 1000);
        }

        /// <summary>Build number as an int (0 for local builds).</summary>
        public static int BuildInt() => int.TryParse(BuildNumber(), out int b) ? b : 0;

        /// <summary>CI run number: "-otukenBuild N" on the command line, else env GITHUB_RUN_NUMBER, else null.</summary>
        public static string BuildNumber()
        {
            string arg = CommandLineValue("-otukenBuild");
            if (!string.IsNullOrEmpty(arg)) return arg;
            string env = Environment.GetEnvironmentVariable("GITHUB_RUN_NUMBER");
            return string.IsNullOrEmpty(env) ? null : env.Trim();
        }

        /// <summary>True for the release tag build (no build metadata): "-otukenRelease" or GITHUB_REF_NAME == unity-vX.Y.Z.</summary>
        public static bool IsRelease()
        {
            if (HasArg("-otukenRelease")) return true;
            string refType = Environment.GetEnvironmentVariable("GITHUB_REF_TYPE");
            string refName = Environment.GetEnvironmentVariable("GITHUB_REF_NAME");
            return refType == "tag" && refName == TagPrefix + SemVer();
        }

        /// <summary>"0.6.0" or "0.6.0+42".</summary>
        public static string Full()
        {
            string b = BuildNumber();
            return b == null || IsRelease() ? SemVer() : SemVer() + "+" + b;
        }

        /// <summary>"otuken-0.6.0+42-android-arm64" (add the extension yourself).</summary>
        public static string ArtifactName(string platform, string variant) => $"otuken-{Full()}-{platform}-{variant}";

        public static void WriteVersionFile()
        {
            Directory.CreateDirectory(BuildsDir);
            File.WriteAllText(VersionOut, Full());
        }

        static bool HasArg(string name)
        {
            foreach (var a in Environment.GetCommandLineArgs()) if (a == name) return true;
            return false;
        }

        static string CommandLineValue(string name)
        {
            var args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++) if (args[i] == name) return args[i + 1];
            return null;
        }
    }
}
