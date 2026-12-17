using System.Collections.Generic;
using UnityEngine;

namespace Otuken
{
    /// <summary>
    /// Şahmaran, half-woman half-serpent queen of snakes. Ranged control and poison for Erlik's Horde.
    /// </summary>
    public sealed class SahmaranScript : HeroScript
    {
        public override string Key => "sahmaran";

        static readonly Color Venom = new Color(0.35f, 0.85f, 0.30f);
        static readonly Color VenomDark = new Color(0.12f, 0.35f, 0.10f, 0.8f);

        // The spit flies as kind "stone": Match.Shoot only gives "axe/snare/ember/stone" an arc, and
        // "stone" has no impact of its own in Abilities, so only this script's Impact runs for it.
        const string SpitKind = "stone";

        public override float[] Cooldowns => new[] { 8f, 12f, 14f };

        public override Dictionary<string, string[]> Texts => new Dictionary<string, string[]>
        {
            ["fire"] = new[] { "Venom Darts", "Fires venom darts that deal 24 damage each.",
                               "Zehir Okları", "Her biri 24 hasar veren zehirli oklar fırlatır." },
            ["alt"] = new[] { "Venom Spit", "Spits a glob of venom that leaves a 3 m poison pool for 4 s. Enemies inside take 6 damage every 0.5 s and cannot be healed.",
                              "Zehir Tükürüğü", "Bir yudum zehir tükürür; düştüğü yerde 4 sn kalan 3 m'lik bir zehir gölü bırakır. İçindeki düşmanlar her 0,5 sn'de 6 hasar alır ve iyileştirilemez." },
            ["skill"] = new[] { "Serpent's Gaze", "The enemy in your sights within 14 m is rooted for 1.5 s and revealed for 3 s.",
                                "Yılan Bakışı", "14 m içinde nişan aldığın düşman 1,5 sn yerinde kalır ve 3 sn boyunca görünür olur." },
            ["skill2"] = new[] { "Shed Skin", "Sheds her skin: removes slows, roots, burns and healing block, heals 60, grants 50% speed for 2 s and 0.4 s of invulnerability.",
                                 "Deri Değiştirme", "Derisini değiştirir: yavaşlatma, kök, yanma ve iyileşme engelini siler, 60 can yeniler, 2 sn %50 hız ve 0,4 sn dokunulmazlık verir." },
            ["ult"] = new[] { "Queen of Serpents", "Raises a 6 m serpent lair around her for 6 s. Allies inside heal 15 every 0.5 s; enemies inside are slowed 45% and take 5 damage every 0.5 s.",
                              "Yılanların Şahı", "Çevresinde 6 sn süren 6 m'lik bir yılan yuvası açar. İçerideki dostlar her 0,5 sn'de 15 can yeniler; düşmanlar %45 yavaşlar ve her 0,5 sn'de 5 hasar alır." },
            ["passive"] = new[] { "Venom", "Every hit she lands stops the enemy from being healed for 1 s.",
                                  "Zehir", "İsabet ettirdiği her vuruş, düşmanın 1 sn boyunca iyileşmesini engeller." },
        };

        public override HeroStory.Entry Story => new HeroStory.Entry
        {
            Difficulty = 2,
            StoryEn = "Şahmaran is the queen of snakes of Anatolian and Mesopotamian legend: a woman above, a serpent below, ruling a hidden garden under the earth. She shared her wisdom with Camasb, the young man who found her lair, but he betrayed her to the king, and her flesh was taken as a cure. Those who drink from her know every herb and every poison.",
            StoryTr = "Şahmaran, Anadolu ve Mezopotamya efsanelerinin yılanlar şahıdır: beli yukarısı kadın, aşağısı yılan; yerin altındaki gizli bir bahçeye hükmeder. Yuvasını bulan genç Camasb'a bilgeliğini verdi, ama Camasb onu padişaha ele verdi ve eti şifa diye alındı. Ondan içen her otu ve her zehri bilir.",
            TipsEn = new[] { "Spit venom on healers' targets: no one heals inside the pool.", "Root a diver with Serpent's Gaze, then step back and keep shooting.", "Queen of Serpents holds a point: your team heals while enemies slow down and burn." },
            TipsTr = new[] { "Zehri şifacının hedefinin üstüne tükür: gölün içinde kimse iyileşemez.", "Üstüne atlayanı Yılan Bakışı ile yerinde tut, sonra geri çekilip ateş etmeye devam et.", "Yılanların Şahı bir noktayı tutar: takımın iyileşir, düşmanlar yavaşlar ve yanar." },
            StrongAgainst = new[] { "umay", "ulgen", "albasti" },
            WeakAgainst = new[] { "mergen", "asena" },
        };

