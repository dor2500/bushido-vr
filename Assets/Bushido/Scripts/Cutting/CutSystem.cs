using System.Collections.Generic;
using UnityEngine;

namespace Bushido
{
    /// Sweeps every blade against every target, decides what is a cut, and looks after the pieces.
    [DefaultExecutionOrder(100)] // after the blades and after anything that moves targets in LateUpdate
    public class CutSystem : MonoBehaviour
    {
        const float StepLength = 0.035f;     // metres the edge travels between tests
        const int MaxSteps = 32;
        const float JumpLength = 2.2f;       // further than this in one frame is lost tracking, not a swing
        const float ReachNeeded = 0.4f;      // share of the target's width the edge must cover; less is a scratch
        const float SliverShare = 0.012f;    // of the volume; shaving off less is not a cut
        const int MaxPieces = 40;

        class Lock { public Blade blade; public int swing; public bool left; }

        class Track     // a target we have seen
        {
            public Cuttable cut;
            public MeshFilter filter;
            public Mesh mesh;
            public int frame;
            public Matrix4x4 toWorld, toLocal, prevToWorld, prevToLocal;
            public Vector3 prevCenter;
            public Quaternion rotation;
            public Vector3 spin;
            public Bounds box;
            public bool shapeRead;
            public readonly List<Vector3> verts = new List<Vector3>();
            public readonly List<int> tris = new List<int>(), part = new List<int>();
            public readonly List<Lock> locks = new List<Lock>();

            public void Reset() { cut = null; filter = null; mesh = null; shapeRead = false; locks.Clear(); frame = -10; }
        }

        class Hand      // a blade we have seen
        {
            public Blade blade;
            public int swing, enemyStop = -1;
            public bool swinging;
            public Vector3 dir;
            public float arcStart;
        }

        struct Contact { public Track track; public Hand hand; public BladeSweep.Hit hit; public float when; }
        struct Leftover { public GameObject go; public float time; }

        static CutSystem instance;

        readonly List<Track> tracks = new List<Track>(), spare = new List<Track>();
        readonly Dictionary<Cuttable, Track> trackOf = new Dictionary<Cuttable, Track>();
        readonly List<Hand> hands = new List<Hand>();
        readonly List<Contact> contacts = new List<Contact>();
        readonly List<CutPiece> pieces = new List<CutPiece>();
        readonly Stack<Mesh> meshes = new Stack<Mesh>();
        readonly List<Leftover> leftovers = new List<Leftover>();
        readonly List<Material> mats = new List<Material>();
        readonly List<Transform> children = new List<Transform>();
        MaterialPropertyBlock block;
        GameState state;
        int frame;

        void Awake()
        {
            instance = this;
            block = new MaterialPropertyBlock();
        }

        void OnEnable()
        {
            GameEvents.TargetMissed += OnMissed; GameEvents.CutFailed += OnFailed; GameEvents.PlayerHit += OnHit;
            GameEvents.StateChanged += OnState; GameEvents.StageChanged += OnStage;
        }

        void OnDisable()
        {
            GameEvents.TargetMissed -= OnMissed; GameEvents.CutFailed -= OnFailed; GameEvents.PlayerHit -= OnHit;
            GameEvents.StateChanged -= OnState; GameEvents.StageChanged -= OnStage;
        }

        void OnDestroy()
        {
            foreach (var p in pieces) { if (p.go != null) Kill(p.go); Kill(p.mesh); }
            foreach (var m in meshes) Kill(m);
            foreach (var l in leftovers) if (l.go != null) Kill(l.go);
            if (instance == this) instance = null;
        }

        // The edit mode tests run whole swings
        static void Kill(Object o) { if (Application.isPlaying) Destroy(o); else DestroyImmediate(o); }

        static bool IsMenu(Cuttable t) => t != null && t.kind == TargetKind.Menu;
        void OnMissed(Cuttable t) { if (!IsMenu(t)) CutScoring.Break(); }
        void OnFailed(Cuttable t, Blade b, FailReason r) { if (!IsMenu(t)) CutScoring.Break(); }
        void OnHit(Vector3 from) => CutScoring.Break();
        void OnStage(StageId s) => ClearPieces();

