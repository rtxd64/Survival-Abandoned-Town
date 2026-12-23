using UnityEngine;
using UnityEngine.Rendering;

/// <summary>Controls the scene's sun, moon, fog and sky using a 24-hour clock.</summary>
public sealed class DayNightCycle : MonoBehaviour
{
    [SerializeField, Min(1f)] private float minutesPerDay = 24f;
    [SerializeField, Range(0f, 24f)] private float startingHour = 8f;
    [SerializeField] private bool showClock = true;

    private float hour;
    private Light sun, moon;
    private GameObject moonObject, sunObject;
    private Material sky;
    private Camera view;
    private bool initialized;
    private Quaternion oldSunRotation;
    private Color oldSunColor;
    private float oldSunIntensity;
    private Material oldSky;
    private Color oldFog, oldSkyAmbient, oldEquator, oldGround;
    private float oldAmbientIntensity;
    private AmbientMode oldAmbientMode;
    private bool oldFogEnabled;
    private CameraClearFlags oldClear;
    private Color oldBackground;
    private GUIStyle clockStyle;

    public float Hour => hour;

    private void Awake() => hour = Mathf.Repeat(startingHour, 24f);

    private void Start()
    {
        foreach (Light light in FindObjectsByType<Light>(FindObjectsSortMode.None))
        {
            if (light.gameObject.scene != gameObject.scene || light.type != LightType.Directional) continue;
            if (sun == null || light.gameObject.name == "Directional Light") sun = light;
        }
        if (sun == null)
        {
            sunObject = new GameObject("Daylight");
            sun = sunObject.AddComponent<Light>();
            sun.type = LightType.Directional;
        }
        oldSunRotation = sun.transform.rotation;
        oldSunColor = sun.color;
        oldSunIntensity = sun.intensity;
        oldSky = RenderSettings.skybox;
        oldFog = RenderSettings.fogColor;
        oldFogEnabled = RenderSettings.fog;
        oldAmbientMode = RenderSettings.ambientMode;
        oldSkyAmbient = RenderSettings.ambientSkyColor;
        oldEquator = RenderSettings.ambientEquatorColor;
        oldGround = RenderSettings.ambientGroundColor;
        oldAmbientIntensity = RenderSettings.ambientIntensity;
        var player = GetComponent<SurvivalPlayerController>();
        view = player != null ? player.PlayerCamera : Camera.main;
        if (view != null)
        {
            oldClear = view.clearFlags;
            oldBackground = view.backgroundColor;
        }
        Shader shader = Resources.Load<Shader>("AtmosphereSky");
        if (shader != null && shader.isSupported)
        {
            sky = new Material(shader) { hideFlags = HideFlags.DontSave };
            RenderSettings.skybox = sky;
            if (view != null) view.clearFlags = CameraClearFlags.Skybox;
        }
        else
        {
            // Keep the scene visible if the sky shader is unavailable on this device.
            RenderSettings.skybox = null;
            if (view != null) view.clearFlags = CameraClearFlags.SolidColor;
            Debug.LogWarning("Atmosphere sky unavailable; using a solid background.");
        }
        moonObject = new GameObject("Moonlight");
        moonObject.transform.SetParent(transform, false);
        moon = moonObject.AddComponent<Light>();
        moon.type = LightType.Directional;
        moon.color = new Color(0.55f, 0.69f, 1f);
        moon.shadows = LightShadows.None;
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientIntensity = 1f;
        RenderSettings.fog = true;
        initialized = true;
        Apply();
    }

    public void SetHour(float value)
    {
        if (float.IsNaN(value) || float.IsInfinity(value)) return;
        hour = Mathf.Repeat(value, 24f);
        if (initialized) Apply();
    }

    private void Update()
    {
        if (!initialized) return;
        hour = Mathf.Repeat(hour + Time.deltaTime * 24f / (Mathf.Max(1f, minutesPerDay) * 60f), 24f);
        Apply();
    }

    private static Color Blend(Color night, Color day, Color dusk, float daylight, float twilight)
    {
        return Color.Lerp(Color.Lerp(night, day, daylight), dusk, twilight * 0.75f);
    }

