using UnityEngine;

namespace Bushido
{
    /// The film's title: ink frame, red sun, brush letters. The first showing plays the whole card at eye level,
    /// then the frame opens and the title rises above the menu.
    class TitleCard : MonoBehaviour
    {
        const float Hold = 3.1f, Opened = 4f, HalfFrame = 0.4f;

        Transform frame, sun, stroke;
        HebrewText title, subtitle;
        float t, eye, appear;
        bool played;

        public static TitleCard Create(Transform parent)
        {
            var go = new GameObject("Title");
            go.transform.SetParent(parent, false);
            var c = go.AddComponent<TitleCard>();
            c.Build();
            go.SetActive(false);
            return c;
        }

        void Build()
        {
            var bar = UIShapes.Rect(-1.5f, -0.06f, 1.5f, 0.06f);
            UIShapes.Add(transform, bar, UIColors.Ink, new Vector3(0, HalfFrame, 0.03f));
            UIShapes.Add(transform, bar, UIColors.Ink, new Vector3(0, -HalfFrame, 0.03f));
            frame = UIShapes.Add(transform, UIShapes.Rect(-1.5f, -HalfFrame, 1.5f, HalfFrame), UIColors.Ink, new Vector3(0, 0, 0.06f));
            sun = UIShapes.Add(transform, UIShapes.Blot(0.27f, 0.02f, 0, 3), UIColors.Vermilion, new Vector3(0, 0.07f, 0.045f));
            stroke = UIShapes.Add(transform, UIShapes.Stroke(1.5f, 0.022f, 5), UIColors.Gold, new Vector3(0, -0.175f, 0.02f));
            title = HebrewText.CreateDisplay(transform, "דרך הלהב", 0.4f, UIColors.Bone);
            title.transform.localPosition = new Vector3(0, 0.03f, 0);
            subtitle = HebrewText.Create(transform, "הלהב אינו משקר", 0.095f, UIColors.Bone);
            subtitle.transform.localPosition = new Vector3(0, -0.265f, 0);
        }

        public void Show(float eyeHeight)
        {
            eye = eyeHeight;
            t = played ? Opened : 0;
            played = true;
            appear = 0;
            gameObject.SetActive(true);
            Animate();
        }

        public void Hide() => gameObject.SetActive(false);

        void Update()
        {
            t += UIDirector.Delta;
            appear += UIDirector.Delta;
            Animate();
        }

        void Animate()
        {
            float open = Ease.InOut((t - Hold) / (Opened - Hold));
            UIDirector.Place(transform, new Vector3(0, eye + Mathf.Lerp(0.08f, UIDirector.Flat ? 0.73f : 0.86f, open), 3), eye);
            float size = UIDirector.Flat ? Mathf.Lerp(1, 0.6f, open) : 1;
            transform.localScale = new Vector3(size, size * Mathf.Max(0.001f, Ease.Out(appear / 0.35f)), size);
            frame.localScale = new Vector3(1, Mathf.Max(0.001f, 1 - open), 1);
            if (frame.gameObject.activeSelf != open < 1) frame.gameObject.SetActive(open < 1);

            sun.localScale = Vector3.one * Mathf.Max(0.001f, Ease.Out((t - 0.4f) / 0.6f));
            float write = Ease.Out((t - 1f) / 0.5f);
            title.Alpha = write;
            title.transform.localScale = Vector3.one * Mathf.Lerp(1.25f, 1, write);
            stroke.localScale = new Vector3(Mathf.Max(0.001f, Ease.Out((t - 1.5f) / 0.35f)), 1, 1);
            subtitle.Alpha = Ease.InOut((t - 1.8f) / 0.5f);
        }
    }
}
