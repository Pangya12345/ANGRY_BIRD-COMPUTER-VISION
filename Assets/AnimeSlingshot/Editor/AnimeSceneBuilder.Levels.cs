using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

/// <summary>Cast and scenery of levels 2 to 4, and the hidden TNT.</summary>
public static partial class AnimeSceneBuilder
{
    static Material frogSkin, frogBelly, tyre, tyreWall, steel, skin, moss, root, fur, muzzle, leafCap, sharkSkin, sharkLid, sneaker, sneakerSole, sneakerLace, gum;
    static Material irisBrown, irisGold, irisGreen, irisBlue, barkDark, toadstool, toenail;
    static Material bamboo, driftwood, wetWood, coralStone, thatch, sand, sea, palmLeaf, palmBark, coconut, island, skyBeach, sail, stripeRed, stripeWhite, stripeBlue, shell;
    static Material tntRed, tntPaper, tntInk, tntBoards, tntFrame, rope;
    static GameObject inland, beachProps, sprayFx;

    static readonly Vector4 SunBeach = new Vector4(0.3f, 0.33f, 0.9f, 0);

    static void MakeLevelMaterials()
    {
        // The night level is dim, so its cast carries a little light of its own.
        static System.Action<Material> Lit(string hex, float amount, System.Action<Material> more) => m => { more?.Invoke(m); m.SetColor("_EmissionColor", Hex(hex).linear * amount); };
        System.Action<Material> wet = m => { m.SetFloat("_SpecStrength", 0.55f); m.SetFloat("_SpecSize", 0.35f); m.SetFloat("_RimStrength", 0.9f); };
        frogSkin = Toon("BonecaSkin", Hex("7CCB52"), 2.2f, Lit("6FC04A", 0.2f, wet));
        frogBelly = Toon("BonecaBelly", Hex("E9EFB0"), 1.6f, Lit("E9EFB0", 0.12f, wet));
        tyre = Toon("BonecaTyre", Hex("4A4E5C"), 2.2f, m => { m.SetFloat("_SpecStrength", 0.35f); m.SetFloat("_SpecSize", 0.6f); m.SetFloat("_RimStrength", 1.1f); m.SetColor("_EmissionColor", new Color(0.016f, 0.018f, 0.026f)); });
        tyreWall = Toon("BonecaWhitewall", Hex("F3F1E6"), 0, Lit("F3F1E6", 0.3f, null));
        steel = Toon("BonecaHub", Hex("C9D2DE"), 1.6f, Lit("C9D2DE", 0.12f, m => { m.SetFloat("_SpecStrength", 1.2f); m.SetFloat("_SpecSize", 0.3f); }));
        skin = Toon("BonecaHumanSkin", Hex("F2C19C"), 2f, Lit("F2C19C", 0.17f, m => Shade(m, "C9A0A4", "B08890")));

        moss = Toon("PatapimMoss", Hex("7FA544"), 0, Pattern(7, "4C7238", "B4C65A", 1, m => { Shade(m, "8C92A8", "6C7494"); m.SetFloat("_Cull", 0); m.SetFloat("_Wind", 0.03f); }));
        root = Toon("PatapimRoot", Hex("8A6142"), 2f, Pattern(1, "4E3424", null, 2.6f));
        fur = Toon("PatapimFur", Hex("7A5440"), 2.2f, Pattern(1, "43291F", null, 3.4f));
        muzzle = Toon("PatapimFace", Hex("F0C298"), 2f, m => Shade(m, "C69A9C", "AC808A"));
        leafCap = Toon("PatapimCap", Hex("4FA04C"), 2.2f, m => m.SetFloat("_RimStrength", 0.8f));

        sharkSkin = Toon("TralaleroSkin", Color.white, 2.2f, m => { wet(m); Shade(m, "8F9CC4", "7482B0"); });
        sharkLid = Toon("TralaleroLid", Hex("5E7FA0"), 1.2f, m => Shade(m, "8F9CC4", "7482B0"));
        sneaker = Toon("TralaleroSneaker", Hex("2E74E8"), 2f, m => { m.SetFloat("_SpecStrength", 0.3f); m.SetFloat("_SpecSize", 0.5f); });
        sneakerSole = Toon("TralaleroSole", Hex("FAFAF4"), 1.6f);
        sneakerLace = Toon("TralaleroLace", Hex("FFFFFF"), 0);
        gum = Toon("TralaleroGum", Hex("D8606E"), 1.4f);

        irisBrown = Toon("IrisBrown", Hex("9A5A22"), 0, m => m.SetFloat("_RimStrength", 0));
        irisGold = Toon("IrisGold", Hex("F2B52C"), 0, Lit("F2B52C", 0.3f, m => m.SetFloat("_RimStrength", 0)));
        irisGreen = Toon("IrisGreen", Hex("6E9A34"), 0, m => m.SetFloat("_RimStrength", 0));
        irisBlue = Toon("IrisBlue", Hex("2C6FB8"), 0, m => m.SetFloat("_RimStrength", 0));
        barkDark = Toon("TungCarving", Hex("8A5430"), 0, Pattern(1, "5C3420", null, 2.6f));
        toadstool = Toon("Toadstool", Hex("D8473A"), 1.4f, m => { m.SetFloat("_SpecStrength", 0.4f); m.SetFloat("_SpecSize", 0.4f); });
        toenail = Toon("Toenail", Hex("F8DCC6"), 0, m => { m.SetFloat("_SpecStrength", 0.6f); m.SetFloat("_SpecSize", 0.4f); });

        bamboo = Toon("Bamboo", Hex("DDB873"), 0, Pattern(1, "8E6A38", null, 1.4f));
        driftwood = Toon("Driftwood", Hex("CDA87E"), 0, Pattern(1, "866650"));
        wetWood = Toon("WetWood", Hex("8C5F45"), 0, Pattern(1, "503226"));
        coralStone = Toon("CoralStone", Hex("E9D8BE"), 0, Pattern(2, "A88C78", "F3E8D2", 1.2f));
        thatch = Toon("Thatch", Hex("DDB065"), 0, Pattern(1, "85592C", null, 4f, m => m.SetFloat("_RimStrength", 0.2f)));
        sand = Toon("BeachSand", Hex("F0D5A2"), 0, Pattern(3, "B98F62", "F7E2B8", 1, m => { Shade(m, "A99CA8", "8D84A0"); m.SetFloat("_RimStrength", 0.1f); m.SetFloat("_Threshold", 0.5f); }));
        palmLeaf = Toon("PalmFrond", Hex("6FA63C"), 0, Pattern(7, "3F7A38", "A8C04A", 1, m => { Shade(m, "7C92A0", "5C7688"); m.SetFloat("_Cull", 0); m.SetFloat("_Wind", 0.2f); }));
        palmBark = Toon("PalmBark", Hex("B28C68"), 0, Pattern(1, "6E4F3A", null, 1.2f));
        coconut = Toon("Coconut", Hex("7A4E2E"), 0, Pattern(1, "4A2C1A", null, 3f));
        island = Mountain("IslandGreen", "8A7F6A", "5F9A48", 1f, 0f, 1.6f);
        sail = Toon("Sail", Hex("FFF3DC"), 0, m => m.SetFloat("_Cull", 0));
        stripeRed = Toon("StripeCoral", Hex("F2604E"), 0, m => m.SetFloat("_Cull", 0));
        stripeWhite = Toon("StripeWhite", Hex("FFF6E6"), 0, m => m.SetFloat("_Cull", 0));
        stripeBlue = Toon("StripeTeal", Hex("23A9B8"), 0, m => m.SetFloat("_Cull", 0));
        shell = Toon("Shell", Hex("FFC7B0"), 0, m => { m.SetFloat("_SpecStrength", 0.5f); m.SetFloat("_SpecSize", 0.4f); });

        tntRed = Toon("TntRed", Hex("E0302A"), 2.2f, m => { m.SetFloat("_SpecStrength", 0.45f); m.SetFloat("_SpecSize", 0.45f); m.SetColor("_EmissionColor", new Color(0.12f, 0.01f, 0.01f)); });
        tntPaper = Toon("TntPaper", Hex("FFF0CC"), 1.6f);
        tntInk = Toon("TntInk", Hex("201418"), 0, m => m.SetFloat("_RimStrength", 0));
        tntBoards = Toon("TntBoards", Hex("D9322A"), 2f, Pattern(1, "8E1A1C", null, 1.6f));
        tntFrame = Toon("TntFrame", Hex("E9A23C"), 2f, Pattern(1, "A8651E", null, 2.2f));
        rope = Toon("TntFuse", Hex("D8C29A"), 1.2f, Pattern(1, "8A6E4A", null, 6f));

        var water = new Material(Shader.Find("AnimeSlingshot/Sea")) { name = "BeachSea" };
        sea = Save(water, $"{Root}/Materials/BeachSea.mat");

        var sky = new Material(Shader.Find("AnimeSlingshot/Sky")) { name = "AnimeSkyBeach" };
        sky.SetColor("_Zenith", Hex("1F6FC4"));
        sky.SetColor("_Mid", Hex("5DB4E6"));
        sky.SetColor("_Low", Hex("B4E2F0"));
        sky.SetColor("_Horizon", Hex("E6F3EC"));
        sky.SetVector("_SunDir", SunBeach);
        sky.SetColor("_SunColor", new Color(4.5f, 3.9f, 2.8f));
        sky.SetColor("_CloudColor", new Color(1.5f, 1.48f, 1.42f));
        sky.SetColor("_CloudDark", Hex("9DBBD6"));
        sky.SetFloat("_Cover", 0.5f);
        skyBeach = Save(sky, $"{Root}/Materials/AnimeSkyBeach.mat");
    }

    // ------------------------------------------------------------------ targets

    /// <summary>Lump of a shape pressed into a curved front surface of radius R: a closed tube around a centre.</summary>
    static MeshKit Loop(Vector2 c, Vector2 r, float R, float thick, float from = 0, float to = 360)
    {
        const int N = 16;
        var path = new Vector3[N + 1];
        var radii = new float[N + 1];
        for (int i = 0; i <= N; i++)
        {
            float a = Mathf.Lerp(from, to, i / (float)N) * Mathf.Deg2Rad, x = c.x + r.x * Mathf.Cos(a);
            path[i] = new Vector3(x, c.y + r.y * Mathf.Sin(a), -Mathf.Sqrt(Mathf.Max(0.0001f, R * R - x * x)));
            radii[i] = to - from < 359 ? thick * (0.35f + 0.65f * Mathf.Sin(i / (float)N * Mathf.PI)) : thick;
        }
        return MeshKit.Tube(path, radii, 8, 3);
    }

    static void Toadstool(Transform parent, string bone, Vector3 at, Vector3 euler, float size)
    {
        var t = Empty("Toadstool", parent, at).transform;
        t.localRotation = Quaternion.Euler(euler);
        t.localScale = Vector3.one * size;
        Part("Stem@" + bone, t, M("PatapimShroomStem", () => MeshKit.Lathe(10, new Vector2(0, 0), new Vector2(0.022f, 0), new Vector2(0.015f, 0.05f), new Vector2(0.018f, 0.09f), new Vector2(0, 0.095f))), tntPaper);
        Part("Shroom@" + bone, t, M("PatapimShroomCap", () => MeshKit.Lathe(18, new Vector2(0, 0.07f), new Vector2(0.06f, 0.066f), new Vector2(0.066f, 0.08f), new Vector2(0.05f, 0.115f), new Vector2(0.024f, 0.133f), new Vector2(0, 0.137f))), toadstool);
        for (int i = 0; i < 5; i++)
        {
            float a = i * 72 * Mathf.Deg2Rad;
            Part("Dot@" + bone, t, Ball(), tntPaper, new Vector3(Mathf.Cos(a) * 0.044f, 0.112f, Mathf.Sin(a) * 0.044f), default, new Vector3(0.011f, 0.007f, 0.011f));
        }
    }

    /// <summary>Eye with coloured iris, pupil, glints and a heavy upper lid when awake, a pinched ">" when knocked out.</summary>
    static void Eye(Transform panic, Transform ko, Vector3 at, float size, float yaw, int side, Material iris, Material lid, bool slit = false)
    {
        var look = Quaternion.Euler(0, yaw, 0);
        Vector3 f = look * Vector3.back;
        Part("Eye", panic, Ball(), white, at, new Vector3(0, yaw, 0), new Vector3(size, size * 1.12f, size * 0.6f));
        Part("Pupil", panic, Ball(), black, at + f * (size * 0.46f), new Vector3(0, yaw, 0), new Vector3(size * 0.61f, size * 0.67f, size * 0.15f)); // dark rim of the iris
        Part("Pupil", panic, Ball(), iris, at + f * (size * 0.485f), new Vector3(0, yaw, 0), new Vector3(size * 0.53f, size * 0.59f, size * 0.15f));
        Part("Pupil", panic, Ball(), black, at + f * (size * 0.56f), new Vector3(0, yaw, 0), slit ? new Vector3(size * 0.42f, size * 0.2f, size * 0.11f) : new Vector3(size * 0.3f, size * 0.34f, size * 0.11f));
        Part("Glint", panic, Ball(), white, at + f * (size * 0.67f) + new Vector3(size * 0.15f, size * 0.21f, 0), default, Vector3.one * (size * 0.12f));
        Part("Glint", panic, Ball(), white, at + f * (size * 0.65f) - new Vector3(size * 0.16f, size * 0.17f, 0), default, Vector3.one * (size * 0.06f));
        Part("Lid@Head", panic, M("EyeLid", () => MeshKit.Sphere(1, 24, 16).Warp(p => new Vector3(p.x, Mathf.Max(p.y, 0.5f - 0.1f * p.x * p.x), p.z))), lid, at, new Vector3(0, yaw, -side * 7), new Vector3(size, size * 1.12f, size * 0.64f) * 1.07f);
        Mesh stroke = BoxMesh(new Vector3(0.17f, 0.045f, 0.05f), 0.015f);
        float k = size / 0.14f;
        Part("Squint", ko, stroke, black, at + f * (size * 0.5f) + Vector3.up * (0.04f * k), new Vector3(0, yaw, -side * 32), Vector3.one * k);
        Part("Squint", ko, stroke, black, at + f * (size * 0.5f) - Vector3.up * (0.04f * k), new Vector3(0, yaw, side * 32), Vector3.one * k);
    }

