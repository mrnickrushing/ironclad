using UnityEngine;

namespace Ironclad.Game
{
    /// <summary>
    /// The sounds Ironclad makes for itself rather than loading from files: the engine's chuff, the firebox's roar, the
    /// safety valve, wind over the prairie, the heartbeat under low hull, and the fight (shots, shells, struck plate,
    /// the three-bell whistle). All mono at 22 kHz, built once at start-up.
    /// </summary>
    static class Steamworks
    {
        const int Rate = 22050;

        /// <summary>A sample buffer and its random source, seeded from the sound's name so it is the same every launch.</summary>
        sealed class Tape
        {
            public readonly float[] Samples;
            readonly System.Random _dice;
            public Tape(string name, float seconds, int seed = 0)
            {
                Samples = new float[Mathf.Max(1, (int)(seconds * Rate))];
                _dice = new System.Random(seed != 0 ? seed : StableSeed(name));
            }
            public int Length { get { return Samples.Length; } }
            public float Hiss() { return (float)_dice.NextDouble() * 2f - 1f; }
            public bool Chance(double perSample) { return _dice.NextDouble() < perSample; }
            public float Roll() { return (float)_dice.NextDouble(); }
        }

        static int StableSeed(string name)
        {
            unchecked
            {
                int h = 17;
                foreach (char c in name) h = h * 31 + c;
                return h;
            }
        }

        /// <summary>One-pole low-pass coefficient for a cut-off in Hz.</summary>
        static float Pole(float hz) { return Mathf.Clamp01(2f * Mathf.PI * hz / Rate); }

        static AudioClip Seal(string name, Tape tape, int loopBlend = 0, int fadeIn = 0, int fadeOut = 0)
        {
            var s = tape.Samples;
            int n = s.Length;
            // A loop's tail is blended into its head so the seam doesn't click.
            for (int i = 0; i < loopBlend && i < n / 2; i++)
            {
                float k = i / (float)loopBlend;
                s[i] = s[i] * k + s[n - loopBlend + i] * (1f - k);
            }
            for (int i = 0; i < fadeIn && i < n; i++) s[i] *= i / (float)fadeIn;
            for (int i = 0; i < fadeOut && i < n; i++) s[n - 1 - i] *= i / (float)fadeOut;
            for (int i = 0; i < n; i++) s[i] = Mathf.Clamp(s[i], -1f, 1f);
            var clip = AudioClip.Create(name, n, 1, Rate, false);
            clip.SetData(s, 0);
            return clip;
        }

        /// <summary>Four exhaust beats to a turn of the driving wheels, the first the hardest.</summary>
        public static AudioClip Chuff()
        {
            const float turn = 0.56f;
            var tape = new Tape("chuff", turn, 4);
            float body = 0, depth = 0;
            float[] weight = { 1f, 0.6f, 0.8f, 0.6f };
            for (int i = 0; i < tape.Length; i++)
            {
                float t = i / (float)Rate, beat = turn / 4f;
                int which = Mathf.Min(3, (int)(t / beat));
                float since = t - which * beat;
                float puff = Mathf.Exp(-26f * since) * Mathf.Min(1f, since / 0.004f) * weight[which];
                body += 0.22f * (tape.Hiss() - body);
                depth += 0.05f * (body - depth);
                tape.Samples[i] = (1.4f * body + 2.2f * depth) * puff;
            }
            return Seal("Chuff", tape, fadeOut: 200);
        }

        /// <summary>Low hull: two thumps a beat at 100 a minute over a dark, swelling drone, four beats to the loop.</summary>
        public static AudioClip Heartbeat()
        {
            const float beat = 0.6f;
            var tape = new Tape("heartbeat", beat * 4, 11);
            float rumble = 0;
            for (int i = 0; i < tape.Length; i++)
            {
                float t = i / (float)Rate, inBeat = t % beat;
                float thump = Thump(inBeat, 1f) + Thump(inBeat - 0.17f, 0.7f);
                rumble += 0.02f * (tape.Hiss() - rumble);
                float swell = 0.55f + 0.45f * Mathf.Sin(2f * Mathf.PI * t / (beat * 4));
                float drone = 0;
                drone += 0.45f * Mathf.Sin(2f * Mathf.PI * 110f * t);
                drone += 0.3f * Mathf.Sin(2f * Mathf.PI * 116.5f * t);
                drone += 0.15f * Mathf.Sin(2f * Mathf.PI * 220f * t);
                drone += 0.1f * Mathf.Sin(2f * Mathf.PI * 233f * t);
                tape.Samples[i] = 0.7f * thump + 0.2f * swell * drone + 0.6f * rumble;
            }
            return Seal("Heartbeat", tape, fadeIn: 300, fadeOut: 300);
        }

