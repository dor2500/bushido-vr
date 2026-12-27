using System;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.XR.OpenXR;
using UnityEngine.XR.OpenXR.Features;
#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.XR.OpenXR.Features;
#endif

namespace Bushido
{
    /// Asks Quest for 90 Hz. Unity's own wrapper is in the separate Meta package, so this calls the extension directly.
    /// Must be ticked under Project Settings > XR Plug-in Management > OpenXR > Android.
#if UNITY_EDITOR
    [OpenXRFeature(UiName = "Bushido: 90 Hz on Quest", BuildTargetGroups = new[] { BuildTargetGroup.Android },
        Company = "Bushido", Desc = "Requests a 90 Hz display through XR_FB_display_refresh_rate.",
        OpenxrExtensionStrings = Extension, Version = "1.0.0", FeatureId = Id)]
#endif
    public class QuestDisplayFeature : OpenXRFeature
    {
        public const string Id = "com.bushido.feature.questdisplay";
        const string Extension = "XR_FB_display_refresh_rate";

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        delegate int GetProcAddr(ulong instance, [MarshalAs(UnmanagedType.LPStr)] string name, out IntPtr function);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        delegate int RequestRefreshRate(ulong session, float hz);

        RequestRefreshRate request;

        protected override bool OnInstanceCreate(ulong xrInstance)
        {
            request = null;
            // Always true: false would switch the feature off, and 72 Hz is still playable
            if (!OpenXRRuntime.IsExtensionEnabled(Extension) || xrGetInstanceProcAddr == IntPtr.Zero) return true;
            var get = Marshal.GetDelegateForFunctionPointer<GetProcAddr>(xrGetInstanceProcAddr);
            if (get(xrInstance, "xrRequestDisplayRefreshRateFB", out IntPtr f) >= 0 && f != IntPtr.Zero)
                request = Marshal.GetDelegateForFunctionPointer<RequestRefreshRate>(f);
            return true;
        }

        protected override void OnInstanceDestroy(ulong xrInstance) => request = null;

        // Runs again after the headset wakes, when the rate may have been reset
        protected override void OnSessionBegin(ulong xrSession)
        {
            if (request == null) return;
            int result = request(xrSession, 90f);
            if (result < 0) Debug.LogWarning("[Rig] 90 Hz was refused, OpenXR result " + result);
        }
    }
}
