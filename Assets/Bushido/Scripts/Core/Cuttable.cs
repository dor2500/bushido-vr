using System;
using UnityEngine;

namespace Bushido
{
    /// Anything a blade can cut. The MeshFilter on this object must hold one closed mesh, in readable memory.
    /// Children tagged as attachments follow whichever half they sit on.
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public class Cuttable : MonoBehaviour
    {
        public TargetKind kind;
        public CutMatter matter;
        public Material insideMaterial;     // cap material; cap UVs are planar, 0..1 across the cut
        public Color juice = Color.white;   // splash and debris tint
        public float baseValue = 10;
        public float minSpeed = 2f;         // m/s needed before sharpness forgiveness
        public float radius = 0.1f;         // bounding radius around Center, world metres
        public Vector3 centerLocal;
        public int maxCuts = 1;             // halves with cuts left stay cuttable (tatami, bamboo)
        public bool anchored;               // the lower half stays put (tatami on a stand, trees)
        public bool hasGuide;               // a marked cut line the trial mode scores against
        public Vector3 guideNormalLocal = Vector3.up;
        public Vector3 guidePointLocal;
        public Vector3 velocity;            // moved by whoever spawned it; halves inherit it
        public Func<CutInfo, bool> canCut;  // optional veto, e.g. an enemy whose guard is up (raises Blocked)
        public Action<CutInfo> onCut;       // optional, after slicing and scoring

        public Vector3 Center => transform.TransformPoint(centerLocal);

        void OnEnable() => Services.Targets.Add(this);
        void OnDisable() => Services.Targets.Remove(this);
    }
}
