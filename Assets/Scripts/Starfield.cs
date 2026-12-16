using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 3D background: ~140 small emissive stars at various depths behind the
/// gameplay plane (positive Z), drifting downward and wrapping, plus a
/// ringed planet. This is what sells "3D world, 2D gameplay".
/// </summary>
public class Starfield : MonoBehaviour
{
    private struct Star
    {
        public Transform T;
        public float Speed;
        public float MinY;
        public float MaxY;
    }

    private readonly List<Star> stars = new List<Star>();
    private Camera cam;

    private void Start()
    {
        cam = Camera.main;
        float halfHeight = cam != null ? cam.orthographicSize : 5f;
        float halfWidth = halfHeight * (cam != null ? cam.aspect : 1.6f);

        Color[] palette =
        {
            Color.white,
            new Color(0.7f, 0.9f, 1f),
            new Color(1f, 0.95f, 0.7f),
            new Color(1f, 0.75f, 0.9f),
            new Color(0.65f, 1f, 0.85f),
        };

        for (int i = 0; i < 150; i++)
        {
            float z = Random.Range(4f, 12f);
            float size = Random.Range(0.03f, 0.09f) * (1f + z * 0.06f);
            Color c = palette[Random.Range(0, palette.Length)];
            GameObject star = MaterialFactory.Part(
                Random.value < 0.5f ? PrimitiveType.Sphere : PrimitiveType.Cube,
                "Star" + i, transform,
                new Vector3(Random.Range(-halfWidth - 1f, halfWidth + 1f),
                            Random.Range(-halfHeight - 1f, halfHeight + 1f), z),
                Vector3.one * size, MaterialFactory.Emissive(c, Random.Range(0.8f, 2f)));
            stars.Add(new Star
            {
                T = star.transform,
                Speed = Random.Range(0.08f, 0.35f) * (12f - z) * 0.12f,
                MinY = -halfHeight - 1f,
                MaxY = halfHeight + 1f
            });
        }

        // Distant planet in the upper-right corner, behind the play plane.
        Transform planet = MaterialFactory.Child("Planet", transform);
        planet.position = new Vector3(halfWidth * 0.82f, halfHeight * 0.70f, 10.5f);
        MaterialFactory.Part(PrimitiveType.Sphere, "PlanetBody", planet, Vector3.zero,
            Vector3.one * 1.7f, MaterialFactory.Emissive(new Color(0.55f, 0.35f, 0.85f), 0.55f));
        MaterialFactory.Part(PrimitiveType.Sphere, "PlanetMark", planet, new Vector3(-0.30f, 0.25f, -0.72f),
            new Vector3(0.55f, 0.35f, 0.30f), MaterialFactory.Emissive(new Color(0.80f, 0.55f, 1f), 0.75f));
    }

    private void Update()
    {
        for (int i = 0; i < stars.Count; i++)
        {
            Star s = stars[i];
            Vector3 p = s.T.localPosition;
            p.y -= s.Speed * Time.deltaTime;
            if (p.y < s.MinY) p.y = s.MaxY;
            s.T.localPosition = p;
            stars[i] = s;
        }
    }
}
