using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Always-scrolling 3D background. Three parallax layers behind the gameplay
/// plane (positive Z) stream downward at different speeds — far stars crawl,
/// near stars streak — to sell constant upward flight. Scroll speed scales
/// slightly with the wave (GameManager.ScrollSpeedFactor). Kenney planet
/// sprites (Assets/Resources/Planets, CC0) drift down at far-layer speeds on
/// their own depth planes and re-enter at the top with a random new texture.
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

    private struct PlanetEntry
    {
        public SpriteRenderer Renderer;
        public float Speed;
        public float Radius;
    }

    private const float SpritePixelsPerUnit = 100f;

    private readonly List<Star> stars = new List<Star>();
    private readonly List<PlanetEntry> planets = new List<PlanetEntry>();
    private Sprite[] planetSprites;
    private int lastSpriteIndex = -1;
    private Camera cam;
    private GameManager manager;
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

        CreatePlanets();
    }

    private void CreatePlanets()
    {
        Texture2D[] textures = Resources.LoadAll<Texture2D>("Planets");
        if (textures == null || textures.Length == 0) return;
        System.Array.Sort(textures, (a, b) => string.Compare(a.name, b.name));

        planetSprites = new Sprite[textures.Length];
        for (int i = 0; i < textures.Length; i++)
        {
            Texture2D tex = textures[i];
            planetSprites[i] = Sprite.Create(tex,
                new Rect(0f, 0f, tex.width, tex.height),
                new Vector2(0.5f, 0.5f), SpritePixelsPerUnit);
        }

        // Hero planet (upper-right, like the old primitive), a nearer smaller
        // one, and a tiny distant one — each on its own depth plane.
        AddPlanetSprite(10.5f, 3.2f, 0.45f, halfWidth * 0.82f, halfHeight * 0.70f);
        AddPlanetSprite(9.0f, 1.9f, 0.65f, -halfWidth * 0.62f, halfHeight * 0.30f);
        AddPlanetSprite(11.5f, 1.2f, 0.35f, halfWidth * 0.20f, -halfHeight * 0.15f);
    }

    private void AddPlanetSprite(float z, float diameter, float speed, float x, float y)
    {
        int index = PickSpriteIndex();
        Sprite sprite = planetSprites[index];
        GameObject go = new GameObject("Planet_" + index);
        go.transform.SetParent(transform, false);
        go.transform.localPosition = new Vector3(x, y, z);

        SpriteRenderer rend = go.AddComponent<SpriteRenderer>();
        rend.sprite = sprite;
        rend.color = new Color(0.82f, 0.82f, 0.88f, 1f);

        float spriteWorldWidth = sprite.rect.width / SpritePixelsPerUnit;
        go.transform.localScale = Vector3.one * (diameter / spriteWorldWidth);

        planets.Add(new PlanetEntry
        {
            Renderer = rend,
            Speed = speed,
            Radius = diameter * 0.5f,
        });
    }

    private int PickSpriteIndex()
    {
        if (planetSprites == null || planetSprites.Length == 0) return -1;
        if (planetSprites.Length == 1) return 0;
        int index;
        do
        {
            index = Random.Range(0, planetSprites.Length);
        } while (index == lastSpriteIndex);
        lastSpriteIndex = index;
        return index;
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

        for (int i = 0; i < planets.Count; i++)
        {
            PlanetEntry entry = planets[i];
            Vector3 p = entry.Renderer.transform.localPosition;
            p.y -= entry.Speed * factor * dt;
            if (p.y < -halfHeight - entry.Radius - 0.2f)
            {
                p.y = halfHeight + entry.Radius + 0.2f;
                float side = Random.value < 0.5f ? -1f : 1f;
                p.x = side * Random.Range(halfWidth * 0.45f, halfWidth * 0.85f);
                int index = PickSpriteIndex();
                if (index >= 0) entry.Renderer.sprite = planetSprites[index];
            }
            entry.Renderer.transform.localPosition = p;
            planets[i] = entry;
        }
    }
}
