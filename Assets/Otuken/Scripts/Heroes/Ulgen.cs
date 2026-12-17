using System.Collections.Generic;
using UnityEngine;

namespace Otuken
{
    /// <summary>Ülgen, Altai creator god of the sky and enemy of Erlik: a ranged caster with lightning.</summary>
    public sealed class UlgenScript : HeroScript
    {
        public override string Key => "ulgen";

        const float ClapRadius = 4f, ClapDamage = 30f, ClapSlowTime = 1.5f, ClapSlow = 0.4f;
        const float WardRange = 18f, WardOver = 80f;
        const float BoltRange = 30f, BoltDamage = 60f, BoltBlind = 1f;
        const float WrathRadius = 9f, WrathDamage = 110f, WrathRoot = 1.2f;
        const float SeatCut = 0.15f, SeatHeight = 1f;

        static readonly Color Sky = new Color(0.70f, 0.85f, 1.0f);

        // alt, skill, skill2
        public override float[] Cooldowns => new[] { 6f, 12f, 9f };

        public override Dictionary<string, string[]> Texts => new Dictionary<string, string[]>
        {
            ["fire"] = new[] { "Sky Bolts", "Fast bolts of sky light, 26 damage each.",
                               "Gök Okları", "Hızlı gök ışığı okları, her biri 26 hasar." },
            ["alt"] = new[] { "Thunderclap", "Enemies within 4 m take 30 damage and are slowed by 40% for 1.5 s.",
                              "Gök Gürültüsü", "4 m içindeki düşmanlar 30 hasar alır ve 1,5 sn boyunca %40 yavaşlar." },
            ["skill"] = new[] { "Sky Ward", "The ally in your sights (within 18 m), or yourself, gains 80 overhealth.",
                                "Gök Kalkanı", "Nişan aldığın dost (18 m içinde) ya da sen 80 ek can kazanır." },
            ["skill2"] = new[] { "Lightning", "Strikes the enemy in your sights within 30 m: 60 damage and blinded for 1 s.",
                                 "Yıldırım", "Nişan aldığın 30 m içindeki düşmana yıldırım düşer: 60 hasar ve 1 sn körlük." },
            ["ult"] = new[] { "Wrath of the Sky", "Every enemy within 9 m takes 110 damage and is rooted for 1.2 s.",
                              "Göğün Gazabı", "9 m içindeki her düşman 110 hasar alır ve 1,2 sn yere çakılır." },
            ["passive"] = new[] { "Seat of the Sky", "Take 15% less damage from enemies more than 1 m below you.",
                                  "Göğün Katı", "Senden 1 m'den fazla aşağıdaki düşmanlardan %15 daha az hasar alırsın." },
        };

        public override HeroStory.Entry Story => new HeroStory.Entry
        {
            Difficulty = 2,
            StoryEn = "Ülgen is the creator god of the Altai Turks, who sits on a golden throne on the sixteenth floor of the sky. He shaped the earth and the first people, sends rain, light and thunder, and is the eternal rival of his brother Erlik, lord of the underworld. Shamans rode their drums up the sky floors to bring him offerings.",
            StoryTr = "Ülgen, Altay Türklerinin yaratıcı tanrısıdır; göğün on altıncı katında altın bir tahtta oturur. Yeri ve ilk insanları o yarattı; yağmuru, ışığı ve gök gürültüsünü o gönderir. Yeraltının efendisi kardeşi Erlik'in ezeli rakibidir. Kamlar ona adak götürmek için davullarına binip gök katlarına çıkardı.",
            TipsEn = new[]
            {
                "Fight from high ground: Seat of the Sky cuts damage from enemies below you by 15%.",
                "Aim Sky Ward at the ally taking the most fire, or keep it for yourself when divers reach you.",
                "Wait for enemies to bunch up before Wrath of the Sky: 110 damage and a root on everyone within 9 m.",
            },
            TipsTr = new[]
            {
                "Yüksekten savaş: Göğün Katı, aşağıdaki düşmanlardan aldığın hasarı %15 azaltır.",
                "Gök Kalkanı'nı en çok ateş yiyen dosta ver; üstüne atlayan olursa kendine sakla.",
                "Göğün Gazabı için düşmanların toplanmasını bekle: 9 m içindeki herkese 110 hasar ve yere çakma.",
            },
            StrongAgainst = new[] { "erlik", "albasti", "asena" },
            WeakAgainst = new[] { "mergen", "sulmus" },
        };

