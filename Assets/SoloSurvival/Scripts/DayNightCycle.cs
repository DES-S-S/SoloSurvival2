using UnityEngine;

namespace SoloSurvival
{
    // Day/night loop. Changes the light and tells the zombies how far they can see.
    public class DayNightCycle : MonoBehaviour
    {
        public static DayNightCycle I { get; private set; }
        public static bool IsNight => I == null || I.Night;

        public Light sun;
        public Light playerLight;

        [Header("Day look")]
        public Color dayLightColor = new Color(1f, 0.95f, 0.85f);
        public float dayLightIntensity = 1.2f;
        public Color dayAmbient = new Color(0.55f, 0.57f, 0.6f);

        [Header("Night look")]
        public Color nightLightColor = new Color(0.55f, 0.62f, 0.85f);
        public float nightLightIntensity = 0.9f;
        public Color nightAmbient = new Color(0.32f, 0.34f, 0.42f);
        public float playerLightNightIntensity = 12f;

        public bool Night { get; private set; }
        public float NightAmount { get; private set; } // 0 day .. 1 night, smooth

        float t; // time inside the full cycle

        void Awake() { I = this; }

        void Start()
        {
            var b = GameManager.Balance;
            bool night = b == null || (b.randomStartTime ? Random.value < 0.5f : b.startAtNight);
            t = night ? (b != null ? b.dayLength : 120f) : 0f;   // start at the beginning of the chosen phase
            Night = !night; // so the first Update logs the starting phase
        }

        void OnDestroy() { if (I == this) I = null; }

        void Update()
        {
            var b = GameManager.Balance;
            float day = b != null ? b.dayLength : 120f, night = b != null ? b.nightLength : 120f, tr = b != null ? b.transitionTime : 10f;
            t = (t + Time.deltaTime) % (day + night);

            bool nowNight = t >= day;
            if (nowNight != Night && GameManager.I != null) GameManager.I.Log(nowNight ? "ніч: зомбі бачать гірше" : "день: зомбі бачать далі");
            Night = nowNight;

            // smooth light: fade during the last 'tr' seconds of each phase
            float target;
            if (!Night) target = Mathf.Clamp01((t - (day - tr)) / tr);
            else target = 1f - Mathf.Clamp01((t - (day + night - tr)) / tr);
            NightAmount = target;

            if (sun != null)
            {
                sun.color = Color.Lerp(dayLightColor, nightLightColor, target);
                sun.intensity = Mathf.Lerp(dayLightIntensity, nightLightIntensity, target);
            }
            RenderSettings.ambientLight = Color.Lerp(dayAmbient, nightAmbient, target);
            if (playerLight != null) playerLight.intensity = playerLightNightIntensity * target;
        }

        public float SecondsToChange()
        {
            var b = GameManager.Balance;
            float day = b != null ? b.dayLength : 120f, night = b != null ? b.nightLength : 120f;
            return Night ? day + night - t : day - t;
        }
    }
}
