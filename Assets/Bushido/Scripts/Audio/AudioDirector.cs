using System;
using System.Collections.Generic;
using System.Threading;
using UnityEngine;

namespace Bushido
{
    /// All sound. Everything is synthesised on a worker thread and uploaded in small slices, so nothing hitches.
    public class AudioDirector : MonoBehaviour
    {
        const int Voices = 18, VoicesPerId = 4, Chunk = 32768, ChunksPerFrame = 2;

        class Bank
        {
            public AudioClip[] clips; public int ready, last; public float lastPlayed = -1;
            public float gain = 1, spread = 0.05f, blend = 1;
        }

        class Job
        {
            public Bank bank; public int variation;     // effect
            public int layer = -1, generation;          // music
            public string name;
            public float[] data; public AudioClip clip; public int uploaded;
        }

        struct Voice { public AudioSource src; public Bank bank; public float started, volume; }
        class Air { public Blade blade; public AudioSource src; public bool armed = true; public float level; }

        static AudioDirector instance;

        readonly Dictionary<string, Bank> banks = new Dictionary<string, Bank>();
        readonly Voice[] voices = new Voice[Voices];
        readonly Air[] airs = new Air[2];
        readonly Queue<Job> done = new Queue<Job>(64);
        Job uploading;
        volatile bool stopping;
        volatile int generation; // bumping it makes a running music thread give up

        // Mix, linear. Every clip has a known peak, so these set the real headroom.
        static readonly float[] LayerGain = { 0.34f, 0.17f, 0.15f, 0.30f };
        readonly AudioSource[] music = new AudioSource[Score.Layers];
        readonly AudioClip[] nextMusic = new AudioClip[Score.Layers];
        readonly float[] layerLevel = new float[Score.Layers];
        int nextReady; bool musicPlaying, switching;
        float duck = 1, stageFade;
        GameState state = GameState.Menu;
        int combo;
        float[] tailChunk; readonly float[] chunk = new float[Chunk];

        public static AudioDirector Create()
        {
            if (instance == null) instance = new GameObject("AudioDirector").AddComponent<AudioDirector>();
            return instance;
        }

