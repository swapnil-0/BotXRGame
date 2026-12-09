using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// A malfunctioning warehouse robot - the Warehouse Escape hazard, standing in
/// for the tornado.
///
/// It wanders the arena with no plan: drives to a random point, then glitches.
/// Glitches are what make it read as broken rather than as a patrol - it stalls
/// and shakes, spins on the spot, reverses for no reason, or lunges at full
/// speed. Every few decisions it lunges at where the player IS, so standing
/// still is never fully safe.
///
/// No force field. The tornado pulled; this one only matters on contact. When
/// the player's ship (or the real robot it hovers over, in AprilTag mode) comes
/// inside hitRadius, OnHit fires with the direction to shove the player. Damage,
/// invulnerability and the shove itself belong to BotHealth.
///
/// The arena bounds come from Init, called by WarehouseSet at spawn; until then
/// the robot stands still.
/// </summary>
public class RogueBot : MonoBehaviour
{
    public enum Mode { Idle, Cruise, Stall, Spin, Reverse, Lunge }

    [Header("Target")]
    [Tooltip("Left empty, the ship registered by the placer is used.")]
    public GhostBot bot;

    [Header("Model")]
    [Tooltip("The visual. Shaken during a stall, so keep it a child of this object.")]
    public Transform model;
    [Tooltip("Optional. Plays Idle / Run / Punch / Glitch states if they exist.")]
    public Animator animator;
    [Tooltip("Model height in metres after fitting. JetRover-sized by default.")]
    public float targetHeight = 0.22f;
    [Tooltip("Extra yaw if the model's front is not its +Z.")]
    public float modelYawOffset = 0f;

    [Header("Movement - fractions of arena size, per second")]
    public float cruiseSpeedFraction = 0.12f;
    public float lungeSpeedFraction = 0.30f;
    [Tooltip("Degrees per second when turning toward a heading.")]
    public float turnRate = 240f;
    [Tooltip("Stay this far (fraction of arena) inside the edges.")]
    [Range(0f, 0.3f)] public float edgeInset = 0.08f;
    [Tooltip("Never pick a waypoint this close (metres) to the start point, so " +
             "the player is not hit before they can move.")]
    public float startClearance = 0.30f;

    [Header("Glitches")]
    [Tooltip("Chance, per decision, that the next move is a glitch rather than a cruise.")]
    [Range(0f, 1f)] public float glitchChance = 0.45f;
    [Tooltip("Chance a lunge is aimed at the player instead of a random point.")]
    [Range(0f, 1f)] public float chaseChance = 0.35f;
    public Vector2 stallSeconds = new Vector2(0.4f, 1.4f);
    public Vector2 spinSeconds = new Vector2(0.6f, 1.5f);
    public float spinDegreesPerSecond = 540f;
    public float reverseSeconds = 0.8f;
    [Tooltip("Model jitter during a stall, metres.")]
    public float shakeAmplitude = 0.008f;

    [Header("Contact")]
    [Tooltip("Centre-to-centre distance, metres, that counts as a collision. " +
             "Absolute, because the ship is a fixed physical size.")]
    public float hitRadius = 0.14f;
    [Tooltip("Seconds before this robot can hit again.")]
    public float hitCooldown = 1.0f;
    [Tooltip("Optional sparks, played on every hit and on some glitches.")]
    public ParticleSystem sparks;
    [Tooltip("Optional ring on the floor showing hitRadius.")]
    public Transform dangerRing;

    /// <summary>Raised on contact: the robot, and the flat direction to shove the player.</summary>
    public event System.Action<RogueBot, Vector3> OnHit;

    /// <summary>Every live rogue robot, for the HUD and the stand-down.</summary>
    public static readonly List<RogueBot> Active = new List<RogueBot>();

    // --- telemetry ------------------------------------------------------
    public Mode CurrentMode { get; private set; } = Mode.Idle;
    public float LastDistance { get; private set; } = float.PositiveInfinity;

    private Vector3 origin, forward, right, startPoint;
    private float size, floorY;
    private bool initialised;

    private Vector3 waypoint;
    private float modeTimer;
    private float nextHitTime;
    private float speedScale = 1f;
    private Vector3 modelHome;
    private string animState = "";

    void OnEnable() { if (!Active.Contains(this)) Active.Add(this); }
    void OnDisable() { Active.Remove(this); }

