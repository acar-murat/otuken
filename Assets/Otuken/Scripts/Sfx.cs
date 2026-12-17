using System.Collections.Generic;
using UnityEngine;

namespace Otuken
{
    /// <summary>
    /// Audio manager: plays the 27 CC0 Freesound clips from Resources/Sounds/ plus synthesized cues,
    /// menu throat-singing music, steppe wind ambience, and separate Master/Music/SFX/Lines/Ambience sliders.
    /// </summary>
    public sealed class Sfx
    {
        enum Wave { Sine, Triangle, Square, Saw }

        readonly AudioSource sfxSrc, musicSrc, ambSrc, lineSrc;
        readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
        bool appFocused = true;

        static readonly string[] SoundFiles =
        {
            "arrowhit", "boom", "bow", "dash", "death", "fire", "gong", "heal", "hit", "horn",
            "howl", "hurt", "jump", "kill", "lose", "menu_music", "orb", "respawn", "shield",
            "skill", "sparkle", "strike", "swing", "ui_click", "ult", "win", "wind"
        };

        public Sfx(GameObject host)
        {
            sfxSrc = MakeSource(host);
            musicSrc = MakeSource(host, true);
            ambSrc = MakeSource(host, true);
            lineSrc = MakeSource(host);

            foreach (var name in SoundFiles)
            {
                var c = Resources.Load<AudioClip>("Sounds/" + name);
                if (c != null) clips[name] = c;
            }

            // Synthesized fallbacks and crisp UI/hit confirmation cues
            EnsureSynth("tap", 900, 700, 0.04f, Wave.Sine, 0.25f);
            EnsureSynth("ui_click", 860, 640, 0.04f, Wave.Sine, 0.25f);
            EnsureSynth("tick", 1200, 1450, 0.035f, Wave.Triangle, 0.30f);
            EnsureSynth("headshot", 1550, 2200, 0.07f, Wave.Triangle, 0.42f);
            EnsureSynth("bow", 520, 240, 0.07f, Wave.Triangle, 0.35f);
            EnsureSynth("orb", 700, 900, 0.08f, Wave.Sine, 0.30f);
            EnsureSynth("swing", 180, 90, 0.08f, Wave.Saw, 0.25f);
            EnsureSynth("hit", 140, 60, 0.10f, Wave.Square, 0.22f);
            EnsureSynth("arrowhit", 280, 140, 0.08f, Wave.Triangle, 0.28f);
            EnsureSynth("hurt", 95, 50, 0.15f, Wave.Saw, 0.35f);
            EnsureSynth("skill", 300, 600, 0.20f, Wave.Triangle, 0.38f);
            EnsureSynth("ult", 110, 440, 0.55f, Wave.Saw, 0.40f);
            EnsureSynth("kill", 660, 990, 0.18f, Wave.Triangle, 0.40f);
            EnsureSynth("gong", 220, 218, 0.65f, Wave.Sine, 0.42f);
            EnsureSynth("win", 330, 660, 0.85f, Wave.Triangle, 0.45f);
            EnsureSynth("lose", 330, 110, 0.85f, Wave.Triangle, 0.45f);
            EnsureSynth("boom", 110, 38, 0.38f, Wave.Saw, 0.45f);
            EnsureSynth("dash", 240, 460, 0.12f, Wave.Sine, 0.28f);
            EnsureSynth("heal", 480, 760, 0.25f, Wave.Sine, 0.32f);
            EnsureSynth("sparkle", 880, 1320, 0.18f, Wave.Sine, 0.32f);
            EnsureSynth("shield", 220, 310, 0.16f, Wave.Triangle, 0.32f);
            EnsureSynth("death", 160, 55, 0.45f, Wave.Saw, 0.38f);
            EnsureSynth("respawn", 360, 720, 0.30f, Wave.Sine, 0.32f);
            EnsureSynth("horn", 196, 294, 0.70f, Wave.Saw, 0.38f);

            if (clips.TryGetValue("wind", out var wind)) { ambSrc.clip = wind; ambSrc.Play(); }
            ApplyVolumes();
        }

        static AudioSource MakeSource(GameObject host, bool loop = false)
        {
            var s = host.AddComponent<AudioSource>();
            s.playOnAwake = false;
            s.spatialBlend = 0f;
            s.loop = loop;
            return s;
        }

