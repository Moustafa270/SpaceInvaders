using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Central game director: state machine, score/lives/waves, projectile and
/// explosion pools, manual AABB hit resolution for the XY gameplay plane,
/// camera shake, pause/restart.
/// </summary>
public class GameManager : MonoBehaviour
{
    public enum StateType { Ready, Playing, GameOver }

    public StateType State { get; private set; } = StateType.Ready;
    public PlayerController Player { get; private set; }
    public EnemyWaveDirector Director { get; private set; }
    public MysteryUfo Ufo { get; private set; }
    public HUD Hud { get; private set; }
    public AudioManager Audio { get; private set; }

    public float PlayerBulletSpeed = 13f;
    public float EnemyBombSpeed => Mathf.Min(7.5f, 5.2f + (wave - 1) * 0.25f);
    public float PlayerStartY => -3.90f;
    public float GroundY => -4.62f;
    public float TopY => Cam != null ? Cam.orthographicSize : 5f;
    public float BottomY => -TopY;
    public float HalfWidth => Cam != null ? Cam.orthographicSize * Cam.aspect : 8.5f;
    public int Wave => wave;
    /// <summary>Background scroll multiplier: cruise speed rises slightly each wave.</summary>
    public float ScrollSpeedFactor => Mathf.Min(1.6f, 1f + (wave - 1) * 0.08f);

    private Camera cam;
    private Camera Cam => cam != null ? cam : (cam = Camera.main);
    private Vector3 camBasePos;

    private int score;
    private int highScore;
    private int lives;
    private int wave = 1;
    private bool extraLifeAwarded;
    private const int ExtraLifeAt = 1500;
    private const string HighScoreKey = "SpaceInvadersHighScore";

    private bool isPaused;
    private int bannerSeq;
    private float trauma;
    private float ufoTimer = 20f;

    private readonly List<Projectile> bulletPool = new List<Projectile>();
    private readonly List<Projectile> bombPool = new List<Projectile>();
    private readonly List<ExplosionEffect> explosionPool = new List<ExplosionEffect>();
    private readonly List<Pickup> pickupPool = new List<Pickup>();
    private readonly List<FxPuff> muzzlePool = new List<FxPuff>();
    private readonly List<FxPuff> muzzleSmokePool = new List<FxPuff>();
    private readonly List<FxPuff> trailPool = new List<FxPuff>();
    private readonly List<FloatingText> floatingPool = new List<FloatingText>();
    private Transform poolRoot;

    private static readonly int[] UfoPoints = { 50, 100, 150, 200, 300 };
    private void Awake()
    {
        cam = Camera.main;
        if (cam != null) camBasePos = cam.transform.position;
        EnsureRefs();
    }

    private void EnsureRefs()
    {
        Player = FindAnyObjectByType<PlayerController>();
        if (Player == null && Application.isPlaying)
        {
            GameObject go = new GameObject("Player");
            Player = go.AddComponent<PlayerController>();
        }
        Director = FindAnyObjectByType<EnemyWaveDirector>();
        if (Director == null && Application.isPlaying)
        {
            GameObject go = new GameObject("EnemyWaveDirector");
            Director = go.AddComponent<EnemyWaveDirector>();
        }
        Ufo = FindAnyObjectByType<MysteryUfo>();
        if (Ufo == null && Application.isPlaying)
        {
            GameObject go = new GameObject("MysteryUfo");
            Ufo = go.AddComponent<MysteryUfo>();
        }
        Audio = FindAnyObjectByType<AudioManager>();
        if (Audio == null && Application.isPlaying)
        {
            GameObject go = new GameObject("AudioManager");
            Audio = go.AddComponent<AudioManager>();
        }
        Hud = FindAnyObjectByType<HUD>();
        if (Hud == null && Application.isPlaying)
        {
            GameObject go = new GameObject("HUDCanvas");
            Hud = go.AddComponent<HUD>();
        }
    }

