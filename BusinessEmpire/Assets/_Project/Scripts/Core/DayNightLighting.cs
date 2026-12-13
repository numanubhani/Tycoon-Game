using UnityEngine;

namespace BusinessEmpire.Core
{
    /// <summary>
    /// Moves the sun with the game clock: low warm light in the morning and evening,
    /// bright at midday, dim blue after sunset. Store lights come later with the art pass.
    /// </summary>
    public class DayNightLighting : MonoBehaviour
    {
        [SerializeField] Light sun;
        [SerializeField] Gradient sunColor;
        [SerializeField] AnimationCurve sunIntensity = AnimationCurve.EaseInOut(0f, 0.15f, 1f, 1.2f);
        [SerializeField] float sunrise = 6f, sunset = 20.5f;

        GameClock clock;

        void Start()
        {
            clock = FindAnyObjectByType<GameClock>();
            if (sun == null) sun = FindAnyObjectByType<Light>();
            if (sunColor == null || sunColor.colorKeys.Length < 2)
            {
                sunColor = new Gradient();
                sunColor.SetKeys(
                    new[]
                    {
                        new GradientColorKey(new Color(1f, 0.62f, 0.4f), 0f),
                        new GradientColorKey(new Color(1f, 0.96f, 0.9f), 0.5f),
                        new GradientColorKey(new Color(1f, 0.55f, 0.35f), 1f)
                    },
                    new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) });
            }
        }

        void Update()
        {
            if (clock == null || sun == null) return;
            float hour = clock.MinuteOfDay / 60f;
            float t = Mathf.InverseLerp(sunrise, sunset, hour); // 0 sunrise .. 1 sunset
            bool daytime = hour >= sunrise && hour <= sunset;

            float elevation = daytime ? Mathf.Sin(t * Mathf.PI) * 65f + 5f : 5f;
            sun.transform.rotation = Quaternion.Euler(elevation, Mathf.Lerp(-80f, 80f, t), 0f);
            sun.color = daytime ? sunColor.Evaluate(t) : new Color(0.55f, 0.62f, 0.85f);
            sun.intensity = daytime ? sunIntensity.Evaluate(Mathf.Sin(t * Mathf.PI)) : 0.15f;
        }
    }
}