    /// <summary>Level 1: Tung Tung Tung Sahur, a wooden log with a face, thin limbs and a baseball bat.</summary>
    static GameObject BuildTungPrefab()
    {
        Puppet t = NewPuppet("Tung", 0);
        Transform vis = t.vis, panic = t.panic, ko = t.ko;
        Part("Log", vis, M("TungLog", () => MeshKit.Tube(new[] { new Vector3(0, 0.47f, 0), new Vector3(0.008f, 0.9f, 0), new Vector3(-0.006f, 1.4f, 0), new Vector3(0, 1.93f, 0) }, new[] { 0.27f, 0.3f, 0.29f, 0.28f }, 36, 14)
            .Warp(q =>
            {
                float a = Mathf.Atan2(q.z, q.x), ridge = 1 + 0.018f * Mathf.Sin(a * 9 + q.y * 2) + 0.012f * Mathf.Sin(a * 17 - q.y * 3);
                return new Vector3(q.x * ridge, q.y > 1.93f ? Mathf.Lerp(1.93f, q.y, 0.15f) : q.y, q.z * ridge);
            })), log);
        Part("Rings", vis, M("TungRings", () => MeshKit.Lathe(36, new Vector2(0, 1.965f), new Vector2(0.05f, 1.972f), new Vector2(0.07f, 1.962f), new Vector2(0.12f, 1.97f), new Vector2(0.145f, 1.96f), new Vector2(0.2f, 1.967f), new Vector2(0.245f, 1.95f), new Vector2(0.262f, 1.925f))), logLight);
        Part("Branch", vis, M("TungBranch", () => MeshKit.Tube(new[] { new Vector3(0.2f, 1.78f, 0.1f), new Vector3(0.33f, 1.86f, 0.13f), new Vector3(0.37f, 1.96f, 0.14f) }, new[] { 0.045f, 0.035f, 0.028f }, 10)), log);

        Mesh hand = M("TungHand", () =>
        {
            var k = new MeshKit().Add(MeshKit.Sphere(1, 16, 12), new Vector3(0, -0.03f, 0), null, new Vector3(0.052f, 0.062f, 0.048f));
            for (int i = 0; i < 4; i++)
            {
                float y = -0.005f - i * 0.026f;
                k.Add(MeshKit.Tube(new[] { new Vector3(0.03f, y, -0.02f), new Vector3(0.015f, y, -0.066f), new Vector3(-0.035f, y, -0.06f) }, new[] { 0.016f, 0.016f, 0.013f }, 8, 4), Vector3.zero);
            }
            return k.Add(MeshKit.Tube(new[] { new Vector3(-0.03f, 0.01f, 0), new Vector3(-0.055f, 0.03f, -0.03f), new Vector3(-0.04f, 0.04f, -0.06f) }, new[] { 0.018f, 0.017f, 0.014f }, 8, 4), Vector3.zero);
        });
        Mesh foot = M("TungFoot", () =>
        {
            var k = new MeshKit().Add(MeshKit.Sphere(1, 20, 12).Warp(q => new Vector3(q.x * (0.08f - q.z * 0.016f), 0.05f + Mathf.Max(q.y, -0.8f) * (0.055f + Mathf.Max(0, q.z) * 0.03f), q.z * 0.16f - 0.07f)), Vector3.zero);
            for (int i = 0; i < 5; i++) k.Add(MeshKit.Sphere(1, 10, 8), new Vector3(-0.07f + i * 0.034f, 0.03f, -0.222f + i * i * 0.004f), null, Vector3.one * (i == 0 ? 0.03f : 0.023f));
            return k;
        });
        foreach (int side in new[] { -1, 1 })
        {
            var mirror = new Vector3(side, 1, 1);
            Part("Arm", vis, M("TungArm", () => MeshKit.Tube(new[] { new Vector3(0.24f, 1.12f, 0), new Vector3(0.31f, 1.08f, 0), new Vector3(0.44f, 0.88f, 0.03f), new Vector3(0.46f, 0.65f, -0.08f) }, new[] { 0.05f, 0.05f, 0.046f, 0.038f }, 14, 8)), log, default, default, mirror);
            Part("Hand", vis, hand, logLight, new Vector3(side * 0.46f, 0.64f, -0.08f), default, mirror);
            Part("Leg", vis, M("TungLeg", () => MeshKit.Tube(new[] { new Vector3(0.13f, 0.56f, 0), new Vector3(0.14f, 0.31f, -0.03f), new Vector3(0.15f, 0.08f, 0) }, new[] { 0.066f, 0.056f, 0.046f }, 14, 10)), log, default, default, mirror);
            Part("Foot", vis, foot, logLight, new Vector3(side * 0.155f, 0, 0), new Vector3(0, -side * 8, 0), mirror);

            Eye(panic, ko, new Vector3(side * 0.118f, 1.63f, -0.255f), 0.112f, -side * 13, side, irisBrown, log);
            string lr = side < 0 ? "L" : "R";
            Part("Socket", vis, M("TungSocket" + lr, () => Loop(new Vector2(side * 0.118f, 1.63f), new Vector2(0.125f, 0.138f), 0.297f, 0.013f, 188, 352)), barkDark); // bags under the eyes
            Part("Crease", vis, M("TungCrease" + lr, () => MeshKit.Tube(new[] { new Vector3(side * 0.06f, 1.49f, -0.297f), new Vector3(side * 0.15f, 1.45f, -0.262f), new Vector3(side * 0.205f, 1.37f, -0.218f), new Vector3(side * 0.2f, 1.29f, -0.222f) }, new[] { 0.006f, 0.013f, 0.012f, 0.004f }, 8)), barkDark);
            Part("Cheek", vis, Ball(), log, new Vector3(side * 0.18f, 1.47f, -0.2f), new Vector3(0, -side * 38, 0), new Vector3(0.06f, 0.05f, 0.035f));
            Part("Knob@Fore" + lr, vis, Ball(), logLight, new Vector3(side * 0.44f, 0.88f, 0.03f), default, new Vector3(0.054f, 0.05f, 0.054f));
            Part("Knob@Shin" + lr, vis, Ball(), logLight, new Vector3(side * 0.14f, 0.31f, -0.04f), default, new Vector3(0.064f, 0.06f, 0.062f));
            Part("Ring@Foot" + lr, vis, M("TungAnkle", () => MeshKit.Cylinder(0.056f, 0.052f, 0.03f, 16, 0.008f)), barkDark, new Vector3(side * 0.152f, 0.1f, 0));
            Part("Ring@Hand" + lr, vis, M("TungWrist", () => MeshKit.Cylinder(0.046f, 0.046f, 0.026f, 16, 0.008f)), barkDark, new Vector3(side * 0.46f, 0.69f, -0.066f), new Vector3(-28, 0, 0));
            var toes = Empty("Toes", vis, new Vector3(side * 0.155f, 0, 0)).transform;
            toes.localRotation = Quaternion.Euler(0, -side * 8, 0);
            for (int i = 0; i < 5; i++) Part("Nail@Foot" + lr, toes, Ball(), barkDark, new Vector3(side * (-0.07f + i * 0.034f), 0.046f, -0.238f + i * i * 0.004f), new Vector3(-24, 0, 0), new Vector3(0.015f, 0.006f, 0.014f) * (i == 0 ? 1.35f : 1));
            Part("Brow", panic, BoxMesh(new Vector3(0.17f, 0.045f, 0.05f), 0.015f), bark, new Vector3(side * 0.125f, 1.795f, -0.28f), new Vector3(0, -side * 22, -side * 14), new Vector3(1.05f, 1.1f, 1));
        }
        // Weathered bark: grooves down the sides and back, knots, a crack, moss and a couple of toadstools.
        Part("Log", vis, M("TungGrooves", () =>
        {
            var k = new MeshKit();
            for (int i = 0; i < 11; i++)
            {
                float a = (-28 + i * 23.6f) * Mathf.Deg2Rad, top = i % 3 == 0 ? 1.5f : 1.86f, low = i % 2 == 0 ? 0.56f : 0.8f;
                var path = new Vector3[6];
                for (int j = 0; j < 6; j++)
                {
                    float y = Mathf.Lerp(low, top, j / 5f), b = a + 0.07f * Mathf.Sin(y * 7 + i * 2), r = Mathf.Lerp(0.272f, 0.296f, Mathf.Clamp01((y - 0.47f) / 0.4f)) * (1 + 0.018f * Mathf.Sin(b * 9 + y * 2) + 0.012f * Mathf.Sin(b * 17 - y * 3));
                    path[j] = new Vector3(Mathf.Cos(b) * r, y, Mathf.Sin(b) * r);
                }
                k.Add(MeshKit.Tube(path, new[] { 0.003f, 0.011f, 0.008f, 0.012f, 0.009f, 0.003f }, 6, 4), Vector3.zero);
            }
            return k;
        }), barkDark);
        Part("Log", vis, M("TungKnots", () =>
        {
            var k = new MeshKit();
            foreach (var (c, s) in new[] { (new Vector2(0.05f, 0.94f), 1f), (new Vector2(-0.14f, 0.74f), 0.6f) })
                for (int i = 0; i < 3; i++) k.Add(Loop(c, new Vector2(0.02f + i * 0.022f, 0.028f + i * 0.026f) * s, 0.299f, 0.0075f), Vector3.zero);
            return k.Add(MeshKit.Tube(new[] { new Vector3(0.17f, 1.2f, -0.246f), new Vector3(0.15f, 1.1f, -0.262f), new Vector3(0.18f, 1.02f, -0.243f), new Vector3(0.155f, 0.84f, -0.257f) }, new[] { 0.003f, 0.01f, 0.008f, 0.002f }, 6), Vector3.zero);
        }), barkDark);
        Part("Forehead", vis, M("TungForehead", () => new MeshKit()
            .Add(Loop(new Vector2(0, 1.8f), new Vector2(0.1f, 0.03f), 0.293f, 0.009f, 20, 160), Vector3.zero).Add(Loop(new Vector2(0.01f, 1.845f), new Vector2(0.14f, 0.025f), 0.291f, 0.008f, 25, 155), Vector3.zero)), barkDark);
        Part("Lips", panic, M("TungLips", () => Loop(new Vector2(0, 1.325f), new Vector2(0.162f, 0.092f), 0.3f, 0.017f)), log);
        Part("Lower Teeth", panic, M("TungLowerTeeth", () =>
        {
            var k = new MeshKit();
            for (int i = 0; i < 4; i++) k.Add(MeshKit.Box(new Vector3(0.03f, 0.024f, 0.02f), 0.006f), new Vector3((i - 1.5f) * 0.034f, 1.262f, -0.3f));
            return k;
        }), white);
        Part("Moss", vis, M("TungMoss", () => new MeshKit().Add(MeshKit.Leaves(51, 3, new Vector3(0.11f, 0.02f, 0.06f), 0.05f, 0.075f, 50, 0.03f), new Vector3(-0.15f, 1.95f, 0.05f))), moss);
        Part("Twig Leaf", vis, M("TungTwigLeaf", () => MeshKit.Leaves(52, 1, new Vector3(0.01f, 0.01f, 0.01f), 0.05f, 0.06f, 14, 0.045f)), moss, new Vector3(0.375f, 1.98f, 0.14f));
        Toadstool(vis, "Spine", new Vector3(-0.27f, 0.86f, 0.08f), new Vector3(0, 0, 62), 1f);
        Toadstool(vis, "Spine", new Vector3(-0.28f, 0.77f, -0.02f), new Vector3(0, 0, 70), 0.7f);
        for (int i = 0; i < 3; i++) Part("Band@Bat", vis, M("TungBatBand" + i, () => MeshKit.Cylinder(0.052f + i * 0.0075f, 0.0545f + i * 0.0075f, 0.028f, 20, 0.004f)), i == 1 ? barkDark : leather, new Vector3(0.45f, 1.13f + i * 0.075f, -0.125f));
        foreach (var (y, a) in new[] { (1.36f, 200f), (1.43f, 260f), (1.39f, 310f) })
            Part("Dent@Bat", vis, Ball(), barkDark, new Vector3(0.45f, y, -0.125f) + Quaternion.Euler(0, a, 0) * Vector3.forward * 0.069f, new Vector3(0, a, 20), new Vector3(0.014f, 0.024f, 0.006f));
        Part("Nose", vis, M("TungNose", () => MeshKit.Tube(new[] { new Vector3(0, 1.6f, -0.26f), new Vector3(0, 1.52f, -0.325f), new Vector3(0, 1.45f, -0.345f) }, new[] { 0.022f, 0.036f, 0.05f }, 14, 6)), log);
        Mesh smile = M("TungSmile", () => MeshKit.Tube(new[] { new Vector3(-0.17f, 1.375f, -0.245f), new Vector3(-0.09f, 1.32f, -0.29f), new Vector3(0, 1.305f, -0.302f), new Vector3(0.09f, 1.32f, -0.29f), new Vector3(0.17f, 1.375f, -0.245f) }, new[] { 0.009f, 0.013f, 0.014f, 0.013f, 0.009f }, 8));
        Part("Grimace", ko, smile, black);
        Part("Mouth", panic, Ball(), mouth, new Vector3(0, 1.325f, -0.262f), default, new Vector3(0.155f, 0.088f, 0.055f));
        Part("Tongue", panic, Ball(), tongue, new Vector3(0, 1.28f, -0.287f), default, new Vector3(0.085f, 0.034f, 0.035f));
        Part("Teeth", panic, BoxMesh(new Vector3(0.17f, 0.035f, 0.03f), 0.01f), white, new Vector3(0, 1.385f, -0.297f));
        Part("Tongue", ko, Ball(), tongue, new Vector3(0.07f, 1.27f, -0.3f), new Vector3(0, 0, 10), new Vector3(0.042f, 0.07f, 0.025f));
        Part("Sweat", panic, M("Drop", () => MeshKit.Lathe(12, new Vector2(0, -0.06f), new Vector2(0.045f, -0.04f), new Vector2(0.05f, 0), new Vector2(0.025f, 0.06f), new Vector2(0, 0.12f))), sweat, new Vector3(0.3f, 1.72f, -0.16f), new Vector3(0, 0, -14));
        Part("Bat", vis, M("TungBat", () => MeshKit.Lathe(24, new Vector2(0, -0.12f), new Vector2(0.042f, -0.118f), new Vector2(0.046f, -0.1f), new Vector2(0.028f, -0.08f), new Vector2(0.026f, 0.12f), new Vector2(0.036f, 0.36f), new Vector2(0.062f, 0.62f), new Vector2(0.074f, 0.84f), new Vector2(0.066f, 0.93f), new Vector2(0.035f, 0.97f), new Vector2(0, 0.975f))), slingWood, new Vector3(0.45f, 0.62f, -0.125f));
        Part("Bat Grip", vis, M("TungGrip", () => MeshKit.Cylinder(0.031f, 0.03f, 0.2f, 16, 0.004f)), leather, new Vector3(0.45f, 0.54f, -0.125f));

        t.Bone("Hips", null, new Vector3(0, 0.5f, 0));
        t.Bone("Spine", "Hips", new Vector3(0, 0.76f, 0));
        t.Bone("Chest", "Spine", new Vector3(0, 1.0f, 0));
        t.Bone("Head", "Chest", new Vector3(0, 1.24f, 0));
        t.Bone("Mouth", "Head", new Vector3(0, 1.37f, -0.262f));
        t.Pair("Eye", "Head", new Vector3(0.118f, 1.63f, -0.255f));
        t.Pair("Pupil", "Eye", new Vector3(0.13f, 1.63f, -0.31f));
        t.Pair("Arm", "Chest", new Vector3(0.29f, 1.1f, 0));
        t.Pair("Fore", "Arm", new Vector3(0.44f, 0.88f, 0.03f));
        t.Pair("Hand", "Fore", new Vector3(0.46f, 0.65f, -0.08f));
        t.Bone("Bat", "HandR", new Vector3(0.45f, 0.62f, -0.125f));
        t.Pair("Leg", "Hips", new Vector3(0.13f, 0.54f, 0));
        t.Pair("Shin", "Leg", new Vector3(0.14f, 0.31f, -0.03f));
        t.Pair("Foot", "Shin", new Vector3(0.15f, 0.08f, 0));
        Skin(t, (part, c) =>
        {
            string side = c.x < 0 ? "L" : "R";
            switch (part)
            {
                case "Arm": return Along(t, t.bind["Hand" + side] + Vector3.down * 0.1f, "Arm" + side, "Fore" + side, "Hand" + side);
                case "Hand": return Rigid("Hand" + side);
                case "Bat": case "Bat Grip": return Rigid("Bat");
                case "Leg": return Along(t, t.bind["Foot" + side] + Vector3.down * 0.07f, "Leg" + side, "Shin" + side, "Foot" + side);
                case "Foot": return Rigid("Foot" + side);
                case "Mouth": case "Teeth": case "Lips": case "Lower Teeth": return Rigid("Mouth");
                case "Tongue": return Rigid(c.x > 0.04f ? "Head" : "Mouth");
                case "Eye": return Rigid("Eye" + side);
                case "Pupil": case "Glint": return Rigid("Pupil" + side);
                case "Log": return Along(t, new Vector3(0, 1.97f, 0), "Hips", "Spine", "Chest", "Head");
                default: return Rigid("Head");
            }
        });
        var limbs = new List<Enemy.Limb> { Limb(t, "Hips", -1, new Vector3(0, 0.76f, 0), new Vector3(0, 1.68f, 0), 0.28f, 3f) };
        foreach (string s in new[] { "L", "R" })
        {
            limbs.AddRange(TwoPiece(t, "Leg" + s, "Shin" + s, "Foot" + s, 0, limbs.Count, 0.07f));
            limbs.AddRange(TwoPiece(t, "Arm" + s, "Fore" + s, "Hand" + s, 0, limbs.Count, 0.05f));
        }
        return Finish(t, limbs.ToArray());
    }

