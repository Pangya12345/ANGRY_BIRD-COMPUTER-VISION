using System;
using UnityEngine;

/// <summary>The acting: every clip is a function from 0..1 to a pose, recorded into an AnimationClip by Record().</summary>
public static partial class AnimeSceneBuilder
{
    static Acting Actor(Puppet p)
    {
        switch (p.enemy.name)
        {
            case "Tung": return new TungActing();
            case "Boneca": return new BonecaActing();
            case "Patapim": return new PatapimActing();
            default: return new TralaleroActing();
        }
    }

    /// <summary>Shared body mechanics. Each character overrides its stance and its signature moves.</summary>
    abstract class Acting
    {
        protected static float S(float u, float cycles = 1, float shift = 0) => Mathf.Sin(2 * Mathf.PI * (u * cycles + shift));
        protected static float Ease(float a, float b, float x) { x = Mathf.Clamp01((x - a) / (b - a)); return x * x * (3 - 2 * x); }
        protected static float Bump(float u, float center, float half) { float d = (u - center) / half; return Mathf.Abs(d) < 1 ? (1 - d * d) * (1 - d * d) : 0; }
        protected static float Blink(float u, params float[] at) { float lid = 1; foreach (float c in at) lid -= Bump(u, c, 0.024f); return Mathf.Max(0.06f, lid); }
        protected static Vector3 V(float x, float y, float z = 0) => new Vector3(x, y, z);

        public abstract float TauntLength { get; }
        /// <summary>Neutral stance the other moves start from.</summary>
        protected abstract Pose Stance();
        protected abstract Pose TauntMove(float u);

        /// <summary>Breathing, weight rolling from foot to foot, wandering eyes and blinks.</summary>
        public virtual Pose Idle(float u)
        {
            Pose p = Stance();
            float sway = S(u), breath = S(u, 2);
            p[J.Hips] += V(0.038f * sway, -0.022f + 0.009f * breath - 0.008f * Mathf.Abs(sway), 0);
            p[J.HipsTurn] += V(0, 3 * S(u, 1, 0.1f), -2.4f * sway);
            p[J.Spine] += V(0.8f * breath, 0, 1.6f * S(u, 1, -0.03f));
            p[J.Chest] += V(1.6f * S(u, 2, -0.05f), -3 * S(u, 1, 0.05f), 1.8f * S(u, 1, -0.06f));
            p[J.Head] += V(1.5f * S(u, 2, -0.12f), 5 * S(u, 1, 0.22f), -3.4f * S(u, 1, -0.1f));
            p[J.Body] += V(0.014f * S(u, 2, -0.03f), 0.12f + 0.12f * breath);
            p[J.HandL] += V(-0.008f * breath, 0.016f * S(u, 2, -0.1f), 0.014f * S(u, 1, -0.12f));
            p[J.HandR] += V(0.008f * breath, 0.016f * S(u, 2, -0.13f), 0.014f * S(u, 1, 0.38f));
            p[J.FinL] += V(0, 6 * S(u, 1, 0.1f), 9 * S(u, 2, -0.1f));
            p[J.FinR] += V(0, -6 * S(u, 1, 0.1f), -9 * S(u, 2, -0.1f));
            p[J.Tail] += V(3 * S(u, 2), 16 * S(u, 2, 0.1f), 0);
            p[J.Nose] += V(2 * S(u, 2, -0.15f), 4 * S(u, 1, -0.1f), 0);
            p[J.Face] = V(0.34f + 0.06f * S(u, 2, 0.1f), Blink(u, 0.21f, 0.27f, 0.74f), 1 - 0.03f * breath);
            p[J.Pupil] += V(0.8f * (Ease(0.32f, 0.35f, u) - Ease(0.55f, 0.58f, u)) - 0.8f * (Ease(0.8f, 0.83f, u) - Ease(0.94f, 0.97f, u)), 0);
            return p;
        }

