using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using UnityEngine;
using UnityEngine.Rendering;

namespace Bushido
{
    /// Owns everything one stage created, moves what the wind moves, and frees the meshes when it goes.
    sealed class StageRoot : MonoBehaviour
    {
        struct Sway { public Transform t; public Quaternion rest; public float amp, speed, phase; }
        struct Drift { public Transform t; public Vector3 rest, range; public float speed, phase; }

        readonly List<Mesh> meshes = new List<Mesh>();
        readonly List<Sway> sways = new List<Sway>();
        readonly List<Drift> drifts = new List<Drift>();
        StageCloth cloth;

        /// Colour that distance fades to: whatever Look chose for this stage's fog.
        public Color Haze { get; set; }

        public Transform Emit(string name, StageGeo g, Material m, bool cast = false, Vector3 pivot = default, bool outline = false, bool readable = false)
        {
            var mesh = g.ToMesh(name, pivot, outline || readable);
            meshes.Add(mesh);
            var o = new GameObject(name);
            o.transform.SetParent(transform, false);
            o.transform.localPosition = pivot;
            o.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = o.AddComponent<MeshRenderer>();
            r.sharedMaterial = m;
            r.shadowCastingMode = cast ? ShadowCastingMode.On : ShadowCastingMode.Off;
            r.receiveShadows = true;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            r.motionVectorGenerationMode = MotionVectorGenerationMode.Camera;
            if (outline) Look.AddOutline(o);
            return o.transform;
        }

        public void EmitShadowOnly(string name, StageGeo g, Material m) =>
            Emit(name, g, m, true).GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.ShadowsOnly;

        public void AddSway(Transform t, float degrees, float speed, float phase) =>
            sways.Add(new Sway { t = t, rest = t.localRotation, amp = degrees, speed = speed, phase = phase });

        public void AddDrift(Transform t, Vector3 range, float speed, float phase) =>
            drifts.Add(new Drift { t = t, rest = t.localPosition, range = range, speed = speed, phase = phase });

        public void AddCloth(StageCloth c, Material m)
        {
            c.Bind(Emit("Banners", c.geo, m, true, readable: true).GetComponent<MeshFilter>().sharedMesh);
            cloth = c;
        }

        void Update()
        {
            float t = Time.time;
            // One slow gust shared by everything, so the scene breathes together
            float gust = 0.55f + 0.45f * Mathf.Sin(t * 0.31f) * Mathf.Sin(t * 0.17f + 1.3f);
            for (int i = 0; i < sways.Count; i++)
            {
                var s = sways[i];
                float a = t * s.speed + s.phase;
                s.t.localRotation = Quaternion.Euler((Mathf.Sin(a) * 0.7f + 0.3f * Mathf.Sin(a * 2.3f)) * s.amp * gust, 0,
                    (Mathf.Sin(a * 0.83f + 1.1f) + 0.6f) * s.amp * gust) * s.rest;
            }
            for (int i = 0; i < drifts.Count; i++)
            {
                var d = drifts[i];
                d.t.localPosition = d.rest + d.range * Mathf.Sin(t * d.speed + d.phase);
            }
            cloth?.Step(t, gust);
        }

        void OnDestroy()
        {
            foreach (var m in meshes) if (m) Kill(m);
            meshes.Clear();
        }

        public static void Kill(Object o) { if (Application.isPlaying) Destroy(o); else DestroyImmediate(o); }

        /// Runs the rest of a build in slices short enough not to drop frames in the headset.
        public IEnumerator Run(IEnumerator<bool> steps)
        {
            var w = new Stopwatch();
            yield return null;
            while (true)
            {
                w.Restart();
                do { if (!steps.MoveNext()) yield break; } while (w.Elapsed.TotalMilliseconds < 3.0);
                yield return null;
            }
        }

        public enum Air { Motes, Leaves, Petals }

