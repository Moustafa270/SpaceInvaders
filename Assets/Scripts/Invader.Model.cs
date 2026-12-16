using System.Collections.Generic;
using UnityEngine;

/// <summary>Partial of Invader (model). See Invader.cs for the class overview;</summary>
/// <remarks>moved here verbatim during the readability split — no logic changes.</remarks>
public partial class Invader
{
    private void BuildShieldBubble()
    {
        if (shieldBubble != null || Archetype != EnemyArchetype.Shielded) return;
        Texture2D tex = FxTextures.Get("circle_01");
        if (tex == null) return;
        GameObject go = new GameObject("ShieldBubble");
        go.transform.SetParent(transform, false);
        go.transform.localPosition = new Vector3(0f, 0f, -0.35f);
        go.transform.localScale = Vector3.one * 0.5f;
        Sprite sprite = Sprite.Create(tex, new Rect(0f, 0f, tex.width, tex.height),
            new Vector2(0.5f, 0.5f), 128f);
        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.color = new Color(0.4f, 0.9f, 1f, 0.4f);
        sr.sortingOrder = 5;
        shieldBubble = go;
        go.SetActive(shieldUp);
    }

    /// <summary>Rolls the model about the screen axis on top of its baked pose (capital-ship crossing).</summary>
    public void RollModel(float zDeg)
    {
        if (model != null)
            model.localRotation = Quaternion.Euler(0f, 0f, zDeg) * modelBaseRotation;
    }

    /// <summary>Loads a prepared ship prefab by Resources path; false if unavailable (missing local-only pack assets).</summary>
    private bool TryBuildShipModel(string resourcesPath)
    {
        model = ShipModelBuilder.TryBuild(resourcesPath, transform, PrefabCache);
        return model != null;
    }

    public void SetAnimationFrame(bool second)
    {
        if (frameA != null) frameA.SetActive(!second);
        if (frameB != null) frameB.SetActive(second);
        if (model != null && frameA != null)
            model.localRotation = Quaternion.Euler(0f, second ? 14f : -14f, 0f);
    }

    private void BuildModel(Color color)
    {
        if (model != null) return;
        model = MaterialFactory.Child("Model", transform);
        Material body = MaterialFactory.Fresnel(color, emissionIntensity: 0.5f);
        Material dark = MaterialFactory.Plain(Color.Lerp(color, Color.black, 0.45f));
        Material eye = MaterialFactory.Emissive(Color.white, 2.2f);

        MaterialFactory.Part(PrimitiveType.Cube, "Body", model, new Vector3(0f, -0.02f, 0f),
            new Vector3(0.92f, 0.52f, 0.48f), body);
        if (TypeIndex == 0)
        {
            MaterialFactory.Part(PrimitiveType.Sphere, "Head", model, new Vector3(0f, 0.34f, 0f),
                new Vector3(0.58f, 0.48f, 0.46f), body);
            MaterialFactory.Part(PrimitiveType.Cylinder, "AntennaL", model, new Vector3(-0.18f, 0.62f, 0f),
                new Vector3(0.07f, 0.36f, 0.07f), dark, new Vector3(0f, 0f, 24f));
            MaterialFactory.Part(PrimitiveType.Cylinder, "AntennaR", model, new Vector3(0.18f, 0.62f, 0f),
                new Vector3(0.07f, 0.36f, 0.07f), dark, new Vector3(0f, 0f, -24f));
        }
        else if (TypeIndex == 1)
        {
            MaterialFactory.Part(PrimitiveType.Cube, "Head", model, new Vector3(0f, 0.32f, 0f),
                new Vector3(0.78f, 0.30f, 0.42f), body);
            MaterialFactory.Part(PrimitiveType.Sphere, "ClawL", model, new Vector3(-0.52f, 0.16f, -0.05f),
                Vector3.one * 0.26f, dark);
            MaterialFactory.Part(PrimitiveType.Sphere, "ClawR", model, new Vector3(0.52f, 0.16f, -0.05f),
                Vector3.one * 0.26f, dark);
        }
        else
        {
            MaterialFactory.Part(PrimitiveType.Sphere, "Head", model, new Vector3(0f, 0.30f, 0f),
                new Vector3(0.70f, 0.55f, 0.50f), body);
            for (int i = -1; i <= 1; i++)
            {
                MaterialFactory.Part(PrimitiveType.Cylinder, "Tentacle" + i, model,
                    new Vector3(i * 0.26f, -0.38f, 0f), new Vector3(0.10f, 0.34f, 0.10f), dark,
                    new Vector3(0f, 0f, i * 18f));
            }
        }

        MaterialFactory.Part(PrimitiveType.Sphere, "EyeL", model, new Vector3(-0.19f, 0.14f, -0.30f),
            Vector3.one * 0.13f, eye);
        MaterialFactory.Part(PrimitiveType.Sphere, "EyeR", model, new Vector3(0.19f, 0.14f, -0.30f),
            Vector3.one * 0.13f, eye);

        frameA = new GameObject("FrameA");
        frameA.transform.SetParent(model, false);
        frameB = new GameObject("FrameB");
        frameB.transform.SetParent(model, false);
        for (int i = -1; i <= 1; i++)
        {
            MaterialFactory.Part(PrimitiveType.Cube, "LegA" + i, frameA.transform,
                new Vector3(i * 0.30f, -0.36f, 0f), new Vector3(0.13f, 0.34f, 0.30f), dark,
                new Vector3(0f, 0f, i * 16f));
            MaterialFactory.Part(PrimitiveType.Cube, "LegB" + i, frameB.transform,
                new Vector3(i * 0.30f + 0.14f, -0.30f, 0f), new Vector3(0.13f, 0.34f, 0.30f), dark,
                new Vector3(0f, 0f, -16f));
        }
        frameB.SetActive(false);
        model.localScale = Vector3.one * (TypeIndex == 4 ? 3.2f : (TypeIndex == 3 ? 1.7f : 0.92f));
    }
}
