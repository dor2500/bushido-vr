using UnityEngine;

namespace Bushido
{
    /// Lays out changed text after everything else in the frame has set it.
    [DefaultExecutionOrder(10000)]
    class HebrewTextDriver : MonoBehaviour
    {
        void LateUpdate() => HebrewText.Flush();
    }
}