    private void Start()
    {
        poolRoot = new GameObject("Pools").transform;
        poolRoot.SetParent(transform, false);

        FxTextures.Preload();
        for (int i = 0; i < 32; i++) GetProjectile(ProjectileKind.PlayerBullet);
        for (int i = 0; i < 10; i++) GetProjectile(ProjectileKind.EnemyBomb);
        for (int i = 0; i < 24; i++) CreateExplosion();
        for (int i = 0; i < 8; i++) CreateMuzzlePuff(i);
        for (int i = 0; i < 10; i++) CreateMuzzleSmokePuff(i);
        for (int i = 0; i < 32; i++) CreateTrailPuff(i);
        for (int i = 0; i < 12; i++) CreateFloatingText();

        highScore = PlayerPrefs.GetInt(HighScoreKey, 0);
        UpdateHud();
        StartGame();
    }

    // ---------- public helpers used by other scripts ----------

    /// <summary>Drops a plasma egg: starts at 62% of terminal speed (plus inherited shooter velocity), then gravity/drag settles it to EnemyBombSpeed.</summary>
    public void LaunchBombAt(Vector3 position, Vector2 shooterVelocity = default)
    {
        Projectile bomb = GetProjectile(ProjectileKind.EnemyBomb);
        Vector2 vel = Vector2.down * (EnemyBombSpeed * 0.62f);
        bomb.Launch(position, vel, Vector3.one, 1f, 1, 0, ProjectileStyle.EggBomb, 1f, 0f, 0f,
            shooterVelocity, EnemyBombSpeed);
        if (Audio != null) Audio.PlayEnemyShoot();
    }

    /// <summary>
    /// Enemy touched the player: the enemy explodes (no points) and the
    /// player dies through the normal lives/respawn flow.
    /// </summary>
    public bool CheckEnemyPlayerCollision(Invader inv)
    {
        if (Player == null || !Player.IsAlive || Player.Invulnerable) return false;
        if (inv == null || !inv.IsAlive) return false;
        if (!Overlaps(inv.transform.position, inv.HalfExtents * 0.85f, Player.transform.position, Player.HalfExtents))
            return false;
        if (Director != null) Director.ExplodeInvader(inv, false);
        Player.Die();
        return true;
    }

    public float BombInterval() => Mathf.Max(0.45f, 1.15f - (wave - 1) * 0.12f);

    public void AddScore(int points)
    {
        score += points;
        if (score > highScore)
        {
            highScore = score;
            PlayerPrefs.SetInt(HighScoreKey, highScore);
            PlayerPrefs.Save();
        }
        if (!extraLifeAwarded && score >= ExtraLifeAt)
        {
            extraLifeAwarded = true;
            lives++;
            if (Audio != null) Audio.PlayExtraLife();
        }
        UpdateHud();
    }

    public void AddCameraShake(float amount)
    {
        trauma = Mathf.Clamp01(trauma + amount);
    }

    public void ScheduleUfo()
    {
        ufoTimer = Random.Range(18f, 28f);
    }

    public void SpawnExplosion(Vector3 position, Color color, float scale = 1f)
    {
        foreach (ExplosionEffect fx in explosionPool)
        {
            if (!fx.gameObject.activeSelf)
            {
                fx.Play(position, color, scale);
                return;
            }
        }
        CreateExplosion().Play(position, color, scale);
    }

    private ExplosionEffect CreateExplosion()
    {
        GameObject go = new GameObject("Explosion");
        go.transform.SetParent(poolRoot, false);
        ExplosionEffect fx = go.AddComponent<ExplosionEffect>();
        fx.Build();
        explosionPool.Add(fx);
        return fx;
    }

    /// <summary>Small spark-only burst (bullet hits, shield clangs) without debris cubes. Non-zero dir biases sparks into a cone.</summary>
    public void SpawnHitSparks(Vector3 position, Color color, float scale = 1f, Vector2 dir = default)
    {
        foreach (ExplosionEffect fx in explosionPool)
        {
            if (!fx.gameObject.activeSelf)
            {
                fx.PlayHitSparks(position, color, scale, dir);
                return;
            }
        }
        CreateExplosion().PlayHitSparks(position, color, scale, dir);
    }

    private FxPuff CreateMuzzlePuff(int index)
    {
        string[] tex = { "muzzle_01", "muzzle_02", "muzzle_03" };
        GameObject go = new GameObject("MuzzleFlash");
        go.transform.SetParent(poolRoot, false);
        FxPuff puff = go.AddComponent<FxPuff>();
        puff.Build(tex[index % tex.Length], additive: true, intensity: 2.4f);
        muzzlePool.Add(puff);
        return puff;
    }

