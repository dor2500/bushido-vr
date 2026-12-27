using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR;
using UnityEngine.XR.OpenXR;
using UnityEngine.XR.OpenXR.Input;
using CommonUsages = UnityEngine.XR.CommonUsages;
using InputDevice = UnityEngine.XR.InputDevice;
using Pose = UnityEngine.Pose;

namespace Bushido
{
    /// Head and hands for Quest, PC VR and mouse. Runs before everything else so poses are fresh for the whole frame.
    [DefaultExecutionOrder(-1000)]
    public class PlayerRig : MonoBehaviour, IPlayerRig
    {
        const float DesktopEye = 1.6f, DesktopPitch = 10f, DesktopFov = 60f;
        const float DefaultTilt = 20f, MinTilt = -30f, MaxTilt = 75f;
        const string TiltKey = "rig.tilt";

        /// False when the player leaves (headset off, system menu, window switched), true on return.
        public event Action<bool> FocusChanged;
        /// PC VR starts a moment after the game does, so IsVR can change once.
        public event Action ModeChanged;

        public Camera Head { get; private set; }
        public bool IsVR { get; private set; }
        public float EyeHeight { get; private set; } = DesktopEye;
        public bool MenuPressed { get; private set; }
        public bool Focused { get; private set; } = true;
        public Transform Hand(int hand) => hands[hand == 0 ? 0 : 1];
        public Vector3 Forward => Flatten(Head.transform.rotation);

        readonly Transform[] hands = new Transform[2];
        readonly XrStartup xr = new XrStartup();
        readonly MouseSword sword = new MouseSword();

        public static PlayerRig Create()
        {
            var rig = new GameObject("PlayerRig").AddComponent<PlayerRig>();
            Services.Rig = rig;
            return rig;
        }

        void Awake()
        {
            var head = new GameObject("Head") { tag = "MainCamera" };
            head.transform.SetParent(transform, false);
            Head = head.AddComponent<Camera>();
            Head.nearClipPlane = 0.05f;
            Head.farClipPlane = 400f;
            Head.fieldOfView = DesktopFov;
            Head.clearFlags = CameraClearFlags.Skybox;
            head.AddComponent<AudioListener>();
#pragma warning disable 618
            // Poses are applied here; Unity must not add its own on top
            XRDevice.DisableAutoXRCameraTracking(Head, true);
#pragma warning restore 618
            for (int i = 0; i < 2; i++)
            {
                hands[i] = new GameObject(i == 0 ? "HandL" : "HandR").transform;
                hands[i].SetParent(transform, false);
            }
            tilt = Mathf.Clamp(PlayerPrefs.GetFloat(TiltKey, DefaultTilt), MinTilt, MaxTilt);

            // The mirror window loses desktop focus while the player is in the headset
            if (Application.platform != RuntimePlatform.Android) Application.runInBackground = true;
            else IsVR = true;
            if (!IsVR) EnterDesktop();
        }

        void OnEnable()
        {
            Application.onBeforeRender += BeforeRender;
            GameEvents.StateChanged += OnState;
        }

        void OnDisable()
        {
            Application.onBeforeRender -= BeforeRender;
            GameEvents.StateChanged -= OnState;
        }

        // XR Management must not be started by hand before Start has finished: graphics may not be ready
        IEnumerator Start()
        {
            yield return null;
            yield return xr.Run();
            if (xr.Active)
            {
                bool changed = !IsVR;
                IsVR = true;
                QualitySettings.vSyncCount = 0; // the headset paces frames
                Cursor.lockState = CursorLockMode.None;
                if (changed) { SkipBlades(); ModeChanged?.Invoke(); }
            }
            else if (IsVR)
            {
                IsVR = false;
                EnterDesktop();
                SkipBlades();
                ModeChanged?.Invoke();
            }
            else ResetCamera();
        }

        void OnApplicationQuit() => Shutdown();

        void OnDestroy()
        {
            Shutdown();
            if (cursorTex != null) Destroy(cursorTex);
            if (ReferenceEquals(Services.Rig, this)) Services.Rig = null;
        }

        void Shutdown()
        {
            if (input != null) input.trackingOriginUpdated -= OnOriginUpdated;
            input = null;
            xr.Stop();
        }