        /// <summary>Walk and run. A planted foot slides back at exactly the ground speed of its blend-tree threshold.</summary>
        public virtual Pose Step(float u, bool run)
        {
            Pose p = Stance();
            float duty = run ? 0.4f : 0.6f, reach = run ? 0.22f : 0.25f, lift = run ? 0.17f : 0.1f;
            void Foot(J foot, J toe, float shift)
            {
                float v = Mathf.Repeat(u + shift, 1);
                if (v < duty)
                {
                    float k = v / duty;
                    p[foot] += V(0, 0.05f * Ease(0.7f, 1, k), Mathf.Lerp(-reach, reach, k));
                    p[toe] += V(Mathf.Lerp(14, 0, k * 5) - 30 * Ease(0.65f, 1, k), 0);
                }
                else
                {
                    float k = (v - duty) / (1 - duty);
                    p[foot] += V(0, 0.05f * (1 - k) + lift * Mathf.Sin(k * Mathf.PI), Mathf.Lerp(reach, -reach, Ease(0, 1, k)));
                    p[toe] += V(Mathf.Lerp(-30, 14, Ease(0, 0.8f, k)), 0);
                }
            }
            Foot(J.FootL, J.ToeL, 0);
            Foot(J.FootR, J.ToeR, 0.5f);
            float c = Mathf.Cos(2 * Mathf.PI * u), bounce = S(u, 2, run ? 0.1f : -0.12f), power = run ? 1 : 0.6f;
            p[J.Hips] += V(0.02f * S(u, 1, 0.02f), (run ? -0.025f : -0.035f) + (run ? 0.045f : 0.018f) * bounce, 0);
            p[J.HipsTurn] += V(run ? -5 : -1, -11 * c * power, 4 * S(u, 1, 0.05f) * power);
            p[J.Spine] += V(run ? -7 : -2, 6 * c * power, -2.5f * S(u) * power);
            p[J.Chest] += V((run ? -6 : -2) + 2 * bounce, 15 * c * power, -3 * S(u, 1, -0.05f) * power);
            p[J.Head] += V((run ? 10 : 4) - 3 * S(u, 2, -0.18f), -8 * c * power, 2 * S(u, 1, -0.1f));
            p[J.Body] += V(0.03f * S(u, 2, -0.05f) * power, 0.1f);
            float swing = run ? 0.2f : 0.15f;
            p[J.HandL] += V(0.04f, (run ? 0.17f : 0.03f) + 0.05f * Mathf.Abs(c), swing * c - (run ? 0.1f : 0));
            p[J.HandR] += V(-0.04f, (run ? 0.17f : 0.03f) + 0.05f * Mathf.Abs(c), -swing * c - (run ? 0.1f : 0));
            p[J.FinL] += V(0, 18 * c * power, 10 + 24 * S(u, 2) * power);
            p[J.FinR] += V(0, 18 * c * power, -10 - 24 * S(u, 2) * power);
            p[J.Tail] += V(0, 30 * S(u, 1, -0.1f), 0);
            p[J.Nose] += V(9 * S(u, 2, -0.2f) * power, 7 * S(u, 1, -0.2f), 0);
            p[J.Face] = V(run ? 0.85f + 0.15f * S(u, 2) : 0.4f, run ? 1.08f : 1, 1);
            return p;
        }

        /// <summary>Sees the bird: dips, then jumps with everything flung up.</summary>
        public virtual Pose Startle(float u)
        {
            Pose p = Pose.Mix(Stance(), Scared(0), Ease(0.6f, 1, u));
            float dip = Bump(u, 0.14f, 0.16f), jump = Bump(u, 0.46f, 0.3f), land = Bump(u, 0.82f, 0.14f);
            p[J.Hips] += V(0, -0.09f * dip + 0.2f * jump - 0.07f * land, 0.03f * jump);
            foreach (J f in new[] { J.FootL, J.FootR }) p[f] += V(0, 0.14f * jump, -0.04f * jump);
            foreach (J t in new[] { J.ToeL, J.ToeR }) p[t] += V(-28 * jump, 0);
            p[J.Body] += V(-0.1f * dip + 0.13f * jump - 0.08f * land, 0.5f * jump);
            p[J.Spine] += V(7 * jump - 5 * dip, 0);
            p[J.Head] += V(12 * jump - 8 * dip, 0);
            p[J.HandL] += V(-0.14f, 0.5f, -0.1f) * jump;
            p[J.HandR] += V(0.14f, 0.5f, -0.1f) * jump;
            p[J.FinL] += V(0, 0, -62 * jump);
            p[J.FinR] += V(0, 0, 62 * jump);
            p[J.Tail] += V(30 * jump, 0);
            p[J.Nose] += V(26 * jump - 12 * land, 0);
            p[J.Face] = V(Mathf.Lerp(0.5f, 1.25f, Ease(0.1f, 0.4f, u)), Mathf.Lerp(1, 1.2f, Ease(0.05f, 0.25f, u)), 1);
            return p;
        }