        void OnState(GameState s)
        {
            bool pausing = s == GameState.Paused || state == GameState.Paused && s == GameState.Playing;
            state = s;
            if (pausing) return;
            // Falling pieces finish their fall; only what would stand around in the next scene goes
            foreach (var p in pieces) if (p.fixedBase || p.cut != null) p.Retire();
        }

        /// Fades out everything that was cut.
        public static void ClearPieces()
        {
            if (instance == null) return;
            foreach (var p in instance.pieces) p.Retire();
        }

        // ---------- Frame ----------
        void LateUpdate()
        {
            CutScoring.Tick(Time.time);
            StepPieces();
            UpdateTracks();

            float dt = Mathf.Max(Time.unscaledDeltaTime, 0.002f);
            contacts.Clear();
            for (int i = 0; i < Services.Blades.Count; i++)
            {
                var b = Services.Blades[i];
                if (b == null || b.def == null) continue;
                var h = UpdateHand(b);
                float move = Mathf.Max((b.Tip - b.PrevTip).magnitude, (b.Base - b.PrevBase).magnitude);
                if (move > JumpLength) continue;
                for (int k = 0; k < tracks.Count; k++) Sweep(h, tracks[k]);
            }
            // In the order the edge met them, across targets and hands
            while (contacts.Count > 0)
            {
                int first = 0;
                for (int i = 1; i < contacts.Count; i++) if (contacts[i].when < contacts[first].when) first = i;
                var c = contacts[first];
                contacts.RemoveAt(first);
                if (c.track.cut == null || !c.track.cut.isActiveAndEnabled) continue;
                Resolve(c.hand, c.track, c.hit, dt);
            }
            UpdateLocks();
        }

        Hand UpdateHand(Blade b)
        {
            Hand h = null;
            for (int i = hands.Count - 1; i >= 0; i--)
            {
                if (hands[i].blade == null) hands.RemoveAt(i);
                else if (ReferenceEquals(hands[i].blade, b)) h = hands[i];
            }
            if (h == null) hands.Add(h = new Hand { blade = b });

            // A swing ends when the blade stops or turns back
            Vector3 v = b.Tip - b.PrevTip;
            float speed = v.magnitude;
            bool turned = false;
            if (b.Swinging && speed > 1e-4f)
            {
                v /= speed;
                turned = h.dir != Vector3.zero && Vector3.Dot(v, h.dir) < -0.2f;
                h.dir = turned ? v : Vector3.Lerp(h.dir, v, 0.4f).normalized;
            }
            else if (!b.Swinging) h.dir = Vector3.zero;
            if (turned || b.Swinging && !h.swinging) { h.swing++; h.arcStart = turned ? b.SwingArc : 0; }
            h.swinging = b.Swinging;
            return h;
        }

        void UpdateTracks()
        {
            int now = ++frame;
            var live = Services.Targets;
            for (int i = 0; i < live.Count; i++)
            {
                var t = live[i];
                if (t == null) continue;
                if (!trackOf.TryGetValue(t, out var k))
                {
                    k = spare.Count > 0 ? spare[spare.Count - 1] : new Track();
                    if (spare.Count > 0) spare.RemoveAt(spare.Count - 1);
                    k.Reset();
                    k.cut = t; k.filter = t.GetComponent<MeshFilter>();
                    trackOf.Add(t, k); tracks.Add(k);
                }
                var mesh = k.filter.sharedMesh;
                if (!ReferenceEquals(mesh, k.mesh)) { k.mesh = mesh; k.shapeRead = false; if (mesh != null) k.box = mesh.bounds; }
                var tr = t.transform;
                Matrix4x4 m = tr.localToWorldMatrix;
                Vector3 center = t.Center;
                Quaternion rot = tr.rotation;
                bool known = k.frame == now - 1;
                if (!known) k.locks.Clear();
                // A pooled target that reappears somewhere else must not be read as one long move
                if (known && (center - k.prevCenter).magnitude > 0.3f + t.velocity.magnitude * Time.deltaTime * 2) known = false;
                k.prevToWorld = known ? k.toWorld : m;
                k.toWorld = m; k.toLocal = m.inverse;
                k.prevToLocal = known ? k.prevToWorld.inverse : k.toLocal;
                float dt = Time.deltaTime;
                k.spin = known && dt > 1e-4f ? SpinBetween(k.rotation, rot, dt) : Vector3.zero;
                k.rotation = rot; k.prevCenter = center; k.frame = now;
            }
            for (int i = tracks.Count - 1; i >= 0; i--)
            {
                var k = tracks[i];
                if (k.frame == now) continue;
                trackOf.Remove(k.cut);
                k.Reset();
                spare.Add(k);
                tracks.RemoveAt(i);
            }
        }