    public void SpawnMuzzleFlash(Vector3 position, Color color, Vector2 dir = default)
    {
        Vector2 d = dir.sqrMagnitude > 0.001f ? dir.normalized : Vector2.up;
        float rot = Mathf.Atan2(d.y, d.x) - Mathf.PI * 0.5f + Random.Range(-0.3f, 0.3f);
        foreach (FxPuff puff in muzzlePool)
        {
            if (puff.IsFree)
            {
                Vector3 p = new Vector3(position.x, position.y, -0.6f);
                puff.Play(p, color, rot, Random.Range(0.65f, 1.0f), 0.07f);
                return;
            }
        }
        CreateMuzzlePuff(muzzlePool.Count).Play(new Vector3(position.x, position.y, -0.6f), color, rot, 0.8f, 0.07f);
    }

    private FxPuff CreateMuzzleSmokePuff(int index)
    {
        string[] tex = { "smoke_01", "smoke_03", "smoke_05", "smoke_07" };
        GameObject go = new GameObject("MuzzleSmoke");
        go.transform.SetParent(poolRoot, false);
        FxPuff puff = go.AddComponent<FxPuff>();
        puff.Build(tex[index % tex.Length], additive: false, intensity: 1f, grow: true);
        muzzleSmokePool.Add(puff);
        return puff;
    }

    /// <summary>Short drifting smoke puff ejected from the muzzle along the firing direction.</summary>
    public void SpawnMuzzleSmoke(Vector3 position, Vector2 dir)
    {
        Vector2 d = dir.sqrMagnitude > 0.001f ? dir.normalized : Vector2.up;
        Vector2 perp = new Vector2(-d.y, d.x);
        Vector2 vel = d * 1.3f + Vector2.up * 0.3f + perp * Random.Range(-0.25f, 0.25f);
        Color tint = new Color(0.62f, 0.62f, 0.65f, 0.5f);
        foreach (FxPuff puff in muzzleSmokePool)
        {
            if (puff.IsFree)
            {
                Vector3 p = new Vector3(position.x, position.y, -0.6f);
                puff.Play(p, tint, Random.Range(0f, 6.283f), Random.Range(0.45f, 0.65f), 0.55f, vel);
                return;
            }
        }
        CreateMuzzleSmokePuff(muzzleSmokePool.Count).Play(
            new Vector3(position.x, position.y, -0.6f), tint, Random.Range(0f, 6.283f), 0.55f, 0.55f, vel);
    }

    private FxPuff CreateTrailPuff(int index)
    {
        string[] tex = { "trace_01", "trace_02", "trace_03", "flame_01" };
        GameObject go = new GameObject("TrailPuff");
        go.transform.SetParent(poolRoot, false);
        FxPuff puff = go.AddComponent<FxPuff>();
        puff.Build(tex[index % tex.Length], additive: true, intensity: 1.6f, grow: true);
        trailPool.Add(puff);
        return puff;
    }

    /// <summary>One pooled trail ghost with its own drift velocity (distance-spaced by the caller).</summary>
    public void SpawnTrailPuff(Vector3 position, Color tint, float rotationRad, float size, float life, Vector2 velocity)
    {
        foreach (FxPuff puff in trailPool)
        {
            if (puff.IsFree)
            {
                Vector3 p = new Vector3(position.x, position.y, -0.6f);
                puff.Play(p, tint, rotationRad, size, life, velocity);
                return;
            }
        }
        CreateTrailPuff(trailPool.Count).Play(new Vector3(position.x, position.y, -0.6f), tint, rotationRad, size, life, velocity);
    }

    private FloatingText CreateFloatingText()
    {
        GameObject go = new GameObject("FloatingScore");
        // UI popups must live on the HUD canvas (screen-space overlay).
        go.transform.SetParent(Hud != null ? Hud.transform : poolRoot, false);
        FloatingText ft = go.AddComponent<FloatingText>();
        ft.Build();
        floatingPool.Add(ft);
        return ft;
    }

