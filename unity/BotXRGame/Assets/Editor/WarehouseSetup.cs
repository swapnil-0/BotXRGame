using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Tools > BotXRGame > Set Up Warehouse Escape.
///
///  1. Robot FBX (Quaternius): Generic rig, looping idle/run/glitch clips.
///  2. Assets/Prefabs/Generated/RogueBot.controller - Idle, Run, Punch, Glitch
///     states picked from the FBX's clips by name. Regenerated every run.
///  3. Assets/Prefabs/Generated/RogueBot.prefab - RogueBot + model + danger
///     ring + sparks. Regenerated every run, like the Tornado prefab.
///  4. GameManager (the ArenaPlacer's object) gets WarehouseSet and BotHealth,
///     with the prefab and Kenney props filled in - EMPTY fields only, so
///     hand-tuned lists survive a re-run.
///
/// The menu rows come from ExperienceCatalog via Wire Session Flow.
/// BatchBuild.SetUp runs this.
/// </summary>
public static class WarehouseSetup
{
    private const string RobotFbx = "Assets/ThirdParty/Quaternius_Robot/Robot.fbx";
    private const string KenneyDir = "Assets/ThirdParty/Kenney_FactoryKit";
    private const string GenDir = "Assets/Prefabs/Generated";
    private const string MatDir = "Assets/Materials/Generated";
    private const string ControllerPath = GenDir + "/RogueBot.controller";
    private const string PrefabPath = GenDir + "/RogueBot.prefab";

    private static readonly string[] SideProps =
    {
        "box-large", "box-wide", "box-long", "box-small", "machine", "machine-window",
        "hopper-square", "scanner-high", "robot-arm-a", "structure-yellow-medium",
    };
    private static readonly string[] ExitMarkers = { "cone", "warning-traffic" };
    private const string ExitDoor = "door-wide-open";
    private const string StartMarking = "indicator-special-lines";

    [MenuItem("Tools/BotXRGame/Set Up Warehouse Escape", false, 47)]
    public static void SetUp()
    {
        var done = new List<string>();
        var problems = new List<string>();

        EnsureFolder(GenDir);
        EnsureFolder(MatDir);

        // ------------------------------------------------------------ robot
        var controller = ConfigureRobot(done, problems);
        var prefab = BuildRoguePrefab(controller, done, problems);

        // ------------------------------------------------------- scene wiring
        var placer = Object.FindAnyObjectByType<ArenaPlacer>(FindObjectsInactive.Include);
        if (placer == null)
        {
            problems.Add("No ArenaPlacer in the scene - nothing to attach WarehouseSet to");
        }
        else
        {
            var set = GetOrAdd<WarehouseSet>(placer.gameObject);
            GetOrAdd<BotHealth>(placer.gameObject);
            done.Add("WarehouseSet + BotHealth on " + placer.name);

            var so = new SerializedObject(set);
            FillRef(so, "rogueBotPrefab", prefab);
            FillRef(so, "exitDoor", Kenney(ExitDoor, problems));
            FillRef(so, "startMarking", Kenney(StartMarking, problems));
            FillArray(so, "sideProps", SideProps.Select(n => Kenney(n, problems)));
            FillArray(so, "exitMarkers", ExitMarkers.Select(n => Kenney(n, problems)));
            so.ApplyModifiedProperties();
            done.Add("Rogue prefab and Kenney props filled (empty fields only)");
        }

        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        AssetDatabase.SaveAssets();

        var msg = "Done:\n- " + string.Join("\n- ", done);
        if (problems.Count > 0) msg += "\n\nCheck:\n- " + string.Join("\n- ", problems);
        msg += "\n\nRun Wire Session Flow for the two Warehouse Escape menu rows, then save the scene.";

        Debug.Log("[Warehouse setup] " + msg.Replace("\n", " "));
        if (!Application.isBatchMode) EditorUtility.DisplayDialog("Set Up Warehouse Escape", msg, "OK");
    }

    // ===================================================================== robot

