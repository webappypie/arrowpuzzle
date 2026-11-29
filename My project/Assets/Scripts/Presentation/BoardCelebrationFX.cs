using System.Collections;
using UnityEngine;

namespace ArrowPuzzle.Presentation
{
    /// <summary>
    /// Minimalist confetti-dot & radial ripple burst on level completion.
    /// </summary>
    public sealed class BoardCelebrationFX : MonoBehaviour
    {
        public void PlayBurst(Vector3 center, Sprite dotSprite, Color[] palette, bool reducedMotion)
        {
            if (reducedMotion || dotSprite == null || palette == null || palette.Length == 0)
            {
                return;
            }

            StartCoroutine(BurstRoutine(center, dotSprite, palette));
        }

        private static IEnumerator BurstRoutine(Vector3 center, Sprite dotSprite, Color[] palette)
        {
            const int count = 18;
            var dots = new SpriteRenderer[count];
            var velocities = new Vector3[count];

            for (int i = 0; i < count; i++)
            {
                float angle = (i / (float)count) * Mathf.PI * 2f + Random.Range(-0.15f, 0.15f);
                float speed = Random.Range(2.4f, 4.6f);
                velocities[i] = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f) * speed;

                var go = new GameObject("CelebrateDot");
                go.transform.position = center;
                go.transform.localScale = Vector3.one * Random.Range(0.14f, 0.24f);

                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = dotSprite;
                sr.color = palette[i % palette.Length];
                sr.sortingOrder = 20;
                dots[i] = sr;
            }

            float elapsed = 0f;
            const float duration = 0.55f;
            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                float drag = 1f - Ease.OutQuad(t) * 0.7f;

                for (int i = 0; i < count; i++)
                {
                    if (dots[i] == null) continue;
                    dots[i].transform.position += velocities[i] * (Time.deltaTime * drag);
                    var c = dots[i].color;
                    c.a = 1f - Ease.InCubic(t);
                    dots[i].color = c;
                }
                yield return null;
            }

            for (int i = 0; i < count; i++)
            {
                if (dots[i] != null) Destroy(dots[i].gameObject);
            }
        }
    }
}