    public void SpawnFloatingScore(Vector3 position, int points, Color color)
    {
        string content = "+" + points;
        Color display = Color.Lerp(color, Color.white, 0.35f);
        foreach (FloatingText ft in floatingPool)
        {
            if (ft.IsFree)
            {
                ft.Play(position, content, display);
                return;
            }
        }
        CreateFloatingText().Play(position, content, display);
    }

    private const float WeaponDropShare = 0.75f;

    /// <summary>Gift roll shared by enemy drops and the bonus saucer: 75% weapon, else Life.</summary>
    public void RollGiftDrop(Vector3 position)
    {
        if (Random.value < WeaponDropShare)
        {
            WeaponType[] weaponPool =
            {
                WeaponType.MachineGun, WeaponType.LightningGun, WeaponType.NeutronLance,
                WeaponType.Missiles, WeaponType.Laser
            };
            WeaponType dropWeapon = weaponPool[Random.Range(0, weaponPool.Length)];
            SpawnPickup(position, PickupType.Weapon, dropWeapon);
        }
        else
        {
            SpawnPickup(position, PickupType.Life);
        }
    }

    public Projectile GetProjectile(ProjectileKind kind)
    {
        List<Projectile> pool = kind == ProjectileKind.PlayerBullet ? bulletPool : bombPool;
        foreach (Projectile p in pool)
            if (!p.gameObject.activeSelf) return p;

        GameObject go = new GameObject(kind == ProjectileKind.PlayerBullet ? "PlayerBullet" : "EnemyBomb");
        go.transform.SetParent(poolRoot, false);
        Projectile proj = go.AddComponent<Projectile>();
        proj.Initialize(this, kind);
        pool.Add(proj);
        return proj;
    }

    public void SpawnPickup(Vector3 position, PickupType type, WeaponType weapon = WeaponType.Blaster)
    {
        foreach (Pickup pickup in pickupPool)
        {
            if (!pickup.gameObject.activeSelf && pickup.Type == type &&
                (type != PickupType.Weapon || pickup.Weapon == weapon))
            {
                pickup.DropFrom(position);
                return;
            }
        }
        GameObject go = new GameObject("Pickup_" + type + "_" + weapon);
        go.transform.SetParent(poolRoot, false);
        Pickup created = go.AddComponent<Pickup>();
        created.Initialize(this, type, weapon);
        pickupPool.Add(created);
        created.DropFrom(position);
    }

    /// <returns>True if the pickup was collected (and despawned).</returns>
    public bool CheckPickupCollect(Pickup pickup)
    {
        if (Player == null || !Player.IsAlive) return false;
        if (pickup == null || !pickup.gameObject.activeSelf) return false;
        if (!Overlaps(pickup.transform.position, pickup.HalfExtents, Player.transform.position, Player.HalfExtents))
            return false;

        ApplyPickup(pickup);
        pickup.Deactivate();
        return true;
    }

    private void ApplyPickup(Pickup pickup)
    {
        Vector3 position = pickup.transform.position;
        if (pickup.Type == PickupType.Life)
        {
            lives++;
            SpawnExplosion(position, new Color(0.3f, 1f, 0.45f), 0.9f);
            if (Audio != null) Audio.PlayPickupLife();
        }
        else if (Player != null && Player.CurrentWeapon == pickup.Weapon &&
                 Player.ShotLevel < PlayerController.MaxShotLevel)
        {
            Player.SetShotLevel(Player.ShotLevel + 1);
            SpawnExplosion(position, Pickup.ColorFor(pickup.Weapon), 0.9f);
            if (Audio != null) Audio.PlayPickupWeapon();
        }
        else if (Player != null && Player.CurrentWeapon == pickup.Weapon)
        {
            AddScore(200);
            SpawnFloatingScore(position, 200, new Color(1f, 0.85f, 0.3f));
            SpawnExplosion(position, new Color(1f, 0.85f, 0.3f), 0.9f);
            if (Audio != null) Audio.PlayPickupWeapon();
        }
        else if (Player != null)
        {
            Player.SetWeapon(pickup.Weapon);
            SpawnExplosion(position, Pickup.ColorFor(pickup.Weapon), 0.9f);
            if (Audio != null) Audio.PlayPickupWeapon();
        }
        UpdateHud();
    }