        static Vector3 SpinBetween(Quaternion a, Quaternion b, float dt)
        {
            (b * Quaternion.Inverse(a)).ToAngleAxis(out float deg, out Vector3 axis);
            if (deg > 180) deg -= 360;
            if (Mathf.Abs(deg) < 0.01f || float.IsInfinity(axis.x)) return Vector3.zero;
            return axis * (deg * Mathf.Deg2Rad / dt);
        }

        static Lock LockOf(Track k, Blade b)
        {
            for (int i = 0; i < k.locks.Count; i++) if (ReferenceEquals(k.locks[i].blade, b)) return k.locks[i];
            return null;
        }

        static void LockFor(Track k, Hand h)
        {
            var l = LockOf(k, h.blade);
            if (l == null) k.locks.Add(l = new Lock { blade = h.blade });
            l.swing = h.swing; l.left = false;
        }

        /// A target opens again once the blade has left it and a new swing has begun.
        void UpdateLocks()
        {
            for (int i = 0; i < tracks.Count; i++)
            {
                var k = tracks[i];
                for (int j = k.locks.Count - 1; j >= 0; j--)
                {
                    var l = k.locks[j];
                    if (l.blade == null) { k.locks.RemoveAt(j); continue; }
                    float grow = 0.01f * ScaleOf(k.toLocal);
                    if (!l.left) l.left = !BladeSweep.SegmentHitsBox(k.toLocal.MultiplyPoint3x4(l.blade.Base), k.toLocal.MultiplyPoint3x4(l.blade.Tip), k.box, grow);
                    if (!l.left) continue;
                    for (int n = 0; n < hands.Count; n++)
                        if (ReferenceEquals(hands[n].blade, l.blade) && hands[n].swing != l.swing) { k.locks.RemoveAt(j); break; }
                }
            }
        }

        static float ScaleOf(in Matrix4x4 m) => Mathf.Max(m.GetColumn(0).magnitude, Mathf.Max(m.GetColumn(1).magnitude, m.GetColumn(2).magnitude));

        // ---------- Contact ----------
        void Sweep(Hand h, Track k)
        {
            var b = h.blade;
            if (k.mesh == null || k.cut == null || LockOf(k, b) != null) return;
            if (k.cut.kind == TargetKind.Enemy && h.enemyStop == h.swing) return;

            // The edge as the target sees it: last frame's edge in last frame's target space
            Vector3 b0 = k.prevToLocal.MultiplyPoint3x4(b.PrevBase), t0 = k.prevToLocal.MultiplyPoint3x4(b.PrevTip);
            Vector3 b1 = k.toLocal.MultiplyPoint3x4(b.Base), t1 = k.toLocal.MultiplyPoint3x4(b.Tip);
            float travel = Mathf.Max((b1 - b0).magnitude, (t1 - t0).magnitude), scale = ScaleOf(k.toLocal);
            Vector3 c = k.box.center;
            float r = k.box.extents.magnitude;
            if (!(scale > 0) || scale > 1e4f || travel < 1e-5f * scale || !BladeSweep.SegmentNear(b1, t1, c, r + travel)) return;

            int n = Mathf.Clamp(Mathf.CeilToInt(travel / (StepLength * scale)), 1, MaxSteps);
            Vector3 d0 = t0 - b0, d1 = t1 - b1;
            float l0 = d0.magnitude, l1 = d1.magnitude;
            Vector3 pb = b0, pt = t0;
            for (int i = 1; i <= n; i++)
            {
                // Turning the edge instead of sliding both ends keeps the arc of a fast swing
                float f = i / (float)n;
                Vector3 qb = Vector3.Lerp(b0, b1, f), qt = i == n ? t1 : qb + Vector3.Slerp(d0 / l0, d1 / l1, f) * Mathf.Lerp(l0, l1, f);
                if (BladeSweep.SegmentNear(qb, qt, c, r + travel / n * 1.5f))
                {
                    if (!k.shapeRead) ReadShape(k);
                    if (BladeSweep.Test(k.verts, k.tris, c, pb, pt, qb, qt, out var hit)
                        && hit.reach >= Mathf.Min(hit.width * ReachNeeded, l1 * 0.5f))
                    {
                        contacts.Add(new Contact { track = k, hand = h, hit = hit, when = (i - 1 + hit.when) / n });
                        return;
                    }
                }
                pb = qb; pt = qt;
            }
        }

