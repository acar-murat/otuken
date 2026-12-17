using System.Collections.Generic;
using UnityEngine;

namespace Otuken
{
    /// <summary>Kara Kam: black shaman of Erlik's Horde whose drum carries him to the lower world. Support.</summary>
    public sealed class KamScript : HeroScript
    {
        public override string Key => "kam";

        const float DrumR = 6f, DrumHeal = 30f, DrumHasteT = 3f, DrumHaste = 0.25f;
        const float CallPickD = 18f, CallFindR = 15f, CallHeal = 80f, CallOver = 30f;
        const float TranceR = 10f, TranceHalfCone = 60f * Mathf.Deg2Rad, TranceT = 1.5f, TranceSlow = 0.3f;
        const float ShieldR = 10f, ShieldT = 2.5f, ShieldHealFrac = 0.5f;

        static readonly Color Drum = new Color(0.85f, 0.64f, 0.25f);
        static readonly Color Spirit = new Color(0.55f, 0.85f, 0.95f);

        public override float[] Cooldowns => new[] { 9f, 10f, 12f };

        public override Dictionary<string, string[]> Texts => new Dictionary<string, string[]>
        {
            ["fire"] = new[] { "Spirit Bolts", "Bolts of spirit fire, 15 damage.",
                               "Ruh Okları", "Ruh ateşinden oklar, 15 hasar." },
            ["alt"] = new[] { "Drumbeat", "Beat the drum: you and every ally within 6 m heal 30 and move 25% faster for 3 s.",
                              "Davul Sesi", "Davulu çal: sen ve 6 m içindeki bütün dostların 30 can kazanır, 3 sn boyunca %25 daha hızlı koşar." },
            ["skill"] = new[] { "Spirit Call", "Call a spirit to the ally in your sights (or the most wounded ally within 15 m you can see): heals 80 and gives 30 overhealth.",
                                "Ruh Çağrısı", "Nişan aldığın dosta (ya da 15 m içinde gördüğün en yaralı dosta) bir ruh çağır: 80 can ve 30 fazladan can verir." },
            ["skill2"] = new[] { "Trance", "Fall into a trance: enemies within 10 m in front of you are blinded and slowed by 30% for 1.5 s.",
                                 "Esrime", "Kendinden geç: önündeki 10 m içindeki düşmanlar 1,5 sn boyunca kör olur ve %30 yavaşlar." },
            ["ult"] = new[] { "Spirit Shield", "Spirits guard your allies: everyone within 10 m, you included, cannot be harmed for 2.5 s and heals half of their maximum health.",
                              "Ruh Kalkanı", "Ruhlar dostlarını korur: sen dahil 10 m içindeki herkes 2,5 sn boyunca hasar almaz ve en yüksek canının yarısı kadar iyileşir." },
            ["passive"] = new[] { "Spirit Drum", "Allies within 3 m of you regain 10 health per second (you regain 5).",
                                  "Ruh Davulu", "3 m yakınındaki dostlar saniyede 10 can kazanır (sen 5 kazanırsın)." },
        };

        public override HeroStory.Entry Story => new HeroStory.Entry
        {
            Difficulty = 2,
            StoryEn = "In the old Altai belief the kam is the go-between of the worlds. White shamans climb to Ülgen's sky; the black kam beats his drum until his soul rides it like a horse down into the lower world, to Erlik's court, to bargain for the sick and the dying. Kara Kam has made that journey so often that the spirits of the deep know his drum, and they answer it for his allies.",
            StoryTr = "Eski Altay inancında kam, dünyalar arasındaki aracıdır. Ak kamlar Ülgen'in göğüne yükselir; kara kam ise ruhu davulu bir at gibi binip alt dünyaya, Erlik'in sarayına inene dek çalar ve hastalarla ölmekte olanlar için pazarlık eder. Kara Kam bu yolculuğu öyle çok yapmıştır ki derinlerin ruhları davulunu tanır ve dostları için ona cevap verir.",
            TipsEn = new[]
            {
                "Stay close to your team: Spirit Drum heals allies within 3 m and Drumbeat reaches 6 m.",
                "Aim Spirit Call at a diver's target before the burst lands: the 30 overhealth soaks the first hits.",
                "Save Spirit Shield for the moment an enemy ultimate lands on your group."
            },
            TipsTr = new[]
            {
                "Takımına yakın dur: Ruh Davulu 3 m içindeki dostları iyileştirir, Davul Sesi 6 m'ye ulaşır.",
                "Ruh Çağrısı'nı saldırının hedefine hasar gelmeden at: 30 fazladan can ilk darbeleri emer.",
                "Ruh Kalkanı'nı düşman ultisi grubunun üstüne düştüğü an için sakla."
            },
            StrongAgainst = new[] { "albasti", "asena" },
            WeakAgainst = new[] { "mergen", "sulmus" },
        };

