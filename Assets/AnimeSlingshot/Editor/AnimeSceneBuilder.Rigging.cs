using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.Animations.Rigging;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

/// <summary>Turns a character modelled from parts into a skinned, animated and ragdoll-ready one.</summary>
public static partial class AnimeSceneBuilder
{
    /// <summary>Skeleton under construction. Every bone has no rotation in the bind pose, so its axes are the character's axes (front is -Z).</summary>
    class Puppet
    {
        public Enemy enemy;
        public Transform vis, skeleton, panic, ko;
        public readonly Dictionary<string, Transform> bones = new Dictionary<string, Transform>();
        public readonly Dictionary<string, Vector3> bind = new Dictionary<string, Vector3>(), bindLocal = new Dictionary<string, Vector3>();
        public readonly List<string> order = new List<string>();

        public bool Has(string bone) => bones.ContainsKey(bone);

        public void Bone(string name, string parent, Vector3 at)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent == null ? skeleton : bones[parent], false);
            t.position = vis.TransformPoint(at);
            t.rotation = vis.rotation;
            bones[name] = t;
            bind[name] = at;
            bindLocal[name] = t.localPosition;
            order.Add(name);
        }

        /// <summary>Same joint on both sides; x is given for the right side.</summary>
        public void Pair(string name, string parent, Vector3 at)
        {
            foreach (string s in new[] { "L", "R" })
                Bone(name + s, parent == null ? null : Has(parent + s) ? parent + s : parent, new Vector3(s == "L" ? -at.x : at.x, at.y, at.z));
        }

        /// <summary>Position of a bone in character space, as currently posed.</summary>
        public Vector3 At(string bone) => vis.InverseTransformPoint(bones[bone].position);
        public Quaternion Turn(string bone) => Quaternion.Inverse(vis.rotation) * bones[bone].rotation;
        public void SetTurn(string bone, Quaternion q) => bones[bone].rotation = vis.rotation * q;

        public void Rest()
        {
            foreach (string b in order)
            {
                bones[b].localPosition = bindLocal[b];
                bones[b].localRotation = Quaternion.identity;
                bones[b].localScale = Vector3.one;
            }
        }
    }

    /// <summary>Bones along a line; vertices blend smoothly from one to the next around each joint.</summary>
    class Chain
    {
        public string[] bones;
        public Vector3[] points; // bones.Length + 1: start, the joints between neighbours, end

        public (int, int, float) Weigh(Vector3 p)
        {
            if (bones.Length == 1) return (0, 0, 0);
            float best = float.MaxValue, along = 0, run = 0;
            var at = new float[points.Length];
            for (int i = 0; i < points.Length - 1; i++)
            {
                Vector3 d = points[i + 1] - points[i];
                float length = Mathf.Max(d.magnitude, 1e-4f), f = Mathf.Clamp01(Vector3.Dot(p - points[i], d) / (length * length));
                float distance = (points[i] + d * f - p).sqrMagnitude;
                if (distance < best) { best = distance; along = run + f * length; }
                run += length;
                at[i + 1] = run;
            }
            int near = 1;
            for (int i = 2; i < bones.Length; i++) if (Mathf.Abs(at[i] - along) < Mathf.Abs(at[near] - along)) near = i;
            float soft = 0.45f * Mathf.Min(at[near] - at[near - 1], at[near + 1] - at[near]);
            float k = Mathf.Clamp01((along - at[near]) / (2 * Mathf.Max(soft, 1e-4f)) + 0.5f);
            return (near - 1, near, k * k * (3 - 2 * k));
        }
    }

    static Chain Rigid(string bone) => new Chain { bones = new[] { bone } };

    /// <summary>Chain whose joints are the bones' own positions.</summary>
    static Chain Along(Puppet p, Vector3 end, params string[] bones) => new Chain { bones = bones, points = bones.Select(b => p.bind[b]).Append(end).ToArray() };

    static Puppet NewPuppet(string name, float facing)
    {
        var go = new GameObject(name);
        var col = go.AddComponent<BoxCollider>();
        col.size = new Vector3(0.86f, 2.0f, 0.8f);
        col.center = new Vector3(0, 1f, 0);
        var rb = go.AddComponent<Rigidbody>();
        rb.mass = 2f;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        var p = new Puppet { enemy = go.AddComponent<Enemy>() };
        p.enemy.facing = facing;
        p.vis = Empty("Model", go.transform).transform;
        p.skeleton = Empty("Skeleton", p.vis).transform;
        p.panic = Empty("Panic Face", p.vis).transform;
        p.ko = Empty("KO Face", p.vis).transform;
        return p;
    }

    /// <summary>
    /// Bakes all modelled parts into three skinned meshes: body, living face and knocked-out face.
    /// A part named "Wart@Head" rides on that bone; the character's own rules place the rest.
    /// </summary>
    static void Skin(Puppet p, Func<string, Vector3, Chain> assign)
    {
        var groups = new (string name, Transform root)[] { ("Body", null), ("Face", p.panic), ("KO", p.ko) };
        var filters = p.vis.GetComponentsInChildren<MeshFilter>(true);
        p.Bone("Sweat", "Head", p.vis.InverseTransformPoint(filters.First(f => f.name == "Sweat").transform.position));
        var boneList = p.order.Select(b => p.bones[b]).ToArray();
        var poses = boneList.Select(b => b.worldToLocalMatrix * p.vis.localToWorldMatrix).ToArray();
        foreach (var (group, rootT) in groups)
        {
            var verts = new List<Vector3>(); var normals = new List<Vector3>(); var smooth = new List<Vector4>();
            var uvs = new List<Vector2>(); var colors = new List<Color>(); var weights = new List<BoneWeight>();
            var tris = new Dictionary<Material, List<int>>();
            foreach (var f in filters)
            {
                bool inPanic = f.transform.IsChildOf(p.panic), inKo = f.transform.IsChildOf(p.ko);
                if (rootT == p.panic != inPanic || rootT == p.ko != inKo) continue;
                Mesh m = f.sharedMesh;
                Matrix4x4 to = p.vis.worldToLocalMatrix * f.transform.localToWorldMatrix, nm = to.inverse.transpose;
                Chain chain = f.name == "Sweat" ? Rigid("Sweat") : f.name.Contains("@") ? Rigid(f.name.Substring(f.name.IndexOf('@') + 1)) : assign(f.name, to.MultiplyPoint3x4(m.bounds.center));
                int start = verts.Count;
                var mv = m.vertices; var mn = m.normals; var mt = m.tangents; var mu = m.uv; var mc = m.colors;
                for (int i = 0; i < mv.Length; i++)
                {
                    Vector3 v = to.MultiplyPoint3x4(mv[i]);
                    verts.Add(v);
                    normals.Add(nm.MultiplyVector(mn[i]).normalized);
                    smooth.Add(nm.MultiplyVector(mt[i]).normalized);
                    uvs.Add(mu[i]);
                    colors.Add(mc[i]);
                    var (a, b, k) = chain.Weigh(v);
                    weights.Add(new BoneWeight { boneIndex0 = p.order.IndexOf(chain.bones[a]), weight0 = 1 - k, boneIndex1 = p.order.IndexOf(chain.bones[b]), weight1 = k });
                }
                var mat = f.GetComponent<MeshRenderer>().sharedMaterial;
                if (!tris.TryGetValue(mat, out var list)) tris[mat] = list = new List<int>();
                int[] t = m.triangles;
                bool mirrored = to.determinant < 0;
                for (int i = 0; i < t.Length; i += 3)
                {
                    list.Add(start + t[i]);
                    list.Add(start + t[mirrored ? i + 2 : i + 1]);
                    list.Add(start + t[mirrored ? i + 1 : i + 2]);
                }
            }

            string key = p.enemy.name + group;
            var mesh = new Mesh { name = key, indexFormat = verts.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            mesh.SetVertices(verts);
            mesh.SetNormals(normals);
            mesh.SetTangents(smooth);
            mesh.SetUVs(0, uvs);
            mesh.SetUVs(2, verts); // rest pose, so painted grain stays glued to bending limbs
            mesh.SetColors(colors);
            mesh.boneWeights = weights.ToArray();
            mesh.bindposes = poses;
            mesh.subMeshCount = tris.Count;
            int sub = 0;
            foreach (var list in tris.Values) mesh.SetTriangles(list, sub++);
            mesh.RecalculateBounds();

            var skin = Empty(group, p.vis).AddComponent<SkinnedMeshRenderer>();
            skin.sharedMesh = Save(mesh, $"{Root}/Meshes/{key}.asset");
            skin.sharedMaterials = tris.Keys.ToArray();
            skin.bones = boneList;
            skin.rootBone = p.bones["Hips"];
            skin.localBounds = new Bounds(Vector3.up * 0.4f, Vector3.one * 3.4f);
            skin.quality = SkinQuality.Bone2;
            if (group == "Face") p.enemy.panicFace = skin.gameObject;
            if (group == "KO") p.enemy.koFace = skin.gameObject;
        }
        foreach (Transform child in p.vis.Cast<Transform>().ToArray())
            if (child != p.skeleton && !child.GetComponent<SkinnedMeshRenderer>()) Object.DestroyImmediate(child.gameObject);
        p.enemy.koFace.SetActive(false);
    }

    // ------------------------------------------------------------------ posing

    enum J { Hips, HipsTurn, Spine, Chest, Head, HandL, HandR, PalmL, PalmR, FinL, FinR, FootL, FootR, ToeL, ToeR, Face, Pupil, Tail, Nose, Tyre, Body, Count }

    /// <summary>
    /// One frame of acting. Feet are offsets on the ground, hands are offsets carried by the chest, the rest are angles:
    /// +x leans back or lifts the toes, +y turns to the character's right, +z tips toward the character's right.
    /// Face is mouth opening, eyelids, mouth width; Body is stretch and throat.
    /// </summary>
    class Pose
    {
        readonly Vector3[] v = new Vector3[(int)J.Count];
        public ref Vector3 this[J j] => ref v[(int)j];

        public Pose() { this[J.Face] = new Vector3(0.4f, 1, 1); }

        public static Pose Mix(Pose a, Pose b, float k)
        {
            var p = new Pose();
            for (int i = 0; i < p.v.Length; i++) p.v[i] = Vector3.LerpUnclamped(a.v[i], b.v[i], k);
            return p;
        }
    }

    static void Apply(Puppet p, Pose pose)
    {
        p.Rest();
        Transform B(string b) => p.bones[b];
        void Turn(string b, Vector3 euler) { if (p.Has(b)) B(b).localRotation = Quaternion.Euler(euler); }

        B("Hips").localPosition += pose[J.Hips];
        Turn("Hips", pose[J.HipsTurn]);
        Turn("Spine", pose[J.Spine]);
        Turn("Chest", pose[J.Chest]);
        Turn("Head", pose[J.Head]);
        float stretch = pose[J.Body].x;
        foreach (string b in new[] { "Spine", "Chest", "Head" }) B(b).localPosition *= 1 + stretch;
        if (p.Has("Tyre"))
        {
            B("Tyre").localRotation = Quaternion.Euler(0, 0, pose[J.Tyre].z);
            B("TyreSquash").localScale = new Vector3(1 - stretch * 0.6f, 1 + stretch, 1);
        }
        if (p.Has("Throat")) B("Throat").localScale = Vector3.one + new Vector3(0.14f, 0.45f, 0.14f) * pose[J.Body].y;
        if (p.Has("Mouth")) B("Mouth").localScale = new Vector3(pose[J.Face].z, Mathf.Max(0.1f, pose[J.Face].x), 1);
        foreach (string s in new[] { "L", "R" })
        {
            float lid = Mathf.Max(0.06f, pose[J.Face].y);
            B("Eye" + s).localScale = new Vector3(Mathf.Lerp(1, lid, 0.3f), lid, 1);
            B("Pupil" + s).localPosition += new Vector3(pose[J.Pupil].x, pose[J.Pupil].y, 0) * 0.03f;
        }
        Turn("Tail1", pose[J.Tail] * 0.5f);
        Turn("Tail2", pose[J.Tail]);
        Turn("Nose1", pose[J.Nose]);
        Turn("Nose2", pose[J.Nose] * 1.5f);

        void Reach(string up, string low, string end, Vector3 target, Vector3 bend)
        {
            Vector3 a = p.At(up), upper = p.bind[low] - p.bind[up], lower = p.bind[end] - p.bind[low], d = target - a;
            float l1 = upper.magnitude, l2 = lower.magnitude, reach = Mathf.Clamp(d.magnitude, Mathf.Abs(l1 - l2) + 0.02f, (l1 + l2) * 0.998f);
            Vector3 n = d.normalized, side = Vector3.ProjectOnPlane(bend, n).normalized;
            float x = (reach * reach + l1 * l1 - l2 * l2) / (2 * reach), h = Mathf.Sqrt(Mathf.Max(0, l1 * l1 - x * x));
            Vector3 joint = a + n * x + side * h;
            p.SetTurn(up, Quaternion.FromToRotation(upper, joint - a));
            p.SetTurn(low, Quaternion.FromToRotation(lower, a + n * reach - joint));
        }

        void Leg(string s, Vector3 foot, Vector3 toe)
        {
            if (!p.Has("Leg" + s)) return;
            Reach("Leg" + s, "Shin" + s, "Foot" + s, p.bind["Foot" + s] + foot, Vector3.back);
            p.SetTurn("Foot" + s, Quaternion.Euler(0, pose[J.HipsTurn].y * 0.5f, 0) * Quaternion.Euler(toe));
        }
        Leg("L", pose[J.FootL], pose[J.ToeL]);
        Leg("R", pose[J.FootR], pose[J.ToeR]);

        foreach (string s in new[] { "L", "R" })
        {
            if (!p.Has("Arm" + s)) continue;
            bool left = s == "L";
            if (p.Has("Tail1")) // the shark's fins have no elbows: the wave travels outward
            {
                Vector3 flap = pose[left ? J.FinL : J.FinR];
                Turn("Arm" + s, flap);
                Turn("Fore" + s, flap * 0.45f);
                Turn("Hand" + s, flap * 0.45f);
                continue;
            }
            Quaternion chest = p.Turn("Chest");
            Vector3 wrist = p.At("Chest") + chest * (p.bind["Hand" + s] - p.bind["Chest"] + pose[left ? J.HandL : J.HandR]);
            Reach("Arm" + s, "Fore" + s, "Hand" + s, wrist, chest * new Vector3(left ? -0.6f : 0.6f, -0.25f, 1));
            Vector3 palm = pose[left ? J.PalmL : J.PalmR];
            p.SetTurn("Hand" + s, (p.Has("Bat") && !left ? chest : p.Turn("Fore" + s)) * Quaternion.Euler(palm));
        }
    }

    // ------------------------------------------------------------------ clips and controller

    /// <summary>Samples a motion through the posed skeleton with Unity's GameObjectRecorder and saves an editable clip.</summary>
    static AnimationClip Record(Puppet p, string name, float length, bool loop, Func<float, Pose> motion)
    {
        const float Rate = 30;
        var recorder = new GameObjectRecorder(p.vis.gameObject);
        recorder.BindComponentsOfType<Transform>(p.skeleton.gameObject, true);
        int frames = Mathf.Max(2, Mathf.RoundToInt(length * Rate));
        for (int i = 0; i <= frames; i++)
        {
            Apply(p, motion(loop && i == frames ? 0 : i / (float)frames));
            recorder.TakeSnapshot(i == 0 ? 0 : length / frames + (i == frames ? 0.002f : 0)); // a hair over, or the last frame is dropped and loops hitch
        }
        var clip = new AnimationClip { name = p.enemy.name + name, frameRate = Rate };
        recorder.SaveToClip(clip, Rate, new CurveFilterOptions { keyframeReduction = true, positionError = 0.15f, rotationError = 0.15f, scaleError = 0.15f, floatError = 0.15f, unrollRotation = true });
        Object.DestroyImmediate(recorder);
        var settings = AnimationUtility.GetAnimationClipSettings(clip);
        settings.loopTime = loop;
        AnimationUtility.SetAnimationClipSettings(clip, settings);
        string path = $"{Root}/Animations/{clip.name}.anim";
        AssetDatabase.DeleteAsset(path);
        AssetDatabase.CreateAsset(clip, path);
        return clip;
    }

    static AnimatorController BuildController(Puppet p)
    {
        Acting act = Actor(p);
        AnimationClip Clip(string name, float length, bool loop, Func<float, Pose> motion) => Record(p, name, length, loop, motion);

        string path = $"{Root}/Animations/{p.enemy.name}.controller";
        AssetDatabase.DeleteAsset(path);
        var c = AnimatorController.CreateAnimatorControllerAtPath(path);
        c.AddParameter("Speed", AnimatorControllerParameterType.Float);
        c.AddParameter("Offset", AnimatorControllerParameterType.Float);
        c.AddParameter("Scared", AnimatorControllerParameterType.Bool);
        c.AddParameter("Wobble", AnimatorControllerParameterType.Bool);
        c.AddParameter("Taunt", AnimatorControllerParameterType.Trigger);
        c.AddParameter("Laugh", AnimatorControllerParameterType.Trigger);
        var machine = c.layers[0].stateMachine;

        AnimatorState move = c.CreateBlendTreeInController("Move", out BlendTree tree);
        tree.blendParameter = "Speed";
        tree.useAutomaticThresholds = false;
        tree.AddChild(Clip("Idle", 4f, true, act.Idle), 0f);
        tree.AddChild(Clip("Walk", 0.84f, true, u => act.Step(u, false)), 1f);
        tree.AddChild(Clip("Run", 0.46f, true, u => act.Step(u, true)), 2.4f);
        move.cycleOffsetParameter = "Offset";
        move.cycleOffsetParameterActive = true;
        machine.defaultState = move;

        AnimatorState State(string name, float length, bool loop, Func<float, Pose> motion)
        {
            var s = machine.AddState(name);
            s.motion = Clip(name, length, loop, motion);
            if (loop) { s.cycleOffsetParameter = "Offset"; s.cycleOffsetParameterActive = true; }
            return s;
        }
        AnimatorState startle = State("Startle", 0.55f, false, act.Startle), scared = State("Scared", 1.2f, true, act.Scared), wobble = State("Wobble", 0.9f, true, act.Wobble),
            taunt = State("Taunt", act.TauntLength, false, act.Taunt), laugh = State("Laugh", 1.9f, false, act.Laugh);

        void Link(AnimatorState from, AnimatorState to, float blend, float exit = 0, params (string name, AnimatorConditionMode mode, float value)[] when)
        {
            var t = from ? from.AddTransition(to) : machine.AddAnyStateTransition(to);
            t.hasFixedDuration = true;
            t.duration = blend;
            t.hasExitTime = exit > 0;
            t.exitTime = exit;
            t.canTransitionToSelf = false;
            t.interruptionSource = TransitionInterruptionSource.Destination;
            foreach (var w in when) t.AddCondition(w.mode, w.value, w.name);
        }
        const AnimatorConditionMode On = AnimatorConditionMode.If, Off = AnimatorConditionMode.IfNot;
        Link(null, wobble, 0.15f, 0, ("Wobble", On, 0));
        Link(wobble, move, 0.4f, 0, ("Wobble", Off, 0));
        foreach (var s in new[] { move, taunt, laugh }) Link(s, startle, 0.08f, 0, ("Scared", On, 0), ("Speed", AnimatorConditionMode.Less, 0.4f));
        Link(startle, scared, 0.2f, 0.8f);
        Link(scared, move, 0.45f, 0, ("Scared", Off, 0));
        Link(move, taunt, 0.25f, 0, ("Taunt", On, 0));
        Link(taunt, move, 0.3f, 0.88f);
        Link(move, laugh, 0.2f, 0, ("Laugh", On, 0));
        Link(laugh, move, 0.3f, 0.86f);
        EditorUtility.SetDirty(c);
        return c;
    }

    /// <summary>Clips, Animator, Animation Rigging constraints, ragdoll table and prefab.</summary>
    static GameObject Finish(Puppet p, params Enemy.Limb[] limbs)
    {
        var animator = p.vis.gameObject.AddComponent<Animator>();
        animator.applyRootMotion = false;
        animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        animator.runtimeAnimatorController = BuildController(p);
        p.Rest();

        var rig = Empty("Gaze Rig", p.vis).AddComponent<Rig>();
        Transform look = Empty("Look Target", rig.transform, new Vector3(0, 1.6f, -6)).transform;
        void Aim(string bone, float weight, float limit)
        {
            var aim = Empty("Aim " + bone, rig.transform).AddComponent<MultiAimConstraint>();
            aim.weight = weight;
            ref var d = ref aim.data;
            d.constrainedObject = p.bones[bone];
            d.aimAxis = MultiAimConstraintData.Axis.Z_NEG;
            d.upAxis = MultiAimConstraintData.Axis.Y;
            d.worldUpType = MultiAimConstraintData.WorldUpType.None;
            d.constrainedXAxis = d.constrainedYAxis = d.constrainedZAxis = true;
            d.limits = new Vector2(-limit, limit);
            d.maintainOffset = false;
            d.sourceObjects = new WeightedTransformArray { new WeightedTransform(look, 1) };
        }
        Aim("Chest", 0.16f, 45);
        Aim("Head", 0.6f, 60);
        void Trail(string bone, string source, float lag)
        {
            if (!p.Has(bone)) return;
            var damp = Empty("Trail " + bone, rig.transform).AddComponent<DampedTransform>();
            ref var d = ref damp.data;
            d.constrainedObject = p.bones[bone];
            d.sourceObject = p.bones[source];
            d.dampPosition = 0;
            d.dampRotation = lag;
            d.maintainAim = false;
        }
        Trail("Nose2", "Nose1", 0.72f);
        Trail("Tail2", "Tail1", 0.6f);
        var builder = p.vis.gameObject.AddComponent<RigBuilder>();
        builder.layers.Add(new RigLayer(rig, true));

        p.enemy.animator = animator;
        p.enemy.gaze = rig;
        p.enemy.look = look;
        p.enemy.limbs = limbs;
        p.enemy.sweat = p.bones["Sweat"];
        p.enemy.sweat.localScale = Vector3.zero;
        p.vis.localRotation = Quaternion.Euler(0, p.enemy.facing, 0);
        var prefab = PrefabUtility.SaveAsPrefabAsset(p.enemy.gameObject, $"{Root}/Prefabs/{p.enemy.name}.prefab");
        Object.DestroyImmediate(p.enemy.gameObject);
        return prefab;
    }

    /// <summary>Ragdoll capsule between two points given in character space.</summary>
    static Enemy.Limb Limb(Puppet p, string bone, int parent, Vector3 from, Vector3 to, float radius, float mass) =>
        new Enemy.Limb { bone = p.bones[bone], parent = parent, from = from - p.bind[bone], to = to - p.bind[bone], radius = radius, mass = mass };

    static IEnumerable<Enemy.Limb> TwoPiece(Puppet p, string upper, string lower, string end, int parent, int index, float radius)
    {
        yield return Limb(p, upper, parent, p.bind[upper], p.bind[lower], radius, 0.35f);
        yield return Limb(p, lower, index, p.bind[lower], p.bind[end], radius, 0.35f);
    }
}