        /// <summary>One heart thump <paramref name="u"/> seconds in. Its fundamental is under a phone speaker's range, so
        /// overtones carry it.</summary>
        static float Thump(float u, float level)
        {
            if (u < 0 || u > 0.25f) return 0;
            float env = Mathf.Exp(-22f * u) * Mathf.Min(1f, u / 0.003f) * level;
            float f = Mathf.Sin(2f * Mathf.PI * (52f - 30f * u) * u)
                    + 0.55f * Mathf.Sin(2f * Mathf.PI * (130f - 60f * u) * u)
                    + 0.25f * Mathf.Sin(2f * Mathf.PI * 230f * u);
            return f * env;
        }

        /// <summary>Wind over open country: dark noise breathing slowly in a loop.</summary>
        public static AudioClip Prairie()
        {
            var tape = new Tape("Wind", 6f);
            float air = 0, a = Pole(260f);
            for (int i = 0; i < tape.Length; i++)
            {
                air += a * (tape.Hiss() - air);
                float breath = 0.6f + 0.4f * Mathf.Sin(2f * Mathf.PI * i / tape.Length);
                tape.Samples[i] = 2.2f * air * breath;
            }
            return Seal("Prairie", tape, loopBlend: 2000);
        }

        /// <summary>A band of steady noise in a loop: the fire's roar (low, with coal spitting) or the valve's hiss (high).</summary>
        public static AudioClip Strip(string name, float seconds, float low, float high, float spitsPerSecond)
        {
            var tape = new Tape(name, seconds);
            float upper = 0, lower = 0, spit = 0, a = Pole(high), b = Pole(low);
            bool highBand = low > 200f;
            for (int i = 0; i < tape.Length; i++)
            {
                float w = tape.Hiss();
                upper += a * (w - upper);
                lower += b * (w - lower);
                float tone = highBand ? 3.2f * (upper - lower) : 2.6f * upper;
                if (spitsPerSecond > 0 && tape.Chance(spitsPerSecond / Rate)) spit = 0.5f + 0.5f * tape.Roll();
                spit *= 0.992f;
                float sway = 0.8f + 0.2f * Mathf.Sin(6f * Mathf.PI * i / tape.Length);
                tape.Samples[i] = tone * sway + 0.9f * spit * w;
            }
            return Seal(name, tape, loopBlend: 2000);
        }

        /// <summary>The fight's sounds and the firebox's, by name; null for a name that isn't one of them.</summary>
        public static AudioClip Make(string name)
        {
            switch (name)
            {
                case "shot": return Report(name, 0.12f, 5200, 34, 190, 0.35f, 0.5f);
                case "rifle": return Report(name, 0.38f, 3600, 13, 130, 0.5f, 0.6f);
                case "cannon": return Report(name, 0.7f, 1400, 6.5f, 72, 0.9f, 0.55f);
                case "boom": return Report(name, 1.1f, 900, 4.2f, 52, 1f, 0.5f);
                case "fall": return Report(name, 0.2f, 1500, 18, 150, 0.5f, 0.7f);
                case "zap": return Report(name, 0.2f, 8000, 16, 1400, 0.5f, 0.8f);
                case "flame": return Report(name, 0.4f, 1100, 5, 0, 0, 0);
                case "shovel": return Report(name, 0.22f, 7000, 20, 95, 0.55f, 0.4f);
                case "roar": return Report(name, 0.9f, 520, 3.2f, 46, 0.5f, 0.2f);
                case "hiss": return Report(name, 1.2f, 9000, 2.2f, 0, 0, 0);
                case "clang": return Plate(name, 0.35f, 6000, 12, 880);
                case "clink": return Plate(name, 0.18f, 9000, 26, 1650);
                case "scrape": return Scrape();
                case "whistle": return Whistle();
                case "cue": return Cue();
                default: return null;
            }
        }