    /// <summary>Give the robot its arena. Called once by the spawner.</summary>
    public void Init(Vector3 arenaOrigin, Vector3 arenaForward, float arenaSize,
                     float arenaFloorY, Vector3 playerStart)
    {
        origin = arenaOrigin;
        forward = arenaForward.normalized;
        right = Vector3.Cross(Vector3.up, forward).normalized;
        size = arenaSize;
        floorY = arenaFloorY;
        startPoint = playerStart;
        speedScale = Random.Range(0.85f, 1.15f);   // two robots never move in step

        FitModel();
        if (dangerRing != null)
            dangerRing.localScale = new Vector3(hitRadius * 2f, dangerRing.localScale.y, hitRadius * 2f);

        initialised = true;
        Decide();
    }

    void Start()
    {
        if (bot == null) bot = CollectibleCup.Ship;
    }

    void Update()
    {
        if (!initialised) return;

        float dt = Time.deltaTime;
        modeTimer -= dt;

        switch (CurrentMode)
        {
            case Mode.Cruise: DriveTo(waypoint, cruiseSpeedFraction * size * speedScale, dt); break;
            case Mode.Lunge: DriveTo(waypoint, lungeSpeedFraction * size * speedScale, dt); break;
            case Mode.Reverse: Translate(-Flat(transform.forward) * (cruiseSpeedFraction * size), dt); break;
            case Mode.Spin: transform.Rotate(0f, spinDegreesPerSecond * dt, 0f, Space.World); break;
            case Mode.Stall: Shake(); break;
        }
        if (CurrentMode != Mode.Stall && model != null) model.localPosition = modelHome;

        bool arrived = (CurrentMode == Mode.Cruise || CurrentMode == Mode.Lunge)
                       && FlatDistance(transform.position, waypoint) < 0.03f;
        if (arrived || modeTimer <= 0f) Decide();

        CheckContact();
    }

    // ------------------------------------------------------------ behaviour

    private void Decide()
    {
        if (Random.value < glitchChance)
        {
            float r = Random.value;
            if (r < 0.35f) Enter(Mode.Stall, Random.Range(stallSeconds.x, stallSeconds.y));
            else if (r < 0.60f) Enter(Mode.Spin, Random.Range(spinSeconds.x, spinSeconds.y));
            else if (r < 0.80f) Enter(Mode.Reverse, reverseSeconds);
            else
            {
                waypoint = (bot != null && Random.value < chaseChance) ? Clamp(bot.Center) : RandomPoint();
                Enter(Mode.Lunge, 3f);
            }
            if (sparks != null && CurrentMode != Mode.Lunge && Random.value < 0.5f) sparks.Play();
        }
        else
        {
            waypoint = RandomPoint();
            Enter(Mode.Cruise, 6f);   // timeout, in case a wall stops it short
        }
    }

    private void Enter(Mode m, float seconds)
    {
        CurrentMode = m;
        modeTimer = seconds;
        switch (m)
        {
            case Mode.Cruise:
            case Mode.Lunge:
            case Mode.Reverse: Play("Run"); break;
            case Mode.Spin:
            case Mode.Stall: Play("Glitch"); break;
            default: Play("Idle"); break;
        }
        if (animator != null) animator.speed = m == Mode.Lunge ? 1.6f : 1f;
    }

    private void DriveTo(Vector3 target, float speed, float dt)
    {
        Vector3 to = target - transform.position;
        to.y = 0f;
        if (to.sqrMagnitude < 1e-6f) return;

        // Turn first, then move - a robot that slides sideways reads as a
        // sprite, not a machine.
        Quaternion want = Quaternion.LookRotation(to.normalized, Vector3.up);
        transform.rotation = Quaternion.RotateTowards(transform.rotation, want, turnRate * dt);
        if (Quaternion.Angle(transform.rotation, want) < 35f)
            Translate(Flat(transform.forward) * speed, dt);
    }

    private void Translate(Vector3 velocity, float dt)
    {
        Vector3 p = Clamp(transform.position + velocity * dt);
        p.y = floorY;
        transform.position = p;
    }

    private void Shake()
    {
        if (model == null) return;
        model.localPosition = modelHome + new Vector3(
            Random.Range(-shakeAmplitude, shakeAmplitude), 0f,
            Random.Range(-shakeAmplitude, shakeAmplitude));
    }