        /// Safe to call at any time; silent until the sound has been synthesised.
        public static void Play(string id, Vector3 pos, float volume = 1, float pitch = 1)
        {
            if (instance != null) instance.PlayInternal(id, pos, volume, pitch);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => instance = null;

        void Awake()
        {
            for (int i = 0; i < Voices; i++) voices[i].src = NewSource("Voice", 1);
            for (int i = 0; i < airs.Length; i++) { airs[i] = new Air { src = NewSource("Air", 1) }; airs[i].src.loop = true; airs[i].src.priority = 200; }
            for (int i = 0; i < music.Length; i++) { music[i] = NewSource("Music", 0); music[i].loop = true; music[i].priority = 0; }

            var jobs = new List<Job>();
            foreach (var e in SoundBank.All)
            {
                var b = new Bank { clips = new AudioClip[e.variations] };
                Tune(e.id, b);
                banks[e.id] = b;
                for (int v = 0; v < e.variations; v++) jobs.Add(new Job { bank = b, variation = v, name = e.id });
            }
            // First variation of everything, then the rest, so no id stays silent for long
            jobs.Sort((x, y) => x.variation.CompareTo(y.variation));
            Run(jobs);
        }

        static void Tune(string id, Bank b)
        {
            switch (id)
            {
                case "ui": b.spread = 0.015f; b.blend = 0.4f; b.gain = 0.8f; break;
                case "gong": case "rank": b.spread = 0; b.blend = 0.3f; b.gain = 0.7f; break;
                case "taiko": b.spread = 0.03f; b.blend = 0.4f; b.gain = 0.7f; break;
                case "hurt": b.blend = 0.5f; b.gain = 0.9f; break;
                case "swing": b.spread = 0.08f; b.gain = 0.8f; break;
                case "parry": b.spread = 0.03f; b.gain = 0.9f; break;
                case "cut_metal": case "cut_glass": b.spread = 0.04f; b.gain = 0.85f; break;
            }
        }

        AudioSource NewSource(string n, float blend)
        {
            var g = new GameObject(n);
            g.transform.SetParent(transform, false);
            var s = g.AddComponent<AudioSource>();
            s.playOnAwake = false; s.spatialBlend = blend; s.dopplerLevel = 0;
            s.rolloffMode = AudioRolloffMode.Logarithmic; s.minDistance = 1.2f; s.maxDistance = 30;
            s.volume = 0;
            return s;
        }

        void OnEnable()
        {
            GameEvents.Cut += OnCut; GameEvents.CutFailed += OnFailed; GameEvents.Parried += OnParried;
            GameEvents.PlayerHit += OnHit; GameEvents.StateChanged += OnState; GameEvents.StageChanged += OnStage;
            GameEvents.ComboChanged += OnCombo;
            AudioSettings.OnAudioConfigurationChanged += OnDevice;
        }

        void OnDisable()
        {
            GameEvents.Cut -= OnCut; GameEvents.CutFailed -= OnFailed; GameEvents.Parried -= OnParried;
            GameEvents.PlayerHit -= OnHit; GameEvents.StateChanged -= OnState; GameEvents.StageChanged -= OnStage;
            GameEvents.ComboChanged -= OnCombo;
            AudioSettings.OnAudioConfigurationChanged -= OnDevice;
        }

        void OnDestroy()
        {
            stopping = true; generation++;
            foreach (var b in banks.Values) foreach (var c in b.clips) if (c != null) Destroy(c);
            foreach (var s in music) if (s != null && s.clip != null) Destroy(s.clip);
            foreach (var c in nextMusic) if (c != null) Destroy(c);
            if (uploading != null && uploading.clip != null) Destroy(uploading.clip);
            if (instance == this) instance = null;
        }

        // ---------- Synthesis and upload ----------
        void Run(List<Job> jobs)
        {
            int stage = currentStage;
            var t = new Thread(() =>
            {
                foreach (var j in jobs)
                {
                    if (stopping || (j.layer >= 0 && j.generation != generation)) return;
                    try { j.data = j.layer >= 0 ? Score.Render(stage, j.layer) : SoundBank.Render(j.name, j.variation); }
                    catch (Exception e) { Debug.LogException(e); continue; }
                    lock (done) done.Enqueue(j);
                }
            });
            t.IsBackground = true; t.Priority = System.Threading.ThreadPriority.BelowNormal; t.Name = "Bushido synth";
            t.Start();
        }

        void Upload()
        {
            for (int n = 0; n < ChunksPerFrame; n++)
            {
                if (uploading == null)
                {
                    lock (done) { if (done.Count == 0) return; uploading = done.Dequeue(); }
                    if (Stale(uploading)) { uploading = null; continue; }
                    uploading.clip = AudioClip.Create(uploading.name, uploading.data.Length, 1, Synth.Rate, false);
                }
                var j = uploading;
                if (Stale(j)) { Destroy(j.clip); uploading = null; continue; }
                int left = j.data.Length - j.uploaded;
                if (left > 0)
                {
                    // SetData writes the whole array and wraps, so the last slice needs its exact size
                    var part = chunk;
                    if (left < Chunk) part = tailChunk = tailChunk != null && tailChunk.Length == left ? tailChunk : new float[left];
                    Array.Copy(j.data, j.uploaded, part, 0, part.Length);
                    j.clip.SetData(part, j.uploaded);
                    j.uploaded += part.Length;
                }
                if (j.uploaded < j.data.Length) continue;
                if (j.layer >= 0) { nextMusic[j.layer] = j.clip; nextReady++; }
                else j.bank.clips[j.bank.ready++] = j.clip;
                uploading = null;
            }
        }

        bool Stale(Job j) => j.layer >= 0 && j.generation != generation;

        // ---------- Playback ----------
        void PlayInternal(string id, Vector3 pos, float volume, float pitch)
        {
            if (id == null || !banks.TryGetValue(id, out var b) || b.ready == 0) return;
            float now = Time.unscaledTime;
            // Two systems reacting to one event must not double the level
            if (now - b.lastPlayed < 0.03f) return;
            b.lastPlayed = now;

            int free = -1, same = 0, oldestSame = -1, quietest = 0; float quiet = float.MaxValue;
            for (int i = 0; i < Voices; i++)
            {
                if (!voices[i].src.isPlaying) { if (free < 0) free = i; continue; }
                if (voices[i].bank == b) { same++; if (oldestSame < 0 || voices[i].started < voices[oldestSame].started) oldestSame = i; }
                float score = voices[i].volume / (1 + 3 * (now - voices[i].started));
                if (score < quiet) { quiet = score; quietest = i; }
            }
            int slot = same >= VoicesPerId ? oldestSame : free >= 0 ? free : quietest;

            // Round robin that never repeats, with a random skip when there is room for one
            int step = b.ready > 2 && FxRand.Value < 0.35f ? 2 : 1;
            b.last = (b.last + step) % b.ready;
            float vol = Mathf.Clamp01(volume * b.gain * FxRand.Range(0.92f, 1f));
            var s = voices[slot].src;
            if (s.isPlaying) s.Stop();
            s.transform.position = pos;
            s.clip = b.clips[b.last];
            s.spatialBlend = b.blend;
            s.pitch = Mathf.Clamp(pitch * (1 + FxRand.Range(-b.spread, b.spread)), 0.4f, 2.5f);
            s.volume = vol;
            s.Play();
            voices[slot].bank = b; voices[slot].started = now; voices[slot].volume = vol;
        }

        static string CutId(CutMatter m)
        {
            switch (m)
            {
                case CutMatter.Straw: return "cut_straw";
                case CutMatter.Wood: return "cut_wood";
                case CutMatter.Glass: return "cut_glass";
                case CutMatter.Metal: return "cut_metal";
                case CutMatter.Paper: return "cut_paper";
                case CutMatter.Ink: return "cut_ink";
                case CutMatter.Flesh: return "cut_flesh";
                default: return "cut_plastic"; // wax is as short and hollow as plastic
            }
        }

        void OnCut(CutInfo c)
        {
            float force = Mathf.Clamp01(c.speed / 9f);
            var matter = c.target != null ? c.target.matter : CutMatter.Straw;
            // Bigger things sound lower
            float size = c.target != null ? Mathf.Clamp(Mathf.Pow(0.12f / Mathf.Max(c.target.radius, 0.02f), 0.18f), 0.8f, 1.2f) : 1;
            PlayInternal(CutId(matter), c.point, 0.6f + 0.4f * force, size * (0.95f + 0.1f * force));
            if (matter == CutMatter.Glass) PlayInternal("cut_plastic", c.point, 0.4f, 0.85f); // what was in the bottle
            if (c.score.rank == Rank.S) { PlayInternal("taiko", c.point, 0.55f, 0.9f); duck = Mathf.Min(duck, 0.5f); }
            else if (c.score.rank == Rank.A) duck = Mathf.Min(duck, 0.7f);
        }

        void OnFailed(Cuttable t, Blade b, FailReason r)
        {
            if (r == FailReason.Missed) return;
            Vector3 p = b != null ? Vector3.Lerp(b.Base, b.Tip, 0.6f) : t != null ? t.Center : Vector3.forward;
            PlayInternal("bounce", p, r == FailReason.Blocked ? 1 : 0.75f, r == FailReason.TooSlow ? 0.88f : 1);
        }

        void OnParried(Vector3 p, Blade b) { PlayInternal("parry", p, 1, 1); duck = Mathf.Min(duck, 0.45f); }
        void OnHit(Vector3 from) { PlayInternal("hurt", from, 1, 1); duck = Mathf.Min(duck, 0.35f); }
        void OnCombo(int n) => combo = n;
        void OnState(GameState s) { state = s; if (s != GameState.Playing && s != GameState.Paused) combo = 0; }

        int currentStage = -1;

        void OnStage(StageId s)
        {
            if ((int)s == currentStage) return;
            currentStage = (int)s;
            generation++;
            for (int i = 0; i < Score.Layers; i++) { if (nextMusic[i] != null) Destroy(nextMusic[i]); nextMusic[i] = null; }
            nextReady = 0; switching = true;
            var jobs = new List<Job>();
            for (int l = 0; l < Score.Layers; l++) jobs.Add(new Job { layer = l, generation = generation, name = "Music" + l });
            Run(jobs);
        }

        // Unplugging headphones or switching to the headset stops every source
        void OnDevice(bool deviceChanged)
        {
            if (musicPlaying) StartLayers();
        }

        void StartLayers()
        {
            double t0 = AudioSettings.dspTime + 0.15;
            for (int i = 0; i < music.Length; i++) { music[i].Stop(); music[i].volume = 0; music[i].PlayScheduled(t0); }
            stageFade = 0; musicPlaying = true;
        }

        float LayerTarget(int layer)
        {
            bool play = state == GameState.Playing || state == GameState.Paused;
            switch (layer)
            {
                case Score.Koto: return play ? 0.85f : 1;
                case Score.Lead: return !play ? 0.7f : combo >= 10 ? 1 : 0.3f;
                case Score.Bass: return play ? 0.8f + 0.2f * Mathf.Clamp01(combo / 10f) : 0;
                default: return !play ? 0 : Mathf.Clamp01(0.35f + combo * 0.08f);
            }
        }

        void Update()
        {
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            Upload();
            UpdateMusic(dt);
            UpdateAir(dt);
        }

        void UpdateMusic(float dt)
        {
            if (switching)
            {
                stageFade = Mathf.MoveTowards(stageFade, 0, dt / 0.8f);
                if (nextReady == Score.Layers && (stageFade <= 0 || !musicPlaying))
                {
                    for (int i = 0; i < music.Length; i++)
                    {
                        music[i].Stop();
                        if (music[i].clip != null) Destroy(music[i].clip);
                        music[i].clip = nextMusic[i]; nextMusic[i] = null;
                    }
                    nextReady = 0; switching = false;
                    StartLayers();
                }
            }
            else if (musicPlaying) stageFade = Mathf.MoveTowards(stageFade, 1, dt / 2f);
            if (!musicPlaying) return;

            duck = Mathf.MoveTowards(duck, 1, dt * 0.9f);
            float master = stageFade * stageFade * duck * (state == GameState.Paused ? 0.3f : 1);
            for (int i = 0; i < music.Length; i++)
            {
                layerLevel[i] = Mathf.Lerp(layerLevel[i], LayerTarget(i), 1 - Mathf.Exp(-dt / 0.9f));
                float v = layerLevel[i] * LayerGain[i] * master;
                // Fast enough to duck, slow enough not to click
                music[i].volume = Mathf.Lerp(music[i].volume, v, 1 - Mathf.Exp(-dt / 0.05f));
            }
        }

        void UpdateAir(float dt)
        {
            var clip = banks["air"].ready > 0 ? banks["air"].clips[0] : null;
            for (int i = 0; i < airs.Length; i++)
            {
                var a = airs[i];
                if (a.blade != null && !Services.Blades.Contains(a.blade)) a.blade = null;
                if (a.blade == null)
                    for (int k = 0; k < Services.Blades.Count; k++)
                    {
                        var b = Services.Blades[k];
                        if (b != null && airs[1 - i].blade != b) { a.blade = b; a.armed = true; break; }
                    }

                float speed = a.blade != null && a.blade.def != null && Time.timeScale > 0 ? a.blade.TipSpeed : 0;
                float want = Mathf.Pow(Mathf.Clamp01((speed - 1f) / 11f), 1.4f) * 0.45f;
                a.level = Mathf.Lerp(a.level, want, 1 - Mathf.Exp(-dt / (want > a.level ? 0.02f : 0.07f)));
                if (clip != null)
                {
                    if (a.level > 0.003f && !a.src.isPlaying) { a.src.clip = clip; a.src.time = 0.6f * i; a.src.Play(); }
                    else if (a.level < 0.001f && a.src.isPlaying) a.src.Stop();
                    a.src.volume = a.level;
                }
                if (a.blade == null) continue;
                // Long and heavy blades move more air
                float body = a.blade.def != null ? Mathf.Clamp(Mathf.Pow(0.72f / Mathf.Max(a.blade.def.bladeLength, 0.1f), 0.3f), 0.85f, 1.45f) : 1;
                a.src.transform.position = a.blade.Tip;
                a.src.pitch = Mathf.Clamp((0.65f + speed * 0.075f) * body, 0.5f, 2.2f);

                if (a.armed && speed > 4f)
                {
                    a.armed = false;
                    PlayInternal("swing", a.blade.Tip, Mathf.Clamp(speed / 11f, 0.25f, 0.9f), body * Mathf.Clamp(0.8f + speed * 0.03f, 0.85f, 1.25f));
                }
                else if (speed < 1.8f) a.armed = true;
            }
        }
    }
}
