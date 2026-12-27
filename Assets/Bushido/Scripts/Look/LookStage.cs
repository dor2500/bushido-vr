using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Bushido
{
    public static partial class Look
    {
        /// One stage's light and air. Colours are picked in sRGB.
        struct Mood
        {
            public Color sun, ambTop, ambMid, ambLow, shade, deep, rim, gain, lift;
            public float sunPower;
            public Vector3 lightDir;       // toward the light
            public Color skyTop, skyMid, horizon, disc, cloudLit, cloudShade;
            public Vector3 discDir;        // the moon hangs in view while its light comes from the side, as painted
            public float discSize, glow, moon, clouds, stars;
            public float fogDensity, fogStart, mist, fogMax;
        }

        static readonly Dictionary<(Color, Color, Color, Color, Vector3), Material> skies = new Dictionary<(Color, Color, Color, Color, Vector3), Material>();
        static Light sun;
        static bool stageReady;

        /// Painted sky with a sun disc; shared like every other material. sunDir points toward the sun.
        /// On a clone from Own: _SunSize, _Glow, _Moon, _Clouds, _CloudLit, _CloudShade, _Stars, _Brush.
        public static Material Sky(Color top, Color mid, Color horizon, Color sun, Vector3 sunDir)
        {
            var key = (top, mid, horizon, sun, sunDir);
            if (skies.TryGetValue(key, out var m) && m) return m;
            EnsureStage();
            m = new Material(GetShader("Sky")) { name = "Bushido Sky" };
            m.SetColor("_Top", top);
            m.SetColor("_Mid", mid);
            m.SetColor("_Horizon", horizon);
            m.SetColor("_Sun", sun);
            m.SetColor("_CloudLit", Color.Lerp(horizon, sun, 0.6f));
            m.SetColor("_CloudShade", Color.Lerp(mid, horizon, 0.45f));
            m.SetVector("_SunDir", sunDir.sqrMagnitude > 1e-6f ? sunDir.normalized : Vector3.up);
            shared.Add(m);
            return skies[key] = m;
        }

        /// Sets the directional light, ambient, fog, grade and skybox. In the dojo the sun shines through the paper
        /// screens, so screens, ceiling and the walls on the sun side (-X) must not cast shadows.
        public static void ApplyStage(StageId s)
        {
            var m = GetMood(s);
            stageReady = true;
            SetGlobals(m);

            var light = SunLight();
            light.color = m.sun;
            light.intensity = m.sunPower;
            light.transform.rotation = Quaternion.LookRotation(-m.lightDir.normalized);

            // Our shaders read their own globals; this keeps any foreign material in the same air
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = m.ambTop;
            RenderSettings.ambientEquatorColor = m.ambMid;
            RenderSettings.ambientGroundColor = m.ambLow;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = m.horizon;
            RenderSettings.fogDensity = m.fogDensity;

            var sky = Sky(m.skyTop, m.skyMid, m.horizon, m.disc, m.discDir);
            sky.SetColor("_CloudLit", m.cloudLit);
            sky.SetColor("_CloudShade", m.cloudShade);
            sky.SetFloat("_SunSize", m.discSize);
            sky.SetFloat("_Glow", m.glow);
            sky.SetFloat("_Moon", m.moon);
            sky.SetFloat("_Clouds", m.clouds);
            sky.SetFloat("_Stars", m.stars);
            RenderSettings.skybox = sky;
        }

        /// Without globals everything would render black, e.g. in a test that never loads a stage.
        static void EnsureStage()
        {
            if (stageReady) return;
            stageReady = true;
            SetGlobals(GetMood(StageId.Dojo));
        }

        static Light SunLight()
        {
            if (sun) return sun;
            // Two directional lights would fight over being the main one
            sun = RenderSettings.sun;
            if (!sun)
            {
                sun = new GameObject("Sun").AddComponent<Light>();
                sun.type = LightType.Directional;
            }
            sun.useColorTemperature = false;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 1;
            sun.cullingMask = ~0;
            RenderSettings.sun = sun;
            return sun;
        }

        static void SetGlobals(in Mood m)
        {
            Shader.SetGlobalTexture("_BushidoPaint", Paint());
            SetColor("_BushidoAmbTop", m.ambTop);
            SetColor("_BushidoAmbMid", m.ambMid);
            SetColor("_BushidoAmbLow", m.ambLow);
            SetColor("_BushidoShade", m.shade);
            SetColor("_BushidoDeep", m.deep);
            SetColor("_BushidoRim", m.rim);
            SetColor("_BushidoSkyTop", m.skyTop);
            SetColor("_BushidoFogColor", m.horizon);
            Shader.SetGlobalVector("_BushidoFogParams", new Vector4(m.fogDensity, m.fogStart, m.mist, m.fogMax));
            Shader.SetGlobalVector("_BushidoGain", m.gain);
            SetColor("_BushidoLift", m.lift);
        }

        // Converted here because globals carry no colour-space information
        static void SetColor(string name, Color c) =>
            Shader.SetGlobalVector(name, QualitySettings.activeColorSpace == ColorSpace.Linear ? c.linear : c);

        static Color C(float r, float g, float b) => new Color(r, g, b, 1);

        static Mood GetMood(StageId s)
        {
            switch (s)
            {
                case StageId.BambooForest:
                    return new Mood
                    {
                        sun = C(0.95f, 1f, 0.80f), sunPower = 0.85f, lightDir = new Vector3(0.6f, 0.75f, 0.2f),
                        ambTop = C(0.54f, 0.66f, 0.64f), ambMid = C(0.40f, 0.55f, 0.52f), ambLow = C(0.26f, 0.38f, 0.32f),
                        shade = C(0.20f, 0.38f, 0.42f), deep = C(0.08f, 0.19f, 0.24f), rim = C(0.86f, 1f, 0.84f),
                        gain = C(0.98f, 1.02f, 0.98f), lift = C(0.06f, 0.12f, 0.13f),
                        skyTop = C(0.36f, 0.58f, 0.62f), skyMid = C(0.58f, 0.75f, 0.72f), horizon = C(0.76f, 0.86f, 0.80f),
                        disc = C(1f, 0.99f, 0.86f), cloudLit = C(0.92f, 0.96f, 0.88f), cloudShade = C(0.62f, 0.77f, 0.74f),
                        discDir = new Vector3(0.5f, 0.42f, 0.8f), discSize = 0.07f, glow = 0.7f, clouds = 0.4f,
                        fogDensity = 0.045f, fogStart = 2.5f, mist = 0.9f, fogMax = 0.96f
                    };
                case StageId.MoonRooftop:
                    return new Mood
                    {
                        sun = C(0.68f, 0.77f, 1f), sunPower = 0.68f, lightDir = new Vector3(0.65f, 0.65f, 0.25f),
                        ambTop = C(0.30f, 0.33f, 0.56f), ambMid = C(0.30f, 0.24f, 0.46f),
                        ambLow = C(0.40f, 0.15f, 0.17f), // lantern light rising from the street
                        shade = C(0.20f, 0.18f, 0.44f), deep = C(0.08f, 0.055f, 0.19f), rim = C(0.80f, 0.88f, 1f),
                        gain = C(1.02f, 1f, 1.03f), lift = C(0.08f, 0.055f, 0.14f),
                        skyTop = C(0.045f, 0.055f, 0.17f), skyMid = C(0.12f, 0.13f, 0.34f), horizon = C(0.33f, 0.23f, 0.46f),
                        disc = Palette.Moon, cloudLit = C(0.82f, 0.36f, 0.30f), cloudShade = C(0.20f, 0.15f, 0.36f),
                        discDir = new Vector3(-0.28f, 0.42f, 0.86f), discSize = 0.21f, glow = 0.45f, moon = 1, clouds = 0.5f, stars = 1,
                        fogDensity = 0.016f, fogStart = 6f, mist = 0.4f, fogMax = 0.9f
                    };
                default:
                    return new Mood
                    {
                        sun = C(1f, 0.84f, 0.60f), sunPower = 0.95f, lightDir = new Vector3(-0.75f, 0.6f, 0.2f),
                        ambTop = C(0.54f, 0.48f, 0.47f), ambMid = C(0.50f, 0.41f, 0.40f), ambLow = C(0.44f, 0.31f, 0.26f),
                        shade = C(0.44f, 0.29f, 0.41f), deep = C(0.24f, 0.13f, 0.25f), rim = C(1f, 0.86f, 0.62f),
                        gain = C(1.03f, 1f, 0.95f), lift = C(0.12f, 0.07f, 0.09f),
                        skyTop = C(0.33f, 0.42f, 0.62f), skyMid = C(0.86f, 0.64f, 0.50f), horizon = C(0.97f, 0.80f, 0.55f),
                        disc = C(1f, 0.95f, 0.78f), cloudLit = C(1f, 0.88f, 0.70f), cloudShade = C(0.72f, 0.50f, 0.54f),
                        discDir = new Vector3(-0.75f, 0.35f, 0.55f), discSize = 0.1f, glow = 0.8f, clouds = 0.5f,
                        fogDensity = 0.012f, fogStart = 5f, mist = 0.2f, fogMax = 0.85f
                    };
            }
        }
    }
}