    /// <summary>Level 2: Boneca Ambalabu, a frog's head on a car tyre with a pair of human legs.</summary>
    static GameObject BuildBonecaPrefab()
    {
        Puppet t = NewPuppet("Boneca", 0);
        Transform vis = t.vis, panic = t.panic, ko = t.ko;

        // Tyre, with the hole facing the player.
        var wheel = Empty("Tyre", vis, new Vector3(0, 0.93f, 0.02f)).transform;
        wheel.localRotation = Quaternion.Euler(90, 0, 0);
        Part("Rubber", wheel, M("BonecaTyre", () => MeshKit.Lathe(44, new Vector2(0.24f, -0.1f), new Vector2(0.27f, -0.15f), new Vector2(0.36f, -0.185f), new Vector2(0.44f, -0.165f), new Vector2(0.48f, -0.11f),
            new Vector2(0.49f, 0), new Vector2(0.48f, 0.11f), new Vector2(0.44f, 0.165f), new Vector2(0.36f, 0.185f), new Vector2(0.27f, 0.15f), new Vector2(0.24f, 0.1f))), tyre);
        Part("Treads", wheel, M("BonecaTreads", () =>
        {
            var k = new MeshKit();
            for (int i = 0; i < 22; i++)
                foreach (int s in new[] { -1, 1 })
                {
                    var turn = Quaternion.Euler(0, (i + (s > 0 ? 0.5f : 0)) * 360f / 22, 0);
                    k.Add(MeshKit.Box(new Vector3(0.085f, 0.13f, 0.05f), 0.012f), turn * new Vector3(0, s * 0.072f, 0.488f), turn * Quaternion.Euler(0, 0, s * 18));
                }
            return k;
        }), tyre);
        Part("Whitewall", wheel, M("BonecaWhitewall", () => MeshKit.Lathe(44, new Vector2(0.318f, -0.172f), new Vector2(0.322f, -0.19f), new Vector2(0.352f, -0.197f), new Vector2(0.358f, -0.18f))), tyreWall);
        Part("Hub", wheel, M("BonecaHub", () => MeshKit.Lathe(36, new Vector2(0, -0.13f), new Vector2(0.05f, -0.125f), new Vector2(0.07f, -0.09f), new Vector2(0.19f, -0.07f), new Vector2(0.225f, -0.11f), new Vector2(0.255f, -0.11f), new Vector2(0.255f, 0.1f), new Vector2(0, 0.1f))), steel);
        for (int i = 0; i < 5; i++)
        {
            Vector3 d = Quaternion.Euler(0, i * 72, 0) * Vector3.forward;
            Part("Bolt", wheel, Ball(), steel, d * 0.125f + Vector3.down * 0.085f, default, Vector3.one * 0.024f);
        }

        Part("Ribs@Tyre", wheel, M("BonecaRibs", () =>
        {
            var k = new MeshKit();
            for (int i = 0; i < 48; i++)
            {
                var turn = Quaternion.Euler(0, i * 7.5f, 0);
                k.Add(MeshKit.Box(new Vector3(0.011f, 0.014f, 0.052f), 0.003f), turn * new Vector3(0, -0.172f, 0.425f), turn * Quaternion.Euler(-16, 0, 0));
            }
            return k;
        }), tyre);
        Part("Lettering@Tyre", wheel, M("BonecaLettering", () =>
        {
            // Raised maker's marks, like the size code moulded into a real tyre.
            var k = new MeshKit();
            for (int half = 0; half < 2; half++)
                for (int i = 0; i < 7; i++)
                {
                    if (i == 3) continue;
                    var turn = Quaternion.Euler(0, half * 180 + (i - 3) * 8.5f, 0);
                    k.Add(MeshKit.Box(new Vector3(i % 2 == 0 ? 0.03f : 0.016f, 0.014f, 0.034f), 0.003f), turn * new Vector3(0, -0.181f, 0.385f), turn * Quaternion.Euler(-10, 0, 0));
                }
            return k;
        }), tyreWall);
        Part("Valve@Tyre", wheel, M("BonecaValve", () => MeshKit.Cylinder(0.012f, 0.009f, 0.06f, 10, 0.003f)), steel, new Vector3(0.2f, -0.08f, 0.04f), new Vector3(180, 0, 0));
        Part("Hub Cap@Tyre", wheel, Ball(), steel, new Vector3(0, -0.125f, 0), default, new Vector3(0.045f, 0.022f, 0.045f));
        for (int i = 0; i < 5; i++) // dark slots between the spokes
            Part("Slot@Tyre", wheel, Ball(), black, Quaternion.Euler(0, i * 72 + 36, 0) * Vector3.forward * 0.155f + Vector3.down * 0.078f, new Vector3(0, i * 72 + 36, 0), new Vector3(0.034f, 0.008f, 0.026f));

        // Human legs and bare feet.
        Mesh leg = M("BonecaLeg", () => MeshKit.Tube(new[] { new Vector3(0, 0.02f, 0.02f), new Vector3(0.015f, -0.16f, -0.035f), new Vector3(0.01f, -0.26f, -0.045f), new Vector3(0, -0.4f, 0.03f), new Vector3(0, -0.53f, 0.03f) },
            new[] { 0.115f, 0.1f, 0.078f, 0.082f, 0.052f }, 18));
        Mesh foot = M("BonecaFoot", () =>
        {
            var k = new MeshKit().Add(MeshKit.Sphere(1, 18, 12), new Vector3(0, 0.055f, -0.07f), null, new Vector3(0.078f, 0.055f, 0.16f)).Add(MeshKit.Sphere(1, 14, 10), new Vector3(0, 0.07f, 0.03f), null, new Vector3(0.06f, 0.07f, 0.065f));
            for (int i = 0; i < 5; i++) k.Add(MeshKit.Sphere(1, 10, 8), new Vector3(-0.058f + i * 0.029f, 0.032f, -0.215f + i * i * 0.003f), null, Vector3.one * (i == 0 ? 0.028f : 0.02f));
            return k;
        });
        void Leg(string name, int s)
        {
            var hip = Empty(name, vis, new Vector3(s * 0.2f, 0.56f, 0)).transform;
            hip.localRotation = Quaternion.Euler(0, 0, s * 5);
            Part("Shin", hip, leg, skin);
            var sole = Part("Foot", hip, foot, skin, new Vector3(0, -0.56f, 0), new Vector3(0, -s * 14, -s * 5), new Vector3(s, 1, 1)).transform;
            string lr = s < 0 ? "L" : "R";
            for (int i = 0; i < 5; i++) Part("Nail@Foot" + lr, sole, Ball(), toenail, new Vector3(-0.058f + i * 0.029f, 0.047f, -0.229f + i * i * 0.003f), new Vector3(-28, 0, 0), new Vector3(0.013f, 0.005f, 0.013f) * (i == 0 ? 1.35f : 1));
            foreach (int e in new[] { -1, 1 }) Part("Ankle@Foot" + lr, hip, Ball(), skin, new Vector3(e * 0.046f, -0.46f, 0.035f), default, new Vector3(0.018f, 0.024f, 0.024f));
            Part("Knee@Shin" + lr, hip, Ball(), skin, new Vector3(0.013f, -0.215f, -0.095f), default, new Vector3(0.05f, 0.052f, 0.032f));
            Part("Calf@Shin" + lr, hip, Ball(), skin, new Vector3(0.004f, -0.345f, 0.045f), default, new Vector3(0.068f, 0.1f, 0.055f));
            Part("Hair@Shin" + lr, hip, M("BonecaHair", () =>
            {
                var k = new MeshKit();
                for (int i = 0; i < 16; i++)
                {
                    float y = -0.29f - i % 8 * 0.021f, a = (200 + i * 47 % 140) * Mathf.Deg2Rad;
                    var root = new Vector3(Mathf.Cos(a) * 0.076f + 0.005f, y, Mathf.Sin(a) * 0.076f + Mathf.Lerp(-0.03f, 0.025f, (-y - 0.29f) / 0.15f));
                    k.Add(MeshKit.Tube(new[] { root, root + new Vector3(Mathf.Cos(a) * 0.014f, -0.02f, Mathf.Sin(a) * 0.014f) }, new[] { 0.0028f, 0.001f }, 4, 2), Vector3.zero);
                }
                return k;
            }), barkDark);
        }
        Leg("Left Leg", -1);
        Leg("Right Leg", 1);

        // Frog head.
        Part("Head", vis, M("BonecaHead", () => MeshKit.Sphere(1, 36, 22).Warp(p =>
        {
            float jaw = Mathf.Clamp01(-p.y);
            return new Vector3(p.x * (0.5f + jaw * 0.07f), p.y * 0.27f, p.z * 0.4f - 0.06f * (1 - Mathf.Abs(p.y)));
        })), frogSkin, new Vector3(0, 1.58f, -0.03f));
        Part("Throat", vis, Ball(), frogBelly, new Vector3(0, 1.475f, -0.075f), default, new Vector3(0.47f, 0.19f, 0.385f));
        foreach (int s in new[] { -1, 1 })
        {
            Part("Eye Socket", vis, Ball(), frogSkin, new Vector3(s * 0.25f, 1.82f, -0.1f), default, new Vector3(0.175f, 0.17f, 0.17f));
            Eye(panic, ko, new Vector3(s * 0.255f, 1.845f, -0.205f), 0.135f, -s * 12, s, irisGold, frogSkin, true);
            Part("Nostril", vis, Ball(), black, new Vector3(s * 0.05f, 1.675f, -0.475f), default, new Vector3(0.016f, 0.012f, 0.01f));
            Part("Cheek", vis, Ball(), tongue, new Vector3(s * 0.37f, 1.56f, -0.335f), new Vector3(0, -s * 45, 0), new Vector3(0.06f, 0.035f, 0.02f));
            for (int i = 0; i < 3; i++) Part("Spot", vis, Ball(), leafCap, new Vector3(s * (0.1f + i * 0.14f), 1.835f - i * i * 0.045f, 0.1f + (i % 2) * 0.08f), default, new Vector3(0.06f, 0.025f, 0.055f));
        }
        Vector3 Skull(float yaw, float pitch) // point on the head's surface
        {
            Vector3 p = Quaternion.Euler(-pitch, yaw, 0) * Vector3.back;
            return new Vector3(p.x * (0.5f + Mathf.Clamp01(-p.y) * 0.07f), p.y * 0.27f, p.z * 0.4f - 0.06f * (1 - Mathf.Abs(p.y))) + new Vector3(0, 1.58f, -0.03f);
        }
        for (int i = 0; i < 26; i++)
        {
            float yaw = (i * 61 % 300 - 150) * 1f, pitch = 14 + i * 37 % 52, size = 0.012f + i % 4 * 0.004f;
            if (Mathf.Abs(Mathf.Abs(yaw) - 45) < 22 && pitch > 40) continue; // keeps the eyes clear
            Part("Wart@Head", vis, Ball(), i % 3 == 0 ? leafCap : frogSkin, Skull(yaw, pitch), default, new Vector3(size, size * 0.8f, size));
        }
        foreach (int s in new[] { -1, 1 })
        {
            Part("Eardrum@Head", vis, Ball(), leafCap, new Vector3(s * 0.465f, 1.63f, 0.02f), new Vector3(0, -s * 78, 0), new Vector3(0.062f, 0.062f, 0.02f));
            Part("Eardrum@Head", vis, Ball(), frogSkin, new Vector3(s * 0.472f, 1.63f, 0.018f), new Vector3(0, -s * 78, 0), new Vector3(0.04f, 0.04f, 0.02f));
            Part("Back Stripe@Head", vis, M("BonecaStripe" + (s < 0 ? "L" : "R"), () => MeshKit.Tube(new[] { Skull(s * 18, 62), Skull(s * 100, 66), Skull(s * 140, 42), Skull(s * 150, 12) }, new[] { 0.008f, 0.02f, 0.02f, 0.006f }, 8)), leafCap);
        }
        Part("Lip Line@Head", vis, M("BonecaLipLine", () => MeshKit.Tube(new[] { Skull(-74, 4), Skull(-52, -7), Skull(-26, -2), Skull(0, 0), Skull(26, -2), Skull(52, -7), Skull(74, 4) }, new[] { 0.006f, 0.012f, 0.013f, 0.013f, 0.013f, 0.012f, 0.006f }, 8)), leafCap);
        Mesh smile = M("BonecaSmile", () => MeshKit.Tube(new[] { new Vector3(-0.42f, 0.045f, -0.215f), new Vector3(-0.24f, -0.01f, -0.4f), new Vector3(0, 0.0f, -0.465f), new Vector3(0.24f, -0.01f, -0.4f), new Vector3(0.42f, 0.045f, -0.215f) }, new[] { 0.012f, 0.017f, 0.017f, 0.017f, 0.012f }, 8));
        Part("Lips", ko, smile, black, new Vector3(0, 1.545f, -0.025f));
        Part("Mouth", panic, Ball(), mouth, new Vector3(0, 1.515f, -0.395f), default, new Vector3(0.29f, 0.1f, 0.1f));
        Part("Tongue", panic, Ball(), tongue, new Vector3(0, 1.465f, -0.43f), default, new Vector3(0.17f, 0.045f, 0.07f));
        Part("Tongue", ko, Ball(), tongue, new Vector3(0.16f, 1.46f, -0.45f), new Vector3(0, 0, 10), new Vector3(0.055f, 0.1f, 0.03f));
        Part("Sweat", panic, meshes["Drop"], sweat, new Vector3(0.49f, 1.78f, -0.1f), new Vector3(0, 0, -14));
        t.Bone("Hips", null, new Vector3(0, 0.56f, 0.02f));
        t.Bone("Spine", "Hips", new Vector3(0, 0.78f, 0.02f));
        t.Bone("TyreSquash", "Spine", new Vector3(0, 0.93f, 0.02f));
        t.Bone("Tyre", "TyreSquash", new Vector3(0, 0.93f, 0.02f));
        t.Bone("Chest", "Spine", new Vector3(0, 1.28f, 0.02f));
        t.Bone("Head", "Chest", new Vector3(0, 1.4f, 0.02f));
        t.Bone("Throat", "Head", new Vector3(0, 1.48f, -0.07f));
        t.Bone("Mouth", "Head", new Vector3(0, 1.55f, -0.38f));
        t.Pair("Eye", "Head", new Vector3(0.255f, 1.845f, -0.205f));
        t.Pair("Pupil", "Eye", new Vector3(0.255f, 1.845f, -0.28f));
        t.Pair("Leg", "Hips", new Vector3(0.2f, 0.56f, 0.02f));
        t.Pair("Shin", "Leg", new Vector3(0.225f, 0.3f, -0.045f));
        t.Pair("Foot", "Shin", new Vector3(0.245f, 0.07f, 0.03f));
        Skin(t, (part, c) =>
        {
            string side = c.x < 0 ? "L" : "R";
            switch (part)
            {
                case "Shin": return Along(t, t.bind["Foot" + side] + Vector3.down * 0.07f, "Leg" + side, "Shin" + side, "Foot" + side);
                case "Foot": return Rigid("Foot" + side);
                case "Rubber": case "Treads": case "Whitewall": case "Hub": case "Bolt": return Rigid("Tyre");
                case "Throat": return Rigid("Throat");
                case "Mouth": case "Tongue": return Rigid(c.x > 0.1f ? "Head" : "Mouth");
                case "Eye": return Rigid("Eye" + side);
                case "Pupil": case "Glint": return Rigid("Pupil" + side);
                default: return Rigid("Head");
            }
        });
        var limbs = new List<Enemy.Limb>
        {
            Limb(t, "Hips", -1, new Vector3(0, 0.93f, 0), new Vector3(0, 0.94f, 0), 0.43f, 2.2f),
            Limb(t, "Head", 0, new Vector3(-0.2f, 1.6f, 0), new Vector3(0.2f, 1.6f, 0), 0.25f, 1f),
        };
        foreach (string s in new[] { "L", "R" }) limbs.AddRange(TwoPiece(t, "Leg" + s, "Shin" + s, "Foot" + s, 0, limbs.Count, 0.08f));
        return Finish(t, limbs.ToArray());
    }

