using UnityEngine;

/// <summary>Partial of Projectile (models). See Projectile.cs for the class overview;</summary>
/// <remarks>moved here verbatim during the readability split — no logic changes.</remarks>
public partial class Projectile
{
    private void BuildModel()
    {
        if (model != null) return;
        model = MaterialFactory.Child("Model", transform);
        if (Kind == ProjectileKind.PlayerBullet)
        {
            bulletModel = BuildBulletModel();
            peaModel = BuildPeaModel();
            orbModel = BuildOrbModel();
            missileModel = BuildMissileModel();
        }
        else
        {
            eggModel = BuildEggModel();
        }
        ActivateStyle(Style);
    }

    private Transform StyleChild(string name)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(model, false);
        return go.transform;
    }

    private Transform BuildBulletModel()
    {
        Transform root = StyleChild("Bullet");
        Material mat = MaterialFactory.Emissive(new Color(1f, 0.95f, 0.55f), 3f);
        Material dark = MaterialFactory.Plain(new Color(0.45f, 0.4f, 0.2f));
        MaterialFactory.Part(PrimitiveType.Cylinder, "Body", root, Vector3.zero,
            new Vector3(0.09f, 0.55f, 0.09f), mat);
        MaterialFactory.Part(PrimitiveType.Sphere, "Tip", root, new Vector3(0f, 0.28f, 0f),
            Vector3.one * 0.11f, mat);
        MaterialFactory.Part(PrimitiveType.Sphere, "Tail", root, new Vector3(0f, -0.28f, 0f),
            Vector3.one * 0.09f, mat);
        // Off-axis stripe so longitudinal roll is visible.
        MaterialFactory.Part(PrimitiveType.Cube, "Stripe", root, new Vector3(0.045f, 0f, 0f),
            new Vector3(0.02f, 0.5f, 0.02f), dark);
        // Additive tracer streak behind the body (texture fades along its length).
        Material streak = MaterialFactory.Fx(FxTextures.Get("trace_01"), true, 1.8f, new Color(1f, 0.9f, 0.5f));
        MaterialFactory.Part(PrimitiveType.Quad, "Streak", root, new Vector3(0f, -0.62f, 0.06f),
            new Vector3(0.16f, 1.15f, 1f), streak);
        return root;
    }

    private Transform BuildPeaModel()
    {
        Transform root = StyleChild("Pea");
        Material mat = MaterialFactory.Emissive(new Color(0.55f, 0.95f, 1f), 3f);
        Material dark = MaterialFactory.Plain(new Color(0.2f, 0.45f, 0.55f));
        MaterialFactory.Part(PrimitiveType.Cylinder, "Body", root, Vector3.zero,
            new Vector3(0.07f, 0.42f, 0.07f), mat);
        MaterialFactory.Part(PrimitiveType.Sphere, "Tip", root, new Vector3(0f, 0.22f, 0f),
            Vector3.one * 0.09f, mat);
        MaterialFactory.Part(PrimitiveType.Cube, "Stripe", root, new Vector3(0.035f, 0f, 0f),
            new Vector3(0.018f, 0.38f, 0.018f), dark);
        Material streak = MaterialFactory.Fx(FxTextures.Get("trace_02"), true, 1.8f, new Color(0.5f, 0.9f, 1f));
        MaterialFactory.Part(PrimitiveType.Quad, "Streak", root, new Vector3(0f, -0.48f, 0.06f),
            new Vector3(0.12f, 0.85f, 1f), streak);
        return root;
    }

    private Transform BuildOrbModel()
    {
        Transform root = StyleChild("Orb");
        Material mat = MaterialFactory.Emissive(new Color(0.72f, 0.4f, 1f), 2.8f);
        Material core = MaterialFactory.Emissive(new Color(0.95f, 0.85f, 1f), 3.2f);
        MaterialFactory.Part(PrimitiveType.Sphere, "Body", root, Vector3.zero,
            new Vector3(0.34f, 0.62f, 0.34f), mat);
        GameObject coreGo = MaterialFactory.Part(PrimitiveType.Sphere, "Core", root, new Vector3(0f, 0.1f, -0.12f),
            Vector3.one * 0.18f, core);
        orbCore = coreGo.transform;
        Material halo = MaterialFactory.Fx(FxTextures.Get("light_01"), true, 1.5f, new Color(0.72f, 0.4f, 1f));
        MaterialFactory.Part(PrimitiveType.Quad, "Halo", root, new Vector3(0f, 0f, 0.18f),
            new Vector3(0.95f, 0.95f, 1f), halo);
        return root;
    }

    private Transform BuildMissileModel()
    {
        Transform root = StyleChild("Missile");
        Material body = MaterialFactory.Emissive(new Color(0.85f, 0.87f, 0.9f), 0.7f);
        Material tip = MaterialFactory.Emissive(new Color(1f, 0.4f, 0.15f), 2.4f);
        Material fin = MaterialFactory.Emissive(new Color(0.9f, 0.3f, 0.2f), 1.2f);
        MaterialFactory.Part(PrimitiveType.Cylinder, "Body", root, Vector3.zero,
            new Vector3(0.16f, 0.5f, 0.16f), body);
        MaterialFactory.ConePart("Nose", root, new Vector3(0f, 0.38f, 0f),
            new Vector3(0.17f, 0.3f, 0.17f), tip);
        GameObject flameGo = MaterialFactory.ConePart("Flame", root, new Vector3(0f, -0.36f, 0f),
            new Vector3(0.13f, 0.26f, 0.13f), tip, new Vector3(0f, 0f, 180f));
        missileFlame = flameGo.transform;
        missileFlameBaseScale = flameGo.transform.localScale;
        for (int i = 0; i < 4; i++)
        {
            float ang = i * 90f;
            Vector3 off = Quaternion.Euler(0f, 0f, ang) * Vector3.up * 0.16f;
            MaterialFactory.Part(PrimitiveType.Cube, "Fin" + i, root,
                new Vector3(off.x, -0.24f, off.y), new Vector3(0.16f, 0.24f, 0.05f), fin,
                new Vector3(0f, 0f, ang));
        }
        // Attached continuous exhaust (flame) + smoke, emitted from the tail in world space.
        missileExhaust = BuildEmitter(root, new Vector3(0f, -0.5f, 0f), "flame_01", true, 2.2f,
            new Color(1f, 0.55f, 0.25f), 70f, 0.4f, 0.32f, 2.5f, 4.5f, true, 28f, false);
        missileSmoke = BuildEmitter(root, new Vector3(0f, -0.45f, 0f), "smoke_01", false, 1f,
            new Color(0.6f, 0.6f, 0.65f, 0.5f), 26f, 0.7f, 0.4f, 1.2f, 2.8f, true, 35f, true);
        return root;
    }

    private Transform BuildEggModel()
    {
        Transform root = StyleChild("EggBomb");
        Material mat = MaterialFactory.Emissive(new Color(1f, 0.45f, 0.25f), 2.6f);
        MaterialFactory.Part(PrimitiveType.Sphere, "Core", root, Vector3.zero,
            Vector3.one * 0.30f, mat);
        MaterialFactory.ConePart("Spike", root, new Vector3(0f, -0.22f, 0f),
            new Vector3(0.16f, 0.30f, 0.16f), mat, new Vector3(0f, 0f, 180f));
        MaterialFactory.Part(PrimitiveType.Sphere, "Eye", root, new Vector3(0f, 0.02f, -0.13f),
            Vector3.one * 0.10f, MaterialFactory.Emissive(Color.white, 2f));
        // Attached smoke trail so the falling arc reads in the air.
        eggSmoke = BuildEmitter(root, new Vector3(0f, 0.12f, 0.05f), "smoke_01", false, 1f,
            new Color(0.62f, 0.6f, 0.62f, 0.45f), 18f, 0.8f, 0.5f, 0.12f, 0.4f, false, 0f, true);
        return root;
    }

    private void ActivateStyle(ProjectileStyle style)
    {
        if (bulletModel != null) bulletModel.gameObject.SetActive(style == ProjectileStyle.Bullet);
        if (peaModel != null) peaModel.gameObject.SetActive(style == ProjectileStyle.Pea);
        if (orbModel != null) orbModel.gameObject.SetActive(style == ProjectileStyle.Orb);
        if (missileModel != null) missileModel.gameObject.SetActive(style == ProjectileStyle.Missile);
        if (eggModel != null) eggModel.gameObject.SetActive(style == ProjectileStyle.EggBomb);
    }

    private void OrientToVelocity(Vector2 velocity)
    {
        if (model == null || Style == ProjectileStyle.EggBomb) return;
        if (velocity.sqrMagnitude < 0.001f) return;
        float z = Mathf.Atan2(velocity.y, velocity.x) * Mathf.Rad2Deg - 90f;
        model.localRotation = Quaternion.Euler(0f, 0f, z);
    }

    private void ResetModelPose()
    {
        if (model == null) return;
        model.localRotation = Quaternion.identity;
        model.localScale = baseModelScale;
        if (bulletModel != null) bulletModel.localRotation = Quaternion.identity;
        if (peaModel != null) peaModel.localRotation = Quaternion.identity;
        if (orbModel != null) orbModel.localRotation = Quaternion.identity;
        if (orbCore != null) orbCore.localRotation = Quaternion.identity;
        if (missileModel != null) missileModel.localRotation = Quaternion.identity;
        if (missileFlame != null) missileFlame.localScale = missileFlameBaseScale;
        if (eggModel != null)
        {
            eggModel.localRotation = Quaternion.identity;
            eggModel.localScale = Vector3.one;
        }
    }

    private void UpdateVisuals(float dt)
    {
        switch (Style)
        {
            case ProjectileStyle.Bullet:
                if (bulletModel != null) bulletModel.Rotate(0f, rollRate * dt, 0f);
                break;
            case ProjectileStyle.Pea:
                if (peaModel != null) peaModel.Rotate(0f, rollRate * dt, 0f);
                break;
            case ProjectileStyle.Orb:
                if (orbModel != null) orbModel.Rotate(0f, 0f, spinRate * dt);
                if (orbCore != null) orbCore.Rotate(0f, 0f, -spinRate * 1.4f * dt);
                break;
            case ProjectileStyle.Missile:
                if (missileModel != null) missileModel.Rotate(0f, rollRate * dt, 0f);
                if (missileFlame != null)
                {
                    float thrustF = Mathf.Clamp01(Speed / Mathf.Max(1f, cruiseSpeed));
                    float f = 0.75f + thrustF * 0.5f + Mathf.Sin(age * 47f) * 0.12f + Random.Range(-0.08f, 0.08f);
                    missileFlame.localScale = new Vector3(
                        missileFlameBaseScale.x * f, missileFlameBaseScale.y * f, missileFlameBaseScale.z * f);
                }
                if (missileExhaust != null)
                {
                    ParticleSystem.EmissionModule em = missileExhaust.emission;
                    em.rateOverTime = Mathf.Lerp(35f, 75f, Mathf.Clamp01(Speed / Mathf.Max(1f, cruiseSpeed)));
                }
                break;
            case ProjectileStyle.EggBomb:
                if (eggModel != null)
                {
                    eggModel.Rotate(tumbleRate * dt, 0f, 0f);
                    float pulse = 1f + Mathf.Sin(age * 9f) * 0.04f;
                    eggModel.localScale = Vector3.one * pulse;
                }
                break;
        }
    }
}