        void Update()
        {
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            if (IsVR) UpdateVR(dt); else UpdateDesktop(dt);
            UpdateMenuButton();
            UpdateFocus();
        }

        void BeforeRender()
        {
            // The newest prediction, so the blade does not trail the real hand
            if (IsVR && ReadPoses()) ApplyPoses();
        }

        // ---------- VR ----------
        static readonly List<XRInputSubsystem> inputs = new List<XRInputSubsystem>();
        static readonly List<XRDisplaySubsystem> displays = new List<XRDisplaySubsystem>();
        XRInputSubsystem input;
        XRDisplaySubsystem display;

        readonly InputDevice[] devices = new InputDevice[2];
        InputDevice headDevice;
        Vector3 headPos;
        Quaternion headRot = Quaternion.identity;
        readonly Vector3[] gripPos = { new Vector3(-0.2f, 1.1f, 0.3f), new Vector3(0.2f, 1.1f, 0.3f) };
        readonly Quaternion[] gripRot = { Quaternion.identity, Quaternion.identity };
        readonly bool[] tracked = new bool[2];

        bool calibrated;
        float steadyTime;
        int recenterIn;   // frames to wait, 0 = nothing pending

        float tilt, stickTime;
        bool tiltDirty;

        int mainHand = -1;
        bool offHandOn;
        float offHandBlend, offHandSign;

        void UpdateVR(float dt)
        {
            if (display == null || input == null) FindSubsystems();
            bool headOk = ReadPoses();
            TrackHandLoss();
            UpdateTilt(dt);
            UpdateOffHand(dt);
            ApplyPoses();

            if (!calibrated)
            {
                // Wait until the headset is really on a head; on a table it would calibrate to the table
                bool worn = headOk && OpenXRUtility.IsSessionFocused && OpenXRUtility.IsUserPresent;
                steadyTime = worn ? steadyTime + dt : 0;
                if (steadyTime > 0.4f) Recenter();
            }
            else if (recenterIn > 0 && --recenterIn == 0) Recenter();
        }

        void FindSubsystems()
        {
            if (display == null)
            {
                SubsystemManager.GetSubsystems(displays);
                if (displays.Count > 0)
                {
                    display = displays[0];
                    if (Application.platform == RuntimePlatform.Android)
                        display.foveatedRenderingLevel = 0.6f; // fixed foveation; ink lines still hold at the edges
                }
            }
            if (input == null)
            {
                SubsystemManager.GetSubsystems(inputs);
                if (inputs.Count == 0 || !inputs[0].running) return;
                input = inputs[0];
                input.TrySetTrackingOriginMode(TrackingOriginModeFlags.Floor);
                // Without this the Floor origin is stage space, which ignores the headset's own recentre button
                OpenXRSettings.SetAllowRecentering(true, 1.5f);
                input.trackingOriginUpdated += OnOriginUpdated;
            }
        }

        // Poses change a frame after the event, and Unity may raise it twice
        void OnOriginUpdated(XRInputSubsystem _) => recenterIn = 3;

        bool ReadPoses()
        {
            if (!headDevice.isValid) headDevice = InputDevices.GetDeviceAtXRNode(XRNode.Head);
            bool ok = ReadPose(headDevice, CommonUsages.centerEyePosition, CommonUsages.centerEyeRotation, ref headPos, ref headRot);
            for (int h = 0; h < 2; h++)
            {
                if (!devices[h].isValid) devices[h] = InputDevices.GetDeviceAtXRNode(h == 0 ? XRNode.LeftHand : XRNode.RightHand);
                ReadPose(devices[h], CommonUsages.devicePosition, CommonUsages.deviceRotation, ref gripPos[h], ref gripRot[h]);
            }
            return ok;
        }

        static bool ReadPose(InputDevice d, InputFeatureUsage<Vector3> posUsage, InputFeatureUsage<Quaternion> rotUsage, ref Vector3 pos, ref Quaternion rot)
        {
            // A device without tracking reports zeros: keep the last good pose instead
            var s = Tracking(d);
            bool any = false;
            if ((s & InputTrackingState.Position) != 0 && d.TryGetFeatureValue(posUsage, out Vector3 p)) { pos = p; any = true; }
            if ((s & InputTrackingState.Rotation) != 0 && d.TryGetFeatureValue(rotUsage, out Quaternion q)
                && q.x * q.x + q.y * q.y + q.z * q.z + q.w * q.w > 0.5f) rot = q;
            return any;
        }