    /// <summary>Level 3: Brr Brr Patapim, a long-nosed forest monkey grown together with roots and moss, on two huge bare feet.</summary>
    static GameObject BuildPatapimPrefab()
    {
        Puppet t = NewPuppet("Patapim", 0);
        Transform vis = t.vis, panic = t.panic, ko = t.ko;

        Part("Torso", vis, M("PatapimTorso", () => MeshKit.Lathe(26, new Vector2(0, 0.56f), new Vector2(0.17f, 0.58f), new Vector2(0.29f, 0.7f), new Vector2(0.31f, 0.88f), new Vector2(0.27f, 1.08f), new Vector2(0.21f, 1.24f), new Vector2(0.13f, 1.34f), new Vector2(0, 1.36f))), fur);
        Part("Vines", vis, M("PatapimVines", () =>
        {
            var k = new MeshKit();
            for (int v = 0; v < 4; v++)
            {
                var path = new Vector3[8];
                var radii = new float[8];
                for (int i = 0; i < 8; i++)
                {
                    float f = i / 7f, a = v * 1.6f + f * (v % 2 == 0 ? 4.4f : -3.8f), r = Mathf.Lerp(0.315f, 0.2f, f * f) * (f < 0.1f ? 0.8f : 1);
                    path[i] = new Vector3(Mathf.Cos(a) * r, 0.6f + f * 0.66f, Mathf.Sin(a) * r);
                    radii[i] = Mathf.Lerp(0.042f, 0.018f, f);
                }
                k.Add(MeshKit.Tube(path, radii, 8, 5), Vector3.zero);
            }
            return k;
        }), root);
        Part("Moss Coat", vis, M("PatapimMossCoat", () => new MeshKit()
            .Add(MeshKit.Leaves(3, 5, new Vector3(0.2f, 0.06f, 0.13f), 0.1f, 0.15f, 90, 0.045f), new Vector3(0.03f, 1.23f, 0.06f))
            .Add(MeshKit.Leaves(17, 4, new Vector3(0.1f, 0.1f, 0.03f), 0.06f, 0.09f, 60, 0.04f), new Vector3(0.12f, 1.02f, -0.22f))
            .Add(MeshKit.Leaves(9, 3, new Vector3(0.08f, 0.09f, 0.04f), 0.07f, 0.1f, 70, 0.04f), new Vector3(-0.2f, 0.82f, -0.2f))
            .Add(MeshKit.Leaves(12, 3, new Vector3(0.07f, 0.07f, 0.04f), 0.06f, 0.09f, 60, 0.04f), new Vector3(0.2f, 0.68f, -0.18f))), moss);

        // Root legs running into oversized feet.
        Mesh leg = M("PatapimLeg", () => new MeshKit()
            .Add(MeshKit.Tube(new[] { new Vector3(-0.02f, 0.72f, 0.02f), new Vector3(0.05f, 0.5f, 0.05f), new Vector3(-0.01f, 0.3f, 0), new Vector3(0, 0.1f, 0.03f) }, new[] { 0.1f, 0.068f, 0.062f, 0.085f }, 12), Vector3.zero)
            .Add(MeshKit.Tube(new[] { new Vector3(0.07f, 0.7f, -0.04f), new Vector3(-0.05f, 0.46f, -0.05f), new Vector3(0.06f, 0.26f, -0.02f), new Vector3(-0.05f, 0.09f, 0.05f) }, new[] { 0.045f, 0.035f, 0.03f, 0.04f }, 8), Vector3.zero)
            .Add(MeshKit.Tube(new[] { new Vector3(-0.07f, 0.66f, 0.05f), new Vector3(0.05f, 0.4f, -0.06f), new Vector3(-0.06f, 0.2f, 0.02f), new Vector3(0.07f, 0.08f, 0.02f) }, new[] { 0.035f, 0.03f, 0.024f, 0.035f }, 8), Vector3.zero));
        Mesh foot = M("PatapimFoot", () =>
        {
            var k = new MeshKit()
                .Add(MeshKit.Sphere(1, 22, 14).Warp(p => new Vector3(p.x * (0.115f - p.z * 0.028f), Mathf.Max(p.y, -0.75f) * (0.085f + Mathf.Max(0, p.z) * 0.05f), p.z * 0.27f)), new Vector3(0, 0.07f, -0.14f));
            for (int i = 0; i < 5; i++)
            {
                float x = -0.108f + i * 0.054f, z = -0.405f + i * i * 0.0065f, s = i == 0 ? 1.35f : 1 - i * 0.06f;
                k.Add(MeshKit.Sphere(1, 12, 8), new Vector3(x, 0.042f, z), null, new Vector3(0.033f, 0.034f, 0.05f) * s);
            }
            return k;
        });
        Mesh nail = Ball();
        foreach (int s in new[] { -1, 1 })
        {
            Part("Leg", vis, leg, root, new Vector3(s * 0.16f, 0, 0), default, new Vector3(s, 1, 1));
            var f = Part("Foot", vis, foot, muzzle, new Vector3(s * 0.19f, 0, 0.02f), new Vector3(0, -s * 12, 0), new Vector3(s, 1, 1)).transform;
            for (int i = 0; i < 5; i++) Part("Nail", f, nail, tntPaper, new Vector3(-0.108f + i * 0.054f, 0.066f, -0.432f + i * i * 0.0065f), new Vector3(-30, 0, 0), new Vector3(0.018f, 0.008f, 0.02f) * (i == 0 ? 1.3f : 1));
        }

        // Thin dangling arms with long fingers.
        Mesh arm = M("PatapimArm", () => MeshKit.Tube(new[] { Vector3.zero, new Vector3(0.13f, -0.1f, -0.03f), new Vector3(0.17f, -0.36f, -0.02f), new Vector3(0.14f, -0.62f, -0.09f) }, new[] { 0.055f, 0.04f, 0.034f, 0.03f }, 10));
        Mesh hand = M("PatapimHand", () =>
        {
            var k = new MeshKit().Add(MeshKit.Sphere(1, 14, 10), Vector3.zero, null, new Vector3(0.05f, 0.06f, 0.035f));
            for (int i = 0; i < 4; i++)
            {
                float x = (i - 1.5f) * 0.026f;
                k.Add(MeshKit.Tube(new[] { new Vector3(x, -0.03f, 0), new Vector3(x * 1.4f, -0.1f, -0.01f), new Vector3(x * 1.5f, -0.15f, -0.035f) }, new[] { 0.014f, 0.013f, 0.009f }, 7, 4), Vector3.zero);
            }
            return k;
        });
        void Arm(string name, int s)
        {
            var pivot = Empty(name, vis, new Vector3(s * 0.2f, 1.2f, 0)).transform;
            Part("Limb", pivot, arm, root, default, default, new Vector3(s, 1, 1));
            Part("Hand", pivot, hand, muzzle, new Vector3(s * 0.14f, -0.66f, -0.1f));
            Part("Moss Cuff", pivot, M("PatapimCuff", () => MeshKit.Leaves(21, 2, new Vector3(0.03f, 0.04f, 0.03f), 0.055f, 0.07f, 45, 0.032f)), moss, new Vector3(s * 0.15f, -0.2f, -0.03f));
        }
        foreach (int s in new[] { -1, 1 })
        {
            string lr = s < 0 ? "L" : "R";
            for (int i = 0; i < 4; i++)
            {
                float x = (i - 1.5f) * 0.026f;
                Part("Knuckle@Hand" + lr, vis, Ball(), muzzle, new Vector3(s * 0.34f + x * 1.35f, 0.445f, -0.113f), default, Vector3.one * 0.0165f);
                Part("Finger Nail@Hand" + lr, vis, Ball(), tntPaper, new Vector3(s * 0.34f + x * 1.5f, 0.392f, -0.146f), new Vector3(40, 0, 0), new Vector3(0.008f, 0.012f, 0.005f));
            }
            Part("Elbow@Fore" + lr, vis, Ball(), root, new Vector3(s * 0.37f, 0.85f, -0.015f), default, new Vector3(0.048f, 0.055f, 0.048f));
            Part("Knee@Shin" + lr, vis, Ball(), root, new Vector3(s * 0.16f, 0.4f, -0.02f), default, new Vector3(0.085f, 0.07f, 0.08f));
            Part("Bracelet@Foot" + lr, vis, M("PatapimAnklet", () => MeshKit.Leaves(61, 5, new Vector3(0.07f, 0.01f, 0.07f), 0.03f, 0.045f, 24, 0.026f)), moss, new Vector3(s * 0.17f, 0.16f, 0.02f));
            Part("Twig@Chest", vis, M("PatapimTwig", () => new MeshKit()
                .Add(MeshKit.Tube(new[] { Vector3.zero, new Vector3(0.07f, 0.1f, 0.02f), new Vector3(0.09f, 0.22f, 0.05f) }, new[] { 0.02f, 0.013f, 0.005f }, 7), Vector3.zero)
                .Add(MeshKit.Tube(new[] { new Vector3(0.065f, 0.09f, 0.02f), new Vector3(0.14f, 0.13f, 0), new Vector3(0.17f, 0.19f, 0) }, new[] { 0.011f, 0.008f, 0.004f }, 6), Vector3.zero)), root, new Vector3(s * 0.2f, 1.2f, 0.12f), new Vector3(20, 0, 0), new Vector3(s, 1, 1));
            Part("Twig Leaf@Chest", vis, M("PatapimTwigLeaf", () => MeshKit.Leaves(62, 1, new Vector3(0.01f, 0.01f, 0.01f), 0.045f, 0.055f, 12, 0.04f)), moss, new Vector3(s * 0.36f, 1.36f, 0.19f));
            Part("Eye Bag@Head", vis, M("PatapimEyeBag", () => MeshKit.Tube(new[] { new Vector3(-0.075f, 0.02f, 0.035f), new Vector3(-0.03f, -0.02f, 0), new Vector3(0.03f, -0.02f, 0.0f), new Vector3(0.075f, 0.02f, 0.035f) }, new[] { 0.004f, 0.013f, 0.013f, 0.004f }, 8)), muzzle, new Vector3(s * 0.105f, 1.565f, -0.25f), new Vector3(0, -s * 14, 0));
            Part("Nose", vis, Ball(), black, new Vector3(s * 0.032f, 1.287f, -0.432f), new Vector3(0, 0, s * 24), new Vector3(0.015f, 0.012f, 0.022f)); // nostrils
            Part("Inner Ear@Head", vis, Ball(), tongue, new Vector3(s * 0.29f, 1.57f, -0.022f), new Vector3(0, s * 25, 0), new Vector3(0.033f, 0.055f, 0.022f));
            for (int i = 0; i < 6; i++) // shaggy cheeks
            {
                float a = (-58 + i * 18) * Mathf.Deg2Rad;
                var dir = new Vector3(s * Mathf.Cos(a), Mathf.Sin(a) - 0.35f, -0.35f);
                Part("Tuft@Head", vis, M("PatapimTuft", () => MeshKit.Lathe(6, new Vector2(0, -0.02f), new Vector2(0.034f, 0), new Vector2(0.022f, 0.05f), new Vector2(0, 0.12f))), fur, new Vector3(s * Mathf.Cos(a) * 0.235f, 1.56f + Mathf.Sin(a) * 0.25f, -0.075f), Quaternion.FromToRotation(Vector3.up, dir).eulerAngles);
            }
        }
        for (int i = 0; i < 3; i++) // folds of skin across the long nose
            Part("Nose", vis, M("PatapimNoseFold" + i, () =>
            {
                float y = 1.515f - i * 0.05f, z = -0.385f - i * 0.024f;
                return MeshKit.Tube(new[] { new Vector3(-0.066f, y + 0.014f, z + 0.045f), new Vector3(0, y, z - 0.034f + i * 0.004f), new Vector3(0.066f, y + 0.014f, z + 0.045f) }, new[] { 0.004f, 0.011f, 0.004f }, 7);
            }), muzzle);
        Part("Belly", vis, Ball(), muzzle, new Vector3(0, 0.89f, -0.18f), new Vector3(4, 0, 0), new Vector3(0.2f, 0.23f, 0.155f));
        Part("Navel@Spine", vis, Ball(), root, new Vector3(0, 0.8f, -0.322f), default, new Vector3(0.016f, 0.02f, 0.008f));
        for (int i = 0; i < 2; i++) foreach (int s in new[] { -1, 1 })
            Part("Mouth", panic, M("PatapimTooth", () => MeshKit.Box(new Vector3(0.032f, 0.036f, 0.018f), 0.007f)), tntPaper, new Vector3(s * (0.02f + i * 0.035f), 1.434f - i * 0.003f, -0.283f + i * 0.008f));
        Toadstool(vis, "Head", new Vector3(-0.2f, 1.93f, -0.07f), new Vector3(-8, 0, 16), 1.15f);
        Toadstool(vis, "Head", new Vector3(-0.1f, 1.955f, -0.13f), new Vector3(-14, 30, 4), 0.75f);
        Toadstool(vis, "Chest", new Vector3(0.24f, 1.1f, -0.1f), new Vector3(-10, 0, -55), 0.8f);
        Arm("Left Arm", -1);
        Arm("Right Arm", 1);

        // Head: fur hood, pale face, moss beard, the long nose and a leaf cap.
        Part("Hood", vis, Ball(), fur, new Vector3(0, 1.58f, 0.03f), default, new Vector3(0.285f, 0.3f, 0.26f));
        Part("Face", vis, Ball(), muzzle, new Vector3(0, 1.57f, -0.08f), default, new Vector3(0.22f, 0.235f, 0.18f));
        Part("Muzzle", vis, Ball(), muzzle, new Vector3(0, 1.45f, -0.15f), default, new Vector3(0.17f, 0.115f, 0.13f));
        Part("Beard", vis, M("PatapimBeard", () => MeshKit.Leaves(31, 6, new Vector3(0.17f, 0.06f, 0.05f), 0.055f, 0.085f, 60, 0.038f)), moss, new Vector3(0, 1.345f, -0.11f));
        foreach (int s in new[] { -1, 1 })
        {
            Part("Ear", vis, Ball(), muzzle, new Vector3(s * 0.285f, 1.57f, 0.0f), new Vector3(0, s * 25, 0), new Vector3(0.055f, 0.085f, 0.035f));
            Eye(panic, ko, new Vector3(s * 0.105f, 1.64f, -0.225f), 0.088f, -s * 12, s, irisGreen, muzzle);
            Part("Brow", panic, M("PatapimBrow", () => MeshKit.Leaves(41, 2, new Vector3(0.045f, 0.004f, 0.004f), 0.028f, 0.034f, 36, 0.024f)), moss, new Vector3(s * 0.12f, 1.75f, -0.235f), new Vector3(0, 0, -s * 22));
        }
        Part("Nose", vis, M("PatapimNose", () => MeshKit.Tube(new[] { new Vector3(0, 0.1f, 0.04f), new Vector3(0, 0.05f, -0.1f), new Vector3(0, -0.09f, -0.2f), new Vector3(0, -0.23f, -0.205f) }, new[] { 0.04f, 0.062f, 0.085f, 0.072f }, 18, 8)), muzzle, new Vector3(0, 1.57f, -0.2f));
        Part("Mouth", panic, Ball(), mouth, new Vector3(0, 1.405f, -0.245f), default, new Vector3(0.12f, 0.05f, 0.045f));
        Part("Mouth", ko, Ball(), mouth, new Vector3(0, 1.405f, -0.25f), default, new Vector3(0.09f, 0.02f, 0.04f));
        Part("Sweat", panic, meshes["Drop"], sweat, new Vector3(0.33f, 1.74f, -0.12f), new Vector3(0, 0, -14));
        Part("Cap", vis, M("PatapimCap", () => MeshKit.Lathe(30, new Vector2(0, 0), new Vector2(0.29f, -0.02f), new Vector2(0.385f, 0.01f), new Vector2(0.385f, 0.05f), new Vector2(0.31f, 0.13f), new Vector2(0.16f, 0.185f), new Vector2(0, 0.2f))
            .Warp(p => p + new Vector3(p.y * 0.5f, Mathf.Sin(p.x * 7 + 1) * 0.02f - p.x * 0.16f, 0))), leafCap, new Vector3(0, 1.79f, 0.0f), new Vector3(8, 0, 0));
        Part("Cap Leaf", vis, M("PatapimLeaf", () => MeshKit.Blade(
            new[] { new Vector2(0, 0), new Vector2(0.055f, 0.06f), new Vector2(0.07f, 0.14f), new Vector2(0.04f, 0.23f), new Vector2(0, 0.3f) },
            new[] { new Vector2(0, 0), new Vector2(-0.055f, 0.06f), new Vector2(-0.07f, 0.14f), new Vector2(-0.04f, 0.23f), new Vector2(0, 0.3f) }, 0.018f).Warp(p => p + new Vector3(0, 0, p.y * p.y * 1.6f))), moss, new Vector3(0.1f, 1.95f, 0), new Vector3(20, 25, -28));
        t.Bone("Hips", null, new Vector3(0, 0.66f, 0));
        t.Bone("Spine", "Hips", new Vector3(0, 0.84f, 0));
        t.Bone("Chest", "Spine", new Vector3(0, 1.05f, 0));
        t.Bone("Head", "Chest", new Vector3(0, 1.34f, 0.02f));
        t.Bone("Nose1", "Head", new Vector3(0, 1.62f, -0.2f));
        t.Bone("Nose2", "Nose1", new Vector3(0, 1.5f, -0.38f));
        t.Bone("Mouth", "Head", new Vector3(0, 1.415f, -0.245f));
        t.Pair("Eye", "Head", new Vector3(0.105f, 1.64f, -0.225f));
        t.Pair("Pupil", "Eye", new Vector3(0.11f, 1.64f, -0.27f));
        t.Pair("Arm", "Chest", new Vector3(0.2f, 1.2f, 0));
        t.Pair("Fore", "Arm", new Vector3(0.37f, 0.86f, -0.015f));
        t.Pair("Hand", "Fore", new Vector3(0.34f, 0.575f, -0.09f));
        t.Pair("Leg", "Hips", new Vector3(0.16f, 0.7f, 0.02f));
        t.Pair("Shin", "Leg", new Vector3(0.165f, 0.39f, 0));
        t.Pair("Foot", "Shin", new Vector3(0.175f, 0.12f, 0.02f));
        Skin(t, (part, c) =>
        {
            string side = c.x < 0 ? "L" : "R";
            switch (part)
            {
                case "Torso": case "Vines": case "Moss Coat": case "Belly": return Along(t, t.bind["Head"], "Hips", "Spine", "Chest");
                case "Leg": return Along(t, t.bind["Foot" + side] + Vector3.down * 0.1f, "Leg" + side, "Shin" + side, "Foot" + side);
                case "Foot": case "Nail": return Rigid("Foot" + side);
                case "Limb": case "Moss Cuff": return Along(t, t.bind["Hand" + side] + Vector3.down * 0.1f, "Arm" + side, "Fore" + side, "Hand" + side);
                case "Hand": return Rigid("Hand" + side);
                case "Nose": return Along(t, new Vector3(0, 1.3f, -0.41f), "Nose1", "Nose2");
                case "Mouth": return Rigid("Mouth");
                case "Eye": return Rigid("Eye" + side);
                case "Pupil": case "Glint": return Rigid("Pupil" + side);
                default: return Rigid("Head");
            }
        });
        var limbs = new List<Enemy.Limb>
        {
            Limb(t, "Hips", -1, new Vector3(0, 0.82f, 0), new Vector3(0, 1.15f, 0), 0.25f, 2.2f),
            Limb(t, "Head", 0, new Vector3(0, 1.55f, 0), new Vector3(0, 1.7f, 0), 0.25f, 0.9f),
        };
        foreach (string s in new[] { "L", "R" })
        {
            limbs.AddRange(TwoPiece(t, "Leg" + s, "Shin" + s, "Foot" + s, 0, limbs.Count, 0.09f));
            limbs.AddRange(TwoPiece(t, "Arm" + s, "Fore" + s, "Hand" + s, 0, limbs.Count, 0.05f));
        }
        return Finish(t, limbs.ToArray());
    }

