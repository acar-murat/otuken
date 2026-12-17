using System.Collections.Generic;
using UnityEngine;

namespace Otuken
{
    /// <summary>
    /// Bozkurt, the grey wolf who led the Turks out of Ergenekon. Scout and flanker: marks and reveals
    /// prey, dashes leaving a haste trail, and hits revealed enemies harder.
    /// </summary>
    public sealed class BozkurtScript : HeroScript
    {
        public override string Key => "bozkurt";

        const float HowlRange = 25f;
        const float HowlCone = 0.35f;
        const float HowlConeBot = 0.6f;
        const float HowlReveal = 5f;
        const float HowlMark = 4f;

        const float DashSpeed = 20f;
        const float DashTime = 0.26f;
        const float DashDmg = 40f;
        const float TrailR = 2.2f;
        const float TrailLife = 4f;

        const float NoseRange = 20f;
        const float NoseReveal = 4f;
        const float NoseHaste = 0.3f;
        const float NoseHasteT = 3f;

        const float UltAllyR = 14f;
        const float UltHaste = 0.35f;
        const float UltHasteT = 6f;
        const float UltOver = 50f;
        const float UltRevealR = 30f;
        const float UltRevealT = 6f;

        const float PackBonus = 1.15f;

        static readonly Color Grey = new Color(0.62f, 0.72f, 0.80f);

        public override float[] Cooldowns => new[] { 8f, 9f, 12f };

        public override Dictionary<string, string[]> Texts => new Dictionary<string, string[]>
        {
            ["fire"] = new[] { "Grey Claws", "Fast claw strikes, 21 damage.",
                               "Boz Pençeler", "Hızlı pençe darbeleri, 21 hasar." },
            ["alt"] = new[] { "Howl", "Howl at the enemy in your sights (up to 25 m): revealed for 5 s and marked for 4 s, taking 25% more damage.",
                              "Uluma", "Nişangâhındaki düşmana ulu (25 m'ye kadar): 5 sn görünür olur, 4 sn işaretlenir ve %25 fazla hasar alır." },
            ["skill"] = new[] { "Ergenekon Path", "Dash about 5 m forward, dealing 40 damage to enemies in your path, and leave a trail for a few seconds that makes allies on it 35% faster.",
                                "Ergenekon Yolu", "Yaklaşık 5 m ileri atıl, yolundaki düşmanlara 40 hasar ver ve birkaç saniye boyunca üstündeki dostları %35 hızlandıran bir iz bırak." },
            ["skill2"] = new[] { "Keen Nose", "Sniff out every enemy within 20 m: they are revealed for 4 s. You gain 30% speed for 3 s.",
                                 "Keskin Burun", "20 m içindeki bütün düşmanların kokusunu al: 4 sn görünür olurlar. 3 sn boyunca %30 hızlanırsın." },
            ["ult"] = new[] { "Grey Wolf's Road", "Show your pack the way: allies within 14 m gain 35% speed for 6 s and 50 overhealth, and every enemy within 30 m is revealed for 6 s.",
                              "Bozkurt'un Yolu", "Sürüne yolu göster: 14 m içindeki dostlar 6 sn %35 hızlanır ve 50 ek can kazanır; 30 m içindeki bütün düşmanlar 6 sn görünür olur." },
            ["passive"] = new[] { "Pack Sense", "You deal 15% more damage to revealed enemies.",
                                  "Sürü Sezgisi", "Görünür olan düşmanlara %15 fazla hasar verirsin." },
        };