        void EnsureSynth(string name, float f0, float f1, float dur, Wave wave, float vol)
        {
            if (clips.ContainsKey(name)) return;
            const int rate = 44100;
            int n = Mathf.Max(1, (int)(rate * dur));
            var data = new float[n];
            double phase = 0;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)n;
                float f = f0 * Mathf.Pow(f1 / f0, t);
                phase += f / rate;
                float p = (float)(phase - System.Math.Floor(phase));
                float x = wave == Wave.Sine ? Mathf.Sin(p * Util.Tau)
                        : wave == Wave.Triangle ? 1f - 4f * Mathf.Abs(p - 0.5f)
                        : wave == Wave.Square ? (p < 0.5f ? 1f : -1f)
                        : 2f * p - 1f;
                float env = (1f - t) * (1f - t) * Mathf.Min(1f, i / 200f);
                data[i] = x * env * vol;
            }
            var clip = AudioClip.Create(name, n, 1, rate, false);
            clip.SetData(data, 0);
            clips[name] = clip;
        }

        public void SetFocus(bool focused)
        {
            appFocused = focused;
            ApplyVolumes();
        }

        public void SetMenuMusic(bool inMenu)
        {
            if (!clips.TryGetValue("menu_music", out var mClip)) return;
            if (inMenu)
            {
                if (musicSrc.clip != mClip) musicSrc.clip = mClip;
                if (!musicSrc.isPlaying) musicSrc.Play();
            }
            else if (musicSrc.isPlaying)
            {
                musicSrc.Stop();
            }
        }

        public void ApplyVolumes()
        {
            float master = (!appFocused && Settings.BgMute) ? 0f : Settings.Volume;
            AudioListener.volume = Mathf.Clamp01(master);
            sfxSrc.volume = Mathf.Clamp01(Settings.SfxVolume);
            musicSrc.volume = Mathf.Clamp01(Settings.MusicVolume);
            ambSrc.volume = Mathf.Clamp01(Settings.AmbienceVolume);
            lineSrc.volume = Mathf.Clamp01(Settings.LinesVolume);
        }

        public void Play(string name)
        {
            if (name == "cap") name = "gong";
            else if (name == "tap") name = clips.ContainsKey("ui_click") ? "ui_click" : "tap";
            if (clips.TryGetValue(name, out var c) && c != null)
                sfxSrc.PlayOneShot(c);
        }
    }

    /// <summary>Hero voice lines and optional subtitles (off by default per commit 03e7abd).</summary>
    public sealed class VoiceLines
    {
        public struct Caption
        {
            public string Speaker, Words;
            public Color Col;
            public float Left;
            public bool Ult;
        }

        const float LineRange = 22f, Cooldown = 4f;

        static readonly Dictionary<string, string[]> Lines = new Dictionary<string, string[]>
        {
            ["alp:skill"] = new[] { "Felt holds, steel breaks!", "Keçe tutar, çelik kırılır!" },
            ["alp:skill2"] = new[] { "Tonga leaps!", "Tonga atılır!" },
            ["alp:ult"] = new[] { "Brave men, tear your collars! To me!", "Yakanızı yırtın, alpler! Bana!" },
            ["alp:ult_enemy"] = new[] { "Hear the lament of the brave!", "Alplerin ağıdını duyun!" },
            ["alp:kill"] = new[] { "The tiger does not miss.", "Kaplan ıskalamaz." },
            ["alp:death"] = new[] { "The world... is turning...", "Dünya... döner..." },
            ["alp:spawn"] = new[] { "The Saka stand with me.", "Sakalar benimle." },

            ["asena:skill"] = new[] { "See the dog star!", "Çolpan'a bak!" },
            ["asena:skill2"] = new[] { "Follow me out!", "Ardımdan gelin!" },
            ["asena:ult"] = new[] { "The pack runs with us!", "Sürü bizimle koşuyor!" },
            ["asena:ult_enemy"] = new[] { "You hear the pack. Run.", "Sürüyü duydun. Kaç." },
            ["asena:kill"] = new[] { "The wolf feeds.", "Kurt doydu." },
            ["asena:death"] = new[] { "Ergenekon... remember...", "Ergenekon'u... unutma..." },
            ["asena:spawn"] = new[] { "The grey wolf leads.", "Boz kurt önde." },

            ["mergen:skill"] = new[] { "Judged.", "Hüküm verildi." },
            ["mergen:skill2"] = new[] { "White horse, ride!", "Ak at, koş!" },
            ["mergen:ult"] = new[] { "Tengri guides this arrow!", "Bu oku Tengri yönlendirir!" },
            ["mergen:ult_enemy"] = new[] { "No shield stops Tengri's arrow.", "Tengri'nin okunu kalkan durdurmaz." },
            ["mergen:kill"] = new[] { "As it was meant.", "Yazılan buydu." },
            ["mergen:death"] = new[] { "I missed... once.", "Bir kez... ıskaladım." },
            ["mergen:spawn"] = new[] { "My eye is clear.", "Gözüm açık." },

            ["umay:skill"] = new[] { "Hold the cradle string!", "Beşik ipine tutun!" },
            ["umay:skill2"] = new[] { "Burn, Od Ana!", "Yan, Od Ana!" },
            ["umay:ult"] = new[] { "Your souls are in my keeping. Rise!", "Canlarınız bende. Kalkın!" },
            ["umay:ult_enemy"] = new[] { "The Mother calls her children home.", "Ana yavrularını çağırıyor." },
            ["umay:kill"] = new[] { "Go to the earth.", "Toprağa dön." },
            ["umay:death"] = new[] { "My children...", "Yavrularım..." },
            ["umay:spawn"] = new[] { "I watch over you.", "Üzerinizdeyim." },

            ["tepegoz:skill"] = new[] { "Mother's ring!", "Anamın yüzüğü!" },
            ["tepegoz:skill2"] = new[] { "Tribute!", "Haraç!" },
            ["tepegoz:ult"] = new[] { "The earth shakes!", "Yer sarsılsın!" },
            ["tepegoz:ult_enemy"] = new[] { "I'll grind you into the ground!", "Sizi toprağa gömerim!" },
            ["tepegoz:kill"] = new[] { "Sixty sheep, one more man.", "Altmış koyun, bir yiğit daha." },
            ["tepegoz:death"] = new[] { "My eye! My eye!", "Gözüm! Gözüm!" },
            ["tepegoz:spawn"] = new[] { "Bring me young men.", "Getirin bana yiğitleri." },

            ["albasti:skill"] = new[] { "Sleep... I'm on your chest.", "Uyu... göğsündeyim." },
            ["albasti:skill2"] = new[] { "Who am I now?", "Şimdi ben kimim?" },
            ["albasti:ult"] = new[] { "Dream with me...", "Benimle düş gör..." },
            ["albasti:ult_enemy"] = new[] { "Close your eyes. Close them.", "Kapat gözlerini. Kapat." },
            ["albasti:kill"] = new[] { "Sweet dreams.", "Tatlı düşler." },
            ["albasti:death"] = new[] { "My hair... untied...", "Saçım... çözüldü..." },
            ["albasti:spawn"] = new[] { "They're asleep. Good.", "Uyuyorlar. İyi." },

            ["sulmus:skill"] = new[] { "Wrong way!", "Yanlış yol!" },
            ["sulmus:skill2"] = new[] { "Down below!", "Aşağıya!" },
            ["sulmus:ult"] = new[] { "A black star falls!", "Kara yıldız düşüyor!" },
            ["sulmus:ult_enemy"] = new[] { "Look up. It's coming.", "Yukarı bak. Geliyor." },
            ["sulmus:kill"] = new[] { "Lost forever.", "Yolunu yitirdi." },
            ["sulmus:death"] = new[] { "Back to the dark...", "Karanlığa dönüş..." },
            ["sulmus:spawn"] = new[] { "Erlik sends me.", "Beni Erlik gönderdi." },

            ["erlik:skill"] = new[] { "The underworld answers.", "Yeraltı cevap verir." },
            ["erlik:skill2"] = new[] { "Rise, servants.", "Kalkın, kullarım." },
            ["erlik:ult"] = new[] { "All souls come to me in the end!", "Sonunda bütün canlar bana gelir!" },
            ["erlik:ult_enemy"] = new[] { "Your soul is already mine.", "Canın zaten benim." },
            ["erlik:kill"] = new[] { "Another for my halls.", "Sarayıma bir can daha." },
            ["erlik:death"] = new[] { "I'll be waiting below.", "Aşağıda beklerim." },
            ["erlik:spawn"] = new[] { "The khan of the underworld walks.", "Yeraltının hanı yürüyor." },
        };

        public readonly List<Caption> Captions = new List<Caption>();
        readonly Dictionary<int, float> lastSpoken = new Dictionary<int, float>();

        public void Tick(float dt)
        {
            for (int i = Captions.Count - 1; i >= 0; i--)
            {
                var c = Captions[i];
                c.Left -= dt;
                if (c.Left <= 0f) Captions.RemoveAt(i);
                else Captions[i] = c;
            }
        }

        public void Say(Unit u, string ev, Unit me, float now)
        {
            if (u == null || me == null) return;
            bool isUlt = ev == "ult";
            int id = u.GetHashCode();
            if (!isUlt)
            {
                if (lastSpoken.TryGetValue(id, out float prev) && now - prev < Cooldown) return;
                float chance = ev == "death" ? 0.8f : (ev == "spawn" ? 0.35f : 0.55f);
                if (Random.value > chance) return;
                if (u != me && Vector3.Distance(u.transform.position, me.transform.position) > LineRange) return;
            }
            string key = u.Hero.Key + ":" + (isUlt && u.Team != me.Team ? "ult_enemy" : ev);
            if (!Lines.TryGetValue(key, out var pair)) return;
            lastSpoken[id] = now;
            if (!Settings.Subtitles) return;

            string words = Loc.Lang == "tr" ? pair[1] : pair[0];
            Color tc = Color.Lerp(HeroDb.TeamColor[Mathf.Clamp(u.Team, 0, HeroDb.TeamColor.Length - 1)], Color.white, 0.35f);
            Captions.Add(new Caption { Speaker = u == me ? u.Hero.Name : u.DisplayName, Words = words, Col = tc, Left = isUlt ? 3.2f : 2.6f, Ult = isUlt });
            if (Captions.Count > 3) Captions.RemoveAt(0);
        }
    }

    /// <summary>Nine-step practice round for new players, ported from scripts/tutorial.gd.</summary>
    public sealed class Tutorial
    {
        public static readonly string[] Steps = { "move", "look", "jump", "fire", "alt", "skill", "skill2", "ult", "takedown", "done" };
        public int StepIndex;
        public float Progress;

        float t, yaw0, turned;
        Vector2 fromPos;
        int hits, uses0, kills0;
        Unit dummy;

        public string Key => Steps[Mathf.Clamp(StepIndex, 0, Steps.Length - 1)];
        public bool Finished => Key == "done";

        public void Begin(Match m, float curYaw)
        {
            StepIndex = 0;
            yaw0 = curYaw;
            var p = m.Player;
            if (p != null)
            {
                Vector2 fwd = p.Dir2.normalized;
                Vector2 side = new Vector2(-fwd.y, fwd.x);
                int i = 0;
                foreach (var u in m.Units)
                    if (u != p && u.Team == p.Team)
                    {
                        u.Place(Steppe.ClampToField(p.Pos2 - fwd * 6f + side * ((i - 1.5f) * 2.2f), u.R));
                        i++;
                    }
            }
            Enter(m);
        }

        public void OnHit() => hits++;

        public void Update(Match m, float curYaw, float dt)
        {
            if (Finished || m?.Player == null || !m.Player.Alive) return;
            t += dt;
            var p = m.Player;
            switch (Key)
            {
                case "move":
                    Progress = Mathf.Clamp01(Vector2.Distance(p.Pos2, fromPos) / 8f);
                    break;
                case "look":
                    turned += Util.AngDiff(curYaw, yaw0);
                    yaw0 = curYaw;
                    Progress = Mathf.Clamp01(turned / 4f);
                    break;
                case "jump":
                    if (p.Velocity.y > 1.5f && !p.IsOnFloor) Progress = 1f;
                    break;
                case "fire":
                    KeepDummy(m);
                    Progress = Mathf.Clamp01(hits / 3f);
                    break;
                case "alt":
                case "skill":
                case "skill2":
                case "ult":
                    if (Key == "ult" && (t < 0.2f || Used(m) == uses0)) p.Ult = 100f;
                    KeepDummy(m);
                    Progress = Used(m) > uses0 ? 1f : 0f;
                    break;
                case "takedown":
                    KeepDummy(m);
                    Progress = p.Kills > kills0 ? 1f : (dummy != null ? Mathf.Clamp(1f - dummy.Hp / Mathf.Max(1f, dummy.MaxHp), 0f, 0.95f) : 0f);
                    break;
            }
            if (Progress >= 1f && t > 0.6f)
            {
                StepIndex++;
                Enter(m);
                m.OnSound?.Invoke("gong");
            }
        }

        void Enter(Match m)
        {
            t = 0f; Progress = 0f; turned = 0f; hits = 0;
            if (m.Player != null)
            {
                fromPos = m.Player.Pos2;
                kills0 = m.Player.Kills;
                uses0 = Used(m);
            }
            if (Key == "takedown" && dummy != null && dummy.Alive)
                dummy.Hp = dummy.MaxHp * 0.35f;
        }

        int Used(Match m) => m.Player != null && m.Uses.TryGetValue(m.Player.Hero.Key + ":" + Key, out int c) ? c : 0;

        void KeepDummy(Match m)
        {
            var p = m.Player;
            if (dummy == null || !dummy.Alive)
            {
                dummy = null;
                foreach (var u in m.Units) if (u.Alive && u.Team != p.Team) { dummy = u; break; }
                if (dummy == null) return;
                dummy.Place(Steppe.ClampToField(p.Pos2 + p.Dir2 * 7f, dummy.R));
            }
            if (Vector2.Distance(dummy.Pos2, p.Pos2) > 25f) dummy = null;
        }
    }
}
