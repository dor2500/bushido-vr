#if DEVELOPMENT_BUILD || UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace Bushido
{
    /// Test player for development builds: -autoplay <folder> plays every mode with a virtual mouse,
    /// saves screenshots and a log, and quits with the number of errors.
    class AutoPlay : MonoBehaviour
    {
        string dir;
        Mouse mouse;
        StreamWriter log;
        int shots, errors, cuts, fails, missed, hits, parries;
        readonly Dictionary<string, int> tally = new Dictionary<string, int>();
        float worst, sum;
        int frames;
        bool wantShot;
        RenderTexture rt;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Run()
        {
            var args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, "-autoplay");
            if (i < 0 || i + 1 >= args.Length) return;
            new GameObject("AutoPlay").AddComponent<AutoPlay>().dir = args[i + 1];
        }

        IEnumerator Start()
        {
            Directory.CreateDirectory(dir);
            log = new StreamWriter(Path.Combine(dir, "log.txt")) { AutoFlush = true };
            Application.logMessageReceived += (m, stack, type) =>
            {
                if (type == LogType.Log) return;
                if (type != LogType.Warning) errors++;
                log.WriteLine($"[{type}] {m}\n{stack}");
            };
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            foreach (var d in new List<InputDevice>(InputSystem.devices))
                if (d is Mouse || d is Keyboard) InputSystem.DisableDevice(d);
            mouse = InputSystem.AddDevice<Mouse>("AutoMouse");
            mouse.MakeCurrent();
            rt = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4 };
            GameEvents.Cut += c =>
            {
                cuts++;
                Count(c.target.kind.ToString());
                Count("rank " + c.score.rank);
                if (cuts % 4 == 1) wantShot = true;
            };
            GameEvents.CutFailed += (t, b, r) => { fails++; Count("fail " + r); };
            GameEvents.TargetMissed += _ => missed++;
            GameEvents.PlayerHit += _ => hits++;
            GameEvents.Parried += (p, b) => parries++;

            log.WriteLine($"screen {Screen.width}x{Screen.height}, {SystemInfo.graphicsDeviceName}");
            yield return Wait(4);
            yield return Shot("menu");
            yield return Stroke(Pick(), 1);
            yield return Shot("menu-cut");
            yield return Wait(2);
            log.WriteLine($"menu cut -> {GameDirector.State}");

            GameDirector.OpenArmory();
            yield return Wait(2.5f);
            yield return Shot("armory");
            yield return Play(ModeId.Trial, StageId.Dojo, 75);
            yield return Play(ModeId.Flow, StageId.BambooForest, 100);
            yield return Play(ModeId.Duel, StageId.MoonRooftop, 90);
            yield return Play(ModeId.Zen, StageId.Dojo, 20);
            GameDirector.ToMenu();
            yield return Wait(2);
            yield return Shot("end-menu");
            log.WriteLine($"errors {errors}");
            Application.Quit(errors);
        }

        void Count(string k) => tally[k] = tally.TryGetValue(k, out int n) ? n + 1 : 1;

        IEnumerator Play(ModeId m, StageId s, float seconds)
        {
            GameDirector.StartRun(m, s);
            yield return Wait(1.2f);
            yield return Shot(m + "-start");
            cuts = fails = missed = hits = parries = frames = 0;
            worst = sum = 0;
            tally.Clear();
            float end = Time.realtimeSinceStartup + seconds, next = Time.realtimeSinceStartup + 6;
            while (Time.realtimeSinceStartup < end && GameDirector.State == GameState.Playing)
            {
                yield return Stroke(Pick(), UnityEngine.Random.value < 0.5f ? 1 : -1);
                if (wantShot) { wantShot = false; yield return Shot(m + "-cut"); }
                if (Time.realtimeSinceStartup > next) { next += 12; yield return Shot(m + "-play"); }
                yield return Wait(0.12f);
            }
            log.WriteLine($"== {m} on {s}: {GameDirector.State}, cuts {cuts}, fails {fails}, missed {missed}, hits {hits}, parries {parries}, " +
                $"frame avg {sum / Mathf.Max(frames, 1) * 1000:F1} ms, worst {worst * 1000:F0} ms, live targets {Services.Targets.Count}");
            foreach (var k in tally) log.WriteLine($"   {k.Key}: {k.Value}");
            yield return Wait(2.5f);
            yield return Shot(m + "-end");
        }

        void Update()
        {
            // Without a window nothing else limits the frame rate, and at thousands per second swing speed is noise
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = 72;
            float dt = Time.unscaledDeltaTime;
            frames++; sum += dt; worst = Mathf.Max(worst, dt);
            // Tests run behind other windows; the rig must not treat that as leaving the game
            if (Services.Rig is PlayerRig rig) rig.SendMessage("OnApplicationFocus", true);
        }

        static Vector3 Aim(Cuttable t) => t.hasGuide ? t.transform.TransformPoint(t.guidePointLocal) : t.Center;

        static Cuttable Pick()
        {
            Cuttable best = null;
            float nearest = float.MaxValue;
            foreach (var t in Services.Targets)
            {
                Vector3 v = Services.Rig.Head.WorldToViewportPoint(Aim(t));
                if (v.x < 0.08f || v.x > 0.92f || v.y < 0.08f || v.y > 0.92f || v.z < 0.4f || v.z > 1.3f) continue;
                if (v.z < nearest) { nearest = v.z; best = t; }
            }
            return best;
        }

        IEnumerator Stroke(Cuttable t, int side)
        {
            if (t == null) { yield return null; yield break; }
            var cam = Services.Rig.Head;
            Vector2 mid = cam.WorldToViewportPoint(Aim(t) + t.velocity * 0.15f);
            Vector2 dir;
            if (t.hasGuide)
                dir = cam.transform.InverseTransformDirection(Vector3.Cross(t.transform.TransformDirection(t.guideNormalLocal), cam.transform.forward));
            else
                dir = t.anchored ? new Vector2(1, UnityEngine.Random.Range(-0.8f, 0.4f)) : UnityEngine.Random.insideUnitCircle;
            dir = dir.normalized * side;
            Vector2 half = new Vector2(dir.x * Screen.height / Screen.width, dir.y) * 0.24f;
            Send(mid - half, false);
            yield return null;
            for (float u = 0; u < 1; u += Time.unscaledDeltaTime / 0.15f)
            {
                Send(Vector2.Lerp(mid - half, mid + half, u), true);
                yield return null;
            }
            Send(mid + half, true);
            yield return null;
            Send(mid + half, false);
            yield return Wait(0.18f);
        }

        void Send(Vector2 viewport, bool down)
        {
            var s = new MouseState { position = new Vector2(viewport.x * Screen.width, viewport.y * Screen.height) };
            InputSystem.QueueStateEvent(mouse, s.WithButton(MouseButton.Left, down));
        }

        static IEnumerator Wait(float s) { yield return new WaitForSecondsRealtime(s); }

        IEnumerator Shot(string name)
        {
            yield return null;
            var cam = Services.Rig.Head;
            cam.targetTexture = rt;
            cam.Render();
            cam.targetTexture = null;
            var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
            RenderTexture.active = rt;
            tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            RenderTexture.active = null;
            File.WriteAllBytes(Path.Combine(dir, $"{shots++:D3}-{name}.jpg"), tex.EncodeToJPG(88));
            Destroy(tex);
        }
    }
}
#endif
