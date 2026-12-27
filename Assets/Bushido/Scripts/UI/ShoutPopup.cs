using UnityEngine;

namespace Bushido
{
    /// One short word at a point in the world: a failed cut, a miss, a parry.
    class ShoutPopup : MonoBehaviour
    {
        const float Life = 0.95f;
        HebrewText text;
        float age, scale;
        Vector3 origin;

        public static ShoutPopup Create(Transform parent)
        {
            var go = new GameObject("Shout");
            go.transform.SetParent(parent, false);
            var p = go.AddComponent<ShoutPopup>();
            p.text = HebrewText.Make(go.transform, "", 0.055f, UIColors.Bone, TextAnchor.MiddleCenter, true, 96);
            go.SetActive(false);
            return p;
        }

        public void Show(string he, Color c, Vector3 pos, Quaternion rot, float distance)
        {
            age = 0;
            scale = distance;
            origin = pos;
            text.Text = he;
            text.Color = c;
            transform.SetPositionAndRotation(pos, rot);
            transform.localScale = Vector3.one * scale * 0.6f;
            gameObject.SetActive(true);
        }

        void Update()
        {
            age += UIDirector.Delta;
            if (age >= Life) { gameObject.SetActive(false); return; }
            transform.localScale = Vector3.one * scale * Mathf.Lerp(0.6f, 1, Ease.Out(age / 0.12f));
            transform.position = origin + Vector3.up * (0.06f * scale * Ease.Out(age / Life));
            text.Alpha = 1 - Ease.In((age - 0.6f) / (Life - 0.6f));
        }
    }
}