    /// <summary>Level 4: Tralalero Tralala, a shark strutting on two long legs in plain blue sneakers.</summary>
    static GameObject BuildTralaleroPrefab()
    {
        Puppet t = NewPuppet("Tralalero", 34);
        Transform vis = t.vis, panic = t.panic, ko = t.ko;
        Color back = Hex("5E7FA0"), belly = Hex("F4F6F4");
        Color Countershade(Vector3 p, float line) { float k = Mathf.SmoothStep(0, 1, Mathf.Clamp01((p.y - line) / 0.05f + 0.5f)); return Color.Lerp(belly, back, k); }

        // The nose points to -Z; the whole body tips up so the face reads from the slingshot.
        var body = Empty("Body", vis, new Vector3(0, 1.3f, 0.04f)).transform;
        body.localRotation = Quaternion.Euler(16, 0, 0);
        Vector3 HullAt(float z, float angle) // point on the skin
        {
            float f = (z + 0.82f) / 1.68f, a = angle * Mathf.Deg2Rad;
            float r = Mathf.Max(0.05f, f < 0.42f ? Mathf.Pow(Mathf.Sin(f / 0.42f * Mathf.PI * 0.5f), 0.62f) : Mathf.Pow(Mathf.Cos((f - 0.42f) / 0.58f * Mathf.PI * 0.5f), 0.85f) * 0.86f + 0.14f * (1 - (f - 0.42f) / 0.58f)) * 0.36f;
            return new Vector3(Mathf.Cos(a) * r * 0.94f, Mathf.Sin(a) * r * (Mathf.Sin(a) > 0 ? 1 : 0.92f) + Mathf.Max(0, f - 0.5f) * 0.28f + Mathf.Max(0, 0.22f - f) * 0.35f, z);
        }
        Part("Hull", body, M("TralaleroHull", () =>
        {
            var k = new MeshKit();
            const int Rings = 40, Segments = 40;
            for (int j = 0; j <= Rings; j++)
            {
                float f = j / (float)Rings, z = Mathf.Lerp(-0.82f, 0.86f, f);
                float r = f < 0.42f ? Mathf.Pow(Mathf.Sin(f / 0.42f * Mathf.PI * 0.5f), 0.62f) : Mathf.Pow(Mathf.Cos((f - 0.42f) / 0.58f * Mathf.PI * 0.5f), 0.85f) * 0.86f + 0.14f * (1 - (f - 0.42f) / 0.58f);
                r = Mathf.Max(r, j == Rings ? 0 : 0.05f) * 0.36f;
                float lift = Mathf.Max(0, f - 0.5f) * 0.28f + Mathf.Max(0, 0.22f - f) * 0.35f; // raised snout and tail
                for (int s = 0; s <= Segments; s++)
                {
                    float a = s / (float)Segments * Mathf.PI * 2;
                    var d = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0);
                    k.Vert(new Vector3(d.x * r * 0.94f, d.y * r * (d.y > 0 ? 1 : 0.92f) + lift, z), d + Vector3.forward * (f < 0.2f ? (f - 0.2f) * 5 : (f - 0.42f) * 0.6f), new Vector2(z, a));
                }
            }
            for (int j = 0; j < Rings; j++)
                for (int s = 0; s < Segments; s++) { int q = j * (Segments + 1) + s; k.Quad(q, q + 1, q + Segments + 2, q + Segments + 1); }
            return k.Tint(p => Countershade(p, 0.02f + Mathf.Max(0, p.z) * 0.12f + Mathf.Max(0, -0.45f - p.z) * 0.3f));
        }), sharkSkin);
        Mesh dorsal = M("TralaleroDorsal", () => MeshKit.Blade(
            new[] { new Vector2(-0.2f, 0), new Vector2(-0.1f, 0.14f), new Vector2(0.03f, 0.26f), new Vector2(0.16f, 0.33f) },
            new[] { new Vector2(0.2f, 0), new Vector2(0.14f, 0.11f), new Vector2(0.13f, 0.22f), new Vector2(0.18f, 0.33f) }, 0.05f).Tint(_ => back));
        Part("Dorsal Fin", body, dorsal, sharkSkin, new Vector3(0, 0.32f, 0.08f), new Vector3(0, -90, 0));
        Mesh tail = M("TralaleroTail", () => MeshKit.Blade(
            new[] { new Vector2(0.3f, 0.42f), new Vector2(0.1f, 0.2f), new Vector2(-0.04f, 0.04f), new Vector2(0.08f, -0.14f), new Vector2(0.22f, -0.27f) },
            new[] { new Vector2(0.33f, 0.4f), new Vector2(0.2f, 0.17f), new Vector2(0.11f, 0.01f), new Vector2(0.15f, -0.12f), new Vector2(0.24f, -0.26f) }, 0.045f).Tint(_ => back));
        Part("Tail Fin", body, tail, sharkSkin, new Vector3(0, 0.14f, 0.8f), new Vector3(0, -90, 0));