        static void ReadShape(Track k)
        {
            k.shapeRead = true;
            k.verts.Clear(); k.tris.Clear();
            if (!k.mesh.isReadable) return;
            k.mesh.GetVertices(k.verts);
            for (int s = 0; s < k.mesh.subMeshCount; s++) { k.mesh.GetTriangles(k.part, s); k.tris.AddRange(k.part); }
        }

        void Resolve(Hand h, Track k, in BladeSweep.Hit hit, float dt)
        {
            var b = h.blade;
            var t = k.cut;
            if (t.kind == TargetKind.Enemy && h.enemyStop == h.swing) return;
            LockFor(k, h);

            Vector3 along = (b.Tip - b.Base).normalized;
            Vector3 onEdge = Vector3.Lerp(b.Base, b.Tip, hit.along), before = Vector3.Lerp(b.PrevBase, b.PrevTip, hit.along);
            Vector3 edgeLocal = k.toLocal.MultiplyPoint3x4(onEdge), beforeLocal = k.prevToLocal.MultiplyPoint3x4(before);
            Vector3 own = Vector3.ProjectOnPlane((onEdge - before) / dt, along);
            Vector3 relative = Vector3.ProjectOnPlane(k.toWorld.MultiplyVector(edgeLocal - beforeLocal) / dt, along);
            float ownSpeed = own.magnitude;
            if (ownSpeed < CutScoring.TouchSpeed) return; // resting against it, or held in its way
            // The target's own speed helps, but it cannot do the cutting for the player
            float speed = Mathf.Min(relative.magnitude, ownSpeed * 1.5f);

            float error = Mathf.Min(Vector3.Angle(b.EdgeDir, own), relative.sqrMagnitude > 0.01f ? Vector3.Angle(b.EdgeDir, relative) : 180);
            if (b.def.doubleEdged)
                error = Mathf.Min(error, 180 - Mathf.Max(Vector3.Angle(b.EdgeDir, own), relative.sqrMagnitude > 0.01f ? Vector3.Angle(b.EdgeDir, relative) : 0));

            if (speed < CutScoring.SpeedNeeded(t, b.def)) { Fail(h, k, FailReason.TooSlow, own); return; }
            if (error > CutScoring.AngleAllowed(b.def)) { Fail(h, k, FailReason.FlatEdge, own); return; }

            // The plane follows the player's own stroke through the middle of what the edge met, so a flying
            // target is cut along the line that was drawn and not along its own drift
            Vector3 swing = own / ownSpeed, normal = Vector3.Cross(along, swing).normalized, point = k.toWorld.MultiplyPoint3x4(hit.center);
            var info = new CutInfo
            {
                target = t, blade = b, point = point, planeNormal = normal, swingDir = swing, speed = speed,
                edgeAlignment = CutScoring.EdgeAlignment(error), swingArc = Mathf.Max(0, b.SwingArc - h.arcStart),
                centrality = Centrality(k, normal, point), time = Time.time,
            };
            if (t.canCut != null && !t.canCut(info)) { Fail(h, k, FailReason.Blocked, own); return; }

            Vector3 nLocal = k.toWorld.transpose.MultiplyVector(normal), pLocal = k.toLocal.MultiplyPoint3x4(point);
            var renderer = t.GetComponent<MeshRenderer>();
            renderer.GetSharedMaterials(mats);
            int subs = k.mesh.subMeshCount;
            bool capped = PieceOf(t) != null;
            if (!MeshSlicer.Prepare(k.mesh, nLocal, pLocal, capped)) return;
            float vp = Mathf.Abs(MeshSlicer.Positive.Volume(out Vector3 cp)), vn = Mathf.Abs(MeshSlicer.Negative.Volume(out Vector3 cn));
            float share = vp + vn > 0 ? vp / (vp + vn) : 0.5f;
            if (Mathf.Min(share, 1 - share) < SliverShare) return;

            if (!capped)
            {
                // Exactly one material per submesh, with the cap last
                while (mats.Count > subs) mats.RemoveAt(mats.Count - 1);
                while (mats.Count < subs) mats.Add(mats.Count > 0 ? mats[mats.Count - 1] : t.insideMaterial);
                mats.Add(t.insideMaterial != null ? t.insideMaterial : mats[mats.Count - 1]);
            }
            info.pieces = Split(k, h, renderer, info, share, cp, cn);

            CutScoring.Score(ref info);
            GameEvents.RaiseCut(info);
            t.onCut?.Invoke(info);
        }

