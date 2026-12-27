using UnityEngine;

namespace Bushido
{
    /// Lives on the weapon root. Tracks the edge through space; CutSystem reads it after LateUpdate.
    [DefaultExecutionOrder(-50)]
    public class Blade : MonoBehaviour
    {
        public WeaponDef def;
        public int hand = 1;

        public Vector3 Base { get; private set; }
        public Vector3 Tip { get; private set; }
        public Vector3 PrevBase { get; private set; }
        public Vector3 PrevTip { get; private set; }
        public Vector3 EdgeDir => -transform.up;          // where the edge faces
        public Vector3 BladeDir => transform.forward;
        public float TipSpeed { get; private set; }       // smoothed, unscaled m/s
        public float SwingArc { get; private set; }       // degrees since the swing began
        public bool Swinging { get; private set; }

        bool fresh = true;
        Vector3 lastDir;

        void OnEnable() { Services.Blades.Add(this); fresh = true; }
        void OnDisable() => Services.Blades.Remove(this);

        /// Call after teleporting or recentring so the jump is not read as a swing.
        public void Skip() => fresh = true;

        void LateUpdate()
        {
            if (def == null) return;
            PrevBase = Base; PrevTip = Tip;
            Base = transform.TransformPoint(0, 0, def.bladeStart);
            Tip = transform.TransformPoint(0, 0, def.bladeStart + def.bladeLength);
            if (fresh)
            {
                PrevBase = Base; PrevTip = Tip; lastDir = BladeDir;
                TipSpeed = SwingArc = 0; Swinging = fresh = false;
                return;
            }
            // Unscaled: the hand keeps its real speed through slow motion
            float v = (Tip - PrevTip).magnitude / Mathf.Max(Time.unscaledDeltaTime, 0.002f);
            TipSpeed = Mathf.Lerp(TipSpeed, v, 0.6f);
            if (TipSpeed > 1.5f) { Swinging = true; SwingArc += Vector3.Angle(lastDir, BladeDir); }
            else if (TipSpeed < 0.8f) { Swinging = false; SwingArc = 0; }
            lastDir = BladeDir;
        }

        public Vector3 VelocityAt(Vector3 world)
        {
            float t = Mathf.Clamp01(Vector3.Dot(world - Base, Tip - Base) / Mathf.Max((Tip - Base).sqrMagnitude, 1e-6f));
            return Vector3.Lerp(Base - PrevBase, Tip - PrevTip, t) / Mathf.Max(Time.unscaledDeltaTime, 0.002f);
        }
    }
}