        public override float GaitPace => 2.6f;
        public override float GaitLean => 0.3f;
        public override string GaitSteps => "light";

        public override void TuneKit(Kit k)
        {
            k.Damage = 26f;
            k.ProjSpeed *= 1.15f;
        }

        public override bool Alt(Match m, Unit u)
        {
            m.Fx.Shockwave(u.transform.position, ClapRadius, Sky, 0.5f, 0.18f);
            m.Fx.Sparks(u.Chest, Sky, 18, 8f, 0.08f);
            foreach (var e in Abilities.FoesIn(m, u, u.Pos2, ClapRadius))
            {
                m.Damage(u, e, ClapDamage, u.Pos2);
                e.Give("slow", ClapSlowTime, ClapSlow);
            }
            m.ShakeNear(u, 0.25f, 6f);
            if (u.IsPlayer) m.OnSound?.Invoke("boom");
            return true;
        }

        public override bool Skill(Match m, Unit u)
        {
            var a = u.IsPlayer ? Abilities.Pick(m, u, false, WardRange, 0.5f) : null;
            if (a == null && !u.IsPlayer)   // bots aim at enemies, so they ward the most hurt ally they can see
            {
                float low = 0.6f;
                foreach (var b in Abilities.AlliesIn(m, u, u.Pos2, WardRange))
                    if (b != u && b.HpFrac < low && m.World.LineOfSight(u.Chest, b.Chest)) { low = b.HpFrac; a = b; }
            }
            if (a == null) a = u;
            a.Over = Mathf.Max(a.Over, WardOver);
            m.Fx.Pillar(a.transform.position, Sky, 3.0f, 0.45f, 0.7f);
            if (a != u) m.Fx.Beam(u.Chest, a.Chest, Sky, 0.05f, 0.3f);
            if (u.IsPlayer || a.IsPlayer) m.OnSound?.Invoke("shield");
            return true;
        }

        public override bool Skill2(Match m, Unit u)
        {
            var t = Abilities.Pick(m, u, true, BoltRange, u.IsPlayer ? 0.18f : 0.40f);
            if (t == null) return false;
            Vector3 top = t.Chest + Vector3.up * 12f;
            m.Fx.Beam(top, t.Chest, Sky, 0.18f, 0.25f);
            m.Fx.Beam(top, t.Chest, Color.white, 0.06f, 0.2f);
            m.Fx.Sparks(t.Chest, Sky, 22, 9f, 0.08f);
            m.Damage(u, t, BoltDamage, u.Pos2);
            t.Give("blind", BoltBlind);
            m.OnSound?.Invoke("strike");
            return true;
        }

        public override void Ult(Match m, Unit u)
        {
            m.Fx.Shockwave(u.transform.position, WrathRadius, Sky, 0.8f, 0.12f);
            foreach (var e in Abilities.FoesIn(m, u, u.Pos2, WrathRadius))
            {
                m.Fx.Pillar(e.transform.position, Sky, 8f, 0.5f, 0.6f);
                m.Fx.Beam(e.Chest + Vector3.up * 14f, e.Chest, Color.white, 0.12f, 0.25f);
                m.Damage(u, e, WrathDamage, u.Pos2);
                e.Give("root", WrathRoot);
            }
            m.ShakeNear(u, 0.6f, 14f);
            m.OnSound?.Invoke("boom");
        }

        public override void Bot(Match m, Unit u, BotState A, Unit t, float dist, float hpR, bool ready)
        {
            A.WantAlt = t != null && dist < ClapRadius;
            bool hurtAlly = false;
            foreach (var a in Abilities.AlliesIn(m, u, u.Pos2, WardRange))
                if (a != u && a.HpFrac < 0.6f && m.World.LineOfSight(u.Chest, a.Chest)) { hurtAlly = true; break; }
            A.WantSkill = hurtAlly || hpR < 0.5f;
            A.WantSkill2 = ready && dist < BoltRange;
            int n = m.CountNear(u, WrathRadius, true);
            A.WantUlt = n >= 2 || (n >= 1 && hpR < 0.4f);
        }

        public override float DamageTaken(Match m, Unit src, Unit t, float amt)
        {
            if (src != null && t.transform.position.y > src.transform.position.y + SeatHeight)
                amt *= 1f - SeatCut;
            return amt;
        }
    }
}