        /// <summary>A burst of noise with a falling tone under it: gunfire, shells, the fire catching.</summary>
        static AudioClip Report(string name, float seconds, float cutoff, float decay, float tone, float toneLevel, float fall)
        {
            var tape = new Tape(name, seconds);
            float noise = 0, a = Pole(cutoff), phase = 0;
            for (int i = 0; i < tape.Length; i++)
            {
                float t = i / (float)Rate, k = i / (float)tape.Length;
                noise += a * (tape.Hiss() - noise);
                phase += 2f * Mathf.PI * tone * (1f - fall * k) / Rate;
                float env = Mathf.Exp(-decay * t) * Mathf.Min(1f, i / 40f) * (1f - k * k * k);
                tape.Samples[i] = (1.8f * noise + toneLevel * Mathf.Sin(phase)) * env;
            }
            return Seal(name, tape);
        }

        /// <summary>The call to blow the whistle: two quick bright bell strokes, the second higher, so it stands apart
        /// from every gun and plate in the fight.</summary>
        static AudioClip Cue()
        {
            const float seconds = 0.62f, gap = 0.16f;
            var tape = new Tape("cue", seconds);
            for (int i = 0; i < tape.Length; i++)
            {
                float t = i / (float)Rate, v = 0;
                for (int k = 0; k < 2; k++)
                {
                    float at = t - k * gap; if (at < 0) continue;
                    float f = k == 0 ? 1046.5f : 1568f;      // C6, then G6
                    float ring = 0.6f * Mathf.Sin(2 * Mathf.PI * f * at) + 0.25f * Mathf.Sin(2 * Mathf.PI * f * 2.01f * at) + 0.12f * Mathf.Sin(2 * Mathf.PI * f * 3.03f * at);
                    v += ring * Mathf.Exp(-(k == 0 ? 14f : 8f) * at) * Mathf.Min(1f, at * 400f);
                }
                tape.Samples[i] = 0.55f * v * (1f - Mathf.Pow(t / seconds, 4));
            }
            return Seal("cue", tape);
        }

        /// <summary>Struck iron: a short noise with three inharmonic partials ringing on.</summary>
        static AudioClip Plate(string name, float seconds, float cutoff, float decay, float pitch)
        {
            var tape = new Tape(name, seconds);
            float noise = 0, a = Pole(cutoff), phase = 0;
            for (int i = 0; i < tape.Length; i++)
            {
                float t = i / (float)Rate, k = i / (float)tape.Length;
                noise += a * (tape.Hiss() - noise);
                phase += 2f * Mathf.PI * pitch / Rate;
                float ring = 0.5f * Mathf.Sin(phase) + 0.3f * Mathf.Sin(2.76f * phase) + 0.2f * Mathf.Sin(5.4f * phase);
                float env = Mathf.Exp(-decay * t) * Mathf.Min(1f, i / 40f) * (1f - k * k * k);
                tape.Samples[i] = (1.8f * noise + 0.6f * ring) * env;
            }
            return Seal(name, tape);
        }

        /// <summary>The shovel through the coal: grit that brightens as the blade digs, lumps catching it.</summary>
        static AudioClip Scrape()
        {
            var tape = new Tape("scrape", 0.3f, 31);
            float bright = 0, dull = 0, lump = 0;
            for (int i = 0; i < tape.Length; i++)
            {
                float k = i / (float)tape.Length, w = tape.Hiss();
                bright += Pole(Mathf.Lerp(1800f, 5200f, k)) * (w - bright);
                dull += 0.04f * (w - dull);
                if (tape.Chance(0.004)) lump = 1;
                lump *= 0.985f;
                float env = Mathf.Min(1f, i / 300f) * (1f - k * k) * (0.55f + 0.45f * lump);
                tape.Samples[i] = 2.4f * (bright - dull) * env;
            }
            return Seal("scrape", tape);
        }

