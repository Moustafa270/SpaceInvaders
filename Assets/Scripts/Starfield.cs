using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Always-scrolling 3D background. Three parallax layers behind the gameplay
/// plane (positive Z) stream downward at different speeds — far stars crawl,
/// near stars streak — to sell constant upward flight. Scroll speed scales
/// slightly with the wave (GameManager.ScrollSpeedFactor). The planet drifts
/// down at far-layer speed and wraps back in at the top.
/// </summary>
public class Starfield : MonoBehaviour
{
    private struct Star
    {
        public Transform T;
        public float BaseSpeed;
        public float MinY;
        public float MaxY;
    }

    private static readonly Color[] Palette =
    {
        Color.white,
        new Color(0.7f, 0.9f, 1f),
        new Color(1f, 0.95f, 0.7f),
        new Color(1f, 0.75f, 0.9f),
        new Color(0.65f, 1f, 0.85f),
    };

    private const float PlanetSpeed = 0.45f;

    private readonly List<Star> stars = new List<Star>();
    private Camera cam;
    private GameManager manager;
    private Transform planet;
    private float halfHeight = 5f;
    private float halfWidth = 8f;

    private void Start()
    {
        cam = Camera.main;
        manager = FindAnyObjectByType<GameManager>();
        halfHeight = cam != null ? cam.orthographicSize : 5f;
        halfWidth = halfHeight * (cam != null ? cam.aspect : 1.6f);

        // Far layer: tiny, dim, slow.
        AddStars(70, 10f, 12f, 0.45f, 0.65f, 0.03f, 0.06f, 1f, 0.5f, 1.0f);
        // Mid layer: small dots, moderate speed.
        AddStars(70, 6.5f, 9.5f, 1.1f, 1.7f, 0.05f, 0.09f, 1f, 0.9f, 1.5f);
        // Near layer: fast vertical streaks sell the forward flight.
        AddStars(45, 3f, 5.5f, 2.4f, 3.4f, 0.035f, 0.06f, 4f, 1.2f, 2.0f);

        // Distant planet in the upper-right, drifting with the far layer.
        planet = MaterialFactory.Child("Planet", transform);
        planet.localPosition = new Vector3(halfWidth * 0.82f, halfHeight * 0.70f, 10.5f);
        MaterialFactory.Part(PrimitiveType.Sphere, "PlanetBody", planet, Vector3.zero,
            Vector3.one * 1.7f, MaterialFactory.Emissive(new Color(0.55f, 0.35f, 0.85f), 0.55f));
        MaterialFactory.Part(PrimitiveType.Sphere, "PlanetMark", planet, new Vector3(-0.30f, 0.25f, -0.72f),
            new Vector3(0.55f, 0.35f, 0.30f), MaterialFactory.Emissive(new Color(0.80f, 0.55f, 1f), 0.75f));
    }

    private void AddStars(int count, float zMin, float zMax,
        float speedMin, float speedMax, float sizeMin, float sizeMax,
        float stretchY, float intensityMin, float intensityMax)
    {
        for (int i = 0; i < count; i++)
        {
            float size = Random.Range(sizeMin, sizeMax);
            Vector3 scale = stretchY > 1f
                ? new Vector3(size, size * stretchY, size)
                : Vector3.one * size;
            Color c = Palette[Random.Range(0, Palette.Length)];
            GameObject star = MaterialFactory.Part(
                Random.value < 0.5f ? PrimitiveType.Sphere : PrimitiveType.Cube,
                "Star" + stars.Count, transform,
                new Vector3(Random.Range(-halfWidth - 1f, halfWidth + 1f),
                            Random.Range(-halfHeight - 1f, halfHeight + 1f),
                            Random.Range(zMin, zMax)),
                scale, MaterialFactory.Emissive(c, Random.Range(intensityMin, intensityMax)));
            stars.Add(new Star
            {
                T = star.transform,
                BaseSpeed = Random.Range(speedMin, speedMax),
                MinY = -halfHeight - 1f,
                MaxY = halfHeight + 1f,
            });
        }
    }

    private void Update()
    {
        if (manager == null) manager = FindAnyObjectByType<GameManager>();
        float factor = manager != null ? manager.ScrollSpeedFactor : 1f;
        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        for (int i = 0; i < stars.Count; i++)
        {
            Star s = stars[i];
            Vector3 p = s.T.localPosition;
            p.y -= s.BaseSpeed * factor * dt;
            if (p.y < s.MinY)
            {
                p.y = s.MaxY;
                p.x = Random.Range(-halfWidth - 1f, halfWidth + 1f);
            }
            s.T.localPosition = p;
            stars[i] = s;
        }

        if (planet != null)
        {
            Vector3 p = planet.localPosition;
            p.y -= PlanetSpeed * factor * dt;
            if (p.y < -halfHeight - 2.2f)
            {
                p.y = halfHeight + 2.2f;
                float side = Random.value < 0.5f ? -1f : 1f;
                p.x = side * Random.Range(halfWidth * 0.45f, halfWidth * 0.85f);
            }
            planet.localPosition = p;
        }
    }
}
