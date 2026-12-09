using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Warehouse Escape's course: the rogue robots inside the arena and the
/// warehouse dressing around it. ArenaPlacer calls Build instead of spawning
/// tornadoes when GameMode.Hazard is RogueBots.
///
/// The dressing stays OUTSIDE the arena rectangle. The real robot cannot see
/// virtual crates, so anything inside the course would be a wall the player
/// drives straight through - the arena itself stays clear floor, and only the
/// rogue robots move in it.
///
/// Every prop is fitted to a height in metres at spawn, so the FBX's own units
/// (Kenney's 1 m grid, Quaternius's export scale) never matter.
///
/// Lives on the GameManager with ArenaPlacer; the editor setup adds it and
/// fills its prefab lists.
/// </summary>
public class WarehouseSet : MonoBehaviour
{
    [Header("Rogue robots")]
    public GameObject rogueBotPrefab;
    public int rogueCount = 2;
    [Tooltip("Rogue robots on arenas under ~4 ft. The ship does not shrink with " +
             "the arena, so two robots in 3 ft leave nowhere to go.")]
    public int smallArenaRogueCount = 1;

    [Header("Dressing - outside the arena edges")]
    [Tooltip("Shelving, crates and machines lined up along both sides.")]
    public GameObject[] sideProps;
    [Tooltip("Exit door just past the finish line.")]
    public GameObject exitDoor;
    [Tooltip("Cones and warning signs either side of the exit.")]
    public GameObject[] exitMarkers;
    [Tooltip("Flat marking on the floor at the start.")]
    public GameObject startMarking;

    [Tooltip("Typical side-prop height, metres. Varied per prop.")]
    public float sidePropHeight = 0.28f;
    public Vector2 sideHeightVariation = new Vector2(0.7f, 1.15f);
    [Tooltip("Gap between the arena edge and the props, metres.")]
    public float edgeGap = 0.06f;
    [Tooltip("Space between neighbouring props, metres.")]
    public float propSpacing = 0.04f;
    public float exitDoorHeight = 0.40f;
    public float exitMarkerHeight = 0.12f;
    public float startMarkingWidth = 0.30f;
    [Tooltip("Extra yaw for every prop, if the kit's models face the wrong way.")]
    public float propYawOffset = 0f;

    /// <summary>Root of everything Build spawned; destroyed by Clear.</summary>
    public Transform Root { get; private set; }
    public IReadOnlyList<RogueBot> Rogues => rogues;
    private readonly List<RogueBot> rogues = new List<RogueBot>();

    public void Build(Vector3 origin, Vector3 forward, float size, float floorY,
                      Vector3 playerStart, BotHealth health)
    {
        Clear();
        Root = new GameObject("WarehouseSet").transform;

        forward.y = 0f;
        forward.Normalize();
        Vector3 right = Vector3.Cross(Vector3.up, forward).normalized;
        Vector3 floorOrigin = new Vector3(origin.x, floorY, origin.z);

        SpawnRogues(floorOrigin, forward, right, size, floorY, playerStart, health);
        DressSide(floorOrigin, forward, right, size, +1f);
        DressSide(floorOrigin, forward, right, size, -1f);
        DressExit(floorOrigin, forward, right, size);
        DressStart(playerStart, forward, floorY);

        Debug.LogFormat("[Warehouse] built: {0} rogue robots, {1} objects, arena {2:F2} m",
            rogues.Count, Root.childCount, size);
    }

    public void Clear()
    {
        rogues.Clear();
        if (Root != null) Destroy(Root.gameObject);
        Root = null;
    }

    /// <summary>Set every robot moving again (Restart after a finish).</summary>
    public void PowerUp()
    {
        foreach (var r in rogues) if (r != null) r.Resume();
    }

    /// <summary>Stop every robot, e.g. when the run is finished.</summary>
    public void PowerDown()
    {
        foreach (var r in rogues) if (r != null) r.PowerDown();
    }

    // ----------------------------------------------------------------- rogues

    private void SpawnRogues(Vector3 origin, Vector3 forward, Vector3 right, float size,
                             float floorY, Vector3 playerStart, BotHealth health)
    {
        if (rogueBotPrefab == null)
        {
            Debug.LogWarning("[Warehouse] no rogueBotPrefab - run Tools > BotXRGame > Set Up Warehouse Escape");
            return;
        }

        int count = size < 1.3f ? Mathf.Min(smallArenaRogueCount, rogueCount) : rogueCount;
        var ship = CollectibleCup.Ship;

        for (int i = 0; i < count; i++)
        {
            // Spread along the course, away from the start, facing anywhere.
            float fwd = Mathf.Lerp(0.45f, 0.85f, count == 1 ? 0.5f : i / (float)(count - 1));
            float side = Random.Range(-0.3f, 0.3f);
            Vector3 p = origin + forward * (fwd * size) + right * (side * size);

            var go = Instantiate(rogueBotPrefab, new Vector3(p.x, floorY, p.z),
                                 Quaternion.Euler(0f, Random.Range(0f, 360f), 0f), Root);
            go.name = "RogueBot_" + i;
            var rogue = go.GetComponent<RogueBot>();
            if (rogue == null) continue;

            if (ship != null) rogue.bot = ship;
            rogue.Init(origin, forward, size, floorY, playerStart);
            if (health != null) rogue.OnHit += health.TakeHit;
            rogues.Add(rogue);
        }
    }