    private static AnimatorController ConfigureRobot(List<string> done, List<string> problems)
    {
        var importer = AssetImporter.GetAtPath(RobotFbx) as ModelImporter;
        if (importer == null)
        {
            problems.Add("Robot model missing: " + RobotFbx);
            return null;
        }

        bool changed = false;
        if (importer.animationType != ModelImporterAnimationType.Generic)
        {
            importer.animationType = ModelImporterAnimationType.Generic;
            changed = true;
        }

        // Loop the clips that play for a while. Only when nobody has
        // customised the clip list - a hand-edited one is left alone.
        if (importer.clipAnimations == null || importer.clipAnimations.Length == 0)
        {
            var clips = importer.defaultClipAnimations;
            foreach (var c in clips)
                c.loopTime = Matches(c.name, "idle", "run", "walk", "danc");
            importer.clipAnimations = clips;
            changed = true;
        }
        if (changed)
        {
            importer.SaveAndReimport();
            done.Add("Robot FBX: Generic rig, looping idle/run/dance");
        }

        var all = AssetDatabase.LoadAllAssetsAtPath(RobotFbx).OfType<AnimationClip>()
                               .Where(c => !c.name.StartsWith("__preview__")).ToList();
        if (all.Count == 0)
        {
            problems.Add("No animation clips in " + RobotFbx + " - rogue robots will slide unanimated");
            return null;
        }

        var states = new (string state, AnimationClip clip)[]
        {
            ("Idle", Pick(all, "idle")),
            ("Run", Pick(all, "run", "walk")),
            ("Punch", Pick(all, "punch", "attack")),
            ("Glitch", Pick(all, "danc", "no", "jump", "yes")),
        };

        AssetDatabase.DeleteAsset(ControllerPath);
        var ctrl = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
        var sm = ctrl.layers[0].stateMachine;
        foreach (var (state, clip) in states)
        {
            if (clip == null) { problems.Add("No clip for " + state + " (clips: " + string.Join(", ", all.Select(c => c.name)) + ")"); continue; }
            var s = sm.AddState(state);
            s.motion = clip;
            if (state == "Idle") sm.defaultState = s;
        }
        done.Add("RogueBot.controller: " + string.Join(", ", states.Where(s => s.clip != null)
                                                               .Select(s => s.state + "=" + s.clip.name)));
        return ctrl;
    }

