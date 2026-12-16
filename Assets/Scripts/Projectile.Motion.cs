using UnityEngine;

/// <summary>Partial of Projectile (motion). See Projectile.cs for the class overview;</summary>
/// <remarks>moved here verbatim during the readability split — no logic changes.</remarks>
public partial class Projectile
{
    private struct MotionProfile
    {
        public float Gravity;
        public float LinearDrag;
        public float QuadDrag;
        public float CruiseSpeed;
        public float Thrust;
        public float InheritFactor;
        public float RollRate;
        public float SpinRate;
        public float TumbleRate;
        public float WobbleAccel;
        public float WobbleFreq;
    }

    private static MotionProfile MotionFor(ProjectileStyle style, float terminalSpeed)
    {
        MotionProfile p = new MotionProfile();
        switch (style)
        {
            case ProjectileStyle.Pea:
                p.LinearDrag = 0.04f; p.InheritFactor = 0.08f; p.RollRate = 900f;
                break;
            case ProjectileStyle.Orb:
                p.LinearDrag = 0.06f; p.InheritFactor = 0.15f; p.SpinRate = 180f;
                p.WobbleAccel = 7f; p.WobbleFreq = 1.3f;
                break;
            case ProjectileStyle.Missile:
                p.Gravity = 1.0f; p.LinearDrag = 0.02f; p.CruiseSpeed = 13f; p.Thrust = 16f;
                p.InheritFactor = 0.35f; p.RollRate = 360f;
                break;
            case ProjectileStyle.EggBomb:
                p.Gravity = 7.5f; p.InheritFactor = 0.85f; p.TumbleRate = 150f;
                float term = terminalSpeed > 0.1f ? terminalSpeed : 6f;
                p.QuadDrag = p.Gravity / (term * term);
                break;
            default: // Bullet
                p.LinearDrag = 0.02f; p.InheritFactor = 0.10f; p.RollRate = 720f;
                break;
        }
        return p;
    }

    private static Vector2 BaseExtentsFor(ProjectileStyle style)
    {
        switch (style)
        {
            case ProjectileStyle.Pea: return new Vector2(0.06f, 0.22f);
            case ProjectileStyle.Orb: return new Vector2(0.16f, 0.30f);
            case ProjectileStyle.Missile: return new Vector2(0.16f, 0.20f);
            case ProjectileStyle.EggBomb: return new Vector2(0.16f, 0.18f);
            default: return new Vector2(0.07f, 0.34f);
        }
    }

    private Vector2 ComputeAcceleration(float stepAge)
    {
        Vector2 acc = new Vector2(0f, -gravity);
        float speed = Velocity.magnitude;
        if (speed > 0.001f)
        {
            Vector2 n = Velocity / speed;
            acc -= Velocity * linearDrag;
            acc -= Velocity * (quadDrag * speed);
            if (Style == ProjectileStyle.Missile)
            {
                float f = Mathf.Clamp01(1f - speed / Mathf.Max(1f, cruiseSpeed));
                acc += n * (thrust * f);
            }
            if (Style == ProjectileStyle.Orb)
            {
                Vector2 perp = new Vector2(-n.y, n.x);
                float wob = Mathf.Sin(stepAge * Mathf.PI * 2f * wobbleFreq) * wobbleAccel * Mathf.Exp(-stepAge * 0.6f);
                acc += perp * wob;
            }
        }
        else if (Style == ProjectileStyle.Missile)
        {
            acc += lastHeading * thrust;
        }
        return acc;
    }

    private void AcquireHomingTarget()
    {
        if (homingTarget != null && homingTarget.IsAlive) return;
        homingTarget = null;
        if (manager == null || manager.Director == null) return;
        Vector3 p = transform.position;
        Invader bestAhead = null;
        float bestAheadSq = float.MaxValue;
        Invader bestAny = null;
        float bestAnySq = float.MaxValue;
        foreach (Invader inv in manager.Director.AllInvaders)
        {
            if (!inv.IsAlive) continue;
            Vector3 d = inv.transform.position - p;
            float sq = d.sqrMagnitude;
            if (sq < bestAnySq) { bestAnySq = sq; bestAny = inv; }
            if (sq > 0.001f && Vector2.Dot(lastHeading, (Vector2)d.normalized) > 0.05f && sq < bestAheadSq)
            {
                bestAheadSq = sq;
                bestAhead = inv;
            }
        }
        homingTarget = bestAhead != null ? bestAhead : bestAny;
    }

    private void SteerHoming(float stepDt, float stepAge)
    {
        if (stepAge < 0.08f) return; // launch straight off the rail first
        if (homingTarget == null || !homingTarget.IsAlive) AcquireHomingTarget();
        if (homingTarget == null) return;
        Vector2 toTarget = (Vector2)(homingTarget.transform.position - transform.position);
        float dist = toTarget.magnitude;
        if (dist < 0.001f) return;
        float speed = Mathf.Max(5f, Velocity.magnitude);
        float tau = dist / speed;
        Vector2 aim = (Vector2)homingTarget.transform.position + homingTarget.CurrentVelocity * (tau * 0.75f);
        Vector2 toAim = aim - (Vector2)transform.position;
        if (toAim.sqrMagnitude < 0.001f) return;
        float curAng = Mathf.Atan2(lastHeading.y, lastHeading.x);
        float wantAng = Mathf.Atan2(toAim.y, toAim.x);
        float delta = Mathf.DeltaAngle(curAng * Mathf.Rad2Deg, wantAng * Mathf.Rad2Deg) * Mathf.Deg2Rad;
        float turnRate = Mathf.Lerp(2.2f, 4.5f, Mathf.Clamp01(stepAge / 0.5f));
        float maxTurn = turnRate * stepDt;
        float newAng = curAng + Mathf.Clamp(delta, -maxTurn, maxTurn);
        Vector2 heading = new Vector2(Mathf.Cos(newAng), Mathf.Sin(newAng));
        float spd = Velocity.magnitude;
        if (spd > 0.001f) Velocity = heading * spd;
        lastHeading = heading;
    }
}
