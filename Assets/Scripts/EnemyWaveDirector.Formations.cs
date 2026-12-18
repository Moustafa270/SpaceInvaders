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
        int holdRow = NextFreeHoldRow();
        for (int i = 0; i < count; i++)
        {
            EnemyType type = (i == count / 2) ? EnemyType.Squid : EnemyType.Crab;
            float x = centerX + (i - (count - 1) * 0.5f) * spacing;
            bool isCenter = type == EnemyType.Squid;
            Invader inv = SpawnInvader(new Vector3(x, y, 0f), type, EnemyBehavior.Descend, 1.15f, shipName: isCenter ? ShipCatalog.Kestrel : ShipCatalog.Azurite,
                archetype: isCenter ? EnemyArchetype.ArmoredElite : EnemyArchetype.Standard,
                health: isCenter ? (wave == 1 ? 2 : 3) : 1);
            if (holdRow >= 0) AssignHoldRow(inv, holdRow);
        }
    }

    private void SpawnVee()
    {
        float centerX = Random.Range(-3f, 3f);
        centerX = Mathf.Clamp(centerX, -(manager.HalfWidth - 3.5f), manager.HalfWidth - 3.5f);
        float leaderY = manager.TopY + 0.8f;
        int holdRow = NextFreeHoldRow();

        Invader leader = SpawnInvader(new Vector3(centerX, leaderY, 0f), EnemyType.Squid, EnemyBehavior.Sine, 1.25f, shipName: ShipCatalog.Kestrel,
            archetype: EnemyArchetype.ArmoredElite, health: 3);
        if (holdRow >= 0) AssignHoldRow(leader, holdRow);
        leader.SineAmplitude = 0.35f;
        leader.SineFrequency = 0.8f;
        leader.SinePhase = 0f;

        for (int side = -1; side <= 1; side += 2)
        {
            for (int i = 1; i <= 2; i++)
            {
                Vector3 pos = new(centerX + side * i * 1.05f, leaderY + i * 0.75f, 0f);
                Invader wing = SpawnInvader(pos, EnemyType.Crab, EnemyBehavior.Sine, 1.25f, shipName: ShipCatalog.Azurite);
                if (holdRow >= 0) AssignHoldRow(wing, holdRow);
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
        int holdRow = NextFreeHoldRow();
        for (int i = 0; i < count; i++)
        {
            EnemyType type = (i == count / 2 || i == count / 2 - 1) ? EnemyType.Crab : EnemyType.Octopus;
            float x = centerX + (i - (count - 1) * 0.5f) * spacing;
            bool shielded = wave >= 4 && Random.value < 0.25f;
            Invader inv = SpawnInvader(new Vector3(x, y, 0f), type, EnemyBehavior.Sine, 1.05f, shipName: ShipCatalog.Starling,
                archetype: shielded ? EnemyArchetype.Shielded : EnemyArchetype.Standard);
            if (holdRow >= 0) AssignHoldRow(inv, holdRow);
            inv.SineAmplitude = amp;
            inv.SineFrequency = 1.6f;
            inv.SinePhase = i * 0.6f;
        }
    }

    private void SpawnDiveColumn()
    {
        int count = Random.Range(4, 7);
        float x = Random.Range(-(manager.HalfWidth - 2f), manager.HalfWidth - 2f);
        int overflowIndex = 0;
        for (int i = 0; i < count; i++)
        {
            float y = manager.TopY + 0.9f + i * 1.15f;
            EnemyType type = i == 0 ? EnemyType.Crab : (i == count - 1 ? EnemyType.Squid : EnemyType.Octopus);
            bool isTailCoward = wave >= 3 && count > 1 && i == count - 1;
            if (isTailCoward) type = EnemyType.Octopus;
            string ship = isTailCoward ? ShipCatalog.Dustwing : (type == EnemyType.Squid ? ShipCatalog.Hornet : ShipCatalog.Lancer);
            Invader inv = SpawnInvader(new Vector3(x, y, 0f), type, EnemyBehavior.DiveColumn, 1.35f, shipName: ship,
                archetype: isTailCoward ? EnemyArchetype.Coward : EnemyArchetype.Standard,
                health: isTailCoward ? 2 : 1);
            inv.WillDive = i == 0;
            inv.DiveTriggerY = 2.2f;
            // Column leader dives at DiveTriggerY and gets no hold row; every other
            // member holds on its own row until killed.
            if (i == 0) continue;
            if (!TryAssignHoldRow(inv))
            {
                // Free rows ran out mid-formation: stack overflow members on distinct
                // rows just below the last configured row so they still hold on screen.
                overflowIndex++;
                inv.HasHoldRow = true;
                inv.HoldRowIndex = -1;
                inv.HoldY = HoldRowYs[HoldRowYs.Length - 1] - 0.45f * overflowIndex;
            }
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
            Invader inv = SpawnInvader(new Vector3(spawnX, spawnY, 0f), EnemyType.Crab, EnemyBehavior.Waypoint, 1.7f, shipName: ShipCatalog.Nightjar);
            Vector3 mid = new(spawnX * 0.45f, 2.0f, 0f);
            Vector3 exit = new(mid.x, manager.BottomY - 2.5f, 0f);
            inv.SetWaypoints(new[] { mid, exit });
        }
    }

    private void SpawnHolders()
    {
        const float spacing = 1.3f;
        float centerX = RandomCenterX((3 - 1) * spacing, 1.0f);
        float[] holdYs = { 1.7f, 2.1f, 1.4f };
        EnemyType[] types = { EnemyType.Crab, EnemyType.Squid, EnemyType.Crab };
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
                shipName: types[i] == EnemyType.Squid ? ShipCatalog.Bulwark : ShipCatalog.Sentry, archetype: arch, health: hp);
            inv.HoldY = holdYs[i];
            inv.HoldTime = Random.Range(7f, 10f);
            inv.ShootInterval = Random.Range(1.5f, 2.2f);
            inv.StrafeAmplitude = 0.9f;
            inv.StrafeFrequency = 0.55f;
        }
    }
}