        /// <summary>A three-bell steam whistle (G, B, D) with breath in it, sagging a little as it opens.</summary>
        static AudioClip Whistle()
        {
            const float seconds = 1.5f;
            var tape = new Tape("whistle", seconds, 7);
            float breath = 0;
            float[] bells = { 392f, 494f, 587f };
            for (int i = 0; i < tape.Length; i++)
            {
                float t = i / (float)Rate;
                breath += 0.35f * (tape.Hiss() - breath);
                float sag = 1f - 0.03f * Mathf.Exp(-9f * t), voice = 0;
                foreach (float f in bells)
                    voice += 0.2f * Mathf.Sin(2f * Mathf.PI * f * sag * t) + 0.06f * Mathf.Sin(4f * Mathf.PI * f * sag * t);
                float env = Mathf.Min(1f, t / 0.08f) * Mathf.Min(1f, (seconds - t) / 0.35f);
                tape.Samples[i] = 0.8f * env * (voice + 0.35f * breath);
            }
            return Seal("whistle", tape);
        }
    }

    /// <summary>
    /// Ironclad's sound desk: interface sounds from Resources/Audio (a name may have takes name_2..name_4, picked at
    /// random), the fight's sounds from <see cref="Steamworks"/>, two music loops ("day" rolling, "night" at rest)
    /// cross-faded, and the running beds (wind, the engine, the firebox, the heartbeat at low hull).
    /// </summary>
    public static class Calliope
    {
        const string MusicKey = "ironclad.audio.music", MuteKey = "ironclad.audio.muted";
        const float MusicVolume = 0.32f;
        const int Voices = 10;

        static readonly System.Collections.Generic.Dictionary<string, AudioClip[]> Takes = new System.Collections.Generic.Dictionary<string, AudioClip[]>();
        static AudioSource[] _voices;
        static int _nextVoice;
        static AudioSource _wind, _engine, _dayTune, _nightTune, _heart, _firebox, _valve;

        /// <summary>Music on or off; separate from the sounds.</summary>
        public static bool Music
        {
            get { return PlayerPrefs.GetInt(MusicKey, 1) != 0; }
            set { PlayerPrefs.SetInt(MusicKey, value ? 1 : 0); PlayerPrefs.Save(); }
        }

        /// <summary>Everything silent.</summary>
        public static bool Muted
        {
            get { return PlayerPrefs.GetInt(MuteKey, 0) != 0; }
            set
            {
                PlayerPrefs.SetInt(MuteKey, value ? 1 : 0);
                PlayerPrefs.Save();
                AudioListener.volume = value ? 0f : 1f;
            }
        }

        static AudioSource Channel(Transform desk, string name, AudioClip clip, bool loop, int priority = 128)
        {
            var source = new GameObject(name).AddComponent<AudioSource>();
            source.transform.SetParent(desk, false);
            source.clip = clip;
            source.loop = loop;
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            source.volume = 0f;
            source.priority = priority;
            return source;
        }

        public static void Init(Transform root)
        {
            var desk = new GameObject("Sound desk").transform;
            desk.SetParent(root, false);
            _voices = new AudioSource[Voices];
            for (int i = 0; i < Voices; i++) _voices[i] = Channel(desk, "Voice " + (i + 1), null, false);

            _wind = Channel(desk, "Wind", Steamworks.Prairie(), true);
            _wind.volume = 0.05f;
            _wind.Play();
            _engine = Channel(desk, "Engine", Steamworks.Chuff(), true);
            // Christmas (1-26 December by the phone's date) has its own two tunes.
            bool yule = Ironclad.Core.Railroad.InSeason(System.DateTime.Now);
            _dayTune = Channel(desk, "Music day", (yule ? Resources.Load<AudioClip>("Audio/Music/christmas_day") : null) ?? Resources.Load<AudioClip>("Audio/Music/day"), true, 0);
            _nightTune = Channel(desk, "Music night", (yule ? Resources.Load<AudioClip>("Audio/Music/christmas_night") : null) ?? Resources.Load<AudioClip>("Audio/Music/night"), true, 0);
            _heart = Channel(desk, "Heartbeat", Steamworks.Heartbeat(), true, 0);
            _firebox = Channel(desk, "Firebox", Steamworks.Strip("Firebox", 3f, 40f, 420f, 9f), true);
            _valve = Channel(desk, "Safety valve", Steamworks.Strip("Hiss", 2f, 2600f, 9500f, 0f), true);
            AudioListener.volume = Muted ? 0f : 1f;
        }