    private void CheckContact()
    {
        if (bot == null) { LastDistance = float.PositiveInfinity; return; }

        // Center, not transform.position - the ship's pivot is off its mesh
        // (same trap the tornado hit).
        Vector3 away = bot.Center - transform.position;
        away.y = 0f;
        LastDistance = away.magnitude;

        if (LastDistance > hitRadius || Time.time < nextHitTime) return;
        nextHitTime = Time.time + hitCooldown;

        Vector3 dir = LastDistance > 1e-4f ? away / LastDistance : Flat(transform.forward);
        if (sparks != null) sparks.Play();

        // Back off after a hit so it does not sit on the player, swinging as
        // it goes (Punch after Enter, or Enter's Run would replace it).
        Enter(Mode.Reverse, reverseSeconds);
        Play("Punch");

        OnHit?.Invoke(this, dir);
    }

    /// <summary>Freeze in place, e.g. once the run is finished.</summary>
    public void PowerDown()
    {
        Enter(Mode.Idle, float.PositiveInfinity);
        initialised = false;
        if (model != null) model.localPosition = modelHome;
    }

    /// <summary>Undo PowerDown. Does nothing before Init.</summary>
    public void Resume()
    {
        if (initialised || size <= 0f) return;
        initialised = true;
        Decide();
    }

    // ---------------------------------------------------------------- helpers

    private Vector3 RandomPoint()
    {
        for (int i = 0; i < 12; i++)
        {
            float side = Random.Range(-0.5f + edgeInset, 0.5f - edgeInset);
            float fwd = Random.Range(edgeInset, 1f - edgeInset);
            Vector3 p = origin + right * (side * size) + forward * (fwd * size);
            if (FlatDistance(p, startPoint) >= startClearance) return new Vector3(p.x, floorY, p.z);
        }
        Vector3 mid = origin + forward * (size * 0.5f);
        return new Vector3(mid.x, floorY, mid.z);
    }

    private Vector3 Clamp(Vector3 p)
    {
        Vector3 rel = p - origin;
        float side = Mathf.Clamp(Vector3.Dot(rel, right), (-0.5f + edgeInset) * size, (0.5f - edgeInset) * size);
        float fwd = Mathf.Clamp(Vector3.Dot(rel, forward), edgeInset * size, (1f - edgeInset) * size);
        Vector3 q = origin + right * side + forward * fwd;
        return new Vector3(q.x, floorY, q.z);
    }

    /// <summary>Scale the model to targetHeight and stand it on the floor, whatever the FBX's units.</summary>
    private void FitModel()
    {
        if (model == null) return;
        model.localRotation = Quaternion.Euler(0f, modelYawOffset, 0f);

        var rs = model.GetComponentsInChildren<Renderer>();
        if (rs.Length == 0) { modelHome = model.localPosition; return; }

        Bounds b = rs[0].bounds;
        foreach (var r in rs) b.Encapsulate(r.bounds);
        float k = b.size.y > 1e-4f ? targetHeight / b.size.y : 1f;
        model.localScale *= k;

        // Bounds are not refreshed until the next render (skinned meshes), so
        // work out the scaled bottom instead of re-measuring: scaling about the
        // pivot moves every point's height from the pivot by the same factor.
        float pivotY = model.position.y;
        float bottom = pivotY + (b.min.y - pivotY) * k;
        model.position += Vector3.up * (transform.position.y - bottom);
        modelHome = model.localPosition;
    }

    private void Play(string state)
    {
        if (animator == null || animator.runtimeAnimatorController == null || state == animState) return;
        int hash = Animator.StringToHash(state);
        if (!animator.HasState(0, hash)) return;
        animator.CrossFadeInFixedTime(hash, 0.12f);
        animState = state;
    }

    private static Vector3 Flat(Vector3 v)
    {
        v.y = 0f;
        return v.sqrMagnitude < 1e-6f ? Vector3.forward : v.normalized;
    }

    private static float FlatDistance(Vector3 a, Vector3 b)
    {
        a.y = 0f; b.y = 0f;
        return Vector3.Distance(a, b);
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 0.3f, 0.2f, 0.8f);
        Gizmos.DrawWireSphere(transform.position, hitRadius);
    }
}
