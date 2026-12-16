using System.Collections.Generic;
using UnityEngine;

/// <summary>Partial of EnemyWaveDirector (combat). See EnemyWaveDirector.cs for the class overview;</summary>
/// <remarks>moved here verbatim during the readability split — no logic changes.</remarks>
public partial class EnemyWaveDirector
{
    /// <summary>Front-most shooter selection: lowest invader in its x-neighbourhood.</summary>
    private void DropBombFront()
    {
        if (manager == null || AllInvaders.Count == 0) return;
        var candidates = new List<Invader>();
        foreach (Invader inv in AllInvaders)
        {
            if (inv.Behavior == EnemyBehavior.Diver || inv.Behavior == EnemyBehavior.Holder ||
                inv.Behavior == EnemyBehavior.Flee) continue;
            Vector3 p = inv.transform.position;
            if (p.y > manager.TopY) continue;
            bool blocked = false;
            foreach (Invader other in AllInvaders)
            {
                if (other == inv) continue;
                Vector3 op = other.transform.position;
                if (Mathf.Abs(op.x - p.x) < 0.55f && op.y < p.y - 0.1f)
                {
                    blocked = true;
                    break;
                }
            }
            if (!blocked) candidates.Add(inv);
        }
        if (candidates.Count == 0) return;
        Invader shooter = candidates[Random.Range(0, candidates.Count)];
        Vector3 sp = shooter.transform.position;
        manager.LaunchBombAt(new Vector3(sp.x, sp.y - 0.55f, sp.z), shooter.CurrentVelocity);
    }

    /// <summary>Applies one bullet hit. Returns true if the invader died.</summary>
    public bool DamageInvader(Invader inv, Vector3 hitPos, int damage = 1,
        float slowFactor = 1f, float slowDuration = 0f, Vector2 impactDir = default)
    {
        if (inv == null || !inv.IsAlive) return true;
        bool wasCarrier = inv.TypeIndex == 3;
        Vector3 center = inv.transform.position;
        bool died = inv.TakeDamage(hitPos, damage, slowFactor, slowDuration, impactDir);
        if (!died) return false;

        ExplodeInvader(inv, true);
        if (wasCarrier && manager != null)
        {
            manager.SpawnExplosion(center + new Vector3(-0.8f, 0.4f, 0f), inv.DisplayColor, 1.6f);
            manager.SpawnExplosion(center + new Vector3(0.8f, -0.3f, 0f), inv.DisplayColor, 1.6f);
            manager.AddCameraShake(0.6f);
            if (manager.Audio != null) manager.Audio.PlayExplosion();
        }
        return true;
    }

    /// <summary>Radial splash damage around a point (missile impacts). Iterates a copy because kills mutate AllInvaders.</summary>
    public void DamageInvaderSplash(Vector3 center, float radius, int damage, Invader exclude)
    {
        if (radius <= 0f || manager == null) return;
        var copy = new List<Invader>(AllInvaders);
        foreach (Invader inv in copy)
        {
            if (inv == null || !inv.IsAlive || inv == exclude) continue;
            Vector2 delta = (Vector2)(inv.transform.position - center);
            if (delta.sqrMagnitude > radius * radius) continue;
            DamageInvader(inv, inv.transform.position, damage);
        }
    }

    public void ExplodeInvader(Invader inv, bool awardPoints)
    {
        if (inv == null || !inv.IsAlive) return;
        inv.IsAlive = false;
        if (inv == carrierRef) carrierRef = null;
        if (inv == capitalRef) capitalRef = null;
        AllInvaders.Remove(inv);
        if (manager != null)
        {
            manager.SpawnExplosion(inv.transform.position, inv.DisplayColor, 1f);
            if (awardPoints)
            {
                if (manager.Audio != null) manager.Audio.PlayInvaderHit();
                int totalPoints = inv.Points + (inv.Archetype == EnemyArchetype.Coward && inv.IsFleeing ? 20 : 0);
                manager.AddScore(totalPoints);
                manager.SpawnFloatingScore(inv.transform.position, totalPoints, inv.DisplayColor);

                bool guaranteed = inv.TypeIndex == 3 || inv.TypeIndex == 4; // carrier + capital always drop
                if (guaranteed || Random.value < PickupDropChance)
                    manager.RollGiftDrop(inv.transform.position);
            }
            else if (manager.Audio != null)
            {
                manager.Audio.PlayExplosion();
            }
        }
        Destroy(inv.gameObject);
    }
}