    private static GameObject BuildRoguePrefab(AnimatorController ctrl, List<string> done, List<string> problems)
    {
        var model = AssetDatabase.LoadAssetAtPath<GameObject>(RobotFbx);
        var root = new GameObject("RogueBot");
        var rogue = root.AddComponent<RogueBot>();

        Transform modelT = null;
        Animator anim = null;
        if (model != null)
        {
            var m = (GameObject)PrefabUtility.InstantiatePrefab(model);
            m.name = "Model";
            m.transform.SetParent(root.transform, false);
            foreach (var c in m.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
            modelT = m.transform;

            anim = m.GetComponent<Animator>();
            if (anim == null) anim = m.AddComponent<Animator>();
            anim.runtimeAnimatorController = ctrl;
            anim.applyRootMotion = false;
            anim.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
        }
        else problems.Add("Robot model missing - RogueBot prefab has no visual");

        // Floor ring at the hit radius, so the danger zone is readable in
        // passthrough. RogueBot.Init sizes it.
        var ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        ring.name = "DangerRing";
        Object.DestroyImmediate(ring.GetComponent<Collider>());
        ring.transform.SetParent(root.transform, false);
        ring.transform.localPosition = new Vector3(0f, 0.002f, 0f);
        ring.transform.localScale = new Vector3(0.28f, 0.001f, 0.28f);
        ring.GetComponent<Renderer>().sharedMaterial =
            TransparentMaterial("RogueDangerRing", new Color(1f, 0.25f, 0.15f, 0.25f));

        var sparks = BuildSparks(root.transform);

        var so = new SerializedObject(rogue);
        so.FindProperty("model").objectReferenceValue = modelT;
        so.FindProperty("animator").objectReferenceValue = anim;
        so.FindProperty("dangerRing").objectReferenceValue = ring.transform;
        so.FindProperty("sparks").objectReferenceValue = sparks;
        so.ApplyModifiedPropertiesWithoutUndo();

        var prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        Object.DestroyImmediate(root);
        done.Add("RogueBot prefab: " + PrefabPath);
        return prefab;
    }

    private static ParticleSystem BuildSparks(Transform parent)
    {
        var go = new GameObject("Sparks");
        go.transform.SetParent(parent, false);
        go.transform.localPosition = new Vector3(0f, 0.12f, 0f);

        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = ps.main;
        main.playOnAwake = false;
        main.loop = false;
        main.duration = 0.3f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.2f, 0.45f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.4f, 1.0f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.006f, 0.014f);
        main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.85f, 0.3f), new Color(1f, 0.4f, 0.1f));
        main.gravityModifier = 1.5f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 60;

        var emission = ps.emission;
        emission.rateOverTime = 0f;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 30) });

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = 0.03f;

        // A material ASSET, so the shader is in the build (CLAUDE.md rule 6).
        var r = go.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = ParticleMaterial("RogueSparks");
        return ps;
    }

    // ================================================================= helpers

    private static GameObject Kenney(string name, List<string> problems)
    {
        string path = KenneyDir + "/" + name + ".fbx";
        var go = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (go == null) problems.Add("Missing prop " + path);
        return go;
    }

    private static AnimationClip Pick(List<AnimationClip> clips, params string[] keys)
    {
        foreach (var k in keys)
            foreach (var c in clips)
                if (Matches(c.name, k)) return c;
        return null;
    }

    /// <summary>
    /// Word match on the clip's last name segment. Keys of 3+ letters match a
    /// word's start ("run" finds "Robot_Running"); shorter keys must be the
    /// whole word, so "no" matches "Robot|No" but not "Robot|Normal".
    /// </summary>
    private static bool Matches(string clipName, params string[] keys)
    {
        string n = clipName.ToLowerInvariant();
        int cut = Mathf.Max(n.LastIndexOf('|'), n.LastIndexOf(':'));
        if (cut >= 0) n = n.Substring(cut + 1);
        var words = n.Split('_', ' ', '-', '.');
        foreach (var k in keys)
            foreach (var w in words)
                if (w == k || (k.Length >= 3 && w.StartsWith(k))) return true;
        return false;
    }

    private static void FillRef(SerializedObject so, string field, Object value)
    {
        var p = so.FindProperty(field);
        if (p != null && p.objectReferenceValue == null && value != null) p.objectReferenceValue = value;
    }

    private static void FillArray(SerializedObject so, string field, IEnumerable<GameObject> values)
    {
        var p = so.FindProperty(field);
        if (p == null || p.arraySize > 0) return;
        var list = values.Where(v => v != null).ToList();
        p.arraySize = list.Count;
        for (int i = 0; i < list.Count; i++) p.GetArrayElementAtIndex(i).objectReferenceValue = list[i];
    }

    private static T GetOrAdd<T>(GameObject go) where T : Component
    {
        var c = go.GetComponent<T>();
        if (c == null) c = Undo.AddComponent<T>(go);
        return c;
    }

    private static Material TransparentMaterial(string name, Color colour)
    {
        string path = MatDir + "/" + name + ".mat";
        var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (existing != null) return existing;

        var mat = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { name = name };
        mat.SetColor("_BaseColor", colour);
        mat.SetFloat("_Surface", 1f);
        mat.SetFloat("_Blend", 0f);
        mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        mat.SetFloat("_ZWrite", 0f);
        mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        mat.renderQueue = (int)RenderQueue.Transparent;
        AssetDatabase.CreateAsset(mat, path);
        return mat;
    }

    private static Material ParticleMaterial(string name)
    {
        string path = MatDir + "/" + name + ".mat";
        var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (existing != null) return existing;

        var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit")
                     ?? Shader.Find("Universal Render Pipeline/Unlit");
        var mat = new Material(shader) { name = name };
        mat.SetColor("_BaseColor", Color.white);
        AssetDatabase.CreateAsset(mat, path);
        return mat;
    }

    private static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        var parts = path.Split('/');
        string current = parts[0];
        for (int i = 1; i < parts.Length; i++)
        {
            string next = current + "/" + parts[i];
            if (!AssetDatabase.IsValidFolder(next)) AssetDatabase.CreateFolder(current, parts[i]);
            current = next;
        }
    }
}