        /// <summary>Cowering: low, knees together, shivering, glancing for a way out.</summary>
        public virtual Pose Scared(float u)
        {
            Pose p = Stance();
            float shiver = S(u, 12), pant = S(u, 3);
            p[J.Hips] += V(0.006f * shiver, -0.085f + 0.01f * pant, 0.03f);
            p[J.HipsTurn] += V(0, 4 * S(u), 0);
            p[J.Spine] += V(-5, 0, 1.2f * shiver);
            p[J.Chest] += V(-5 + 2.5f * pant, 0, 0);
            p[J.Head] += V(7, 10 * S(u, 1, 0.1f), 1.4f * S(u, 12, 0.3f));
            p[J.Body] += V(-0.035f + 0.015f * pant, 0.35f + 0.3f * pant);
            p[J.FootL] += V(0.035f, 0, 0.02f);
            p[J.FootR] += V(-0.035f, 0, -0.02f);
            p[J.ToeL] += V(0, -14);
            p[J.ToeR] += V(0, 14);
            p[J.HandL] += V(0.1f, 0.36f + 0.012f * shiver, -0.16f);
            p[J.HandR] += V(-0.1f, 0.36f - 0.012f * shiver, -0.16f);
            p[J.FinL] += V(0, -34, 14 + 5 * shiver);
            p[J.FinR] += V(0, 34, -14 - 5 * shiver);
            p[J.Tail] += V(-12, 10 * S(u, 3), 0);
            p[J.Nose] += V(3 * S(u, 12, 0.2f), 4 * shiver, 0);
            p[J.Face] = V(0.85f + 0.12f * pant, 1.12f, 0.94f);
            p[J.Pupil] += V(0.5f * S(u, 2), 0);
            return p;
        }

        /// <summary>Windmilling arms and a lifted foot while the floor shakes.</summary>
        public virtual Pose Wobble(float u)
        {
            Pose p = Stance();
            float a = 2 * Mathf.PI * u, tip = S(u);
            p[J.Hips] += V(0.07f * tip, -0.05f + 0.015f * S(u, 2), 0.03f * S(u, 1, 0.25f));
            p[J.HipsTurn] += V(4 * S(u, 1, 0.25f), 0, 8 * tip);
            p[J.Spine] += V(5 * S(u, 1, 0.3f), 0, -9 * S(u, 1, -0.06f));
            p[J.Chest] += V(0, 8 * S(u, 1, 0.2f), -9 * S(u, 1, -0.1f));
            p[J.Head] += V(5, 0, 9 * S(u, 1, -0.14f));
            p[J.FootL] += V(-0.06f, 0.12f * Mathf.Max(0, tip), -0.05f * Mathf.Max(0, tip));
            p[J.FootR] += V(0.06f, 0.12f * Mathf.Max(0, -tip), -0.05f * Mathf.Max(0, -tip));
            p[J.HandL] += V(-0.2f, 0.36f, 0) + new Vector3(0, Mathf.Sin(a), Mathf.Cos(a)) * 0.2f;
            p[J.HandR] += V(0.2f, 0.36f, 0) + new Vector3(0, Mathf.Sin(a + 2.6f), Mathf.Cos(a + 2.6f)) * 0.2f;
            p[J.FinL] += V(0, 20 * Mathf.Cos(a), -20 + 44 * S(u, 2));
            p[J.FinR] += V(0, -20 * Mathf.Cos(a), 20 - 44 * S(u, 2, 0.2f));
            p[J.Tail] += V(0, 34 * S(u, 1, 0.2f), 0);
            p[J.Nose] += V(0, 16 * S(u, 1, -0.2f), 0);
            p[J.Face] = V(1.1f, 1.15f, 1);
            return p;
        }