        void Fail(Hand h, Track k, FailReason why, Vector3 own)
        {
            // A blade stopped by one part of an opponent does not go on through the others
            if (k.cut.kind == TargetKind.Enemy) h.enemyStop = h.swing;
            if (PieceOf(k.cut) is CutPiece p && !p.fixedBase) k.cut.velocity += Vector3.ClampMagnitude(own * 0.3f, 1.5f);
            GameEvents.RaiseCutFailed(k.cut, h.blade, why);
        }

        static float Centrality(Track k, Vector3 normal, Vector3 point)
        {
            var t = k.cut;
            if (t.hasGuide)
            {
                Vector3 gn = k.toLocal.transpose.MultiplyVector(t.guideNormalLocal), gp = k.toWorld.MultiplyPoint3x4(t.guidePointLocal);
                float angle = Vector3.Angle(gn, normal);
                return CutScoring.GuideMatch(Mathf.Min(angle, 180 - angle), Mathf.Abs(Vector3.Dot(gp - point, normal)), t.radius);
            }
            Vector3 n = k.toWorld.transpose.MultiplyVector(normal);
            float lo = float.MaxValue, hi = float.MinValue;
            for (int i = 0; i < k.verts.Count; i++)
            {
                float d = Vector3.Dot(k.verts[i], n);
                if (d < lo) lo = d;
                if (d > hi) hi = d;
            }
            float at = Vector3.Dot(k.toLocal.MultiplyPoint3x4(point), n);
            return CutScoring.Centrality(Mathf.Abs(at - (lo + hi) * 0.5f), (hi - lo) * 0.5f, t.anchored);
        }

        // ---------- Pieces ----------
        CutPiece PieceOf(Cuttable t)
        {
            for (int i = 0; i < pieces.Count; i++) if (ReferenceEquals(pieces[i].cut, t)) return pieces[i];
            return null;
        }

