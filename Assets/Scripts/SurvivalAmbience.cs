using System.Collections.Generic;
using UnityEngine;

/// <summary>Local wind, rain, distant city sounds and grounded player footsteps.</summary>
public sealed class SurvivalAmbience : MonoBehaviour
{
    [Header("Volume")]
    [SerializeField, Range(0f, 1f)] private float windVolume = 0.32f;
    [SerializeField, Range(0f, 1f)] private float rainVolume = 0.42f;
    [SerializeField, Range(0f, 1f)] private float cityVolume = 0.24f;
    [SerializeField, Range(0f, 1f)] private float footstepVolume = 0.5f;
    [Header("Optional replacement clips")]
    [SerializeField] private AudioClip windClip, rainClip, cityClip, creakClip;
    [SerializeField] private AudioClip[] footsteps;

    private AudioSource wind, rain, city, step, distant;
    private SurvivalPlayerController player;
    private CharacterController controller;
    private readonly List<Bounds> cityBounds = new List<Bounds>();
    private float rainLevel = 0.25f, rainTarget = 0.25f;
    private float weatherTimer, creakTimer, roofTimer, shelter, distanceWalked;
    private bool covered;
    private int lastStep = -1;

    private void Start()
    {
        player = GetComponent<SurvivalPlayerController>();
        controller = GetComponent<CharacterController>();
        windClip = windClip != null ? windClip : Resources.Load<AudioClip>("Ambience/Wind");
        rainClip = rainClip != null ? rainClip : Resources.Load<AudioClip>("Ambience/Rain");
        cityClip = cityClip != null ? cityClip : Resources.Load<AudioClip>("Ambience/DistantCity");
        creakClip = creakClip != null ? creakClip : Resources.Load<AudioClip>("Ambience/MetalCreak");
        if (footsteps == null || footsteps.Length == 0)
        {
            footsteps = new AudioClip[4];
            for (int i = 0; i < footsteps.Length; i++)
                footsteps[i] = Resources.Load<AudioClip>("Ambience/Footstep" + i);
        }
        wind = CreateSource("Wind ambience", windClip, true, 0f);
        rain = CreateSource("Rain ambience", rainClip, true, 0f);
        city = CreateSource("City ambience", cityClip, true, 0f);
        step = CreateSource("Footsteps", null, false, 0.75f);
        distant = CreateSource("Distant sounds", null, false, 1f);
        distant.transform.SetParent(null, true);
        UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(distant.gameObject, gameObject.scene);
        step.minDistance = 2f; step.maxDistance = 16f;
        distant.minDistance = 8f; distant.maxDistance = 65f;
        foreach (string name in new[] { "Town Ground", "Outer District Ground", "East Square Ground", "West Square Ground", "Rear Square Ground" })
        {
            var obj = GameObject.Find(name);
            if (obj != null && obj.TryGetComponent<Collider>(out var ground)) cityBounds.Add(ground.bounds);
        }
        weatherTimer = Random.Range(45f, 90f);
        creakTimer = Random.Range(12f, 30f);
    }

    private AudioSource CreateSource(string name, AudioClip clip, bool loop, float spatial)
    {
        var obj = new GameObject(name);
        obj.transform.SetParent(transform, false);
        var source = obj.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.loop = loop;
        source.spatialBlend = spatial;
        source.volume = 0f;
        source.clip = clip;
        if (loop && clip != null) source.Play();
        return source;
    }

    private void Update()
    {
        if (player == null) return;
        float dt = Time.deltaTime;
        if (dt <= 0f) return;
        weatherTimer -= dt;
        if (weatherTimer <= 0f)
        {
            rainTarget = rainTarget > 0.4f ? 0f : Random.Range(0.55f, 1f);
            weatherTimer = rainTarget > 0f ? Random.Range(90f, 180f) : Random.Range(90f, 240f);
        }
        rainLevel = Mathf.MoveTowards(rainLevel, rainTarget, dt / 16f);
        roofTimer -= dt;
        if (roofTimer <= 0f)
        {
            roofTimer = 0.8f;
            covered = false;
            foreach (RaycastHit hit in Physics.RaycastAll(transform.position + Vector3.up * 1.8f,
                         Vector3.up, 25f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                if (hit.transform.IsChildOf(transform) || hit.collider.GetComponentInParent<CharacterController>() != null) continue;
                covered = true;
                break;
            }
        }
        shelter = Mathf.MoveTowards(shelter, covered ? 1f : 0f, dt * 0.8f);
        float cityDistance = float.PositiveInfinity;
        Vector3 p = transform.position;
        foreach (Bounds b in cityBounds)
        {
            float dx = Mathf.Max(b.min.x - p.x, 0f, p.x - b.max.x);
            float dz = Mathf.Max(b.min.z - p.z, 0f, p.z - b.max.z);
            cityDistance = Mathf.Min(cityDistance, Mathf.Sqrt(dx * dx + dz * dz));
        }
        float urban = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(10f, 100f, cityDistance));
        float gust = Mathf.Lerp(0.65f, 1f, Mathf.PerlinNoise(Time.time * 0.065f, 2.7f));
        wind.volume = windVolume * gust * Mathf.Lerp(1f, 0.32f, shelter);
        rain.volume = rainVolume * rainLevel * Mathf.Lerp(1f, 0.28f, shelter);
        city.volume = cityVolume * urban;
        creakTimer -= dt;
        if (creakTimer <= 0f)
        {
            creakTimer = Random.Range(18f, 45f);
            if (urban > 0.25f && creakClip != null && !distant.isPlaying)
            {
                Vector2 circle = Random.insideUnitCircle.normalized * Random.Range(18f, 38f);
                distant.transform.position = p + new Vector3(circle.x, Random.Range(1f, 6f), circle.y);
                distant.pitch = Random.Range(0.8f, 1.05f);
                distant.volume = cityVolume * urban * 0.8f;
                distant.clip = creakClip;
                distant.Play();
            }
        }
        UpdateSteps(dt);
    }

    private void OnDestroy()
    {
        if (distant != null) Destroy(distant.gameObject);
    }

    private void UpdateSteps(float dt)
    {
        if (controller == null || !controller.enabled || !controller.isGrounded || player.IsDead ||
            player.IsDrivingVehicle || player.IsRidingBicycle || player.IsRidingMotorcycle)
        {
            distanceWalked = 0f;
            return;
        }
        Vector3 velocity = controller.velocity;
        velocity.y = 0f;
        float speed = velocity.magnitude;
        if (speed < 0.55f || speed > 15f) { distanceWalked = 0f; return; }
        distanceWalked += speed * dt;
        float spacing = player.IsSprinting ? 1.75f : 1.55f;
        if (distanceWalked < spacing) return;
        distanceWalked %= spacing;
        if (footsteps == null || footsteps.Length == 0) return;
        int index = Random.Range(0, footsteps.Length);
        if (footsteps.Length > 1 && index == lastStep) index = (index + 1) % footsteps.Length;
        lastStep = index;
        if (footsteps[index] == null) return;
        step.pitch = Random.Range(0.9f, 1.1f);
        step.volume = footstepVolume;
        step.PlayOneShot(footsteps[index]);
    }
}
