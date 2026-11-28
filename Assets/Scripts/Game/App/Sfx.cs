using System.Collections.Generic;
using UnityEngine;

namespace Ironclad.Game
{
    /// <summary>
    /// Sound: interface clips from Resources/Audio (takes named name, name_2, name_3 are picked at random), the music,
    /// and a quiet bed of wind made in code.
    /// </summary>
    public static class Sfx
    {
        static readonly Dictionary<string, AudioClip[]> _clips = new Dictionary<string, AudioClip[]>();
        static AudioSource[] _pool;
        static AudioSource _bed;
        static int _next;
        static AudioSource _day, _night, _chuff, _danger;
        static AudioSource _fire, _steam;       // the firebox's roar and the boiler's hiss, while the run rolls
        const float MusicLevel = 0.32f;

        /// <summary>Music on or off (its own switch: plenty of people want the sounds without it).</summary>
        public static bool Music
        {
            get { return PlayerPrefs.GetInt("re_music", 1) == 1; }
            set { PlayerPrefs.SetInt("re_music", value ? 1 : 0); PlayerPrefs.Save(); }
        }

        /// <summary>
        /// Keeps the music with the game: the driving "day" loop while the train rolls (night 0), the quiet "night" one
        /// at the depot and in stations (night 1), a slow
        /// cross-fade between them, and both down while the title screen or a card wants quiet (<paramref name="duck"/>).
        /// </summary>
        /// <param name="danger">0..1: the hull is low. A heartbeat and a low drone come in over the music and the
        /// driving loop steps back.</param>
        public static void TickMusic(float night, float dt, float duck = 1f, float danger = 0f)
        {
            if (_day == null) return;
            float on = Music ? MusicLevel * duck : 0;
            float wantDay = on * (1 - night) * (1 - 0.45f * danger), wantNight = on * night * 1.1f;
            if (_danger != null)
            {
                float want = on * danger * 1.5f;
                _danger.volume = Mathf.MoveTowards(_danger.volume, want, dt * (want > _danger.volume ? 0.5f : 0.25f));
                if (_danger.volume > 0.001f && !_danger.isPlaying) _danger.Play();
                else if (_danger.volume <= 0.001f && _danger.isPlaying) _danger.Stop();
            }
            _day.volume = Mathf.MoveTowards(_day.volume, wantDay, dt * 0.12f);
            _night.volume = Mathf.MoveTowards(_night.volume, wantNight, dt * 0.12f);
            // A silent track is stopped (nothing decoding for nothing) and starts again from the top when wanted.
            foreach (var src in new[] { _day, _night })
            {
                bool want = src == _day ? wantDay > 0 : wantNight > 0;
                if (src.clip == null) continue;
                if (want && !src.isPlaying) src.Play();
                else if (!want && src.volume <= 0.0001f && src.isPlaying) src.Stop();
            }
        }

        /// <summary>The bed of sound: wind over open country, and the engine's chuff, louder and quicker with its speed
        /// (<paramref name="rolling"/> 0 standing .. 1 at full speed; <paramref name="pace"/> the running speed).</summary>
        public static void TickAmbience(float rolling, float dt, float pace = 1f)
        {
            if (_bed == null) return;
            _bed.volume = Mathf.MoveTowards(_bed.volume, Mathf.Lerp(0.035f, 0.06f, rolling), dt * 0.06f);
            if (_chuff == null) return;
            _chuff.volume = Mathf.MoveTowards(_chuff.volume, rolling * 0.16f, dt * 0.25f);
            _chuff.pitch = Mathf.Lerp(0.6f, 1f, rolling) * Mathf.Lerp(1f, 1.25f, Mathf.Clamp01((pace - 1f) / 2f));
            if (_chuff.volume > 0.001f && !_chuff.isPlaying) _chuff.Play();
            else if (_chuff.volume <= 0.001f && _chuff.isPlaying) _chuff.Stop();
        }

