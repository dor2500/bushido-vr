using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;
using UnityEngine.XR.Management;

namespace Bushido
{
    /// Finds out whether a headset is there. Windows starts the loader here; Android has already started it.
    /// -flat skips XR, -vr waits for the headset without a time limit.
    class XrStartup
    {
        const float Timeout = 12f;

        public bool Active { get; private set; }
        public bool Starting { get; private set; }

        XRManagerSettings manager;
        bool owned; // we started it, so we stop it

        public IEnumerator Run()
        {
            bool android = Application.platform == RuntimePlatform.Android;
            if (!android && HasArg("-flat")) yield break;
            var settings = XRGeneralSettings.Instance;
            manager = settings != null ? settings.Manager : null;
            if (manager == null)
            {
                Debug.Log("[Rig] No XR settings in this build, using mouse and keyboard");
                yield break;
            }

            Starting = true;
            float deadline = Time.realtimeSinceStartup + Timeout;
            if (manager.activeLoader == null)
            {
                owned = true;
                var init = manager.InitializeLoader();
                while (Step(init) && Time.realtimeSinceStartup < deadline) yield return null;
                if (manager.activeLoader == null) { Fail("no OpenXR runtime or headset"); yield break; }
                if (!StartSubsystems()) { Fail("subsystems did not start"); yield break; }
                // A cold SteamVR can use the whole budget inside the one blocking call above
                deadline = Time.realtimeSinceStartup + Timeout;
            }

            // On Quest there is nothing to fall back to, so there is nothing to wait for either
            bool patient = HasArg("-vr");
            while (!android && !HeadTracked())
            {
                if (!patient && Time.realtimeSinceStartup > deadline) { Fail("the headset is not being worn"); yield break; }
                yield return null;
            }
            Starting = false;
            Active = true;
        }

        bool StartSubsystems()
        {
            try { manager.StartSubsystems(); return true; }
            catch (Exception e) { Debug.LogException(e); return false; }
        }

        static bool Step(IEnumerator e)
        {
            try { return e.MoveNext(); }
            catch (Exception ex) { Debug.LogException(ex); return false; }
        }

        static readonly List<XRDisplaySubsystem> displays = new List<XRDisplaySubsystem>();

        static bool HeadTracked()
        {
            SubsystemManager.GetSubsystems(displays);
            if (displays.Count == 0 || !displays[0].running) return false;
            var head = InputDevices.GetDeviceAtXRNode(XRNode.Head);
            return head.isValid && head.TryGetFeatureValue(CommonUsages.isTracked, out bool t) && t;
        }

        void Fail(string why)
        {
            Debug.Log("[Rig] Using mouse and keyboard: " + why);
            Stop();
        }

        public void Stop()
        {
            Starting = Active = false;
            if (!owned || manager == null) return;
            owned = false;
            if (manager.activeLoader == null) return;
            manager.StopSubsystems();
            manager.DeinitializeLoader();
        }

        static bool HasArg(string name)
        {
            foreach (var a in Environment.GetCommandLineArgs())
                if (string.Equals(a, name, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }
    }
}