    public int CountActiveBullets()
    {
        int count = 0;
        foreach (Projectile p in bulletPool) if (p.gameObject.activeSelf) count++;
        return count;
    }

    private void DeactivateAllProjectiles()
    {
        foreach (Projectile p in bulletPool) p.Deactivate();
        foreach (Projectile p in bombPool) p.Deactivate();
        if (Player != null) Player.StopLaserFx();
    }

    // ---------- collision resolution (manual AABB on the XY plane) ----------

    private static bool Overlaps(Vector3 aPos, Vector2 aHalf, Vector3 bPos, Vector2 bHalf)
    {
        return Mathf.Abs(aPos.x - bPos.x) <= aHalf.x + bHalf.x &&
               Mathf.Abs(aPos.y - bPos.y) <= aHalf.y + bHalf.y;
    }

    /// <returns>True if the projectile was consumed by a hit.</returns>
    public bool HandleProjectile(Projectile proj)
    {
        Vector3 pos = proj.transform.position;

        if (proj.Kind == ProjectileKind.PlayerBullet)
        {
            if (Ufo != null && Ufo.IsActive && Overlaps(pos, proj.HalfExtents, Ufo.transform.position, Ufo.HalfExtents))
            {
                Ufo.KillByBullet();
                if (proj.SplashRadius > 0f && Director != null)
                    Director.DamageInvaderSplash(pos, proj.SplashRadius, 1, null);
                proj.Deactivate();
                return true;
            }

            foreach (Invader inv in Director.AllInvaders)
            {
                if (!inv.IsAlive || !Overlaps(pos, proj.HalfExtents, inv.transform.position, inv.HalfExtents))
                    continue;
                if (proj.PierceRemaining > 0)
                {
                    if (proj.HasHitInvader(inv)) continue;
                    Director.DamageInvader(inv, pos, proj.Damage, proj.SlowFactor, proj.SlowDuration, proj.Velocity);
                    proj.MarkInvaderHit(inv);
                    proj.PierceRemaining--;
                    if (proj.PierceRemaining <= 0)
                    {
                        proj.Deactivate();
                        return true;
                    }
                    return false;
                }
                Director.DamageInvader(inv, pos, proj.Damage, proj.SlowFactor, proj.SlowDuration, proj.Velocity);
                if (proj.SplashRadius > 0f)
                    Director.DamageInvaderSplash(pos, proj.SplashRadius, 1, inv);
                proj.Deactivate();
                return true;
            }

            foreach (Projectile bomb in bombPool)
            {
                if (bomb.gameObject.activeSelf &&
                    Overlaps(pos, proj.HalfExtents, bomb.transform.position, bomb.HalfExtents + Vector2.one * 0.04f))
                {
                    SpawnExplosion((pos + bomb.transform.position) * 0.5f, Color.white, 0.7f);
                    if (proj.SplashRadius > 0f && Director != null)
                        Director.DamageInvaderSplash(pos, proj.SplashRadius, 1, null);
                    bomb.Deactivate();
                    proj.Deactivate();
                    return true;
                }
            }
        }
        else
        {
            if (Player != null && Player.IsAlive && !Player.Invulnerable &&
                Overlaps(pos, proj.HalfExtents, Player.transform.position, Player.HalfExtents))
            {
                Player.Die();
                proj.Deactivate();
                return true;
            }

            if (pos.y <= GroundY)
            {
                SpawnExplosion(new Vector3(pos.x, GroundY, 0f), new Color(1f, 0.4f, 0.3f), 0.6f);
                proj.Deactivate();
                return true;
            }
        }
        return false;
    }

    // ---------- game flow ----------

    public void OnPlayerDeath()
    {
        lives--;
        UpdateHud();
        trauma = Mathf.Max(trauma, 0.7f);
        if (lives > 0)
            StartCoroutine(RespawnRoutine());
        else
            GameOver("GAME OVER");
    }

    private IEnumerator RespawnRoutine()
    {
        if (Player != null) Player.HideForRespawn();
        yield return new WaitForSeconds(1.5f);
        if (State == StateType.Playing && Player != null)
            Player.Revive();
    }