        Part("Second Dorsal", body, dorsal, sharkSkin, HullAt(0.56f, 90) + Vector3.down * 0.015f, new Vector3(0, -90, 0), Vector3.one * 0.36f);
        Part("Anal Fin", body, dorsal, sharkSkin, HullAt(0.52f, 270) + Vector3.up * 0.015f, new Vector3(0, -90, 0), new Vector3(0.34f, -0.34f, 0.34f));
        Mesh seam = M("TralaleroScar", () => MeshKit.Tube(new[] { new Vector3(0, -0.06f, 0.004f), new Vector3(0, 0, -0.004f), new Vector3(0, 0.06f, 0.004f) }, new[] { 0.003f, 0.008f, 0.003f }, 6, 4).Tint(_ => belly));
        foreach (var (z, a, tilt) in new[] { (0.02f, 46f, 24f), (0.07f, 43f, 18f), (0.12f, 47f, 27f), (-0.42f, 58f, -35f) }) // old fights
            foreach (float flip in new[] { 180f }) // on the side the player sees
                Part("Scar", body, seam, sharkSkin, HullAt(z, flip - a), new Vector3(tilt, 0, 90 - a), Vector3.one);
        foreach (int s in new[] { -1, 1 })
        {
            float Side(float a) => s > 0 ? a : 180 - a;
            Part("Lateral Line", body, M("TralaleroLine" + (s < 0 ? "L" : "R"), () => MeshKit.Tube(new[] { HullAt(-0.1f, Side(18)), HullAt(0.15f, Side(20)), HullAt(0.4f, Side(22)), HullAt(0.66f, Side(24)) }, new[] { 0.002f, 0.005f, 0.005f, 0.002f }, 6).Tint(_ => Color.Lerp(back, Color.black, 0.35f))), sharkSkin);
            for (int i = 0; i < 9; i++) // pores on the snout
                Part("Pore@Head", body, Ball(), black, HullAt(-0.77f + i % 3 * 0.045f, Side(62 - i / 3 * 20 - i % 3 * 4)), default, Vector3.one * 0.0065f);
        }

        // Side fins flap in panic.
        Mesh fin = M("TralaleroFin", () => MeshKit.Blade(
            new[] { new Vector2(0, 0.1f), new Vector2(0.16f, 0.07f), new Vector2(0.32f, -0.04f), new Vector2(0.42f, -0.19f) },
            new[] { new Vector2(0, -0.12f), new Vector2(0.14f, -0.12f), new Vector2(0.28f, -0.17f), new Vector2(0.4f, -0.21f) }, 0.04f).Tint(_ => back));
        void Fin(string name, int s)
        {
            var pivot = Empty(name, body, new Vector3(s * 0.31f, -0.05f, -0.16f)).transform;
            Part("Fin", pivot, fin, sharkSkin, default, new Vector3(0, s * 20, 0), new Vector3(s, 1, 1));
        }
        Fin("Left Fin", -1);
        Fin("Right Fin", 1);

        // Two elongated fin-legs, each in a sneaker.
        Mesh shoe = M("TralaleroShoe", () => MeshKit.Sphere(1, 26, 16).Warp(p => new Vector3(p.x * (0.098f - p.z * 0.008f), 0.06f + Mathf.Max(p.y, -0.3f) * (0.085f + Mathf.Max(0, p.z + 0.15f) * 0.075f), p.z * 0.19f - 0.06f)));
        Mesh sole = M("TralaleroSole", () => MeshKit.Cylinder(1f, 0.97f, 0.05f, 28, 0.02f).Warp(p => new Vector3(p.x * (0.108f - p.z * 0.008f), p.y, p.z * 0.208f - 0.06f)));
        Mesh collar = M("TralaleroCollar", () => MeshKit.Lathe(20, new Vector2(0.05f, 0), new Vector2(0.088f, 0), new Vector2(0.088f, 0.035f), new Vector2(0.07f, 0.06f), new Vector2(0.05f, 0.05f)));
        Mesh cap = M("TralaleroToe", () => MeshKit.Sphere(1, 20, 12).Warp(p => new Vector3(p.x * 0.088f, 0.048f + Mathf.Max(p.y, -0.2f) * 0.058f, p.z * 0.075f - 0.188f)));
        Mesh lace = BoxMesh(new Vector3(0.11f, 0.016f, 0.02f), 0.006f);
        void Leg(string name, Vector3 hip, Vector3 foot, float yaw)
        {
            Vector3 mid = Vector3.Lerp(hip, foot, 0.5f) + new Vector3(Mathf.Sign(hip.x) * 0.05f, 0, -0.05f);
            string lr = hip.x < 0 ? "L" : "R";
            Part(name, vis, M("Tralalero" + name.Replace(" ", ""), () => MeshKit.Tube(new[] { hip, mid, foot + Vector3.up * 0.1f }, new[] { 0.13f, 0.085f, 0.05f }, 16, 10).Tint(p => Countershade(p, 0.72f))), sharkSkin);
            var s = Empty("Sneaker", vis, foot).transform;
            s.localRotation = Quaternion.Euler(0, yaw, 0);
            Part("Upper", s, shoe, sneaker);
            Part("Sole Line@Foot" + lr, s, M("TralaleroSoleLine", () => MeshKit.Cylinder(1f, 1f, 0.012f, 28, 0.004f).Warp(p => new Vector3(p.x * (0.1095f - p.z * 0.008f), p.y, p.z * 0.21f - 0.06f))), sneaker, new Vector3(0, 0.02f, 0));
            Part("Sock@Foot" + lr, s, M("TralaleroSock", () => MeshKit.Lathe(18, new Vector2(0.05f, 0), new Vector2(0.066f, 0.005f), new Vector2(0.061f, 0.07f), new Vector2(0.066f, 0.09f), new Vector2(0.066f, 0.115f), new Vector2(0.05f, 0.12f))), sneakerLace, new Vector3(0, 0.16f, 0.012f));
            Part("Sock Stripe@Foot" + lr, s, M("TralaleroSockStripe", () => MeshKit.Cylinder(0.0675f, 0.0675f, 0.011f, 18, 0.003f)), stripeRed, new Vector3(0, 0.251f, 0.012f));
            Part("Heel Tab@Foot" + lr, s, M("TralaleroHeel", () => MeshKit.Box(new Vector3(0.05f, 0.06f, 0.016f), 0.006f)), sneakerSole, new Vector3(0, 0.115f, 0.118f), new Vector3(-12, 0, 0));
            foreach (int e in new[] { -1, 1 })
            {
                for (int i = 0; i < 2; i++) Part("Panel@Foot" + lr, s, M("TralaleroPanel", () => MeshKit.Box(new Vector3(0.012f, 0.062f, 0.017f), 0.004f)), sneakerSole, new Vector3(e * 0.0875f, 0.092f, 0.005f - i * 0.036f), new Vector3(28, 0, e * 20));
                for (int i = 0; i < 3; i++) Part("Eyelet@Foot" + lr, s, Ball(), steel, new Vector3(e * 0.055f, 0.143f - i * 0.016f, -0.066f - i * 0.034f), default, Vector3.one * 0.0085f);
                Part("Bow@Foot" + lr, s, M("TralaleroBow", () => MeshKit.Tube(new[] { Vector3.zero, new Vector3(0.03f, 0.018f, -0.012f), new Vector3(0.052f, 0.002f, -0.02f), new Vector3(0.03f, -0.012f, -0.016f), Vector3.zero }, new[] { 0.005f, 0.006f, 0.006f, 0.006f, 0.005f }, 6)), sneakerLace, new Vector3(0, 0.168f, -0.068f), default, new Vector3(e, 1, 1));
            }
            Part("Knee@Shin" + lr, vis, M("TralaleroKnee", () => MeshKit.Sphere(1, 16, 10).Tint(_ => belly)), sharkSkin, mid + new Vector3(0, 0.0f, -0.03f), default, new Vector3(0.07f, 0.075f, 0.068f));
            Part("Sole", s, sole, sneakerSole);
            Part("Collar", s, collar, sneakerSole, new Vector3(0, 0.125f, 0.015f));
            Part("Toe", s, cap, sneakerSole);
            for (int i = 0; i < 3; i++) Part("Lace", s, lace, sneakerLace, new Vector3(0, 0.15f - i * 0.016f, -0.07f - i * 0.034f), new Vector3(-26, 0, i % 2 == 0 ? 7 : -7));
        }
        // Under the middle of the body, so it balances.
        Leg("Left Leg", new Vector3(-0.16f, 1.12f, 0.03f), new Vector3(-0.21f, 0, 0.02f), 12);
        Leg("Right Leg", new Vector3(0.16f, 1.12f, 0.03f), new Vector3(0.21f, 0, 0.02f), -12);

