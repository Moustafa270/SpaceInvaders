using UnityEngine;

/// <summary>Partial of PlayerController (ship). See PlayerController.cs for the class overview;</summary>
/// <remarks>moved here verbatim during the readability split — no logic changes.</remarks>
public partial class PlayerController
{
    /// <summary>Loads the prepared Sparrow hero ship; false if unavailable (missing local-only pack).</summary>
    private bool TryBuildShipModel()
    {
        model = ShipModelBuilder.TryBuild(ShipCatalog.Load(ShipCatalog.Sparrow), transform);
        return model != null;
    }

    private void BuildModel()
    {
        if (model != null) return;
        if (TryBuildShipModel())
        {
            modelBaseRotation = model.localRotation;
            modelBaseScale = model.localScale;
            modelBaseLocalPosition = model.localPosition;
            return;
        }
        model = MaterialFactory.Child("Model", transform);
        Material hull = MaterialFactory.Fresnel(new Color(0.25f, 0.80f, 0.92f), emissionIntensity: 0.55f);
        Material darkMetal = MaterialFactory.Plain(new Color(0.16f, 0.22f, 0.30f));
        Material glow = MaterialFactory.Emissive(new Color(0.75f, 1f, 1f), 2.4f);

        MaterialFactory.Part(PrimitiveType.Cube, "Hull", model, Vector3.zero,
            new Vector3(0.95f, 0.30f, 0.55f), hull);
        MaterialFactory.Part(PrimitiveType.Sphere, "Nose", model, new Vector3(0f, 0.10f, -0.05f),
            new Vector3(0.55f, 0.34f, 0.50f), hull);
        MaterialFactory.Part(PrimitiveType.Cube, "WingL", model, new Vector3(-0.68f, -0.06f, 0.02f),
            new Vector3(0.58f, 0.12f, 0.42f), darkMetal, new Vector3(0f, 0f, -16f));
        MaterialFactory.Part(PrimitiveType.Cube, "WingR", model, new Vector3(0.68f, -0.06f, 0.02f),
            new Vector3(0.58f, 0.12f, 0.42f), darkMetal, new Vector3(0f, 0f, 16f));
        MaterialFactory.Part(PrimitiveType.Sphere, "TipL", model, new Vector3(-0.94f, 0.02f, -0.10f),
            Vector3.one * 0.11f, MaterialFactory.Emissive(Color.red, 2.5f));
        MaterialFactory.Part(PrimitiveType.Sphere, "TipR", model, new Vector3(0.94f, 0.02f, -0.10f),
            Vector3.one * 0.11f, MaterialFactory.Emissive(Color.green, 2.5f));
        MaterialFactory.Part(PrimitiveType.Sphere, "Cockpit", model, new Vector3(0f, 0.24f, -0.06f),
            new Vector3(0.44f, 0.30f, 0.44f), glow);
        MaterialFactory.Part(PrimitiveType.Cylinder, "Cannon", model, new Vector3(0f, 0.34f, -0.10f),
            new Vector3(0.10f, 0.55f, 0.10f), darkMetal);
        MaterialFactory.Part(PrimitiveType.Sphere, "Muzzle", model, new Vector3(0f, 0.62f, -0.10f),
            Vector3.one * 0.13f, glow);

        flame = MaterialFactory.ConePart("ThrusterFlame", model,
            new Vector3(0f, -0.34f, 0f), new Vector3(0.30f, 0.45f, 0.30f),
            MaterialFactory.Emissive(new Color(1f, 0.55f, 0.15f), 2.8f), new Vector3(0f, 0f, 180f)).transform;
        model.localScale = Vector3.one * 0.94f;
        modelBaseRotation = model.localRotation;
        modelBaseScale = model.localScale;
        modelBaseLocalPosition = model.localPosition;
    }
}