        public override float GaitPace => 2.6f;
        public override float GaitLean => 0.3f;
        public override string GaitSteps => "";
        public override bool GaitHover => true;

        public override void TuneKit(Kit k)
        {
            k.Hp = 240f;
            k.Damage = 24f;
        }

        public override bool Alt(Match m, Unit u)
        {
            m.Shoot(u, (u.AimDir + new Vector3(0f, 0.12f, 0f)).normalized, 0f, 16f, 24f, 0.15f, SpitKind);
            m.Fx.Sparks(u.Eye + u.AimDir * 0.5f, Venom, 6, 3f, 0.06f);
            return true;
        }

        public override bool Skill(Match m, Unit u)
        {
            var t = Abilities.Pick(m, u, true, 14f, u.IsPlayer ? 0.3f : 0.5f);
            if (t == null) return false;
            t.Give("root", 1.5f);
            t.Give("reveal", 3f);
            t.Dashing = false;
            m.Fx.Beam(u.Eye + u.AimDir * 0.5f, t.Chest, Venom, 0.06f, 0.35f);
            m.Fx.RingAt(t.Pos2, 0.2f, 1.1f, 0.5f, Venom, 0.1f);
            return true;
        }

        public override bool Skill2(Match m, Unit u)
        {
            foreach (var s in new[] { "slow", "root", "burn", "noheal" })
            {
                u.St.Remove(s);
                u.Stv.Remove(s);
            }
            m.Heal(u, u, 60f);
            u.Give("haste", 2f, 0.5f);
            u.Invuln = Mathf.Max(u.Invuln, 0.4f);
            m.Fx.Smoke(u.Chest, VenomDark, 1.0f, 10, 0.9f);
            m.Fx.Shockwave(u.transform.position, 1.8f, Venom, 0.4f);
            return true;
        }

        public override void Ult(Match m, Unit u)
        {
            m.AddZone("dome", u, u.Pos2, 6f, 6f, m.Fx.ZoneVisual(u.Pos2, 6f, Venom, 6f, true));
            m.Fx.Shockwave(u.transform.position, 6f, Venom, 0.7f);
        }

        public override void Impact(Match m, Unit src, string kind, Vector3 at, Unit hit)
        {
            if (kind != SpitKind) return;
            Vector2 p = new Vector2(at.x, at.z);
            if (src.IsPlayer) m.OnSound?.Invoke("fire");
            m.Fx.Sparks(at, Venom, 10, 4f, 0.07f);
            m.AddZone("ember", src, p, 3f, 4f, m.Fx.ZoneVisual(p, 3f, Venom, 4f));
        }

        public override void Bot(Match m, Unit u, BotState A, Unit t, float dist, float hpR, bool ready)
        {
            A.WantAlt = ready && dist < 18f;
            A.WantSkill = ready && dist < 14f;
            A.WantSkill2 = hpR < 0.45f;
            A.WantUlt = m.CountNear(u, 7f, true) >= 2 || m.CountNear(u, 6f, false, 0.6f) >= 2;
        }

        public override float DamageDealt(Match m, Unit src, Unit t, float amt)
        {
            t.Give("noheal", 1f);
            return amt;
        }
    }
}
