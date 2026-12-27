using System;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

namespace Bushido
{
    /// The one mover for everything thrown at the player. Uses scaled time and closed-form arcs, so slow motion
    /// and uneven frames never change where a target ends up. Missed targets go back to a pool.
    class TargetMover : MonoBehaviour
    {
        struct Flight
        {
            public Cuttable target;
            public TargetKind kind;
            public Vector3 from, speed, spinAxis;
            public Quaternion rotation;
            public float gravity, spin, time;
        }

        readonly List<Flight> flights = new List<Flight>(32);
        readonly Queue<Cuttable>[] pool = new Queue<Cuttable>[Enum.GetValues(typeof(TargetKind)).Length];

        public int InAir => flights.Count;

        Cuttable Rent(TargetKind kind)
        {
            var spares = pool[(int)kind];
            while (spares != null && spares.Count > 0)
            {
                var c = spares.Dequeue();
                if (c != null) { c.gameObject.SetActive(true); return c; }
            }
            return TargetFactory.Create(kind);
        }

        void Return(Cuttable c, TargetKind kind)
        {
            c.velocity = Vector3.zero;
            c.gameObject.SetActive(false);
            (pool[(int)kind] ??= new Queue<Cuttable>()).Enqueue(c);
        }

        /// Builds a target ahead of time so the first throw does not hitch.
        public void Prepare(TargetKind kind)
        {
            var c = TargetFactory.Create(kind);
            if (c != null) Return(c, kind);
        }

        /// Throws a target so that its centre is at `at` after `seconds`.
        public Cuttable Throw(TargetKind kind, Vector3 from, Vector3 at, float seconds)
        {
            var c = Rent(kind);
            if (c == null) return null;
            bool flat = kind == TargetKind.Shuriken;
            bool round = kind == TargetKind.Fruit;
            float g = flat ? Tuning.FlatGravity : Tuning.ThrowGravity;
            var f = new Flight
            {
                target = c,
                kind = kind,
                from = from,
                gravity = g,
                speed = (at - from + Vector3.up * (0.5f * g * seconds * seconds)) / seconds,
                rotation = round ? Random.rotationUniform : flat ? Quaternion.Euler(30, Random.Range(-25f, 25f), 0) : Quaternion.identity,
                spinAxis = round ? Random.onUnitSphere : new Vector3(0.25f, 0, 1).normalized,
                spin = flat ? 0 : round ? Random.Range(60f, 160f) : 35,
            };
            c.transform.rotation = f.rotation;
            c.transform.position += from - c.Center;
            c.velocity = f.speed;
            flights.Add(f);
            AudioDirector.Play("launch", from, 0.7f, Random.Range(0.92f, 1.08f));
            return c;
        }

        void OnEnable() => GameEvents.Cut += OnCut;
        void OnDisable() => GameEvents.Cut -= OnCut;

        void OnCut(CutInfo c)
        {
            // From here on the pieces belong to CutSystem
            for (int i = flights.Count - 1; i >= 0; i--)
                if (ReferenceEquals(flights[i].target, c.target)) { flights.RemoveAt(i); return; }
        }

        void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0) return;
            for (int i = flights.Count - 1; i >= 0; i--)
            {
                var f = flights[i];
                if (f.target == null || !f.target.gameObject.activeSelf) { flights.RemoveAt(i); continue; }
                f.time += dt;
                Vector3 pos = f.from + f.speed * f.time;
                pos.y -= 0.5f * f.gravity * f.time * f.time;
                var t = f.target.transform;
                // A shuriken spins itself (TargetSpin)
                if (f.spin != 0) t.rotation = Quaternion.AngleAxis(f.spin * f.time, f.spinAxis) * f.rotation;
                t.position += pos - f.target.Center;   // the centre flies the arc, wherever the origin is
                f.target.velocity = f.speed + Vector3.down * (f.gravity * f.time);
                flights[i] = f;

                if (pos.z > Tuning.MissZ && pos.y > -0.3f) continue;
                flights.RemoveAt(i);
                GameEvents.RaiseTargetMissed(f.target);
                if (f.target != null) Return(f.target, f.kind);
            }
        }

        /// Destroys everything in the air and everything pooled.
        public void Clear()
        {
            foreach (var f in flights) if (f.target != null) Destroy(f.target.gameObject);
            flights.Clear();
            foreach (var spares in pool)
            {
                if (spares == null) continue;
                foreach (var c in spares) if (c != null) Destroy(c.gameObject);
                spares.Clear();
            }
        }
    }
}
