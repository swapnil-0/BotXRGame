using UnityEngine;

/// <summary>
/// The player's hit points in Warehouse Escape.
///
/// A rogue robot's contact costs one HP and gives:
///   - a knockback: a short, decaying velocity away from the robot. The
///     virtual ship takes it through GhostBot.AddExternalVelocity; on the real
///     robot BotCommandMixer sends it on /cmd_vel instead of the stick.
///   - a stun: the stick is ignored for stunSeconds (virtual ship locked, real
///     robot holds still once the shove is over).
///   - invulnerability for invulnerableSeconds, shown by the ship blinking, so
///     one bump is one hit even if the robots pile in.
/// At 0 HP OnShutdown fires; ArenaRun handles the hold, penalty and reset.
///
/// Lives on the GameManager next to ArenaRun; the warehouse spawner finds it
/// with GetComponent, so there is no scene wiring.
/// </summary>
public class BotHealth : MonoBehaviour
{
    [Header("Hit points")]
    public int maxHp = 3;
    public float invulnerableSeconds = 1.5f;

    [Header("Hit reaction")]
    [Tooltip("Shove speed at the moment of impact, m/s. On the real robot this " +
             "is a real command - keep it gentle.")]
    public float knockbackSpeed = 0.25f;
    [Tooltip("Seconds for the shove to die away.")]
    public float knockbackSeconds = 0.35f;
    [Tooltip("Seconds the stick is ignored after a hit (includes the shove).")]
    public float stunSeconds = 0.7f;
    [Tooltip("Ship blink rate while invulnerable, flashes per second.")]
    public float blinkRate = 10f;

    [Header("Audio (optional)")]
    public AudioSource audioSource;
    public AudioClip hitClip;
    public AudioClip shutdownClip;

    public int Hp { get; private set; }
    public int HitsTaken { get; private set; }
    public bool IsInvulnerable => Time.time < invulnerableUntil;
    public bool IsStunned => Time.time < stunnedUntil;
    /// <summary>Seconds since the last hit; large when never hit. For HUD flashes.</summary>
    public float SinceLastHit => Time.time - lastHitTime;

    /// <summary>Current shove, world space, m/s. Zero when no shove is active.</summary>
    public Vector3 KnockbackVelocity
    {
        get
        {
            float t = (Time.time - lastHitTime) / Mathf.Max(knockbackSeconds, 0.01f);
            return t >= 1f ? Vector3.zero : knockDir * (knockbackSpeed * (1f - t));
        }
    }

    public event System.Action<int> OnHit;        // hp left
    public event System.Action OnShutdown;

    private float invulnerableUntil, stunnedUntil, lastHitTime = -999f;
    private Vector3 knockDir;
    private GhostBot ship;
    private Renderer[] shipRenderers;
    private bool lockedShip;

    void Awake() { Hp = maxHp; }

    /// <summary>
    /// Full health, no shove, visible ship. newRun also clears the hit count;
    /// a reboot after a shutdown keeps it, so the finish shows the whole run.
    /// </summary>
    public void Refill(GhostBot forShip, bool newRun = true)
    {
        if (forShip != null && forShip != ship)
        {
            SetShipVisible(true);   // restore the old ship before switching
            ship = forShip;
            // Only renderers that are on now: blinking must not switch on a
            // debug marker or anything else deliberately hidden.
            var list = new System.Collections.Generic.List<Renderer>();
            foreach (var r in ship.GetComponentsInChildren<Renderer>(true))
                if (r.enabled) list.Add(r);
            shipRenderers = list.ToArray();
        }
        Hp = maxHp;
        if (newRun) HitsTaken = 0;
        invulnerableUntil = stunnedUntil = 0f;
        lastHitTime = -999f;
        SetShipVisible(true);
        Unlock();
    }

    /// <summary>Wire to RogueBot.OnHit.</summary>
    public void TakeHit(RogueBot from, Vector3 awayDirection)
    {
        if (Hp <= 0 || IsInvulnerable) return;

        Hp--;
        HitsTaken++;
        lastHitTime = Time.time;
        invulnerableUntil = Time.time + invulnerableSeconds;
        stunnedUntil = Time.time + stunSeconds;
        awayDirection.y = 0f;
        knockDir = awayDirection.sqrMagnitude > 1e-6f ? awayDirection.normalized : Vector3.zero;

        if (ship != null && !ship.PoseDrivenExternally)
        {
            ship.MotionLocked = true;
            lockedShip = true;
        }

        Debug.LogFormat("[Rogue] hit by {0}: hp {1}/{2}", from != null ? from.name : "?", Hp, maxHp);

        if (Hp <= 0)
        {
            if (audioSource != null && shutdownClip != null) audioSource.PlayOneShot(shutdownClip);
            OnShutdown?.Invoke();
        }
        else
        {
            if (audioSource != null && hitClip != null) audioSource.PlayOneShot(hitClip);
            OnHit?.Invoke(Hp);
        }
    }

    void Update()
    {
        if (ship == null) return;

        // Virtual ship: the shove goes in as external velocity. In AprilTag mode
        // the ship's pose comes from the tag, so the mixer pushes the robot instead.
        Vector3 kb = KnockbackVelocity;
        if (kb != Vector3.zero && !ship.PoseDrivenExternally) ship.AddExternalVelocity(kb);

        if (lockedShip && !IsStunned) Unlock();

        if (IsInvulnerable && Hp > 0)
            SetShipVisible(Mathf.Repeat(Time.time * blinkRate, 1f) < 0.6f);
        else
            SetShipVisible(true);
    }

    private void Unlock()
    {
        // Only release a lock this script took - the arm also uses MotionLocked.
        if (lockedShip && ship != null) ship.MotionLocked = false;
        lockedShip = false;
    }

    private bool shipVisible = true;

    private void SetShipVisible(bool on)
    {
        if (on == shipVisible || shipRenderers == null) return;
        shipVisible = on;
        foreach (var r in shipRenderers) if (r != null) r.enabled = on;
    }

    /// <summary>"HP 2/3" for the HUD.</summary>
    public string HpText => string.Format("HP {0}/{1}", Mathf.Max(Hp, 0), maxHp);
}