    private void GameOver(string reason)
    {
        State = StateType.GameOver;
        if (Director != null) Director.Active = false;
        if (Ufo != null) Ufo.gameObject.SetActive(false);
        DeactivateAllProjectiles();
        if (Hud != null)
            Hud.ShowMessage(reason, $"SCORE {score}   ·   PRESS R TO PLAY AGAIN");
    }

    private void StartGame()
    {
        StopAllCoroutines();
        isPaused = false;
        Time.timeScale = 1f;
        score = 0;
        lives = 3;
        wave = 1;
        extraLifeAwarded = false;
        DeactivateAllProjectiles();
        if (Ufo != null) Ufo.gameObject.SetActive(false);
        if (Director != null)
        {
            Director.ClearAll();
            Director.Active = false;
        }
        if (Player != null) Player.ResetForNewGame();
        UpdateHud();
        BeginWave("WAVE 1", "DEFEND EARTH!");
    }

    /// <summary>
    /// Starts a wave instantly (no transition pause): the banner is cosmetic
    /// and fades on its own while play continues.
    /// </summary>
    private void BeginWave(string bannerMain, string bannerSub)
    {
        Director.StartWave(wave);
        ScheduleUfo();
        if (Player != null && Player.IsAlive)
            Player.transform.position = new Vector3(0f, PlayerStartY, 0f);
        Director.Active = true;
        State = StateType.Playing;
        if (Hud != null) Hud.ShowMessage(bannerMain, bannerSub);
        StartCoroutine(BannerFadeRoutine(++bannerSeq));
    }

    private IEnumerator BannerFadeRoutine(int seq)
    {
        yield return new WaitForSeconds(1.4f);
        if (seq == bannerSeq && Hud != null) Hud.ClearMessage();
    }

    private void UpdateHud()
    {
        if (Hud == null) return;
        Hud.SetScore(score);
        Hud.SetHighScore(highScore);
        Hud.SetLives(lives);
        Hud.SetWave(wave);
        Hud.SetWeaponDisplay(Player != null ? Player.CurrentWeapon : WeaponType.Blaster,
            Player != null ? Player.ShotLevel : 1);
    }

    private void TogglePause()
    {
        if (State != StateType.Playing) return;
        if (Player != null) Player.StopLaserFx();
        isPaused = !isPaused;
        Time.timeScale = isPaused ? 0f : 1f;
        if (Hud != null)
        {
            if (isPaused) Hud.ShowMessage("PAUSED", "ESC TO RESUME");
            else Hud.ClearMessage();
        }
    }

    private void Update()
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard != null)
        {
            if (keyboard.escapeKey.wasPressedThisFrame || keyboard.pKey.wasPressedThisFrame)
                TogglePause();
            if (keyboard.rKey.wasPressedThisFrame)
                StartGame();
        }

        if (trauma > 0.001f && Cam != null)
        {
            Vector2 offset = Random.insideUnitCircle * trauma * 0.18f;
            Cam.transform.position = camBasePos + new Vector3(offset.x, offset.y, 0f);
            trauma = Mathf.Max(0f, trauma - Time.unscaledDeltaTime * 1.4f);
        }
        else if (Cam != null && Cam.transform.position != camBasePos)
        {
            Cam.transform.position = camBasePos;
        }

        if (State != StateType.Playing) return;

        if (Hud != null && Director != null)
            Hud.SetBossHealth(Director.BossHealthFraction, Director.BossName);

        if (Director != null && Director.IsWaveFinished)
        {
            Director.Active = false;
            DeactivateAllProjectiles();
            if (Ufo != null) Ufo.gameObject.SetActive(false);
            wave++;
            UpdateHud();
            BeginWave($"WAVE {wave}", "GET READY…");
            return;
        }

        if (Ufo != null && !Ufo.IsActive)
        {
            ufoTimer -= Time.deltaTime;
            if (ufoTimer <= 0f)
            {
                if (Director == null || Director.AliveCount <= 50)
                {
                    int points = UfoPoints[Random.Range(0, UfoPoints.Length)];
                    Ufo.Spawn(HalfWidth, points);
                }
                else
                {
                    ScheduleUfo();
                }
            }
        }
    }
}
