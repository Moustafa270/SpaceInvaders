using UnityEngine;

/// <summary>A single invader. Visual model is primitive-built under a swappable "Model" child.</summary>
public class Invader : MonoBehaviour
{
    public int Points;
    public int Column;
    public int Row; // 0 = top row
    public int TypeIndex;
    public bool IsAlive = true;
    public Color DisplayColor = Color.green;
    public readonly Vector2 HalfExtents = new Vector2(0.52f, 0.38f);

    private Transform model;
    private GameObject frameA;
    private GameObject frameB;

    public void Initialize(int column, int row, int typeIndex, int points, Color color)
    {
        Column = column;
        Row = row;
        TypeIndex = typeIndex;
        Points = points;
        DisplayColor = color;
        IsAlive = true;
        BuildModel(color);
    }

    public void SetAnimationFrame(bool secondFrame)
    {
        if (frameA != null) frameA.SetActive(!secondFrame);
        if (frameB != null) frameB.SetActive(secondFrame);
        if (model != null)
            model.localRotation = Quaternion.Euler(0f, secondFrame ? 14f : -14f, 0f);
    }

    private void BuildModel(Color color)
    {
        if (model != null) return;
        model = MaterialFactory.Child("Model", transform);
        Material body = MaterialFactory.Emissive(color, 0.8f);
        Material dark = MaterialFactory.Plain(Color.Lerp(color, Color.black, 0.45f));
        Material eye = MaterialFactory.Emissive(Color.white, 2.2f);

        // Body + head vary per invader type (0=squid, 1=crab, 2=octopus)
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

        // Glowing eyes on the camera-facing side (-Z)
        MaterialFactory.Part(PrimitiveType.Sphere, "EyeL", model, new Vector3(-0.19f, 0.14f, -0.30f),
            Vector3.one * 0.13f, eye);
        MaterialFactory.Part(PrimitiveType.Sphere, "EyeR", model, new Vector3(0.19f, 0.14f, -0.30f),
            Vector3.one * 0.13f, eye);

        // Two-frame marching legs (toggled by the formation on each step)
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
        model.localScale = Vector3.one * 0.92f;
    }
}