        static InputTrackingState Tracking(InputDevice d)
        {
            if (!d.isValid) return InputTrackingState.None;
            // Runtimes that do not report a state are trusted
            return d.TryGetFeatureValue(CommonUsages.trackingState, out InputTrackingState s) ? s
                : InputTrackingState.Position | InputTrackingState.Rotation;
        }

        void TrackHandLoss()
        {
            for (int h = 0; h < 2; h++)
            {
                bool now = (Tracking(devices[h]) & InputTrackingState.Position) != 0;
                if (now && !tracked[h]) SkipBlades(h); // the hand reappears somewhere else
                tracked[h] = now;
            }
        }

        void ApplyPoses()
        {
            Head.transform.SetLocalPositionAndRotation(headPos, headRot);
            for (int h = 0; h < 2; h++)
                hands[h].SetLocalPositionAndRotation(gripPos[h], h == mainHand ? AimBetweenHands(h, WeaponRotation(h)) : WeaponRotation(h));
        }

        // OpenXR grip pose, right-handed axes: -Z runs through the closed fist from little finger to thumb,
        // +X is normal to the palm and points to the player's right for both hands when the thumbs are up,
        // +Y = Z x X. Fist in front, thumb up: Z = down, X = right, so Y = (0,-1,0) x (1,0,0) = (0,0,1),
        // which in OpenXR is backwards, from the knuckles toward the forearm.
        // Unity mirrors Z, so the pose we receive has +Z = out of the thumb side and -Y = toward the knuckles.
        // A sword leaves the fist on the thumb side with its edge toward the knuckles: exactly the contract's
        // axes, so no remapping is needed. What remains is a turn about +X, which tips +Z toward -Y (blade toward
        // the edge): a hilt lies diagonally across the palm, so the blade points further forward than the tube does.
        // With the wrist level the blade then rises forward and its edge faces forward and down.
        Quaternion WeaponRotation(int h) => gripRot[h] * Quaternion.Euler(tilt, 0, 0);

        void UpdateTilt(float dt)
        {
            float y = 0;
            for (int h = 0; h < 2; h++)
                if (devices[h].isValid && devices[h].TryGetFeatureValue(CommonUsages.primary2DAxis, out Vector2 s)
                    && Mathf.Abs(s.y) > 0.6f && Mathf.Abs(s.y) > Mathf.Abs(s.x) * 1.5f && Mathf.Abs(s.y) > Mathf.Abs(y)) y = s.y;
            if (y != 0)
            {
                // The delay ignores a thumb brushing the stick mid-swing
                stickTime += dt;
                if (stickTime < 0.35f) return;
                tilt = Mathf.Clamp(tilt + Mathf.Sign(y) * 30f * dt, MinTilt, MaxTilt);
                tiltDirty = true;
                return;
            }
            stickTime = 0;
            if (!tiltDirty) return;
            tiltDirty = false;
            PlayerPrefs.SetFloat(TiltKey, tilt);
            PlayerPrefs.Save();
        }

        // ---------- Two-handed grip ----------
        void UpdateOffHand(float dt)
        {
            Blade left = null, right = null;
            FindBlades(ref left, ref right);
            int main = (left != null) == (right != null) ? -1 : left != null ? 0 : 1;
            if (main != mainHand) { mainHand = main; offHandOn = false; offHandBlend = 0; }
            if (main < 0) return;

            int off = 1 - main;
            float grip = 0;
            if (tracked[off] && !devices[off].TryGetFeatureValue(CommonUsages.grip, out grip)
                && devices[off].TryGetFeatureValue(CommonUsages.gripButton, out bool b) && b) grip = 1;

            Vector3 blade = WeaponRotation(main) * Vector3.forward;
            Vector3 between = gripPos[off] - gripPos[main];
            if (offHandOn) offHandOn = grip > 0.35f && between.sqrMagnitude < 0.5f * 0.5f;
            else if (grip > 0.55f && offHandBlend < 0.01f)
            {
                var def = (main == 0 ? left : right).def;
                float along = Vector3.Dot(between, blade);
                float nearest = Mathf.Clamp(along, -0.3f, def != null ? def.bladeStart : 0.1f);
                if ((between - blade * nearest).sqrMagnitude < 0.12f * 0.12f)
                {
                    offHandOn = true;
                    offHandSign = along >= 0 ? 1 : -1; // usually behind the main hand, but some hold it the other way round
                    Haptic(off, 0.25f, 0.03f);
                }
            }
            offHandBlend = Mathf.MoveTowards(offHandBlend, offHandOn ? 1 : 0, dt / 0.12f);
        }