        // Face and gills ride on the tilted body.
        foreach (var f in new[] { panic, ko }) { f.SetParent(body, false); }
        foreach (int s in new[] { -1, 1 })
        {
            Eye(panic, ko, new Vector3(s * 0.205f, 0.165f, -0.56f), 0.088f, -s * 36, s, irisBlue, sharkLid);
            for (int i = 0; i < 5; i++)
                Part("Gill", body, M("TralaleroGill", () => MeshKit.Tube(new[] { new Vector3(0, 0.09f, 0), new Vector3(0.012f, 0, 0.02f), new Vector3(0, -0.09f, 0) }, new[] { 0.006f, 0.011f, 0.006f }, 6, 4)), black, new Vector3(s * (0.318f + i * 0.005f), 0.03f, -0.34f + i * 0.046f), default, new Vector3(s, 1, 1));
            Part("Nostril", body, Ball(), black, new Vector3(s * 0.07f, 0.115f, -0.775f), default, new Vector3(0.014f, 0.01f, 0.01f));
        }
        Part("Mouth", panic, Ball(), mouth, new Vector3(0, -0.085f, -0.6f), new Vector3(-20, 0, 0), new Vector3(0.2f, 0.1f, 0.13f));
        Part("Gums", panic, Ball(), gum, new Vector3(0, -0.015f, -0.6f), new Vector3(-14, 0, 0), new Vector3(0.2f, 0.035f, 0.145f));
        Part("Tongue", panic, Ball(), tongue, new Vector3(0, -0.135f, -0.63f), new Vector3(-10, 0, 0), new Vector3(0.11f, 0.035f, 0.09f));
        Mesh tooth = M("TralaleroTooth", () => MeshKit.Lathe(5, new Vector2(0, -0.055f), new Vector2(0.022f, 0), new Vector2(0, 0.004f)));
        for (int i = 0; i < 9; i++)
        {
            float a = Mathf.Lerp(-78, 78, i / 8f) * Mathf.Deg2Rad;
            Part("Tooth", panic, tooth, white, new Vector3(Mathf.Sin(a) * 0.185f, -0.03f, -0.61f - Mathf.Cos(a) * 0.125f), new Vector3(6, -a * Mathf.Rad2Deg, 0));
            Part("Tooth", panic, tooth, white, new Vector3(Mathf.Sin(a + 0.16f) * 0.15f, -0.03f, -0.6f - Mathf.Cos(a + 0.16f) * 0.095f), new Vector3(16, -a * Mathf.Rad2Deg, 0), Vector3.one * 0.75f); // second row
            if (i % 2 == 0 && i > 0 && i < 8) Part("Tooth", panic, tooth, white, new Vector3(Mathf.Sin(a) * 0.165f, -0.155f, -0.595f - Mathf.Cos(a) * 0.105f), new Vector3(180, a * Mathf.Rad2Deg, 0), Vector3.one * 0.8f);
        }
        Part("Grimace", ko, M("TralaleroGrimace", () => MeshKit.Tube(new[] { new Vector3(-0.19f, -0.07f, -0.5f), new Vector3(-0.1f, -0.01f, -0.67f), new Vector3(0, 0.005f, -0.71f), new Vector3(0.1f, -0.01f, -0.67f), new Vector3(0.19f, -0.07f, -0.5f) }, new[] { 0.01f, 0.014f, 0.014f, 0.014f, 0.01f }, 8)), black);
        Part("Tongue", ko, Ball(), tongue, new Vector3(0.09f, -0.06f, -0.69f), new Vector3(0, 0, 12), new Vector3(0.045f, 0.085f, 0.025f));
        Part("Sweat", panic, meshes["Drop"], sweat, new Vector3(0.3f, 0.38f, -0.42f), new Vector3(0, 0, -14));
        // Joints are placed in the tilted body's own space, then expressed in character space.
        Matrix4x4 tilted = vis.worldToLocalMatrix * body.localToWorldMatrix;
        Vector3 B(float x, float y, float z) => tilted.MultiplyPoint3x4(new Vector3(x, y, z));
        t.Bone("Hips", null, B(0, -0.05f, 0.12f));
        t.Bone("Spine", "Hips", B(0, 0, -0.02f));
        t.Bone("Chest", "Spine", B(0, 0.02f, -0.17f));
        t.Bone("Head", "Chest", B(0, 0.04f, -0.34f));
        t.Bone("Tail1", "Hips", B(0, 0.03f, 0.38f));
        t.Bone("Tail2", "Tail1", B(0, 0.12f, 0.64f));
        t.Bone("Mouth", "Head", B(0, -0.02f, -0.6f));
        t.Pair("Eye", "Head", B(0.205f, 0.165f, -0.56f));
        t.Pair("Pupil", "Eye", B(0.235f, 0.165f, -0.6f));
        t.Pair("Arm", "Chest", B(0.31f, -0.05f, -0.16f));
        t.Pair("Fore", "Arm", B(0.46f, -0.08f, -0.21f));
        t.Pair("Hand", "Fore", B(0.59f, -0.15f, -0.26f));
        t.Pair("Leg", "Hips", new Vector3(0.16f, 1.1f, 0.03f));
        t.Pair("Shin", "Leg", new Vector3(0.235f, 0.56f, -0.025f));
        t.Pair("Foot", "Shin", new Vector3(0.21f, 0.11f, 0.02f));
        var hull = new Chain
        {
            bones = new[] { "Head", "Chest", "Spine", "Hips", "Tail1", "Tail2" },
            points = new[] { B(0, 0.1f, -0.85f), t.bind["Head"], t.bind["Chest"], t.bind["Spine"], B(0, 0, 0.3f), t.bind["Tail2"], B(0, 0.24f, 0.95f) },
        };
        Skin(t, (part, c) =>
        {
            string side = c.x < 0 ? "L" : "R";
            switch (part)
            {
                case "Left Leg": return Along(t, t.bind["FootL"] + Vector3.down * 0.1f, "LegL", "ShinL", "FootL");
                case "Right Leg": return Along(t, t.bind["FootR"] + Vector3.down * 0.1f, "LegR", "ShinR", "FootR");
                case "Upper": case "Sole": case "Collar": case "Toe": case "Lace": return Rigid("Foot" + side);
                case "Fin": return Along(t, B(c.x < 0 ? -0.72f : 0.72f, -0.24f, -0.3f), "Arm" + side, "Fore" + side, "Hand" + side);
                case "Tail Fin": return Rigid("Tail2");
                case "Mouth": case "Gums": case "Tooth": return Rigid("Mouth");
                case "Tongue": return Rigid(c.x > 0.04f ? "Head" : "Mouth");
                case "Grimace": case "Squint": return Rigid("Head");
                case "Eye": return Rigid("Eye" + side);
                case "Pupil": case "Glint": return Rigid("Pupil" + side);
                default: return hull;
            }
        });
        var limbs = new List<Enemy.Limb>
        {
            Limb(t, "Hips", -1, B(0, 0, -0.45f), B(0, 0.02f, 0.3f), 0.28f, 2.6f),
            Limb(t, "Tail1", 0, B(0, 0.08f, 0.5f), B(0, 0.16f, 0.8f), 0.1f, 0.4f),
        };
        foreach (string s in new[] { "L", "R" }) limbs.AddRange(TwoPiece(t, "Leg" + s, "Shin" + s, "Foot" + s, 0, limbs.Count, 0.08f));
        return Finish(t, limbs.ToArray());
    }

    // ------------------------------------------------------------------ TNT

    /// <summary>The fuse of a bundle 0.74 high, spitting sparks.</summary>
    static void BurningFuse(Transform vis)
    {
        Part("Fuse", vis, M("TntFuse", () => MeshKit.Tube(new[] { new Vector3(0, 0.74f, 0), new Vector3(0.03f, 0.87f, 0.02f), new Vector3(0.12f, 0.93f, -0.02f), new Vector3(0.19f, 1.0f, -0.06f) }, new[] { 0.02f, 0.018f, 0.018f, 0.016f }, 8)), rope);
        var tip = Empty("Sparks", vis, new Vector3(0.195f, 1.02f, -0.065f));
        var ps = tip.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.15f, 0.45f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.6f, 2.4f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.09f);
        main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.85f, 0.4f), new Color(1f, 0.45f, 0.12f));
        main.gravityModifier = 0.35f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 40;
        var emission = ps.emission;
        emission.rateOverTime = 45;
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = 0.01f;
        var size = ps.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1, AnimationCurve.Linear(0, 1, 1, 0));
        var r = ps.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = fxGlow;
        r.renderMode = ParticleSystemRenderMode.Stretch;
        r.velocityScale = 0.05f;
        r.lengthScale = 1.2f;
        NoShadow(Part("Ember", vis, Ball(), lanternGlow, tip.transform.localPosition, default, Vector3.one * 0.028f));
    }

    /// <summary>The square box: red boards in a wooden frame, TNT on every side. Explodes when it falls to the ground.</summary>
    static Tnt BuildTntBoxPrefab()
    {
        const float Size = 0.76f, Half = Size / 2;
        var go = new GameObject("TNT Box");
        var col = go.AddComponent<BoxCollider>();
        col.size = Vector3.one * Size;
        col.center = Vector3.up * Half;
        var rb = go.AddComponent<Rigidbody>();
        rb.mass = 2.5f;
        rb.sleepThreshold = 0.02f;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        var tnt = go.AddComponent<Tnt>();
        tnt.explodesOnLanding = true;
        tnt.reach = 3.6f;
        Transform vis = tnt.visual = Empty("Visual", go.transform).transform;

        Part("Boards", vis, M("TntBoxBoards", () => MeshKit.Box(Vector3.one * (Size - 0.05f), 0.02f)), tntBoards, Vector3.up * Half);
        Mesh beam = M("TntBoxBeam", () => MeshKit.Box(new Vector3(Size, 0.1f, 0.1f), 0.018f));
        const float Edge = Half - 0.05f;
        for (int x = -1; x <= 1; x += 2)
            for (int z = -1; z <= 1; z += 2)
            {
                Part("Beam", vis, beam, tntFrame, new Vector3(0, Half + x * Edge, z * Edge));
                Part("Beam", vis, beam, tntFrame, new Vector3(z * Edge, Half + x * Edge, 0), new Vector3(0, 90, 0), new Vector3(0.74f, 1, 1));
                Part("Beam", vis, beam, tntFrame, new Vector3(x * Edge, Half, z * Edge), new Vector3(0, 0, 90), new Vector3(0.74f, 1, 1));
                foreach (float y in new[] { -Edge, Edge }) Part("Nail", vis, Ball(), tntInk, new Vector3(x * Edge, Half + y, z * (Half + 0.002f)), default, new Vector3(0.016f, 0.016f, 0.008f));
            }
        Mesh plate = M("TntBoxPlate", () => MeshKit.Box(new Vector3(0.55f, 0.3f, 0.03f), 0.01f));
        for (int side = 0; side < 4; side++)
        {
            Quaternion turn = Quaternion.Euler(0, side * 90, 0);
            Part("Plate", vis, plate, tntPaper, Vector3.up * Half + turn * new Vector3(0, 0, -Half + 0.015f), new Vector3(0, side * 90, 0));
            Part("TNT", vis, meshes["TntLetters"], tntInk, Vector3.up * Half + turn * new Vector3(0, 0, -Half - 0.004f), new Vector3(0, side * 90, 0), new Vector3(1.35f, 1.35f, 1));
        }
        BurningFuse(Empty("Fuse Holder", vis, new Vector3(0, Size - 0.76f, 0)).transform);

        var prefab = PrefabUtility.SaveAsPrefabAsset(go, $"{Root}/Prefabs/TNT Box.prefab");
        Object.DestroyImmediate(go);
        return prefab.GetComponent<Tnt>();
    }

    static Tnt BuildTntPrefab()
    {
        var go = new GameObject("TNT");
        var col = go.AddComponent<BoxCollider>();
        col.size = new Vector3(0.66f, 0.78f, 0.66f);
        col.center = new Vector3(0, 0.39f, 0);
        var rb = go.AddComponent<Rigidbody>();
        rb.mass = 2f;
        rb.sleepThreshold = 0.02f;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        var tnt = go.AddComponent<Tnt>();
        Transform vis = tnt.visual = Empty("Visual", go.transform).transform;

        Mesh stick = M("TntStick", () => MeshKit.Lathe(20, new Vector2(0, 0), new Vector2(0.105f, 0), new Vector2(0.115f, 0.012f), new Vector2(0.115f, 0.748f), new Vector2(0.105f, 0.76f), new Vector2(0.09f, 0.752f), new Vector2(0.085f, 0.73f), new Vector2(0, 0.73f)));
        for (int i = 0; i < 7; i++)
        {
            float a = (i * 60 + 30) * Mathf.Deg2Rad;
            Vector3 p = i == 6 ? Vector3.up * 0.04f : new Vector3(Mathf.Cos(a) * 0.222f, (i * 7 % 3) * 0.012f, Mathf.Sin(a) * 0.222f);
            Part("Stick", vis, stick, tntRed, p, new Vector3(0, i * 50, 0));
            Part("Wick End", vis, Ball(), tntPaper, p + Vector3.up * 0.735f, default, new Vector3(0.075f, 0.018f, 0.075f));
        }
        // Paper label and twine wrap the hexagonal bundle.
        Mesh Wrap(string key, float y, float height, float grow) => M(key, () => MeshKit.Lathe(48, new Vector2(0.3f, y), new Vector2(1f, y), new Vector2(1f, y + height), new Vector2(0.3f, y + height)).Warp(p =>
        {
            float r = new Vector2(p.x, p.z).magnitude;
            if (r < 0.5f) return p;
            float a = Mathf.Atan2(p.z, p.x), corner = Mathf.Repeat(a - Mathf.PI / 6 + Mathf.PI / 6, Mathf.PI / 3) - Mathf.PI / 6;
            float hull = 0.222f * Mathf.Cos(Mathf.PI / 6) / Mathf.Cos(corner) + 0.115f + grow;
            return new Vector3(p.x / r * hull, p.y, p.z / r * hull);
        }));
        Part("Label", vis, Wrap("TntLabel", 0.23f, 0.3f, 0.008f), tntPaper);
        Part("Twine", vis, Wrap("TntTwineLow", 0.12f, 0.045f, 0.02f), rope);
        Part("Twine", vis, Wrap("TntTwineHigh", 0.6f, 0.045f, 0.02f), rope);
        Mesh letters = M("TntLetters", () =>
        {
            var k = new MeshKit();
            void Bar(float x, float y, float w, float h, float tilt = 0) => k.Add(MeshKit.Box(new Vector3(w, h, 0.02f), 0.004f), new Vector3(x, y, 0), Quaternion.Euler(0, 0, tilt));
            foreach (float x in new[] { -0.133f, 0.133f }) { Bar(x, 0.06f, 0.084f, 0.034f); Bar(x, 0, 0.034f, 0.15f); }
            foreach (float x in new[] { -0.05f, 0.05f }) Bar(x, 0, 0.022f, 0.15f);
            Bar(0, 0, 0.022f, 0.165f, 34);
            return k;
        });
        for (int side = 0; side < 6; side += 1)
        {
            if (side % 2 == 1) continue;
            var turn = Quaternion.Euler(0, side * 60, 0);
            Part("TNT", vis, letters, tntInk, turn * new Vector3(0, 0.38f, -0.322f), new Vector3(0, side * 60, 0), new Vector3(1.05f, 1.2f, 1));
        }

        BurningFuse(vis);

        var prefab = PrefabUtility.SaveAsPrefabAsset(go, $"{Root}/Prefabs/TNT.prefab");
        Object.DestroyImmediate(go);
        return prefab.GetComponent<Tnt>();
    }

    // ------------------------------------------------------------------ beach

    static void BuildBeach()
    {
        beachProps = Empty("Beach");
        Transform land = beachProps.transform;
        float Y(float x, float z) => AnimeLandscape.BeachHeight(x, z);

        // UV.x doubles as the "dirt" mask: wet sand along the waterline.
        var ground = Part("Sand", land, M("BeachSand", () => MeshKit.Surface(new Rect(-95, -45, 135, 125), 190, 176, AnimeLandscape.BeachHeight,
            (x, z) => Mathf.Clamp01(1.15f - Mathf.Abs(AnimeLandscape.Shore(x, z) + 0.6f) * 0.28f))), sand);
        ground.AddComponent<MeshCollider>().sharedMesh = ground.GetComponent<MeshFilter>().sharedMesh;
        NoShadow(Part("Sea", land, M("BeachSea", () => MeshKit.Sea(new Vector2(8, 45), (x, z) => AnimeLandscape.SeaLevel - Y(x, z))), sea, new Vector3(0, AnimeLandscape.SeaLevel, 0)));

        var rng = new System.Random(91);
        float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);

        // Coconut palms: ringed, leaning trunks.
        for (int i = 0; i < 3; i++)
        {
            int s = i;
            M("PalmTrunk" + i, () =>
            {
                float lean = 0.8f + s * 0.75f;
                var path = new[] { new Vector3(0, -0.5f, 0), new Vector3(0.12f * lean, 1.3f, 0), new Vector3(0.5f * lean, 3.1f, 0), new Vector3(1.05f * lean, 4.9f, 0), new Vector3(1.4f * lean, 6.5f, 0) };
                var k = MeshKit.Tube(path, new[] { 0.36f, 0.22f, 0.18f, 0.155f, 0.14f }, 14, 14);
                return k.Warp(p => { float ring = 1 + 0.09f * Mathf.Pow(Mathf.Repeat(p.y * 3.1f, 1), 3); float cx = Center(p.y, lean); return new Vector3(cx + (p.x - cx) * ring, p.y, p.z * ring); });
            });
            M("PalmCrown" + i, () => MeshKit.Palm(5 + s * 7, 17));
        }
        float Center(float y, float lean) => lean * 1.4f * Mathf.Pow(Mathf.Clamp01((y + 0.5f) / 7f), 1.7f);
        void Palm(float x, float z, float size, float yaw, int kind)
        {
            var t = Empty("Palm", land, new Vector3(x, Y(x, z), z)).transform;
            t.localScale = Vector3.one * size;
            t.localRotation = Quaternion.Euler(0, yaw, 0);
            Part("Trunk", t, meshes["PalmTrunk" + kind], palmBark);
            var top = new Vector3(1.4f * (0.8f + kind * 0.75f), 6.45f, 0);
            Part("Crown", t, meshes["PalmCrown" + kind], palmLeaf, top);
            for (int i = 0; i < 4; i++) NoShadow(Part("Coconut", t, M("Nut", () => MeshKit.Sphere(1, 12, 8)), coconut, top + Quaternion.Euler(0, i * 100 + 20, 0) * new Vector3(0, -0.2f - i % 2 * 0.12f, 0.23f), default, new Vector3(0.16f, 0.185f, 0.16f)));
        }
        Palm(-8.2f, 9f, 1.05f, 12, 1); Palm(-9.6f, 11.5f, 0.85f, 150, 0); Palm(10.5f, 14f, 1.05f, 195, 1); Palm(-11.5f, 19f, 1.15f, -20, 2); Palm(-13.5f, 24f, 1.25f, 30, 1);
        Palm(12f, 26f, 1.05f, 160, 2); Palm(-12f, 33f, 1.2f, 5, 2); Palm(-10.5f, 40f, 1.25f, -60, 1); Palm(8.5f, 41f, 1.1f, 215, 0);
        for (int i = 0, tries = 0; i < 34 && tries < 500; tries++)
        {
            float x = R(-62, -15), z = R(-4, 62);
            if (AnimeLandscape.Shore(x, z) < 4) continue;
            Palm(x, z, R(0.95f, 1.45f), R(0, 360), rng.Next(3));
            i++;
        }
        // Broad-leaf scrub on the dunes.
        for (int i = 0; i < 60; i++)
        {
            float x = R(-48, -10.5f), z = R(-2, 50);
            if (AnimeLandscape.Shore(x, z) < 3) continue;
            Part("Scrub", land, meshes["Bush"], leaves[rng.Next(2)], new Vector3(x, Y(x, z) + 0.15f, z), new Vector3(0, R(0, 360), 0), Vector3.one * R(0.7f, 1.9f));
        }
        for (int i = 0; i < 30; i++)
        {
            float x = i % 3 == 0 ? R(-24, -9) : R(10, 20), z = R(2, 54);
            Part("Beach Rock", land, meshes[i % 2 == 0 ? "Rock" : "Rock2"], coralStone, new Vector3(x, Y(x, z) + 0.1f, z), new Vector3(R(-10, 10), R(0, 360), 0), Vector3.one * R(0.5f, 1.7f));
        }
        // Sea stacks and islands toward the horizon.
        foreach (Vector4 p in new[] { new Vector4(27, 62, 0.8f, 0), new Vector4(31, 66, 1.25f, 1), new Vector4(-30, 88, 1.5f, 2), new Vector4(52, 110, 2.1f, 2) })
        {
            Part("Sea Stack", land, meshes["Spire" + (int)p.w], coralStone, new Vector3(p.x, 2.2f * p.z, p.y), new Vector3(3, p.x * 41, -4), Vector3.one * p.z);
            Part("Stack Scrub", land, meshes["CrownFar1"], leaves[0], new Vector3(p.x, 8.6f * p.z, p.y), default, new Vector3(1, 0.6f, 1) * p.z);
        }
        for (int i = 0; i < 3; i++)
        {
            int s = i;
            Mesh hill = M("Island" + i, () => MeshKit.Surface(new Rect(-1.2f, -1, 2.4f, 2), 90, 72, (x, z) =>
            {
                float d = 1 - new Vector2(x * 0.85f, z).magnitude + (Mathf.PerlinNoise(x * 3 + s * 9, z * 3 + 4) - 0.5f) * 0.5f;
                return d < 0 ? d * 0.2f : Mathf.Pow(d, 1.2f) * (0.3f + 0.75f * Mathf.PerlinNoise(x * 2.2f + s * 5, z * 2.2f + 7) + 0.2f * Mathf.PerlinNoise(x * 9, z * 9 + s));
            }, (x, z) => 0));
            var at = new[] { new Vector3(-150, -2, 330), new Vector3(215, -2, 430), new Vector3(20, -2, 640) }[i];
            NoShadow(Part("Island", land, hill, island, at, default, new[] { new Vector3(85, 62, 60), new Vector3(120, 95, 80), new Vector3(170, 85, 90) }[i]));
        }

        Parasol(land, new Vector3(-7.6f, Y(-7.6f, 15.5f), 15.5f), 12, stripeRed);
        Parasol(land, new Vector3(9.2f, Y(9.2f, 20.5f), 20.5f), -14, stripeBlue);
        Surfboard(land, new Vector3(-6.4f, Y(-6.4f, 18.4f), 18.4f), 8, stripeBlue);
        Surfboard(land, new Vector3(-5.8f, Y(-5.8f, 19.2f), 19.2f), -12, stripeRed);
        Sailboat(land, new Vector3(44, AnimeLandscape.SeaLevel, 92), -35, 1.5f, stripeRed);
        Sailboat(land, new Vector3(-38, AnimeLandscape.SeaLevel, 150), 30, 1.7f, stripeBlue);

        // Shells and starfish on the sand.
        Mesh star = M("Starfish", () =>
        {
            var k = new MeshKit();
            for (int i = 0; i < 5; i++)
            {
                var d = Quaternion.Euler(0, i * 72, 0);
                k.Add(MeshKit.Tube(new[] { new Vector3(0, 0.03f, 0), new Vector3(0, 0.035f, 0.1f), new Vector3(0.01f, 0.015f, 0.2f) }, new[] { 0.055f, 0.042f, 0.014f }, 8, 4), Vector3.zero, d);
            }
            return k;
        });
        Mesh conch = M("Conch", () => MeshKit.Lathe(12, new Vector2(0, 0), new Vector2(0.05f, 0.03f), new Vector2(0.09f, 0.08f), new Vector2(0.075f, 0.11f), new Vector2(0.07f, 0.12f), new Vector2(0.05f, 0.15f), new Vector2(0.045f, 0.16f), new Vector2(0, 0.24f)));
        for (int i = 0; i < 34; i++)
        {
            float x = R(-9, 11), z = R(2.5f, 27);
            if (Mathf.Abs(x) < 1.5f) continue;
            bool isStar = i % 2 == 0;
            Part(isStar ? "Starfish" : "Shell", land, isStar ? star : conch, isStar ? (i % 4 == 0 ? stripeRed : shell) : shell, new Vector3(x, Y(x, z) + (isStar ? 0 : 0.05f), z), new Vector3(isStar ? 0 : 80, R(0, 360), 0), Vector3.one * R(0.7f, 1.3f));
        }

        // Gulls circling over the bay.
        Mesh gull = M("Gull", () => new MeshKit()
            .Add(MeshKit.Sphere(1, 12, 8), Vector3.zero, null, new Vector3(0.12f, 0.1f, 0.34f))
            .Add(MeshKit.Tube(new[] { new Vector3(-1.1f, 0.08f, 0.16f), new Vector3(-0.5f, 0.26f, -0.02f), new Vector3(0, 0.05f, 0), new Vector3(0.5f, 0.26f, -0.02f), new Vector3(1.1f, 0.08f, 0.16f) }, new[] { 0.02f, 0.1f, 0.13f, 0.1f, 0.02f }, 8, 6).Warp(p => new Vector3(p.x, p.y * 1f, p.z)), Vector3.zero, null, Vector3.one));
        for (int i = 0; i < 6; i++)
        {
            var g = Part("Gull", land, gull, stripeWhite, new Vector3(-14 + i * 8, 13 + i % 3 * 3.2f, 58 + i % 2 * 16), default, Vector3.one * 0.95f);
            NoShadow(g);
            var d = g.AddComponent<Drift>();
            d.bob = 0.6f;
            d.circle = 9 + i * 2;
            d.turn = i % 2 == 0 ? 16 : -13;
        }
    }

    static void Parasol(Transform land, Vector3 at, float tilt, Material stripe)
    {
        var t = Empty("Parasol", land, at).transform;
        t.localRotation = Quaternion.Euler(6, 0, tilt);
        Part("Pole", t, M("ParasolPole", () => MeshKit.Cylinder(0.05f, 0.04f, 2.9f, 10)), stripeWhite, Vector3.down * 0.3f);
        for (int part = 0; part < 2; part++)
        {
            int odd = part;
            Part("Canopy", t, M("ParasolCanopy" + part, () =>
            {
                var k = new MeshKit();
                const int Panels = 10, Steps = 6;
                for (int p = odd; p < Panels; p += 2)
                    for (int j = 0; j <= Steps; j++)
                        for (int i = 0; i <= 3; i++)
                        {
                            float a = (p + i / 3f) * Mathf.PI * 2 / Panels, f = j / (float)Steps, sag = Mathf.Sin(i / 3f * Mathf.PI) * 0.09f * f;
                            Vector3 d = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                            int q = k.Vert(d * (1.75f * Mathf.Sin(f * 1.25f) - sag) + Vector3.up * (0.75f * Mathf.Cos(f * 1.5f) - sag * 0.4f), d * f + Vector3.up * 0.9f, new Vector2(a, f));
                            if (i > 0 && j > 0) k.Quad(q, q - 1, q - 5, q - 4);
                        }
                return k;
            }), part == 0 ? stripe : stripeWhite, new Vector3(0, 1.95f, 0));
        }
        Part("Towel", land, BoxMesh(new Vector3(0.95f, 0.03f, 1.9f), 0.012f), stripe, at + new Vector3(0.9f, 0.05f, -0.5f), new Vector3(0, 18, 0));
        Part("Towel Band", land, BoxMesh(new Vector3(0.97f, 0.034f, 0.22f), 0.012f), stripeWhite, at + new Vector3(0.9f, 0.052f, -0.5f), new Vector3(0, 18, 0));
    }

    static void Surfboard(Transform land, Vector3 at, float tilt, Material stripe)
    {
        var t = Empty("Surfboard", land, at).transform;
        t.localRotation = Quaternion.Euler(-8, 20, tilt);
        Part("Board", t, Ball(), stripeWhite, new Vector3(0, 1f, 0), default, new Vector3(0.29f, 1.28f, 0.05f));
        Part("Stripe", t, Ball(), stripe, new Vector3(0, 1f, -0.008f), default, new Vector3(0.085f, 1.23f, 0.05f));
    }

    static void Sailboat(Transform land, Vector3 at, float yaw, float size, Material stripe)
    {
        var t = Empty("Sailboat", land, at).transform;
        t.localRotation = Quaternion.Euler(0, yaw, 0);
        t.localScale = Vector3.one * size;
        var d = t.gameObject.AddComponent<Drift>();
        d.bob = 0.14f;
        d.rock = 3;
        Part("Hull", t, M("BoatHull", () => MeshKit.Sphere(1, 24, 14).Warp(p => new Vector3(p.x * 2.6f, (p.y > 0 ? 0.55f + p.x * p.x * 0.35f : 0.55f + p.y * 0.95f), p.z * 0.75f * (1 - 0.25f * p.x * p.x)))), wetWood);
        Part("Rail", t, M("BoatRail", () => MeshKit.Sphere(1, 24, 8).Warp(p => new Vector3(p.x * 2.64f, 0.5f + p.x * p.x * 0.33f + p.y * 0.09f, p.z * 0.78f * (1 - 0.25f * p.x * p.x)))), stripeWhite);
        Part("Mast", t, M("BoatMast", () => MeshKit.Cylinder(0.07f, 0.04f, 5.6f, 10)), bamboo, new Vector3(0.2f, 0.4f, 0));
        Mesh Sail(string key, Vector2 a, Vector2 b, Vector2 c) => M(key, () =>
        {
            var k = new MeshKit();
            const int N = 10;
            for (int j = 0; j <= N; j++)
                for (int i = 0; i <= N; i++)
                {
                    float v = j / (float)N, u = i / (float)N;
                    Vector2 p = Vector2.Lerp(Vector2.Lerp(a, b, u), c, v);
                    k.Vert(new Vector3(p.x, p.y, Mathf.Sin(u * Mathf.PI) * Mathf.Sin(Mathf.Min(1, v + 0.3f) * Mathf.PI) * 0.45f), new Vector3((u - 0.5f) * -0.8f, 0.1f, -1), p);
                }
            for (int j = 0; j < N; j++)
                for (int i = 0; i < N; i++) { int q = j * (N + 1) + i; k.Quad(q, q + 1, q + N + 2, q + N + 1); }
            return k;
        });
        Part("Main Sail", t, Sail("BoatMainSail", new Vector2(0.1f, 1.2f), new Vector2(-2.2f, 1.2f), new Vector2(0.15f, 5.8f)), sail);
        Part("Jib", t, Sail("BoatJib", new Vector2(0.4f, 1.25f), new Vector2(2.4f, 1.1f), new Vector2(0.3f, 5f)), stripe);
    }
}
