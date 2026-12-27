using UnityEngine;

namespace Bushido
{
    /// Spins a shuriken in its own plane while it is flying. Whoever throws it only has to set Cuttable.velocity.
    public class TargetSpin : MonoBehaviour
    {
        public float degreesPerSecond = 1080;
        Cuttable target;

        void Awake() => target = GetComponent<Cuttable>();

        void Update()
        {
            if (target.velocity.sqrMagnitude > 0.04f)
                transform.Rotate(0, 0, degreesPerSecond * Time.deltaTime, Space.Self);
        }
    }
}