    // --------------------------------------------------------------- dressing

    private void DressSide(Vector3 origin, Vector3 forward, Vector3 right, float size, float sign)
    {
        if (sideProps == null || sideProps.Length == 0) return;

        Vector3 outward = right * sign;
        float cursor = 0f;
        for (int n = 0; n < 24 && cursor < size; n++)
        {
            var prefab = sideProps[Random.Range(0, sideProps.Length)];
            if (prefab == null) continue;

            float h = sidePropHeight * Random.Range(sideHeightVariation.x, sideHeightVariation.y);
            // Face into the arena.
            var go = Place(prefab, origin, Quaternion.LookRotation(-outward, Vector3.up), h, true);
            if (go == null) continue;

            Bounds b = WorldBounds(go);
            float along = Mathf.Abs(Vector3.Dot(b.size, Abs(forward)));
            float depth = Mathf.Abs(Vector3.Dot(b.size, Abs(right)));
            if (cursor + along > size + 0.02f) { Destroy(go); break; }

            Vector3 at = origin
                       + forward * (cursor + along * 0.5f)
                       + outward * (size * 0.5f + edgeGap + depth * 0.5f);
            MoveBoundsCentreTo(go, at);
            cursor += along + propSpacing;
        }
    }

    private void DressExit(Vector3 origin, Vector3 forward, Vector3 right, float size)
    {
        Vector3 finish = origin + forward * size;

        if (exitDoor != null)
        {
            // Facing the player, just past the finish line.
            var door = Place(exitDoor, finish, Quaternion.LookRotation(-forward, Vector3.up), exitDoorHeight, true);
            if (door != null)
            {
                Bounds b = WorldBounds(door);
                float depth = Mathf.Abs(Vector3.Dot(b.size, Abs(forward)));
                MoveBoundsCentreTo(door, finish + forward * (edgeGap + depth * 0.5f));
            }
        }

        if (exitMarkers == null || exitMarkers.Length == 0) return;
        for (int s = -1; s <= 1; s += 2)
        {
            var prefab = exitMarkers[Random.Range(0, exitMarkers.Length)];
            if (prefab == null) continue;
            var go = Place(prefab, finish, Quaternion.LookRotation(-forward, Vector3.up), exitMarkerHeight, true);
            if (go != null)
                MoveBoundsCentreTo(go, finish + right * (s * size * 0.32f) + forward * edgeGap);
        }
    }

    private void DressStart(Vector3 start, Vector3 forward, float floorY)
    {
        if (startMarking == null) return;
        var go = Place(startMarking, new Vector3(start.x, floorY, start.z),
                       Quaternion.LookRotation(forward, Vector3.up), startMarkingWidth, false);
        if (go != null) MoveBoundsCentreTo(go, new Vector3(start.x, floorY, start.z));
    }

    // ---------------------------------------------------------------- helpers

    /// <summary>Instantiate, rotate, scale to a height (or footprint width) and stand on the floor.</summary>
    private GameObject Place(GameObject prefab, Vector3 at, Quaternion rot, float metres, bool byHeight)
    {
        var go = Instantiate(prefab, at, rot * Quaternion.Euler(0f, propYawOffset, 0f), Root);
        foreach (var c in go.GetComponentsInChildren<Collider>()) Destroy(c);

        Bounds b = WorldBounds(go);
        float measured = byHeight ? b.size.y : Mathf.Max(b.size.x, b.size.z);
        if (measured < 1e-4f) { Destroy(go); return null; }

        go.transform.localScale *= metres / measured;
        return go;
    }

    /// <summary>
    /// Put the object's visible footprint centre at 'at', with its bottom on
    /// at.y. Pivots differ between models, so the bounds are what we place.
    /// </summary>
    private static void MoveBoundsCentreTo(GameObject go, Vector3 at)
    {
        Bounds b = WorldBounds(go);
        Vector3 bottomCentre = new Vector3(b.center.x, b.min.y, b.center.z);
        go.transform.position += at - bottomCentre;
    }

    private static Bounds WorldBounds(GameObject go)
    {
        var rs = go.GetComponentsInChildren<Renderer>();
        if (rs.Length == 0) return new Bounds(go.transform.position, Vector3.zero);
        Bounds b = rs[0].bounds;
        for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
        return b;
    }

    private static Vector3 Abs(Vector3 v) => new Vector3(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z));
}