        /// <summary>The engine at work: four chuffs to the turn of the wheels, the first the strongest, in a loop.</summary>
        static AudioClip Chuff()
        {
            const int rate = 22050; const float seconds = 0.56f;
            int n = (int)(seconds * rate);
            var data = new float[n];
            var rng = new System.Random(4);
            float lp = 0, lp2 = 0;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)rate;
                float beat = seconds / 4f, into = t % beat; int which = (int)(t / beat);
                float env = Mathf.Exp(-into * 26f) * Mathf.Min(1, into / 0.004f) * (which == 0 ? 1f : which == 2 ? 0.8f : 0.6f);
                lp += 0.22f * ((float)rng.NextDouble() * 2 - 1 - lp);
                lp2 += 0.05f * (lp - lp2);
                data[i] = (lp * 1.4f + lp2 * 2.2f) * env;
            }
            for (int i = 0; i < 200; i++) { float k = i / 200f; data[n - 200 + i] *= 1 - k; }      // no click at the seam
            var clip = AudioClip.Create("Chuff", n, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        /// <summary>The danger layer: a heartbeat (two low thumps) at 100 beats a minute over a dark drone that swells
        /// and falls with it, four beats to the loop.</summary>
        static AudioClip Tension()
        {
            const int rate = 22050; const float beat = 0.6f; const int beats = 4;
            int n = (int)(beat * beats * rate);
            var data = new float[n];
            var rng = new System.Random(11);
            float lp = 0;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)rate, into = t % beat;
                float thump = 0;
                foreach (float at in new[] { 0f, 0.17f })
                {
                    float u = into - at;
                    if (u < 0 || u > 0.25f) continue;
                    float env = Mathf.Exp(-u * 22f) * Mathf.Min(1, u / 0.003f) * (at == 0 ? 1f : 0.7f);
                    // The body of the beat is below what a phone's speaker plays: its overtones carry it there.
                    thump += (Mathf.Sin(2 * Mathf.PI * (52f - 30f * u) * u) + 0.55f * Mathf.Sin(2 * Mathf.PI * (130f - 60f * u) * u) + 0.25f * Mathf.Sin(2 * Mathf.PI * 230f * u)) * env;
                }
                lp += 0.02f * ((float)rng.NextDouble() * 2 - 1 - lp);
                float swell = 0.55f + 0.45f * Mathf.Sin(2 * Mathf.PI * t / (beat * beats));
                float drone = (Mathf.Sin(2 * Mathf.PI * 110f * t) * 0.45f + Mathf.Sin(2 * Mathf.PI * 116.5f * t) * 0.3f + Mathf.Sin(2 * Mathf.PI * 220f * t) * 0.15f + Mathf.Sin(2 * Mathf.PI * 233f * t) * 0.1f) * 0.2f * swell;
                data[i] = Mathf.Clamp(thump * 0.7f + drone + lp * 0.6f, -1, 1);
            }
            for (int i = 0; i < 300; i++) { float k = i / 300f; data[n - 300 + i] *= 1 - k; data[i] *= k; }      // no click at the seam
            var clip = AudioClip.Create("Tension", n, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        static AudioSource MusicSource(Transform parent, string name)
        {
            var s = new GameObject("Music " + name).AddComponent<AudioSource>();
            s.transform.SetParent(parent, false);
            s.clip = Resources.Load<AudioClip>("Audio/Music/" + name);
            s.loop = true; s.volume = 0; s.spatialBlend = 0; s.playOnAwake = false; s.priority = 0;
            return s;
        }

        static AudioSource LoopSource(Transform parent, string name, AudioClip clip)
        {
            var s = new GameObject(name).AddComponent<AudioSource>();
            s.transform.SetParent(parent, false);
            s.clip = clip; s.loop = true; s.volume = 0; s.spatialBlend = 0; s.playOnAwake = false;
            return s;
        }

        /// <summary>
        /// The firebox while the run rolls: the fire's roar under the fight, louder and brighter as the pressure climbs and
        /// roaring on a full head of steam; the boiler's hiss creeps in near the top of the gauge, a warning that the safety
        /// valve is close. Silent when nothing is rolling (<paramref name="on"/> false).
        /// </summary>
        public static void TickBoiler(bool on, float pressure, float steamUp, bool fullSteam, float dt)
        {
            if (_fire == null) return;
            float near = Mathf.Clamp01((pressure - 0.82f) / 0.18f);
            Fade(_fire, on ? Mathf.Lerp(0.025f, 0.09f, steamUp) + (fullSteam ? 0.06f : 0) : 0, dt * 0.3f);
            _fire.pitch = Mathf.Lerp(0.85f, 1.15f, steamUp) + (fullSteam ? 0.12f : 0);
            Fade(_steam, on ? near * near * 0.13f + (fullSteam ? 0.025f : 0) : 0, dt * 0.5f);
            _steam.pitch = Mathf.Lerp(0.92f, 1.3f, near);
        }

        static void Fade(AudioSource s, float want, float step)
        {
            s.volume = Mathf.MoveTowards(s.volume, want, step);
            if (s.volume > 0.001f && !s.isPlaying) s.Play();
            else if (s.volume <= 0.001f && s.isPlaying) s.Stop();
        }

        /// <summary>Noise between two cut-offs, steady, in a seamless loop; <paramref name="crackle"/> pops a second
        /// (coal spitting in the fire).</summary>
        static AudioClip NoiseLoop(string name, float seconds, float lowCut, float highCut, float crackle)
        {
            const int rate = 22050;
            int n = (int)(seconds * rate);
            var data = new float[n];
            var rng = new System.Random(name.GetHashCode());
            float hi = 0, lo = 0, a = Mathf.Clamp01(2 * Mathf.PI * highCut / rate), b = Mathf.Clamp01(2 * Mathf.PI * lowCut / rate), pop = 0;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)n, w = (float)rng.NextDouble() * 2 - 1;
                hi += a * (w - hi); lo += b * (w - lo);
                float band = hi - lo * (lowCut > 200 ? 1 : 0);
                if (crackle > 0 && rng.NextDouble() < crackle / rate) pop = 0.5f + 0.5f * (float)rng.NextDouble();
                pop *= 0.992f;
                float env = 0.8f + 0.2f * Mathf.Sin(t * Mathf.PI * 6);      // whole cycles: no step at the seam
                data[i] = Mathf.Clamp((band * (lowCut > 200 ? 3.2f : 2.6f)) * env + pop * w * 0.9f, -1, 1);
            }
            for (int i = 0; i < 2000; i++) { float k = i / 2000f; data[i] = data[i] * k + data[n - 2000 + i] * (1 - k); }   // no click at the seam
            var clip = AudioClip.Create(name, n, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        /// <summary>The shovel dragged through the coal: gritty noise, brightening as the blade digs in.</summary>
        static AudioClip Scrape()
        {
            const int rate = 22050; const float seconds = 0.3f;
            int n = (int)(seconds * rate);
            var data = new float[n];
            var rng = new System.Random(31);
            float hi = 0, lo = 0, grain = 0;
            for (int i = 0; i < n; i++)
            {
                float k = i / (float)n;
                float w = (float)rng.NextDouble() * 2 - 1;
                float a = Mathf.Clamp01(2 * Mathf.PI * Mathf.Lerp(1800, 5200, k) / rate);
                hi += a * (w - hi); lo += 0.04f * (w - lo);
                if (rng.NextDouble() < 0.004) grain = 1;      // a lump of coal catching the blade
                grain *= 0.985f;
                float env = Mathf.Min(1, i / 300f) * (1 - k * k) * (0.55f + 0.45f * grain);
                data[i] = Mathf.Clamp((hi - lo) * 2.4f * env, -1, 1);
            }
            var clip = AudioClip.Create("scrape", n, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        public static bool Muted
        {
            get { return PlayerPrefs.GetInt("re_muted", 0) == 1; }
            set { PlayerPrefs.SetInt("re_muted", value ? 1 : 0); PlayerPrefs.Save(); AudioListener.volume = value ? 0 : 1; }
        }

        public static void Init(Transform root)
        {
            var go = new GameObject("Audio");
            go.transform.SetParent(root, false);
            _pool = new AudioSource[10];
            for (int i = 0; i < _pool.Length; i++)
            {
                _pool[i] = new GameObject("Voice").AddComponent<AudioSource>();
                _pool[i].transform.SetParent(go.transform, false);
                _pool[i].playOnAwake = false; _pool[i].spatialBlend = 0;
            }
            _bed = new GameObject("Bed").AddComponent<AudioSource>();
            _bed.transform.SetParent(go.transform, false);
            _bed.clip = Roar("Wind", 6f, 260f, 0f, loop: true); _bed.loop = true; _bed.volume = 0.05f; _bed.spatialBlend = 0;
            _bed.Play();
            _chuff = new GameObject("Chuff").AddComponent<AudioSource>();
            _chuff.transform.SetParent(go.transform, false);
            _chuff.clip = Chuff(); _chuff.loop = true; _chuff.volume = 0; _chuff.spatialBlend = 0; _chuff.playOnAwake = false;
            _day = MusicSource(go.transform, "day"); _night = MusicSource(go.transform, "night");
            _danger = new GameObject("Music danger").AddComponent<AudioSource>();
            _danger.transform.SetParent(go.transform, false);
            _danger.clip = Tension(); _danger.loop = true; _danger.volume = 0; _danger.spatialBlend = 0; _danger.playOnAwake = false; _danger.priority = 0;
            _fire = LoopSource(go.transform, "Firebox", NoiseLoop("Firebox", 3f, 40f, 420f, 9f));
            _steam = LoopSource(go.transform, "Boiler hiss", NoiseLoop("Hiss", 2f, 2600f, 9500f, 0f));
            AudioListener.volume = Muted ? 0 : 1;
        }

        /// <summary>Filtered noise swelling and fading (a pass-by), with an optional drone under it (propellers).</summary>
        static AudioClip Roar(string name, float seconds, float cutoff, float droneHz, bool loop = false)
        {
            const int rate = 22050;
            int n = (int)(seconds * rate);
            var data = new float[n];
            var rng = new System.Random(name.GetHashCode());
            float lp = 0, a = Mathf.Clamp01(2 * Mathf.PI * cutoff / rate);
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)n;
                lp += a * ((float)rng.NextDouble() * 2 - 1 - lp);
                float env = loop ? 0.6f + 0.4f * Mathf.Sin(t * Mathf.PI * 2) : Mathf.Pow(Mathf.Sin(t * Mathf.PI), 1.6f);
                float drone = droneHz > 0 ? Mathf.Sin(i * 2 * Mathf.PI * droneHz / rate) * 0.25f + Mathf.Sin(i * 2 * Mathf.PI * droneHz * 2.01f / rate) * 0.12f : 0;
                data[i] = (lp * 2.2f + drone) * env;
            }
            if (loop) for (int i = 0; i < 2000; i++) { float k = i / 2000f; data[i] = data[i] * k + data[n - 2000 + i] * (1 - k); }   // no click at the seam
            var clip = AudioClip.Create(name, n, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        /// <summary>
        /// The sounds of the fight, made here rather than recorded: bursts of filtered noise for shots and blasts, a
        /// ring for struck plate, a chord with breath in it for the whistle.
        /// </summary>
        static AudioClip Synth(string name)
        {
            const int rate = 22050;
            float seconds, cutoff, decay, tone = 0, toneLevel = 0, drop = 0;
            switch (name)
            {
                case "shot": seconds = 0.12f; cutoff = 5200; decay = 34; tone = 190; toneLevel = 0.35f; drop = 0.5f; break;
                case "rifle": seconds = 0.38f; cutoff = 3600; decay = 13; tone = 130; toneLevel = 0.5f; drop = 0.6f; break;
                case "cannon": seconds = 0.7f; cutoff = 1400; decay = 6.5f; tone = 72; toneLevel = 0.9f; drop = 0.55f; break;
                case "boom": seconds = 1.1f; cutoff = 900; decay = 4.2f; tone = 52; toneLevel = 1f; drop = 0.5f; break;
                case "fall": seconds = 0.2f; cutoff = 1500; decay = 18; tone = 150; toneLevel = 0.5f; drop = 0.7f; break;
                case "clang": seconds = 0.35f; cutoff = 6000; decay = 12; tone = 880; toneLevel = 0.6f; break;
                case "zap": seconds = 0.2f; cutoff = 8000; decay = 16; tone = 1400; toneLevel = 0.5f; drop = 0.8f; break;
                case "flame": seconds = 0.4f; cutoff = 1100; decay = 5; break;
                // The firebox: a shovel scraping the coal in, the fire roaring up, the safety valve hissing.
                case "shovel": seconds = 0.22f; cutoff = 7000; decay = 20; tone = 95; toneLevel = 0.55f; drop = 0.4f; break;
                case "roar": seconds = 0.9f; cutoff = 520; decay = 3.2f; tone = 46; toneLevel = 0.5f; drop = 0.2f; break;
                case "hiss": seconds = 1.2f; cutoff = 9000; decay = 2.2f; break;
                case "clink": seconds = 0.18f; cutoff = 9000; decay = 26; tone = 1650; toneLevel = 0.6f; break;      // coal on the firebox door
                case "scrape": return Scrape();
                case "whistle": return WhistleClip();
                default: return null;
            }
            int n = (int)(seconds * rate);
            var data = new float[n];
            var rng = new System.Random(name.GetHashCode());
            float lp = 0, a = Mathf.Clamp01(2 * Mathf.PI * cutoff / rate), phase = 0;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)rate, k = i / (float)n;
                lp += a * ((float)rng.NextDouble() * 2 - 1 - lp);
                float env = Mathf.Exp(-decay * t) * Mathf.Min(1, i / 40f) * (1 - k * k * k);
                phase += 2 * Mathf.PI * tone * (1 - drop * k) / rate;
                float ring = name == "clang" || name == "clink" ? Mathf.Sin(phase) * 0.5f + Mathf.Sin(phase * 2.76f) * 0.3f + Mathf.Sin(phase * 5.4f) * 0.2f : Mathf.Sin(phase);
                data[i] = Mathf.Clamp((lp * 1.8f + ring * toneLevel) * env, -1, 1);
            }
            var clip = AudioClip.Create(name, n, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        static AudioClip WhistleClip()
        {
            const int rate = 22050; const float seconds = 1.5f;
            int n = (int)(seconds * rate);
            var data = new float[n];
            var rng = new System.Random(7);
            float lp = 0;
            float[] notes = { 392f, 494f, 587f };      // a steam whistle's three bells
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)rate;
                lp += 0.35f * ((float)rng.NextDouble() * 2 - 1 - lp);
                float env = Mathf.Min(1, t / 0.08f) * Mathf.Min(1, (seconds - t) / 0.35f);
                float bend = 1 - 0.03f * Mathf.Exp(-t * 9);
                float v = 0;
                foreach (float f in notes) v += Mathf.Sin(2 * Mathf.PI * f * bend * t) * 0.2f + Mathf.Sin(2 * Mathf.PI * f * 2 * bend * t) * 0.06f;
                data[i] = (v + lp * 0.35f) * env * 0.8f;
            }
            var clip = AudioClip.Create("whistle", n, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        static AudioClip Clip(string name)
        {
            AudioClip[] takes;
            if (!_clips.TryGetValue(name, out takes))
            {
                var list = new List<AudioClip>();
                var a = Resources.Load<AudioClip>("Audio/" + name);
                if (a != null) list.Add(a);
                for (int i = 2; i <= 4; i++) { var b = Resources.Load<AudioClip>("Audio/" + name + "_" + i); if (b != null) list.Add(b); }
                if (list.Count == 0) { var made = Synth(name); if (made != null) list.Add(made); }
                _clips[name] = takes = list.ToArray();
            }
            return takes.Length == 0 ? null : takes[Random.Range(0, takes.Length)];
        }

        public static void Play(string name, float volume = 1f, float pitch = 1f)
        {
            if (_pool == null) return;
            var clip = Clip(name);
            if (clip != null) Voice(clip, volume, pitch);
        }

        static void Voice(AudioClip clip, float volume, float pitch)
        {
            var s = _pool[_next]; _next = (_next + 1) % _pool.Length;
            s.clip = clip; s.volume = volume; s.pitch = pitch * Random.Range(0.97f, 1.03f);
            s.Play();
        }
    }
}