        GameObject[] Split(Track k, Hand h, MeshRenderer from, in CutInfo c, float share, Vector3 cp, Vector3 cn)
        {
            var t = c.target;
            var tr = t.transform;
            var old = PieceOf(t);
            Vector3 n = c.planeNormal;

            // The base is the half that holds the origin; if the cut runs right through it, the lower half
            int keep = 0;
            if (t.anchored)
            {
                float d = Vector3.Dot(tr.position - c.point, n);
                if (Mathf.Abs(d) < 0.01f) d = k.toWorld.MultiplyPoint3x4(cn).y < k.toWorld.MultiplyPoint3x4(cp).y ? -1 : 1;
                keep = d > 0 ? 1 : -1;
            }

            bool enemy = t.kind == TargetKind.Enemy, still = t.velocity.sqrMagnitude < 0.0025f;
            bool onPost = old == null && still && !t.anchored && (t.kind == TargetKind.Fruit || t.kind == TargetKind.MilkBottle || t.kind == TargetKind.WaterBottle);
            Vector3 post = new Vector3(c.target.Center.x, from.bounds.min.y, c.target.Center.z);
            float push = Mathf.Min(c.speed * 0.1f, 1.1f);
            var made = new GameObject[2];
            for (int i = 0; i < 2; i++)
            {
                int side = i == 0 ? 1 : -1;
                var shape = i == 0 ? MeshSlicer.Positive : MeshSlicer.Negative;
                Vector3 centroid = i == 0 ? cp : cn;
                float mine = i == 0 ? share : 1 - share;
                var p = NewPiece(t, tr, from, shape, centroid);
                made[i] = p.go;
                p.unscaled = t.kind == TargetKind.Menu;
                p.fixedBase = keep == side;
                bool again = t.maxCuts > 1 && !enemy && t.kind != TargetKind.Menu && mine > 0.04f;
                if (again) p.cut = Inherit(t, p, centroid);

                if (p.fixedBase) { p.restTime = p.maxTime = again ? 40 : 6; }
                else
                {
                    if (enemy) { p.restTime = 0.5f; p.maxTime = 1.6f; }
                    // The lighter half jumps further, like the real thing
                    float jump = Mathf.Lerp(0.75f, 0.25f, mine);
                    if (t.anchored) jump *= 0.6f;
                    p.velocity = t.velocity + n * (side * jump) + c.swingDir * (push * Mathf.Lerp(1.2f, 0.5f, mine));
                    Vector3 hingeAxis = Vector3.Cross(n * side, c.swingDir);
                    p.spin = Vector3.ClampMagnitude(k.spin, 8) * 0.7f + hingeAxis * Mathf.Lerp(3.2f, 1, mine) + Random.insideUnitSphere * 0.8f;
                    if (onPost)
                    {
                        p.RestOn(post, 0.065f);
                        if (p.Com.y < k.toWorld.MultiplyPoint3x4(i == 0 ? cn : cp).y) { p.velocity *= 0.25f; p.spin *= 0.15f; }
                    }
                    if (keep != 0) Fall(p, t, c, shape, side);
                }
                if (p.cut != null) { p.cut.velocity = p.velocity; p.cut.enabled = true; }
                pieces.Add(p);
            }
            MoveChildren(tr, made, c, keep);
            Hide(t, old);

            // The blade is still inside both halves
            UpdateNewTracks(made, h);
            Trim(made);
            return made;
        }

        CutPiece NewPiece(Cuttable t, Transform tr, MeshRenderer from, SliceBuffers shape, Vector3 centroid)
        {
            var mesh = meshes.Count > 0 ? meshes.Pop() : new Mesh { name = "CutPiece" };
            MeshSlicer.Write(shape, mesh);
            var go = new GameObject(t.name.EndsWith(" piece") ? t.name : t.name + " piece") { layer = t.gameObject.layer };
            go.SetActive(false);
            go.transform.SetPositionAndRotation(tr.position, tr.rotation);
            go.transform.localScale = tr.lossyScale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.SetSharedMaterials(mats);
            r.shadowCastingMode = from.shadowCastingMode; r.receiveShadows = from.receiveShadows;
            r.lightProbeUsage = from.lightProbeUsage; r.reflectionProbeUsage = from.reflectionProbeUsage;
            if (from.HasPropertyBlock()) { from.GetPropertyBlock(block); r.SetPropertyBlock(block); }
            var p = new CutPiece { mesh = mesh };
            p.Init(go, shape, centroid);
            return p;
        }

        static Cuttable Inherit(Cuttable t, CutPiece p, Vector3 centroid)
        {
            var c = p.go.AddComponent<Cuttable>();
            c.enabled = false; // until it is complete
            c.kind = t.kind; c.matter = t.matter; c.insideMaterial = t.insideMaterial; c.juice = t.juice;
            c.baseValue = t.baseValue; c.minSpeed = t.minSpeed; c.maxCuts = t.maxCuts - 1;
            c.anchored = p.fixedBase; c.canCut = t.canCut; c.onCut = t.onCut;
            c.centerLocal = centroid;
            c.radius = Vector3.Scale(p.mesh.bounds.extents, p.go.transform.localScale).magnitude;
            return c;
        }