        Quaternion AimBetweenHands(int main, Quaternion rot)
        {
            if (offHandBlend <= 0) return rot;
            Vector3 dir = (gripPos[1 - main] - gripPos[main]) * offHandSign;
            float gap = dir.magnitude;
            if (gap < 0.02f) return rot;
            Vector3 blade = rot * Vector3.forward;
            dir /= gap;
            // Hands that nearly touch give a noisy line, and a very different line means a slip rather than an aim
            float w = Mathf.SmoothStep(0, 1, offHandBlend) * Mathf.InverseLerp(0.04f, 0.09f, gap)
                      * Mathf.InverseLerp(85f, 55f, Vector3.Angle(blade, dir));
            // The shortest arc keeps the main wrist in charge of the edge
            return Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(blade, dir), w) * rot;
        }

        static void FindBlades(ref Blade left, ref Blade right)
        {
            var list = Services.Blades;
            for (int i = 0; i < list.Count; i++)
                if (list[i].hand == 0) left = list[i]; else right = list[i];
        }

        // ---------- Recentre, haptics ----------
        public void Recenter()
        {
            if (!IsVR)
            {
                sword.Reset();
                lean = leanVel = 0;
                SkipBlades();
                return;
            }
            if (!ReadPoses())
            {
                // Nobody to centre on yet; the automatic calibration takes over once the head is tracked
                calibrated = false;
                steadyTime = 0;
                return;
            }
            bool floor = input != null && input.GetTrackingOriginMode() == TrackingOriginModeFlags.Floor;
            // Below 0.6 m is a broken floor calibration, not a seated player
            bool plausible = floor && headPos.y > 0.6f && headPos.y < 2.3f;
            EyeHeight = plausible ? headPos.y : DesktopEye;

            Quaternion turn = Quaternion.Inverse(Quaternion.LookRotation(Flatten(headRot)));
            Vector3 origin = -(turn * headPos);
            origin.y = plausible ? 0 : DesktopEye - headPos.y;
            transform.SetPositionAndRotation(origin, turn);
            ApplyPoses();
            calibrated = true;
            recenterIn = 0;
            SkipBlades();
        }

        // Stays correct when looking steeply down or up, where forward alone has no usable heading
        static Vector3 Flatten(Quaternion q)
        {
            Vector3 f = q * Vector3.forward;
            Vector3 v = f - q * Vector3.up * f.y;
            v.y = 0;
            return v.sqrMagnitude > 1e-4f ? v.normalized : Vector3.forward;
        }

        static void SkipBlades(int hand = -1)
        {
            var list = Services.Blades;
            for (int i = 0; i < list.Count; i++)
                if (hand < 0 || list[i].hand == hand) list[i].Skip();
        }

        public void Haptic(int hand, float strength, float seconds)
        {
            if (!IsVR || strength <= 0 || seconds <= 0) return;
            var d = devices[hand == 0 ? 0 : 1];
            // The plugin's own call keeps working through slow motion; frequency 0 lets the runtime choose
            if (d.isValid) OpenXRInput.SendHapticImpulse(d, Mathf.Clamp01(strength), 0f, seconds);
        }

        // ---------- Desktop ----------
        float lean, leanVel, trauma;
        Texture2D cursorTex;

        void EnterDesktop()
        {
            transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            EyeHeight = DesktopEye;
            QualitySettings.vSyncCount = 1;
            ResetCamera();
            sword.Reset();
            if (cursorTex == null) cursorTex = MouseSword.BuildCursor();
            Cursor.SetCursor(cursorTex, new Vector2(16, 16), CursorMode.Auto);
            Cursor.visible = true;
            UpdateDesktop(0);
        }

