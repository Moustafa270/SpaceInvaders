using System.Collections.Generic;
using UnityEngine;

/// <summary>Partial of EnemyWaveDirector (formations). See EnemyWaveDirector.cs for the class overview;</summary>
/// <remarks>moved here verbatim during the readability split — no logic changes.</remarks>
public partial class EnemyWaveDirector
{
    private float RandomCenterX(float span, float extraMargin)
    {
        float limit = manager.HalfWidth - 1.0f - span * 0.5f - extraMargin;
        limit = Mathf.Max(0f, limit);
        return Random.Range(-limit, limit);
    }

    private void SpawnLine()
    {
        int count = Random.Range(5, 8);
        if (wave >= 5) count = Mathf.Min(count + 1, 9);
        const float spacing = 1.05f;
        float span = (count - 1) * spacing;
        float centerX = RandomCenterX(span, 0f);
        float y = manager.TopY + 0.9f;
        for (int i = 0; i < count; i++)
        {
            int type = (i == count / 2) ? 0 : 1;
            float x = centerX + (i - (count - 1) * 0.5f) * spacing;
            bool isCenter = type == 0;
            SpawnInvader(new Vector3(x, y, 0f), type, EnemyBehavior.Descend, 1.15f, shipName: type == 0 ? "Kestrel" : "Azurite",
                archetype: isCenter ? EnemyArchetype.ArmoredElite : EnemyArchetype.Standard,
                health: isCenter ? (wave == 1 ? 2 : 3) : 1);
        }
    }

    private void SpawnVee()
    {
        float centerX = Random.Range(-3f, 3f);
        centerX = Mathf.Clamp(centerX, -(manager.HalfWidth - 3.5f), manager.HalfWidth - 3.5f);
        float leaderY = manager.TopY + 0.8f;

        Invader leader = SpawnInvader(new Vector3(centerX, leaderY, 0f), 0, EnemyBehavior.Sine, 1.25f, shipName: "Kestrel",
            archetype: EnemyArchetype.ArmoredElite, health: 3);
        leader.SineAmplitude = 0.35f;
        leader.SineFrequency = 0.8f;
        leader.SinePhase = 0f;

        for (int side = -1; side <= 1; side += 2)
        {
            for (int i = 1; i <= 2; i++)
            {
                Vector3 pos = new Vector3(centerX + side * i * 1.05f, leaderY + i * 0.75f, 0f);
                Invader wing = SpawnInvader(pos, 1, EnemyBehavior.Sine, 1.25f, shipName: "Azurite");
                wing.SineAmplitude = 0.35f;
                wing.SineFrequency = 0.8f;
                wing.SinePhase = 0f;
            }
        }
    }

    private void SpawnSine()
    {
        int count = 6;
        const float spacing = 1.05f;
        const float amp = 1.4f;
        float span = (count - 1) * spacing;
        float centerX = RandomCenterX(span, amp);
        float y = manager.TopY + 0.9f;
        for (int i = 0; i < count; i++)
        {
            int type = (i == count / 2 || i == count / 2 - 1) ? 1 : 2;
            float x = centerX + (i - (count - 1) * 0.5f) * spacing;
            bool shielded = wave >= 4 && Random.value < 0.25f;
            Invader inv = SpawnInvader(new Vector3(x, y, 0f), type, EnemyBehavior.Sine, 1.05f, shipName: "Starling",
                archetype: shielded ? EnemyArchetype.Shielded : EnemyArchetype.Standard);
            inv.SineAmplitude = amp;
            inv.SineFrequency = 1.6f;
            inv.SinePhase = i * 0.6f;
        }
    }

    private void SpawnDiveColumn()
    {
        int count = Random.Range(4, 7);
        float x = Random.Range(-(manager.HalfWidth - 2f), manager.HalfWidth - 2f);
        for (int i = 0; i < count; i++)
        {
            float y = manager.TopY + 0.9f + i * 1.15f;
            int type = i == 0 ? 1 : (i == count - 1 ? 0 : 2);
            bool isTailCoward = wave >= 3 && count > 1 && i == count - 1;
            if (isTailCoward) type = 2;
            string ship = isTailCoward ? "Dustwing" : (type == 0 ? "Hornet" : "Lancer");
            Invader inv = SpawnInvader(new Vector3(x, y, 0f), type, EnemyBehavior.DiveColumn, 1.35f, shipName: ship,
                archetype: isTailCoward ? EnemyArchetype.Coward : EnemyArchetype.Standard,
                health: isTailCoward ? 2 : 1);
            inv.WillDive = (i == 0);
            inv.DiveTriggerY = 2.2f;
        }
    }

    private void SpawnSweep()
    {
        float side = Random.value < 0.5f ? -1f : 1f;
        float anchorX = side * (manager.HalfWidth - 1.6f);
        float y0 = manager.TopY + 0.9f;
        for (int i = 0; i < 4; i++)
        {
            float spawnX = anchorX - side * i * 1.05f;
            float spawnY = y0 + i * 0.25f;
            Invader inv = SpawnInvader(new Vector3(spawnX, spawnY, 0f), 1, EnemyBehavior.Waypoint, 1.7f, shipName: "Nightjar");
            Vector3 mid = new Vector3(spawnX * 0.45f, 2.0f, 0f);
            Vector3 exit = new Vector3(mid.x, manager.BottomY - 2.5f, 0f);
            inv.SetWaypoints(new[] { mid, exit });
        }
    }

    private void SpawnHolders()
    {
        const float spacing = 1.3f;
        float centerX = RandomCenterX((3 - 1) * spacing, 1.0f);
        float[] holdYs = { 1.7f, 2.1f, 1.4f };
        int[] types = { 1, 0, 1 };
        for (int i = 0; i < 3; i++)
        {
            float x = centerX + (i - 1) * spacing;
            bool isCenter = i == 1;
            EnemyArchetype arch = EnemyArchetype.Gunner;
            int hp = 1;
            if (isCenter)
            {
                if (wave % 2 == 1) { arch = EnemyArchetype.ArmoredElite; hp = 3; }
                else arch = EnemyArchetype.Shielded;
            }
            Invader inv = SpawnInvader(new Vector3(x, manager.TopY + 1.0f, 0f), types[i], EnemyBehavior.Holder, 1.45f,
                shipName: types[i] == 0 ? "Bulwark" : "Sentry", archetype: arch, health: hp);
            inv.HoldY = holdYs[i];
            inv.HoldTime = Random.Range(7f, 10f);
            inv.ShootInterval = Random.Range(1.5f, 2.2f);
            inv.StrafeAmplitude = 0.9f;
            inv.StrafeFrequency = 0.55f;
        }
    }
}