        /// The half that comes off a standing target: a tall trunk tips over its stump, the rest slides off the slope.
        static void Fall(CutPiece p, Cuttable t, in CutInfo c, SliceBuffers shape, int side)
        {
            Vector3 up = c.planeNormal.y < 0 ? -c.planeNormal : c.planeNormal;
            Vector3 downhill = new Vector3(up.x, 0, up.z), swing = new Vector3(c.swingDir.x, 0, c.swingDir.z);
            bool above = c.planeNormal.y * side > 0;
            p.velocity += downhill * 0.7f;
            float height = p.mesh.bounds.size.y * p.go.transform.localScale.y;
            if (!above || up.y < 0.5f || t.kind != TargetKind.Tree && height < 0.9f) return;

            Vector3 player = Services.Rig != null && Services.Rig.Head != null ? Services.Rig.Head.transform.position : Vector3.zero;
            Vector3 away = p.Com - player; away.y = 0;
            away = away.sqrMagnitude > 0.01f ? away.normalized : Vector3.forward;
            Vector3 dir = downhill * 1.5f + swing + away * 0.6f;
            // Never onto the player
            float toward = Vector3.Dot(dir, away);
            if (toward < 0.3f) dir += away * (0.3f - toward);
            if (dir.sqrMagnitude < 0.01f) dir = away;
            p.Topple(c.point, dir.normalized, 0.35f + Mathf.Min(c.speed * 0.03f, 0.35f));
        }

        void MoveChildren(Transform tr, GameObject[] made, in CutInfo c, int keep)
        {
            children.Clear();
            for (int i = 0; i < tr.childCount; i++) children.Add(tr.GetChild(i));
            foreach (var child in children)
            {
                // Where it is attached decides on anchored targets: a stand can reach far above its own foot
                Vector3 at = child.position;
                if (keep == 0 && child.TryGetComponent<Renderer>(out var r)) at = r.bounds.center;
                float d = Vector3.Dot(at - c.point, c.planeNormal);
                if (keep != 0 && (child.position - tr.position).sqrMagnitude < 1e-6f) d = keep;
                child.SetParent(made[d >= 0 ? 0 : 1].transform, true);
            }
            made[0].SetActive(true); made[1].SetActive(true);
        }

        void Hide(Cuttable t, CutPiece old)
        {
            t.gameObject.SetActive(false);
            if (old != null)
            {
                // Its mesh stays intact until the next cut, so listeners can still look at it
                pieces.Remove(old);
                meshes.Push(old.mesh);
                Kill(t.gameObject);
            }
            // Opponents clean up their own body parts
            else if (t.kind != TargetKind.Enemy) leftovers.Add(new Leftover { go = t.gameObject, time = Time.unscaledTime });
        }

        void UpdateNewTracks(GameObject[] made, Hand h)
        {
            foreach (var go in made)
            {
                if (!go.TryGetComponent<Cuttable>(out var c) || !c.enabled) continue;
                var k = spare.Count > 0 ? spare[spare.Count - 1] : new Track();
                if (spare.Count > 0) spare.RemoveAt(spare.Count - 1);
                k.Reset();
                k.cut = c; k.filter = go.GetComponent<MeshFilter>(); k.mesh = k.filter.sharedMesh; k.box = k.mesh.bounds;
                k.toWorld = k.prevToWorld = go.transform.localToWorldMatrix;
                k.toLocal = k.prevToLocal = k.toWorld.inverse;
                k.rotation = go.transform.rotation; k.prevCenter = c.Center; k.frame = frame;
                trackOf.Add(c, k); tracks.Add(k);
                LockFor(k, h);
            }
        }

        void Trim(GameObject[] keep)
        {
            for (int i = 0; pieces.Count > MaxPieces && i < pieces.Count;)
            {
                var p = pieces[i];
                if (p.fixedBase && p.cut != null || p.go == keep[0] || p.go == keep[1]) { i++; continue; }
                Drop(i);
            }
        }

        void Drop(int i)
        {
            var p = pieces[i];
            pieces.RemoveAt(i);
            if (p.go != null) Kill(p.go);
            meshes.Push(p.mesh);
        }

        void StepPieces()
        {
            for (int i = pieces.Count - 1; i >= 0; i--)
            {
                var p = pieces[i];
                // Whoever put the target up may clear its pieces away
                if (p.go == null || !p.go.activeSelf || !p.Step(p.unscaled ? Mathf.Min(Time.unscaledDeltaTime, 0.05f) : Time.deltaTime)) Drop(i);
            }
            for (int i = leftovers.Count - 1; i >= 0; i--)
            {
                var l = leftovers[i];
                if (l.go != null && !l.go.activeSelf && Time.unscaledTime - l.time < 3) continue;
                // Active again: its owner took it back into use
                if (l.go != null && !l.go.activeSelf) Kill(l.go);
                leftovers.RemoveAt(i);
            }
        }
    }
}
