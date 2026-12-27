using UnityEngine;

namespace Bushido
{
    /// A line of text over a brush stroke that is painted in from the right.
    class Banner
    {
        readonly Transform root, stroke, words;
        readonly HebrewText text;
        readonly float height;
        float t, life, strokeWidth;

        public bool Visible => root.gameObject.activeSelf;

        public Banner(Transform parent, float height, bool display, Color c, int seed)
        {
            this.height = height;
            root = new GameObject("Banner").transform;
            root.SetParent(parent, false);
            stroke = UIShapes.Add(root, UIShapes.Stroke(1, 1, seed), UIColors.Ink, new Vector3(0, 0, 0.02f));
            text = display ? HebrewText.CreateDisplay(root, "", height, c) : HebrewText.Create(root, "", height, c);
            text.MaxWidth = 1.7f;
            words = text.transform;
            root.gameObject.SetActive(false);
        }

        public void SetColor(Color c) { c.a = text.Alpha; text.Color = c; }

        public void Show(string he, float seconds, Vector3 pos, float eye)
        {
            if (string.IsNullOrEmpty(he)) { Hide(); return; }
            // Repeating the line that is already up only extends it
            bool same = Visible && t < life && text.Text == he;
            life = seconds > 0 ? Mathf.Max(seconds, 0.6f) : float.PositiveInfinity;
            if (same) { t = Mathf.Min(t, 0.4f); return; }
            t = 0;
            UIDirector.Place(root, pos, eye);
            root.gameObject.SetActive(true);
            text.Text = he;
            text.Refresh();
            strokeWidth = text.Size.x * 1.25f + height * 1.5f;
            Tick(0);
        }

        public void Hide() { if (Visible && t < life) life = t; }

        public void Tick(float dt)
        {
            if (!Visible) return;
            t += dt;
            float leave = (t - life) / 0.22f;
            if (leave >= 1) { root.gameObject.SetActive(false); return; }
            float paint = Mathf.Max(0.001f, Ease.Out(t / 0.28f));
            float shut = Mathf.Max(0.001f, 1 - Ease.In(leave));
            stroke.localScale = new Vector3(strokeWidth * paint, (text.Size.y + height * 0.5f) * shut, 1);
            stroke.localPosition = new Vector3(strokeWidth * (1 - paint) * 0.5f, 0, 0.02f);
            text.Alpha = Mathf.Min(Ease.Out((t - 0.1f) / 0.2f), shut);
            words.localScale = Vector3.one * Mathf.Lerp(1.12f, 1, Ease.Out(t / 0.3f));
        }
    }
}