        /// <summary>Doubled up laughing at a missed shot.</summary>
        public virtual Pose Laugh(float u)
        {
            float env = Ease(0, 0.16f, u) * (1 - Ease(0.82f, 1, u)), ha = Mathf.Max(0, S(u, 6));
            Pose p = Stance();
            p[J.Hips] += V(0, -0.03f + 0.035f * ha, 0);
            p[J.Spine] += V(7 - 6 * ha + 8 * S(u, 1.5f), 0, 2 * S(u, 3));
            p[J.Chest] += V(5 - 5 * ha, 8 * S(u, 1), 0);
            p[J.Head] += V(15 - 9 * ha, 0, 7 * S(u, 1.5f));
            p[J.Body] += V(0.04f * ha, 0.8f * ha);
            p[J.HandL] += V(0.2f, 0.12f + 0.02f * ha, -0.16f); // holds the belly
            p[J.HandR] += V(-0.1f, 0.42f + 0.03f * ha, -0.42f); // points at the player
            p[J.FinL] += V(0, -20, 30 * ha);
            p[J.FinR] += V(0, 20, -30 * ha);
            p[J.Tail] += V(0, 26 * S(u, 4), 0);
            p[J.Nose] += V(14 * ha, 0);
            p[J.Face] = V(0.5f + 0.75f * ha, 0.42f, 1.12f);
            return Pose.Mix(Idle(0), p, env);
        }

        public Pose Taunt(float u) => Pose.Mix(Idle(0), TauntMove(u), Ease(0, 0.1f, u) * (1 - Ease(0.9f, 1, u)));
    }

    /// <summary>Tung Tung Tung Sahur: bat on the shoulder, and three drum beats into the palm.</summary>
    class TungActing : Acting
    {
        public override float TauntLength => 2.7f;

        protected override Pose Stance()
        {
            var p = new Pose();
            p[J.HandL] = V(0.1f, 0.06f, 0.06f); // fist near the hip
            p[J.HandR] = V(-0.02f, 0.3f, -0.13f);
            p[J.PalmR] = V(42, 0, -14); // bat leans back over the shoulder
            return p;
        }

        protected override Pose TauntMove(float u)
        {
            Pose p = Stance();
            float beat = 0, raise = 0;
            for (int i = 0; i < 3; i++)
            {
                float hit = 0.27f + i * 0.2f;
                raise = Mathf.Max(raise, Ease(hit - 0.17f, hit - 0.07f, u) * (1 - Ease(hit - 0.05f, hit, u)));
                beat += Ease(hit - 0.04f, hit, u) * (1 - Ease(hit + 0.02f, hit + 0.11f, u));
            }
            p[J.Hips] += V(0.02f * S(u, 2.5f), -0.03f + 0.04f * raise - 0.05f * beat, 0);
            p[J.Spine] += V(5 * raise - 8 * beat, 0);
            p[J.Chest] += V(3 * raise - 7 * beat, 13 * raise - 12 * beat, 0);
            p[J.Head] += V(6 * raise - 9 * beat, -6 * raise, 5 * S(u, 2.5f));
            p[J.Body] += V(0.05f * raise - 0.06f * beat, 0);
            p[J.HandL] = Vector3.Lerp(V(0.1f, 0.06f, 0.06f), V(0.3f, 0.24f, -0.32f), Ease(0, 0.14f, u) * (1 - Ease(0.86f, 1, u)));
            p[J.HandL] += V(0, -0.05f * beat);
            p[J.HandR] = V(-0.12f, 0.36f, -0.2f) + V(0.04f, 0.22f, 0.12f) * raise + V(-0.06f, -0.06f, -0.06f) * beat;
            p[J.PalmR] = V(14, 0, 0) + V(22, 0, 0) * raise + V(-30, 0, 58) * beat;
            p[J.FootL] += V(0, 0.07f * raise, -0.03f * raise); // stamps along with the beat
            p[J.ToeL] += V(16 * raise, 0);
            p[J.Face] = V(0.3f + 0.8f * beat, 1.05f - 0.25f * beat, 1.1f);
            return p;
        }

        public override Pose Scared(float u)
        {
            Pose p = base.Scared(u);
            p[J.HandR] = V(-0.28f, 0.28f + 0.012f * S(u, 12), -0.3f); // bat held up like a shield
            p[J.HandL] = V(0.36f, 0.16f - 0.012f * S(u, 12), -0.3f);
            p[J.PalmR] = V(4 + 4 * S(u, 12), 0, 12);
            return p;
        }