        public override float GaitPace => 2.6f;
        public override float GaitLean => 0.55f;
        public override string GaitSteps => "light";

        public override void TuneKit(Kit k)
        {
            k.Hp = 260f;
            k.Aura = 10f;
        }

        public override bool Alt(Match m, Unit u)
        {
            foreach (var a in Abilities.AlliesIn(m, u, u.Pos2, DrumR))
            {
                m.Heal(u, a, DrumHeal);
                a.Give("haste", DrumHasteT, DrumHaste);
            }
            m.Fx.Shockwave(u.transform.position, DrumR, Drum, 0.55f, 0.16f);
            m.Fx.Shockwave(u.transform.position, DrumR * 0.6f, Drum, 0.4f, 0.10f);
            if (u.IsPlayer) m.OnSound?.Invoke("boom"); // low thump: the drum
            return true;
        }

        static bool Needs(Unit a) => a.HpFrac < 0.98f || a.Over < CallOver;

        public override bool Skill(Match m, Unit u)
        {
            var a = Abilities.Pick(m, u, false, CallPickD, 0.5f);
            if (a != null && !Needs(a)) a = null;
            if (a == null)
            {
                float low = 0.98f;
                foreach (var b in Abilities.AlliesIn(m, u, u.Pos2, CallFindR))
                    if (b != u && b.HpFrac < low && m.World.LineOfSight(u.Chest, b.Chest)) { low = b.HpFrac; a = b; }
            }
            if (a == null) return false;
            m.Heal(u, a, CallHeal);
            a.Over = Mathf.Max(a.Over, CallOver);
            m.Fx.Beam(u.Chest, a.Chest, Spirit, 0.08f, 0.45f);
            m.Fx.Pillar(a.transform.position, Spirit, 2.6f, 0.35f, 0.7f);
            return true;
        }

        public override bool Skill2(Match m, Unit u)
        {
            foreach (var e in Abilities.FoesIn(m, u, u.Pos2, TranceR))
            {
                Vector2 d = e.Pos2 - u.Pos2;
                bool ahead = d.magnitude < u.R + e.R || Util.AngDiff(Mathf.Atan2(d.y, d.x), u.Ang) < TranceHalfCone;
                if (!ahead || !m.World.LineOfSight(u.Chest, e.Chest)) continue;
                e.Give("blind", TranceT);
                e.Give("slow", TranceT, TranceSlow);
                m.Fx.Smoke(e.Chest, new Color(0.12f, 0.08f, 0.16f, 0.8f), 0.7f, 6, 1.0f);
            }
            Vector3 fwd = new Vector3(Mathf.Cos(u.Ang), 0f, Mathf.Sin(u.Ang));
            for (int i = 1; i <= 3; i++)
                m.Fx.Smoke(u.Chest + fwd * (i * 2.5f), new Color(0.15f, 0.10f, 0.20f, 0.75f), 0.9f + i * 0.4f, 8, 1.1f);
            return true;
        }

        public override void Ult(Match m, Unit u)
        {
            foreach (var a in Abilities.AlliesIn(m, u, u.Pos2, ShieldR))
            {
                a.Invuln = Mathf.Max(a.Invuln, ShieldT);
                m.Heal(u, a, a.MaxHp * ShieldHealFrac);
                m.Fx.Pillar(a.transform.position, Spirit, 3.2f, 0.45f, ShieldT);
            }
            m.Fx.Shockwave(u.transform.position, ShieldR, Spirit, 0.8f, 0.12f);
        }

        public override void Bot(Match m, Unit u, BotState A, Unit t, float dist, float hpR, bool ready)
        {
            A.WantAlt = hpR < 0.6f || m.CountNear(u, DrumR, false, 0.9f) >= 2;
            A.WantSkill = m.CountNear(u, CallFindR, false, 0.9f) > 0;
            A.WantSkill2 = m.CountNear(u, TranceR, true) >= 2 || m.CountNear(u, 4f, true) >= 1;
            A.WantUlt = m.CountNear(u, ShieldR, false, 0.4f) >= 2 || m.CountNear(u, 12f, true) >= 3;
        }
    }
}