    private void Apply()
    {
        float angle = (hour - 6f) * Mathf.PI / 12f;
        float elevation = Mathf.Sin(angle);
        Vector3 direction = new Vector3(Mathf.Cos(angle), elevation, 0.30f).normalized;
        float daylight = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-0.22f, 0.20f, elevation));
        float twilight = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, 0.42f, Mathf.Abs(elevation)));
        Color sunColor = Color.Lerp(new Color(1f, 0.52f, 0.25f), new Color(1f, 0.94f, 0.82f), 1f - twilight);
        sun.transform.rotation = Quaternion.LookRotation(-direction);
        sun.color = sunColor;
        sun.intensity = 1.1f * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-0.04f, 0.24f, elevation));
        moon.transform.rotation = Quaternion.LookRotation(direction);
        moon.intensity = 0.23f * (1f - daylight);
        Color top = Blend(new Color(0.018f, 0.025f, 0.075f), new Color(0.20f, 0.43f, 0.70f),
            new Color(0.30f, 0.24f, 0.42f), daylight, twilight);
        Color horizon = Blend(new Color(0.055f, 0.075f, 0.14f), new Color(0.60f, 0.73f, 0.79f),
            new Color(0.88f, 0.46f, 0.25f), daylight, twilight);
        RenderSettings.fogColor = Color.Lerp(horizon, new Color(0.12f, 0.17f, 0.21f), 0.22f);
        RenderSettings.ambientSkyColor = Blend(new Color(0.14f, 0.18f, 0.28f), new Color(0.52f, 0.59f, 0.65f),
            new Color(0.48f, 0.30f, 0.23f), daylight, twilight);
        RenderSettings.ambientEquatorColor = Blend(new Color(0.085f, 0.11f, 0.18f), new Color(0.32f, 0.36f, 0.38f),
            new Color(0.36f, 0.23f, 0.19f), daylight, twilight);
        RenderSettings.ambientGroundColor = Color.Lerp(new Color(0.055f, 0.065f, 0.10f),
            new Color(0.15f, 0.14f, 0.12f), daylight);
        if (sky != null)
        {
            sky.SetColor("_TopColor", top);
            sky.SetColor("_HorizonColor", horizon);
            sky.SetColor("_BottomColor", RenderSettings.ambientGroundColor);
            sky.SetVector("_SunDirection", new Vector4(direction.x, direction.y, direction.z, 0f));
            sky.SetColor("_SunColor", sunColor);
            sky.SetFloat("_Day", daylight);
        }
        else if (view != null) view.backgroundColor = horizon;
    }

    private void OnGUI()
    {
        if (!showClock || !initialized) return;
        if (clockStyle == null)
        {
            clockStyle = new GUIStyle(GUI.skin.box) { fontSize = 13, alignment = TextAnchor.MiddleCenter };
            clockStyle.normal.textColor = Color.white;
        }
        int h = Mathf.FloorToInt(hour);
        int m = Mathf.FloorToInt((hour - h) * 60f);
        string period = h >= 6 && h < 18 ? "DAY" : "NIGHT";
        GUI.Box(new Rect(Screen.width * 0.5f - 65f, 12f, 130f, 28f),
            h.ToString("00") + ":" + m.ToString("00") + "  |  " + period, clockStyle);
    }

    private void OnDestroy()
    {
        if (!initialized) return;
        RenderSettings.skybox = oldSky;
        RenderSettings.fogColor = oldFog;
        RenderSettings.fog = oldFogEnabled;
        RenderSettings.ambientMode = oldAmbientMode;
        RenderSettings.ambientSkyColor = oldSkyAmbient;
        RenderSettings.ambientEquatorColor = oldEquator;
        RenderSettings.ambientGroundColor = oldGround;
        RenderSettings.ambientIntensity = oldAmbientIntensity;
        if (sun != null)
        {
            sun.transform.rotation = oldSunRotation;
            sun.color = oldSunColor;
            sun.intensity = oldSunIntensity;
        }
        if (view != null)
        {
            view.clearFlags = oldClear;
            view.backgroundColor = oldBackground;
        }
        if (sky != null) Destroy(sky);
        if (moonObject != null) Destroy(moonObject);
        if (sunObject != null) Destroy(sunObject);
    }
}