        public void AddAir(Air kind)
        {
            var o = new GameObject("Air");
            o.transform.SetParent(transform, false);
            o.transform.localPosition = new Vector3(0, kind == Air.Motes ? 1.6f : 4.2f, 2.5f);
            var ps = o.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.duration = 10; main.loop = true; main.prewarm = true; main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 60;
            main.startSpeed = 0;
            var em = ps.emission; em.enabled = true;
            var sh = ps.shape; sh.enabled = true; sh.shapeType = ParticleSystemShapeType.Box;
            var vel = ps.velocityOverLifetime; vel.enabled = true; vel.space = ParticleSystemSimulationSpace.World;
            var noise = ps.noise; noise.enabled = true; noise.quality = ParticleSystemNoiseQuality.Low;
            var fade = ps.sizeOverLifetime; fade.enabled = true;
            fade.size = new ParticleSystem.MinMaxCurve(1, new AnimationCurve(new Keyframe(0, 0), new Keyframe(0.12f, 1), new Keyframe(0.85f, 1), new Keyframe(1, 0)));
            var r = o.GetComponent<ParticleSystemRenderer>();
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            if (kind == Air.Motes)
            {
                main.startLifetime = new ParticleSystem.MinMaxCurve(6, 11);
                main.startSize = new ParticleSystem.MinMaxCurve(0.006f, 0.016f);
                main.startColor = new Color(1, 0.86f, 0.6f, 0.55f);
                em.rateOverTime = 6;
                sh.scale = new Vector3(10, 2.6f, 9);
                vel.x = new ParticleSystem.MinMaxCurve(0.02f, 0.06f);
                vel.y = new ParticleSystem.MinMaxCurve(-0.03f, 0.01f);
                vel.z = new ParticleSystem.MinMaxCurve(-0.02f, 0.02f);
                noise.strength = 0.05f; noise.frequency = 0.4f;
                r.renderMode = ParticleSystemRenderMode.Billboard;
                r.sharedMaterial = StageTex.Mat("motes", () => Look.Unlit(Color.white, StageTex.Glow, true, true));
            }
            else
            {
                bool leaf = kind == Air.Leaves;
                main.startLifetime = new ParticleSystem.MinMaxCurve(6.5f, 8.5f);
                main.startSize = leaf ? new ParticleSystem.MinMaxCurve(0.08f, 0.13f) : new ParticleSystem.MinMaxCurve(0.028f, 0.05f);
                main.startColor = leaf
                    ? new ParticleSystem.MinMaxGradient(new Color(0.80f, 0.74f, 0.32f), new Color(0.45f, 0.58f, 0.24f))
                    : new ParticleSystem.MinMaxGradient(new Color(1, 0.86f, 0.88f), new Color(0.93f, 0.62f, 0.70f));
                main.startRotation3D = true;
                var any = new ParticleSystem.MinMaxCurve(0, 6.28f);
                main.startRotationX = any; main.startRotationY = any; main.startRotationZ = any;
                var rot = ps.rotationOverLifetime; rot.enabled = true; rot.separateAxes = true;
                rot.x = new ParticleSystem.MinMaxCurve(-2.2f, 2.2f);
                rot.y = new ParticleSystem.MinMaxCurve(-1.2f, 1.2f);
                rot.z = new ParticleSystem.MinMaxCurve(-1.6f, 1.6f);
                em.rateOverTime = leaf ? 3.2f : 6.5f;
                sh.scale = new Vector3(14, 1.6f, 13);
                vel.x = new ParticleSystem.MinMaxCurve(-0.55f, -0.15f);
                vel.y = new ParticleSystem.MinMaxCurve(-0.62f, -0.42f);
                vel.z = new ParticleSystem.MinMaxCurve(-0.25f, 0.1f);
                noise.strength = 0.35f; noise.frequency = 0.35f;
                // Real tumbling geometry: camera-facing cards look wrong in stereo
                var g = new StageGeo();
                g.Leaf(new Vector3(0, 0, -0.5f), Vector3.forward, Vector3.right, 1, leaf ? 0.13f : 0.3f, Vector3.up, Color.white, Color.white, true, new Vector2(0.5f, 0.5f));
                var flake = g.ToMesh("Flake", Vector3.zero, true);
                meshes.Add(flake);
                r.renderMode = ParticleSystemRenderMode.Mesh;
                r.mesh = flake;
                r.enableGPUInstancing = false; // Look's shaders do not take procedural particle data
                r.sharedMaterial = StageTex.Mat("flake", () => Look.Unlit(Color.white));
            }
            ps.Play();
        }
    }

    /// Upright banners in a single mesh, rippled on the CPU (a few hundred vertices).
    sealed class StageCloth
    {
        const int NU = 4, NV = 9;
        public readonly StageGeo geo = new StageGeo();
        readonly List<Vector4> seeds = new List<Vector4>(); // right.x, right.z, width, phase
        Vector3[] rest, now, nrm;
        Mesh mesh;

        /// top is the corner at the pole; the cloth hangs down and out along right.
        public void Add(Vector3 top, Vector3 right, float w, float h, float phase)
        {
            Vector3 face = Vector3.Cross(Vector3.up, right);
            for (int side = 0; side < 2; side++)
            {
                int i0 = geo.v.Count;
                for (int j = 0; j <= NV; j++)
                    for (int i = 0; i <= NU; i++)
                    {
                        float u = (float)i / NU, k = (float)j / NV;
                        geo.Vert(top + right * (u * w) + Vector3.down * (k * h), side == 0 ? face : -face, Color.white, new Vector2(u, 1 - k));
                    }
                for (int j = 0; j < NV; j++)
                    for (int i = 0; i < NU; i++)
                    {
                        int a = i0 + j * (NU + 1) + i, b = a + NU + 1;
                        if (side == 0) { geo.Tri(b, a, a + 1); geo.Tri(b, a + 1, b + 1); }
                        else { geo.Tri(a, b, a + 1); geo.Tri(a + 1, b, b + 1); }
                    }
                seeds.Add(new Vector4(right.x, right.z, w, phase));
            }
        }

        public void Bind(Mesh m)
        {
            mesh = m;
            mesh.MarkDynamic();
            var b = mesh.bounds; b.Expand(0.6f); mesh.bounds = b;
            rest = geo.v.ToArray(); now = geo.v.ToArray(); nrm = geo.n.ToArray();
        }

        public void Step(float t, float gust)
        {
            int k = 0;
            for (int b = 0; b < seeds.Count; b++)
            {
                Vector4 s = seeds[b];
                Vector3 right = new Vector3(s.x, 0, s.y), face = new Vector3(s.y, 0, -s.x);
                float sign = (b & 1) == 0 ? 1 : -1;
                for (int j = 0; j <= NV; j++)
                    for (int i = 0; i <= NU; i++, k++)
                    {
                        float u = (float)i / NU, a = u * 4.2f + j * 0.45f - t * 5.2f + s.w, amp = u * s.z * 0.22f * (0.35f + gust);
                        now[k] = rest[k] + face * (Mathf.Sin(a) * amp) - right * (amp * 0.25f);
                        nrm[k] = (face - right * (Mathf.Cos(a) * amp * 4.2f / s.z)).normalized * sign;
                    }
            }
            mesh.SetVertices(now, 0, now.Length, MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices);
            mesh.SetNormals(nrm);
        }
    }
}