        public override HeroStory.Entry Story => new HeroStory.Entry
        {
            Difficulty = 2,
            StoryEn = "In the Ergenekon legend the Turks, beaten and hunted, hid for four hundred years in a valley walled by iron mountains. When a smith melted the mountain, a grey wolf, Bozkurt, appeared and led the people out to the open steppe. The grey wolf became the guide and banner of the Göktürks.",
            StoryTr = "Ergenekon destanında yenilip kovalanan Türkler, dört yüz yıl boyunca demir dağlarla çevrili bir vadide saklandı. Bir demirci dağı erittiğinde bir boz kurt göründü ve halkı açık bozkıra çıkardı. Bozkurt, Göktürklerin kılavuzu ve sancağı oldu.",
            TipsEn = new[]
            {
                "Open with Howl: the target is revealed and takes 25% more damage, and Pack Sense adds 15% more from you.",
                "Use Ergenekon Path to flank or escape; allies who follow your trail move 35% faster.",
                "Keen Nose finds hidden enemies around corners; Grey Wolf's Road starts a team push with speed and 50 overhealth.",
            },
            TipsTr = new[]
            {
                "Uluma ile başla: hedef görünür olur ve %25 fazla hasar alır; Sürü Sezgisi senin vuruşlarına %15 daha ekler.",
                "Ergenekon Yolu ile yandan dolaş ya da kaç; izini takip eden dostlar %35 hızlı koşar.",
                "Keskin Burun köşedeki düşmanları bulur; Bozkurt'un Yolu hız ve 50 ek canla takımca saldırıyı başlatır.",
            },
            StrongAgainst = new[] { "albasti", "mergen", "sahmaran" },
            WeakAgainst = new[] { "tepegoz", "alp", "erlik" },
        };

        public override float GaitPace => 2.1f;
        public override float GaitLean => 0.8f;
        public override string GaitSteps => "light";

        public override void TuneKit(Kit k)
        {
            k.Damage = 21f;
            k.Speed *= 1.05f;
            k.WeaponText = "Fast claw strikes, 21 damage.";
            k.WeaponTextTr = "Hızlı pençe darbeleri, 21 hasar.";
        }

        public override bool Alt(Match m, Unit u)
        {
            var t = Abilities.Pick(m, u, true, HowlRange, u.IsPlayer ? HowlCone : HowlConeBot);
            if (t == null) return false;
            t.Give("reveal", HowlReveal);
            t.Give("mark", HowlMark);
            m.Fx.Beam(u.Eye + u.AimDir * 0.5f, t.Chest, Grey, 0.05f, 0.3f);
            m.Fx.Shockwave(u.transform.position, 2.0f, Grey, 0.4f);
            m.Fx.Sparks(t.Chest, Grey, 12, 5f);
            if (u.IsPlayer) m.OnSound?.Invoke("strike");
            return true;
        }

        public override bool Skill(Match m, Unit u)
        {
            m.AddZone("trail", u, u.Pos2, TrailR, TrailLife, m.Fx.ZoneVisual(u.Pos2, TrailR, Grey, TrailLife));
            Abilities.StartDash(m, u, "wolf", u.Dir2, DashSpeed, DashTime, DashDmg);
            return true;
        }

        public override bool Skill2(Match m, Unit u)
        {
            foreach (var e in Abilities.FoesIn(m, u, u.Pos2, NoseRange))
            {
                e.Give("reveal", NoseReveal);
                m.Fx.Sparks(e.Chest, Grey, 6, 3f);
            }
            u.Give("haste", NoseHasteT, NoseHaste);
            m.Fx.Shockwave(u.transform.position, NoseRange, Grey, 0.6f, 0.08f);
            return true;
        }

        public override void Ult(Match m, Unit u)
        {
            foreach (var a in Abilities.AlliesIn(m, u, u.Pos2, UltAllyR))
            {
                a.Give("haste", UltHasteT, UltHaste);
                a.Over = Mathf.Max(a.Over, UltOver);
                m.Fx.Pillar(a.transform.position, Grey, 2.6f, 0.35f, 0.6f);
            }
            foreach (var e in Abilities.FoesIn(m, u, u.Pos2, UltRevealR))
                e.Give("reveal", UltRevealT);
            m.Fx.Shockwave(u.transform.position, UltAllyR, Grey, 0.8f, 0.1f);
            m.Fx.Pillar(u.transform.position, Abilities.Star, 4.0f, 0.5f, 0.9f);
            if (u.IsPlayer) m.OnSound?.Invoke("boom");
        }

        public override void Bot(Match m, Unit u, BotState A, Unit t, float dist, float hpR, bool ready)
        {
            A.WantAlt = ready && dist < 22f && !t.HasStatus("mark");
            A.WantSkill = ready && dist > 3f && dist < 10f;
            A.WantSkill2 = t == null || dist > 12f;
            A.WantUlt = m.CountNear(u, UltAllyR, false) >= 2 && m.CountNear(u, 15f, true) >= 1;
        }

        public override float DamageDealt(Match m, Unit src, Unit t, float amt)
        {
            if (t != null && t.HasStatus("reveal")) amt *= PackBonus;
            return amt;
        }
    }
}
