using System.IO;
using NUnit.Framework;
using Otuken.Core;

namespace Otuken.Tests
{
    public class AppIconsTests
    {
        static string Dir()
        {
            string dir = Directory.GetCurrentDirectory();
            for (int i = 0; i < 6 && dir != null; i++, dir = Path.GetDirectoryName(dir))
            {
                var p = Path.Combine(dir, AppIcons.AssetDir);
                if (Directory.Exists(p)) return p;
            }
            Assert.Fail(AppIcons.AssetDir + " not found from " + Directory.GetCurrentDirectory());
            return null;
        }

        [Test]
        public void EveryLogoAndIconIsShipped_AsPng()
        {
            var dir = Dir();
            foreach (var name in AppIcons.All)
            {
                var path = Path.Combine(dir, name + ".png");
                Assert.IsTrue(File.Exists(path), name + ".png missing");
                var head = new byte[8];
                using (var f = File.OpenRead(path)) f.Read(head, 0, 8);
                Assert.AreEqual(0x89, head[0], name); Assert.AreEqual((byte)'P', head[1], name);
            }
        }

        [Test]
        public void IconFilesArePlayerIcons_LogosAreNot()
        {
            Assert.IsTrue(AppIcons.IsPlayerIcon(AppIcons.Icon));
            Assert.IsTrue(AppIcons.IsPlayerIcon(AppIcons.AdaptiveForeground));
            Assert.IsTrue(AppIcons.IsPlayerIcon(AppIcons.AdaptiveBackground));
            Assert.IsFalse(AppIcons.IsPlayerIcon(AppIcons.Logo));
            Assert.IsFalse(AppIcons.IsPlayerIcon(AppIcons.LogoRound));
            Assert.IsFalse(AppIcons.IsPlayerIcon(AppIcons.Splash));
        }

        [Test]
        public void SplashHoldsThenFadesOut()
        {
            Assert.AreEqual(1f, AppIcons.SplashAlpha(0f));
            Assert.AreEqual(1f, AppIcons.SplashAlpha(AppIcons.SplashHold));
            Assert.AreEqual(0.5f, AppIcons.SplashAlpha(AppIcons.SplashHold + AppIcons.SplashFade * 0.5f), 1e-4f);
            Assert.AreEqual(0f, AppIcons.SplashAlpha(AppIcons.SplashHold + AppIcons.SplashFade));
            Assert.AreEqual(0f, AppIcons.SplashAlpha(100f));
        }
    }
}