        public override Pose Wobble(float u)
        {
            Pose p = base.Wobble(u);
            p[J.PalmR] = V(20 * S(u), 0, -50 + 25 * S(u, 1, 0.3f));
            return p;
        }

        public override Pose Laugh(float u)
        {
            Pose p = base.Laugh(u);
            p[J.PalmR] += V(-95, 0, 14) * (Ease(0, 0.16f, u) * (1 - Ease(0.82f, 1, u))); // points with the bat
            return p;
        }
    }

    /// <summary>Boneca Ambalabu: a springy strut; taunts by spinning its tyre and puffing its throat.</summary>
    class BonecaActing : Acting
    {
        public override float TauntLength => 2.6f;

        protected override Pose Stance()
        {
            var p = new Pose();
            p[J.Hips] = V(0, -0.015f, 0);
            p[J.ToeL] = V(0, 8);
            p[J.ToeR] = V(0, -8);
            return p;
        }

        public override Pose Idle(float u)
        {
            Pose p = base.Idle(u);
            float croak = Bump(u, 0.45f, 0.06f) + Bump(u, 0.58f, 0.06f);
            p[J.Body] += V(0.02f * S(u, 4), croak);
            p[J.Head] += V(5 * croak, 0);
            p[J.Tyre] += V(0, 0, 9 * S(u, 1, 0.1f));
            return p;
        }

        public override Pose Step(float u, bool run)
        {
            Pose p = base.Step(u, run);
            p[J.Body] += V(0.05f * S(u, 2, -0.08f), 0);
            p[J.Tyre] += V(0, 0, 12 * S(u));
            return p;
        }

        protected override Pose TauntMove(float u)
        {
            Pose p = Stance();
            float spin = Ease(0.12f, 0.8f, u), hop = Mathf.Max(0, S(u, 4)), side = S(u, 2);
            p[J.Tyre] = V(0, 0, -1080 * spin);
            p[J.Hips] += V(0.05f * side, -0.04f + 0.11f * hop, 0);
            p[J.HipsTurn] += V(0, 10 * side, 7 * side);
            p[J.Head] += V(8, 0, -14 * side);
            p[J.Body] += V(0.08f * S(u, 4, -0.1f), hop);
            foreach (J f in new[] { J.FootL, J.FootR }) p[f] += V(0, 0.08f * hop, 0);
            p[J.FootL] += V(-0.05f, 0.1f * Mathf.Max(0, side), -0.08f * Mathf.Max(0, side));
            p[J.FootR] += V(0.05f, 0.1f * Mathf.Max(0, -side), -0.08f * Mathf.Max(0, -side));
            p[J.ToeL] += V(22 * Mathf.Max(0, side), 0);
            p[J.ToeR] += V(22 * Mathf.Max(0, -side), 0);
            p[J.Face] = V(0.25f + 0.85f * hop, 0.8f, 1.08f);
            return p;
        }
    }

    /// <summary>Brr Brr Patapim: loose dangling arms, a swinging nose, and a shivering "brr brr" stomp.</summary>
    class PatapimActing : Acting
    {
        public override float TauntLength => 2.8f;

        protected override Pose Stance()
        {
            var p = new Pose();
            p[J.Hips] = V(0, -0.02f, 0);
            p[J.Spine] = V(-2, 0);
            p[J.HandL] = V(-0.03f, 0.03f, -0.03f);
            p[J.HandR] = V(0.03f, 0.03f, -0.03f);
            return p;
        }

        public override Pose Idle(float u)
        {
            Pose p = base.Idle(u);
            p[J.HandL] += V(0.03f * S(u, 1, -0.16f), 0, 0.045f * S(u, 2, -0.1f));
            p[J.HandR] += V(0.03f * S(u, 1, -0.16f), 0, -0.045f * S(u, 2, -0.1f));
            p[J.PalmL] += V(10 * S(u, 2, -0.2f), 0, 8 * S(u, 1, -0.2f));
            p[J.PalmR] += V(-10 * S(u, 2, -0.2f), 0, 8 * S(u, 1, -0.2f));
            float tap = Mathf.Max(0, S(u, 4)) * (Ease(0.5f, 0.55f, u) - Ease(0.95f, 1, u)); // taps its big foot
            p[J.ToeR] += V(18 * tap, 0);
            return p;
        }

