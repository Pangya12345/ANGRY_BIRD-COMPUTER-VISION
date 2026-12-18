using System.Collections.Generic;
using UnityEngine;

// Living details: birds waiting beside the slingshot, butterflies, sky lanterns, shooting stars, dolphins, flocks.
public static partial class AnimeSceneBuilder
{
    static GameObject dayLife, nightLife, snowLife, seaLife;

    static Wildlife Creature(string name, Transform parent, Vector3 at, Wildlife.Habit habit, float range, float pace)
    {
        var life = Empty(name, parent, at).AddComponent<Wildlife>();
        life.habit = habit;
        life.range = range;
        life.pace = pace;
        return life;
    }

    static void BuildWildlife(SlingshotController sling)
    {
        var waiting = Empty("Waiting Birds").AddComponent<WaitingBirds>();
        waiting.spots = new[]
        {
            new Vector3(-2.7f, 0, 2.6f), new Vector3(3f, 0, 2.8f), new Vector3(-4.3f, 0, 4.2f), new Vector3(4.9f, 0, 4.6f),
            new Vector3(-2.6f, 0, 6.2f), new Vector3(3.3f, 0, 6.6f), new Vector3(-5.6f, 0, 6.8f), new Vector3(6.1f, 0, 7.4f),
        };

        dayLife = Empty("Day Life");
        nightLife = Empty("Night Life");
        snowLife = Empty("Snow Life");
        seaLife = Empty("Sea Life");

        // Butterflies over the meadow.
        Mesh Wing(int s) => M("ButterflyWing" + (s < 0 ? "L" : "R"), () => new MeshKit()
            .Add(MeshKit.Sphere(1, 14, 8), new Vector3(s * 0.1f, 0, 0.05f), Quaternion.Euler(0, s * 35, 0), new Vector3(0.1f, 0.006f, 0.075f))
            .Add(MeshKit.Sphere(1, 12, 8), new Vector3(s * 0.075f, 0, -0.055f), Quaternion.Euler(0, s * -30, 0), new Vector3(0.07f, 0.006f, 0.055f)));
        var colours = new[] { "FF8A3C", "FFE05A", "6FC8FF", "FF7FB2", "FFFFFF" };
        Material Scale(int i) => Toon("Butterfly" + i, Hex(colours[i]), 1.2f, m => { m.SetColor("_EmissionColor", Hex(colours[i]) * 0.35f); m.SetFloat("_Cull", 0); });
        var rng = new System.Random(19);
        float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
        for (int i = 0; i < 12; i++)
        {
            float x = R(-9f, 9f), z = R(3f, 17f);
            var b = Creature("Butterfly", dayLife.transform, new Vector3(x, AnimeLandscape.Height(x, z) + 0.6f, z), Wildlife.Habit.Butterfly, 2.6f, R(0.7f, 1.2f));
            b.transform.localScale = Vector3.one * R(1f, 1.5f);
            NoShadow(Part("Body", b.transform, Ball(), black, default, default, new Vector3(0.022f, 0.022f, 0.11f)));
            b.wings = new Transform[2];
            foreach (int s in new[] { -1, 1 })
            {
                var hinge = Empty("Hinge", b.transform).transform;
                NoShadow(Part("Wing", hinge, Wing(s), Scale(i % colours.Length)));
                b.wings[(s + 1) / 2] = hinge;
            }
        }

        // A skein of geese far away.
        Mesh GooseWing(int s) => M("GooseWing" + (s < 0 ? "L" : "R"), () => MeshKit.Blade(Pts(0, 0.16f, s * 0.6f, 0.2f, s * 1.5f, -0.12f), Pts(0, -0.2f, s * 0.6f, -0.12f, s * 1.5f, -0.16f), 0.05f));
        void Skein(Transform parent, Vector3 at, float range, float pace, int count, Material mat)
        {
            var flock = Creature("Skein", parent, at, Wildlife.Habit.Formation, range, pace);
            var wings = new List<Transform>();
            for (int i = 0; i < count; i++)
            {
                int side = i % 2 == 0 ? 1 : -1, rank = (i + 1) / 2;
                var goose = Empty("Goose", flock.transform, new Vector3(-rank * 2.6f, rank * -0.25f, side * rank * 2.2f)).transform;
                goose.localRotation = Quaternion.Euler(0, 90, 0);
                NoShadow(Part("Body", goose, Ball(), mat, default, default, new Vector3(0.3f, 0.28f, 1.1f)));
                NoShadow(Part("Neck", goose, Ball(), mat, new Vector3(0, 0.1f, 0.85f), default, new Vector3(0.12f, 0.12f, 0.5f)));
                foreach (int s in new[] { -1, 1 })
                {
                    var hinge = Empty("Hinge", goose, new Vector3(s * 0.12f, 0.06f, 0)).transform;
                    NoShadow(Part("Wing", hinge, GooseWing(s), mat, default, new Vector3(90, 0, 0)));
                    wings.Add(hinge);
                }
            }
            flock.wings = wings.ToArray();
        }
        Material goose = Toon("Goose", Hex("5B5568"), 0, m => m.SetFloat("_Cull", 0));
        Skein(dayLife.transform, new Vector3(0, 46, 150), 130, 0.9f, 7, goose);
        Skein(snowLife.transform, new Vector3(0, 52, 160), 140, 0.7f, 9, goose);

        // Paper lanterns drifting into the night sky.
        Mesh paper = M("SkyLantern", () => MeshKit.Lathe(16, new Vector2(0.34f, -0.55f), new Vector2(0.52f, -0.1f), new Vector2(0.56f, 0.3f), new Vector2(0.4f, 0.62f), new Vector2(0, 0.7f)));
        Material paperGlow = Toon("SkyLantern", Hex("FFB057"), 0, m => { m.SetColor("_EmissionColor", new Color(2.3f, 0.95f, 0.26f)); m.SetFloat("_Cull", 0); });
        for (int i = 0; i < 34; i++)
        {
            float near = i / 33f, x = R(-46f, 46f) * Mathf.Lerp(0.6f, 1.5f, near);
            var lamp = Creature("Sky Lantern", nightLife.transform, new Vector3(x, 1f, Mathf.Lerp(42f, 130f, near)), Wildlife.Habit.SkyLantern, Mathf.Lerp(34f, 62f, near), R(0.7f, 1.4f));
            NoShadow(Part("Paper", lamp.transform, paper, paperGlow, default, default, Vector3.one * Mathf.Lerp(1.2f, 2f, near)));
        }
        for (int i = 0; i < 3; i++)
        {
            var star = Creature("Shooting Star", nightLife.transform, new Vector3(-70 + i * 70, 125, 380 + i * 7), Wildlife.Habit.ShootingStar, 110, 1.3f);
            var tail = star.gameObject.AddComponent<TrailRenderer>();
            tail.sharedMaterial = fxTrail;
            tail.time = 0.5f;
            tail.widthMultiplier = 2.2f;
            tail.widthCurve = AnimationCurve.Linear(0, 1, 1, 0);
            tail.startColor = new Color(0.9f, 0.97f, 1f, 1);
            tail.endColor = new Color(0.5f, 0.7f, 1f, 0);
            tail.emitting = false;
            tail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        // Dolphins leaping in the bay.
        Material skin = Toon("Dolphin", Hex("5F8FB0"), 1.5f, m => { m.SetFloat("_SpecStrength", 0.8f); m.SetFloat("_SpecSize", 0.35f); });
        Mesh body = M("Dolphin", () => new MeshKit()
            .Add(MeshKit.Tube(new[] { new Vector3(0, -0.25f, -1.5f), new Vector3(0, 0.05f, -0.8f), new Vector3(0, 0.14f, 0), new Vector3(0, 0.02f, 0.8f), new Vector3(0, -0.12f, 1.15f), new Vector3(0, -0.18f, 1.5f) }, new[] { 0.06f, 0.24f, 0.38f, 0.3f, 0.12f, 0.05f }, 14, 6), Vector3.zero)
            .Add(MeshKit.Sphere(1, 10, 8), new Vector3(0, 0.58f, -0.12f), Quaternion.Euler(-38, 0, 0), new Vector3(0.04f, 0.3f, 0.16f))
            .Add(MeshKit.Sphere(1, 10, 8), new Vector3(0.36f, -0.12f, 0.3f), Quaternion.Euler(0, -35, -28), new Vector3(0.3f, 0.04f, 0.13f))
            .Add(MeshKit.Sphere(1, 10, 8), new Vector3(-0.36f, -0.12f, 0.3f), Quaternion.Euler(0, 35, 28), new Vector3(0.3f, 0.04f, 0.13f))
            .Add(MeshKit.Sphere(1, 12, 8), new Vector3(0, -0.28f, -1.62f), null, new Vector3(0.46f, 0.04f, 0.18f)));
        for (int i = 0; i < 4; i++)
        {
            var d = Creature("Dolphin", seaLife.transform, new Vector3(i < 2 ? 19 + i * 3.5f : -23 - i * 3.5f, 0, 66 + i % 2 * 5), Wildlife.Habit.Dolphin, 3.2f + i % 2 * 0.6f, 0.9f + i * 0.07f);
            NoShadow(Part("Body", d.transform, body, skin, default, default, Vector3.one * 1.35f));
        }
    }
}