        /// <summary>Moves a looping source toward a level and stops it when silent, so nothing decodes for nothing.</summary>
        static void Glide(AudioSource source, float level, float step)
        {
            if (source == null) return;
            source.volume = Mathf.MoveTowards(source.volume, level, step);
            bool audible = source.volume > 0.001f;
            if (audible && !source.isPlaying && source.clip != null) source.Play();
            else if (!audible && source.isPlaying) source.Stop();
        }

        /// <summary>
        /// The music follows the game: "day" while the train rolls (<paramref name="night"/> 0), "night" in the depot and
        /// at stations (1), with a slow cross-fade; <paramref name="duck"/> lowers both for the title or a card, and
        /// <paramref name="danger"/> (0..1, low hull) brings the heartbeat in and draws the day loop back.
        /// </summary>
        public static void KeepTune(float night, float dt, float duck = 1f, float danger = 0f)
        {
            if (_dayTune == null) return;
            float level = Music ? MusicVolume * duck : 0f;
            Glide(_dayTune, level * (1f - night) * (1f - 0.45f * danger), 0.12f * dt);
            Glide(_nightTune, 1.1f * level * night, 0.12f * dt);
            float heart = 1.5f * level * danger;
            Glide(_heart, heart, (heart > _heart.volume ? 0.5f : 0.25f) * dt);
        }

        /// <summary>The wind, and the engine's chuff louder and quicker with its speed (<paramref name="rolling"/> 0
        /// standing .. 1 full speed; <paramref name="pace"/> the game's running speed).</summary>
        public static void KeepAir(float rolling, float dt, float pace = 1f)
        {
            if (_wind == null) return;
            _wind.volume = Mathf.MoveTowards(_wind.volume, Mathf.Lerp(0.035f, 0.06f, rolling), 0.06f * dt);
            _engine.pitch = Mathf.Lerp(0.6f, 1f, rolling) * Mathf.Lerp(1f, 1.25f, Mathf.Clamp01((pace - 1f) / 2f));
            Glide(_engine, 0.16f * rolling, 0.25f * dt);
        }

        /// <summary>The firebox under a rolling run: louder and brighter as pressure builds, roaring at full steam; the
        /// safety valve begins to hiss near the top of the gauge. Silent when <paramref name="on"/> is false.</summary>
        public static void TickBoiler(bool on, float pressure, float steamUp, bool fullSteam, float dt)
        {
            if (_firebox == null) return;
            float nearTop = Mathf.Clamp01((pressure - 0.82f) / 0.18f);
            float roar = on ? Mathf.Lerp(0.025f, 0.09f, steamUp) + (fullSteam ? 0.06f : 0f) : 0f;
            float hiss = on ? nearTop * nearTop * 0.13f + (fullSteam ? 0.025f : 0f) : 0f;
            _firebox.pitch = Mathf.Lerp(0.85f, 1.15f, steamUp) + (fullSteam ? 0.12f : 0f);
            _valve.pitch = Mathf.Lerp(0.92f, 1.3f, nearTop);
            Glide(_firebox, roar, 0.3f * dt);
            Glide(_valve, hiss, 0.5f * dt);
        }

        static AudioClip[] Find(string name)
        {
            if (Takes.TryGetValue(name, out var found)) return found;
            var list = new System.Collections.Generic.List<AudioClip>();
            for (int take = 1; take <= 4; take++)
            {
                var clip = Resources.Load<AudioClip>(take == 1 ? "Audio/" + name : "Audio/" + name + "_" + take);
                if (clip != null) list.Add(clip);
            }
            if (list.Count == 0)
            {
                var made = Steamworks.Make(name);
                if (made != null) list.Add(made);
            }
            found = list.ToArray();
            Takes[name] = found;
            return found;
        }

        /// <summary>Plays a sound once on the next free voice, its pitch nudged a hair each time so repeats don't drone.</summary>
        public static void Play(string name, float volume = 1f, float pitch = 1f)
        {
            if (_voices == null) return;
            var takes = Find(name);
            if (takes.Length == 0) return;
            var voice = _voices[_nextVoice];
            _nextVoice = (_nextVoice + 1) % _voices.Length;
            voice.clip = takes[takes.Length == 1 ? 0 : Random.Range(0, takes.Length)];
            voice.volume = volume;
            voice.pitch = pitch * Random.Range(0.97f, 1.03f);
            voice.Play();
        }
    }
}