        protected override Pose TauntMove(float u)
        {
            Pose p = Stance();
            bool shaking = u < 0.46f;
            float brr = Ease(0.04f, 0.12f, u) * (1 - Ease(0.4f, 0.48f, u)), shiver = S(u, 34) * brr;
            float dance = Ease(0.44f, 0.54f, u), beat = S(u, 5), left = Mathf.Max(0, beat) * dance, right = Mathf.Max(0, -beat) * dance, clap = Mathf.Abs(S(u, 5, 0.25f)) * dance;
            p[J.Hips] += V(0.008f * shiver + 0.05f * beat * dance, -0.06f * brr - 0.02f + 0.05f * (left + right), 0);
            p[J.HipsTurn] += V(0, 0, -6 * beat * dance);
            p[J.Spine] += V(-6 * brr, 0, 3 * shiver + 5 * beat * dance);
            p[J.Chest] += V(0, 5 * shiver, 0);
            p[J.Head] += V(-4 * brr + 8 * dance, 9 * shiver, 8 * beat * dance);
            p[J.Nose] += V(0, 26 * shiver + 22 * beat * dance, 0);
            p[J.HandL] += V(0.24f, 0.34f, -0.1f) * brr + (V(0.06f, 0.56f, -0.3f) + V(0.22f, 0, 0) * clap) * dance;
            p[J.HandR] += V(-0.24f, 0.34f, -0.1f) * brr + (V(-0.06f, 0.56f, -0.3f) - V(0.22f, 0, 0) * clap) * dance;
            p[J.FootL] += V(0, 0.17f * left, -0.06f * left);
            p[J.FootR] += V(0, 0.17f * right, -0.06f * right);
            p[J.ToeL] += V(20 * left, 0);
            p[J.ToeR] += V(20 * right, 0);
            p[J.Face] = V(shaking ? 0.45f + 0.35f * Mathf.Abs(shiver) : 0.7f + 0.5f * clap, Mathf.Lerp(1, 0.3f, brr), shaking ? 0.75f : 1.1f);
            return p;
        }
    }

    /// <summary>Tralalero Tralala: tail always moving, light on its sneakers, and a two-step dance.</summary>
    class TralaleroActing : Acting
    {
        public override float TauntLength => 2.6f;

        protected override Pose Stance()
        {
            var p = new Pose();
            p[J.Hips] = V(0, -0.03f, 0);
            p[J.FinL] = V(0, 0, 6);
            p[J.FinR] = V(0, 0, -6);
            return p;
        }

        public override Pose Idle(float u)
        {
            Pose p = base.Idle(u);
            p[J.Hips] += V(0, 0.016f * S(u, 4), 0); // bounces on the balls of its feet
            p[J.HipsTurn] += V(1.5f * S(u, 4, 0.1f), 0, 0);
            return p;
        }

        protected override Pose TauntMove(float u)
        {
            Pose p = Stance();
            float beat = S(u, 4), hop = Mathf.Abs(beat), left = Mathf.Max(0, beat), right = Mathf.Max(0, -beat);
            p[J.Hips] += V(0.06f * beat, -0.07f + 0.12f * hop, 0);
            p[J.HipsTurn] += V(8 * S(u, 2), 12 * beat, 7 * beat);
            p[J.Chest] += V(0, -9 * beat, 0);
            p[J.Head] += V(9 * S(u, 8), -8 * beat, -9 * beat);
            p[J.Body] += V(0.05f * S(u, 8), 0);
            p[J.FootL] += V(-0.06f * left, 0.05f * hop + 0.2f * left, -0.2f * left);
            p[J.FootR] += V(0.06f * right, 0.05f * hop + 0.2f * right, -0.2f * right);
            p[J.ToeL] += V(32 * left, 0);
            p[J.ToeR] += V(32 * right, 0);
            p[J.FinL] += V(0, 0, -28 + 42 * S(u, 8));
            p[J.FinR] += V(0, 0, 28 - 42 * S(u, 8));
            p[J.Tail] += V(10, 42 * S(u, 4, -0.12f), 0);
            p[J.Face] = V(0.35f + 0.9f * Mathf.Abs(S(u, 4, 0.1f)), 0.95f, 1.05f);
            return p;
        }
    }
}