        // A headset session that started and failed can leave its projection on the camera
        void ResetCamera()
        {
            Head.ResetProjectionMatrix();
            Head.ResetAspect();
            Head.fieldOfView = DesktopFov;
        }

        void UpdateDesktop(float dt)
        {
            float want = 0;
            var kb = Keyboard.current;
            if (kb != null && Focused)
            {
                if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) want -= 1;
                if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) want += 1;
            }
            if (dt > 0) lean = Mathf.SmoothDamp(lean, want, ref leanVel, 0.11f, Mathf.Infinity, dt);

            var eye = new Vector3(lean * 0.25f, DesktopEye - Mathf.Abs(lean) * 0.03f, 0);
            Quaternion look = Quaternion.Euler(DesktopPitch, 0, -lean * 4f);

            Blade left = null, right = null;
            FindBlades(ref left, ref right);
            bool leftLeads = right == null && left != null;
            var lead = leftLeads ? left : right;
            sword.Tick(dt, lead != null ? lead.def : null, leftLeads ? -1 : 1, Focused);
            Pose p = sword.Pose;
            // Mirrored across the player's middle plane, so two swords cut an X
            var mirror = new Pose(new Vector3(-p.position.x, p.position.y, p.position.z),
                                  new Quaternion(p.rotation.x, -p.rotation.y, -p.rotation.z, p.rotation.w));
            Place(leftLeads ? 0 : 1, p, eye, look);
            Place(leftLeads ? 1 : 0, mirror, eye, look);
            if (!sword.Live) SkipBlades(); // only a stroke or a guard touches things, never an idle wave

            // The hands use the steady pose above, so shaking never disturbs the aim
            if (trauma > 0)
            {
                float t = Time.unscaledTime * 22f, k = trauma * trauma;
                look *= Quaternion.Euler(Wobble(t, 1.3f) * k * 1.6f, Wobble(t, 5.3f) * k * 1.6f, Wobble(t, 9.3f) * k * 2.2f);
                eye += new Vector3(Wobble(t, 13.3f), Wobble(t, 17.3f), 0) * (k * 0.012f);
                trauma = Mathf.Max(0, trauma - dt * 2f);
            }
            Head.transform.SetLocalPositionAndRotation(eye, look);
        }

        void Place(int h, Pose p, Vector3 eye, Quaternion look) =>
            hands[h].SetLocalPositionAndRotation(eye + look * p.position, look * p.rotation);

        static float Wobble(float t, float row) => Mathf.PerlinNoise(t, row) * 2f - 1f;

        public void Shake(float strength)
        {
            if (!IsVR) trauma = Mathf.Clamp01(trauma + Mathf.Max(0, strength));
        }

        void OnState(GameState s)
        {
            if (!IsVR) Cursor.lockState = s == GameState.Playing ? CursorLockMode.Confined : CursorLockMode.None;
        }

        // ---------- Menu button and focus ----------
        bool menuHeld;

        void UpdateMenuButton()
        {
            bool held = false;
            // Controllers without a menu button (Index) use a click of the left stick
            if (IsVR && devices[0].isValid && !devices[0].TryGetFeatureValue(CommonUsages.menuButton, out held))
                devices[0].TryGetFeatureValue(CommonUsages.primary2DAxisClick, out held);
            var kb = Keyboard.current;
            MenuPressed = (held && !menuHeld) || (kb != null && kb.escapeKey.wasPressedThisFrame);
            menuHeld = held;
        }

        bool appFocus = true, appPaused, sessionSeen;

        void OnApplicationFocus(bool on) { appFocus = on; UpdateFocus(); }
        void OnApplicationPause(bool paused) { appPaused = paused; UpdateFocus(); }

        void UpdateFocus()
        {
            bool now = !appPaused;
            if (IsVR)
            {
                bool session = OpenXRUtility.IsSessionFocused;
                sessionSeen |= session; // the session takes a moment to gain focus at launch
                now &= session || !sessionSeen;
            }
            else now &= appFocus || xr.Starting; // SteamVR may open its window over ours
            if (now == Focused) return;
            Focused = now;
            if (now) SkipBlades();
            FocusChanged?.Invoke(now);
        }
    }
}
