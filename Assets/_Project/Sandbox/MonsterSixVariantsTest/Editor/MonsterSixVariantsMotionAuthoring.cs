using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace FactoryEscape.Testing.Editor
{
    // Builds the per-monster attack and chase clips for the test scene.
    // Each clip copies an existing source clip (legs, root motion, foot IK goals) and only adds upper-body offsets,
    // so the walking structure and foot contact of the source stay intact. Source clips are read, never written.
    public static class MonsterSixVariantsMotionAuthoring
    {
        public const string AnimationFolder =
            "Assets/_Project/Sandbox/MonsterSixVariantsTest/Animations";
        private const float SampleRate = 30f;
        private const string Mixamo = "Assets/ThirdParty/Mixamo/Animations/";

        public static AnimationClip MixamoIdle => LoadClip(Mixamo + "X Bot@Idle.fbx", "Idle");

        public static AnimationClip MixamoWalk => LoadClip(Mixamo + "Walking.fbx", "mixamo.com");

        public static AnimationClip MixamoRun =>
            LoadClip(Mixamo + "X Bot@Fast Run.fbx", "Fast Run");

        public static AnimationClip MixamoCrawl =>
            LoadClip(Mixamo + "Running Crawl.fbx", "mixamo.com");

        public static Dictionary<string, AnimationClip> BuildHumanoidMotions(
            string monster,
            GameObject model
        )
        {
            EnsureFolder();
            switch (monster)
            {
                case "OfficeGirl":
                    var officeIdle = OfficeGirlIdle();
                    var officeRun = OfficeGirlLocomotion(
                        MixamoRun,
                        "OfficeGirl_Run",
                        0.45f,
                        0f,
                        0.12f,
                        RunForearmStretch,
                        RunLegSpread
                    );
                    return new Dictionary<string, AnimationClip>
                    {
                        ["Idle"] = officeIdle,
                        ["Walk"] = OfficeGirlLocomotion(
                            MixamoWalk,
                            "OfficeGirl_Walk",
                            0.6f,
                            0f,
                            0f,
                            null,
                            0f
                        ),
                        ["Run"] = officeRun,
                        ["Attack"] = OfficeGirlSnatch(model, officeIdle),
                        ["SpecialAttack"] = OfficeGirlUncannyCapture(model, officeIdle),
                        ["SpecialChase"] = OfficeGirlChase(model, officeRun),
                    };
                case "LongNeck":
                    return new Dictionary<string, AnimationClip>
                    {
                        ["SpecialAttack"] = LongNeckLunge(model),
                        ["SpecialChase"] = LongNeckChase(model),
                    };
                case "BigEyes":
                    return new Dictionary<string, AnimationClip>
                    {
                        ["SpecialAttack"] = BigEyesGrinGrab(model),
                        ["SpecialChase"] = BigEyesChase(model),
                    };
                case "TwistedHead":
                    return new Dictionary<string, AnimationClip>
                    {
                        ["SpecialAttack"] = TwistedHeadSnapGrab(model),
                        ["SpecialChase"] = TwistedHeadCrawl(model),
                    };
                case "FacilityStalker":
                    return new Dictionary<string, AnimationClip>
                    {
                        ["SpecialAttack"] = FacilityStalkerEmbrace(model),
                        ["SpecialChase"] = FacilityStalkerKnuckleChase(model),
                    };
                default:
                    return new Dictionary<string, AnimationClip>();
            }
        }

        public static Dictionary<string, AnimationClip> BuildSpiderMotions(
            GameObject model,
            AnimationClip attack,
            AnimationClip chase
        )
        {
            EnsureFolder();
            return new Dictionary<string, AnimationClip>
            {
                ["SpecialAttack"] = SpiderPincerStrike(model, attack),
                ["SpecialChase"] = SpiderScuttle(model, chase),
            };
        }

        // ---------- OfficeGirl ----------

        // Rest-pose arm targets found by searching muscle values on this model (HumanPoseHandler):
        // upper arm about 15 deg out from the torso, elbow about 19 deg, hand beside the thigh, shoulders lowered.
        // Her arms are short for her legs, so even a straight arm leaves the wrist above the hip joint.
        private const float RestShoulderDownUp = -1.0f;
        private const float RestArmDownUp = -0.35f;
        private const float RestArmFrontBack = 0.3f;
        private const float RestForearmStretch = 0.75f;
        private const float RestHandInOut = -0.2f;

        // Mixamo's run pumps the forearms up to about 90 degrees and twists them inward, which gathers both hands
        // in front of the pelvis. The run keeps a moderate bend instead, with the hands passing beside the hips.
        private const float RunForearmStretch = 0.5f;

        // Fast Run plants each foot 5-7 cm past the body's centre line, so on her the legs scissor across.
        // Opening both upper legs by this much lands the feet on the centre line instead (measured on the model).
        private const float RunLegSpread = 0.15f;

        // Holds both arms at the rest pose by weight; the right side differs slightly so the pose is not mirrored.
        private static void RestArms(HumanoidSpec spec, Func<float, float> weight)
        {
            foreach (var (side, tweak) in new[] { ("Left", 0f), ("Right", -0.05f) })
            {
                spec.Blend($"{side} Shoulder Down-Up", RestShoulderDownUp + tweak, weight);
                spec.Blend($"{side} Arm Down-Up", RestArmDownUp - tweak, weight);
                spec.Blend($"{side} Arm Front-Back", RestArmFrontBack - tweak, weight);
                spec.Blend($"{side} Forearm Stretch", RestForearmStretch + tweak, weight);
                spec.Blend($"{side} Arm Twist In-Out", 0f, weight);
                spec.Blend($"{side} Hand Down-Up", 0f, weight);
                spec.Blend($"{side} Hand In-Out", RestHandInOut, weight);
            }
        }

        // Relaxed fingers: long and slightly open, never hooked at rest.
        private static void RelaxedFingers(HumanoidSpec spec, float weight)
        {
            AddHandFingers(spec, "LeftHand", u => -0.05f * weight, u => 0.20f * weight);
            AddHandFingers(spec, "RightHand", u => -0.12f * weight, u => 0.12f * weight);
        }

        private static AnimationClip OfficeGirlIdle()
        {
            var idle = MixamoIdle;
            var spec = new HumanoidSpec(idle, idle.length, true);
            // 0.92 keeps a little of the idle breathing in the arms.
            RestArms(spec, u => 0.92f);
            RelaxedFingers(spec, 1f);
            spec.Add("Head Tilt Left-Right", u => 0.06f);
            return spec.Save("OfficeGirl_Idle");
        }

        // Walk and run keep their stride but swing the arms less, lower the shoulders and keep the wrists neutral.
        private static AnimationClip OfficeGirlLocomotion(
            AnimationClip source,
            string name,
            float swing,
            float armForward,
            float armDown,
            float? forearmStretch,
            float legSpread
        )
        {
            var spec = new HumanoidSpec(source, source.length, true);
            foreach (var side in new[] { "Left", "Right" })
            {
                spec.Add($"{side} Upper Leg In-Out", u => legSpread);
                spec.Damp($"{side} Arm Front-Back", swing);
                spec.Damp($"{side} Arm Down-Up", swing);
                spec.Damp($"{side} Forearm Stretch", 0.7f);
                // Fast Run keeps the arms pumping behind the body with the elbows flared; move the swing
                // forward and in toward the body.
                spec.Add($"{side} Arm Front-Back", u => -armForward);
                spec.Add($"{side} Arm Down-Up", u => -armDown);
                spec.Blend($"{side} Shoulder Down-Up", RestShoulderDownUp, u => 0.6f);
                spec.Blend($"{side} Hand Down-Up", 0f, u => 0.8f);
                spec.Blend($"{side} Hand In-Out", RestHandInOut, u => 0.8f);
                if (forearmStretch.HasValue)
                {
                    spec.Blend($"{side} Forearm Stretch", forearmStretch.Value, u => 0.8f);
                    spec.Blend($"{side} Arm Twist In-Out", 0f, u => 0.8f);
                    // The run's arm pump also lifts the clavicles; hold them down harder than the walk.
                    spec.Blend($"{side} Shoulder Down-Up", RestShoulderDownUp, u => 0.9f);
                }
            }

            RelaxedFingers(spec, 1f);
            return spec.Save(name);
        }

        // Attack: she folds over at the waist and both arms drop low and forward, the right one a beat ahead;
        // the long fingers spread and close. Legs stay in the rest stance.
        private static AnimationClip OfficeGirlSnatch(GameObject model, AnimationClip idle)
        {
            Func<float, float> bend = u => Pulse(u, 0.10f, 0.30f, 0.62f, 0.90f);
            Func<float, float> rightReach = u => Pulse(u, 0.16f, 0.32f, 0.62f, 0.88f);
            Func<float, float> leftReach = u => Pulse(u, 0.22f, 0.38f, 0.62f, 0.90f);
            Func<float, float> close = u => Pulse(u, 0.40f, 0.48f, 0.62f, 0.84f);
            Func<float, float> snap = u => Pulse(u, 0.30f, 0.33f, 0.60f, 0.80f);
            var spec = new HumanoidSpec(idle, 2.2f, false);
            spec.BendForward(model, spine => 0.40f * bend(spine));
            spec.Add("Spine Twist Left-Right", u => -0.12f * bend(u));
            spec.Add("Head Tilt Left-Right", u => -0.50f * snap(u));
            spec.Add("Neck Tilt Left-Right", u => -0.25f * snap(u));
            spec.Add("Neck Nod Down-Up", u => 0.35f * bend(u));
            spec.Add("Head Nod Down-Up", u => 0.25f * bend(u));
            spec.Blend("Right Arm Front-Back", -0.25f, rightReach);
            spec.Blend("Right Arm Down-Up", -0.30f, rightReach);
            spec.Blend("Right Forearm Stretch", 0.80f, rightReach);
            spec.Blend("Left Arm Front-Back", -0.15f, leftReach);
            spec.Blend("Left Arm Down-Up", -0.40f, leftReach);
            spec.Blend("Left Forearm Stretch", 0.70f, leftReach);
            AddHandFingers(
                spec,
                "RightHand",
                u => 0.45f * rightReach(u) - 0.75f * close(u),
                u => 0.7f * rightReach(u) - 0.5f * close(u)
            );
            AddHandFingers(
                spec,
                "LeftHand",
                u => 0.40f * leftReach(u) - 0.65f * close(u),
                u => 0.6f * leftReach(u) - 0.4f * close(u)
            );
            spec.BendTowardForward(
                model,
                name => name.StartsWith("Tentacle_", StringComparison.Ordinal),
                u => 8f * bend(u)
            );
            return spec.Save("OfficeGirl_SnatchAttack");
        }

        // SpecialAttack: the upper body lurches in, the arms open low to the sides and then close around the
        // victim at waist height, one hand a little ahead and higher than the other; the neck snaps at the catch.
        private static AnimationClip OfficeGirlUncannyCapture(GameObject model, AnimationClip idle)
        {
            Func<float, float> tilt = u => Pulse(u, 0.04f, 0.26f, 0.52f, 0.55f);
            Func<float, float> lunge = u => Pulse(u, 0.24f, 0.33f, 0.74f, 0.94f);
            Func<float, float> open = u => Pulse(u, 0.24f, 0.36f, 0.44f, 0.54f);
            Func<float, float> rightWrap = u => Pulse(u, 0.44f, 0.56f, 0.76f, 0.94f);
            Func<float, float> leftWrap = u => Pulse(u, 0.48f, 0.60f, 0.76f, 0.94f);
            Func<float, float> close = u => Pulse(u, 0.58f, 0.64f, 0.76f, 0.90f);
            Func<float, float> snap = u => Pulse(u, 0.56f, 0.59f, 0.76f, 0.92f);
            var spec = new HumanoidSpec(idle, 3.2f, false);
            spec.BendForward(model, spine => 0.45f * lunge(spine));
            spec.Add("Head Tilt Left-Right", u => 0.55f * tilt(u) - 0.35f * snap(u));
            spec.Add("Neck Tilt Left-Right", u => 0.30f * tilt(u) - 0.20f * snap(u));
            spec.Add(
                "Head Turn Left-Right",
                u => 0.10f * Mathf.Sin(u * 45f) * tilt(u) - 0.25f * snap(u)
            );
            spec.Add("Spine Twist Left-Right", u => 0.15f * lunge(u) - 0.20f * snap(u));
            spec.Add("Neck Nod Down-Up", u => 0.35f * lunge(u));
            spec.Add("Head Nod Down-Up", u => 0.25f * lunge(u));
            foreach (var side in new[] { "Left", "Right" })
            {
                spec.Blend($"{side} Arm Front-Back", 0.35f, open);
                spec.Blend($"{side} Arm Down-Up", -0.05f, open);
                spec.Blend($"{side} Forearm Stretch", 0.80f, open);
            }

            spec.Blend("Right Arm Front-Back", -0.35f, rightWrap);
            spec.Blend("Right Arm Down-Up", -0.15f, rightWrap);
            spec.Blend("Right Forearm Stretch", 0.72f, rightWrap);
            spec.Blend("Left Arm Front-Back", -0.28f, leftWrap);
            spec.Blend("Left Arm Down-Up", -0.25f, leftWrap);
            spec.Blend("Left Forearm Stretch", 0.78f, leftWrap);
            AddHandFingers(
                spec,
                "RightHand",
                u => 0.5f * Mathf.Max(open(u), rightWrap(u)) - 0.75f * close(u),
                u => 0.7f * Mathf.Max(open(u), rightWrap(u)) - 0.5f * close(u)
            );
            AddHandFingers(
                spec,
                "LeftHand",
                u => 0.5f * Mathf.Max(open(u), leftWrap(u)) - 0.65f * close(u),
                u => 0.7f * Mathf.Max(open(u), leftWrap(u)) - 0.5f * close(u)
            );
            // Tentacles lean toward the victim; kept within 10 degrees so the hair and tentacle meshes stay intact.
            spec.BendTowardForward(
                model,
                name => name.StartsWith("Tentacle_", StringComparison.Ordinal),
                u => 10f * lunge(u)
            );
            return spec.Save("OfficeGirl_UncannyCapture");
        }

        // SpecialChase: her calmer run, with the left shoulder sagging, the head jerking toward it
        // and the upper body held twisted.
        private static AnimationClip OfficeGirlChase(GameObject model, AnimationClip run)
        {
            var spec = new HumanoidSpec(run, run.length * 4f, true) { BaseCycles = 4f };
            spec.BendForward(model, spine => 0.08f);
            float[] tilts = { -0.45f, -0.20f, -0.55f, -0.10f, -0.50f, 0.15f, -0.35f, -0.45f };
            spec.Add("Head Tilt Left-Right", u => Stepped(u, tilts, 0.15f));
            spec.Add("Neck Tilt Left-Right", u => -0.20f);
            spec.Add("Head Turn Left-Right", u => 0.15f * Mathf.Sin(u * Mathf.PI * 2f * 3f));
            spec.Add(
                "Spine Twist Left-Right",
                u => 0.20f + 0.08f * Mathf.Sin(u * Mathf.PI * 2f * 4f)
            );
            spec.Add("Spine Left-Right", u => -0.15f);
            spec.Add("Left Shoulder Down-Up", u => -0.30f);
            // With the body leaning, the run's bent elbows press the hands against the waist like hands on hips;
            // the chase lets the arms hang loose beside the body instead.
            foreach (var side in new[] { "Left", "Right" })
            {
                spec.Blend($"{side} Forearm Stretch", RestForearmStretch, u => 0.7f);
            }

            return spec.Save("OfficeGirl_SpecialChase");
        }

        // ---------- LongNeck ----------

        private static AnimationClip LongNeckLunge(GameObject model)
        {
            Func<float, float> wind = u => Pulse(u, 0.05f, 0.30f, 0.36f, 0.42f);
            Func<float, float> thrust = u => Pulse(u, 0.38f, 0.46f, 0.70f, 0.92f);
            var spec = new HumanoidSpec(MixamoIdle, 2.6f, false);
            spec.BendForward(model, spine => -0.10f * wind(spine) + 0.45f * thrust(spine));
            spec.Add("Neck Nod Down-Up", u => 0.30f * wind(u) - 0.60f * thrust(u));
            spec.Add("Head Nod Down-Up", u => 0.95f * thrust(u));
            spec.Add("Head Tilt Left-Right", u => 0.25f * Mathf.Sin(u * 30f) * thrust(u));
            ReachArms(spec, ArmPose.PulledBack, thrust);
            AddFingers(spec, u => 0.6f * thrust(u), u => 0.6f * thrust(u));
            spec.BendTowardForward(
                model,
                name => name.StartsWith("NeckLong_", StringComparison.Ordinal),
                u => 14f * thrust(u) - 6f * wind(u)
            );
            return spec.Save("LongNeck_NeckLunge");
        }

        private static AnimationClip LongNeckChase(GameObject model)
        {
            var walk = MixamoWalk;
            var spec = new HumanoidSpec(walk, walk.length * 2f / 1.2f, true) { BaseCycles = 2f };
            spec.BendForward(model, spine => 0.25f);
            spec.Add("Neck Tilt Left-Right", u => 0.5f * Mathf.Sin(u * Mathf.PI * 2f * 2f));
            spec.Add("Neck Nod Down-Up", u => -0.25f + 0.2f * Mathf.Sin(u * Mathf.PI * 2f * 4f));
            spec.Add("Head Turn Left-Right", u => 0.4f * Mathf.Sin(u * Mathf.PI * 2f));
            spec.Add("Head Nod Down-Up", u => 0.45f);
            spec.Add("Spine Twist Left-Right", u => 0.22f * Mathf.Sin(u * Mathf.PI * 2f * 2f + 1f));
            AddBothArms(
                spec,
                side =>
                {
                    spec.Scale($"{side} Arm Front-Back", 0.4f);
                    spec.Add($"{side} Arm Down-Up", v => -0.15f);
                }
            );
            spec.SwayChain(
                model,
                name => name.StartsWith("NeckLong_", StringComparison.Ordinal),
                9f,
                2f
            );
            return spec.Save("LongNeck_SpecialChase");
        }

        // ---------- BigEyes ----------

        private static AnimationClip BigEyesGrinGrab(GameObject model)
        {
            Func<float, float> push = u => Pulse(u, 0.10f, 0.42f, 0.75f, 0.95f);
            Func<float, float> reach = u => Pulse(u, 0.25f, 0.50f, 0.76f, 0.95f);
            Func<float, float> grab = u => Pulse(u, 0.55f, 0.62f, 0.76f, 0.92f);
            var spec = new HumanoidSpec(MixamoIdle, 2.8f, false);
            spec.BendForward(model, spine => 0.35f * push(spine));
            spec.Add("Neck Nod Down-Up", u => -0.30f * push(u));
            spec.Add("Head Nod Down-Up", u => 0.60f * push(u));
            spec.Add(
                "Head Tilt Left-Right",
                u => 0.45f * push(u) + 0.06f * Mathf.Sin(u * 55f) * push(u)
            );
            ReachArms(spec, ArmPose.ChestGrab, reach);
            AddFingers(
                spec,
                u => 0.6f * reach(u) - 1.4f * grab(u),
                u => 0.8f * reach(u) - 0.8f * grab(u)
            );
            return spec.Save("BigEyes_GrinGrab");
        }

        private static AnimationClip BigEyesChase(GameObject model)
        {
            var walk = MixamoWalk;
            var spec = new HumanoidSpec(walk, walk.length * 2f / 1.15f, true)
            {
                BaseCycles = 2f,
                // Uneven stride: playback speed of the walk wobbles within the loop.
                TimeWarp = u =>
                    u + 0.11f * Mathf.Sin(u * Mathf.PI * 2f * 3f) / (Mathf.PI * 2f * 3f) * 3f,
            };
            spec.BendForward(model, spine => 0.12f);
            spec.Add(
                "Head Tilt Left-Right",
                u => 0.45f + 0.08f * Mathf.Sin(u * Mathf.PI * 2f * 4f)
            );
            spec.Add("Neck Tilt Left-Right", u => 0.2f);
            AddBothArms(
                spec,
                side =>
                {
                    spec.Scale($"{side} Arm Front-Back", 0.5f);
                    spec.Add($"{side} Arm Front-Back", v => -0.35f);
                    spec.Add($"{side} Arm Down-Up", v => 0.15f);
                }
            );
            return spec.Save("BigEyes_SpecialChase");
        }

        // ---------- TwistedHead ----------

        private static AnimationClip TwistedHeadSnapGrab(GameObject model)
        {
            Func<float, float> wrench = u => Pulse(u, 0.05f, 0.25f, 0.45f, 0.48f);
            Func<float, float> snap = u => Pulse(u, 0.46f, 0.50f, 0.78f, 0.95f);
            Func<float, float> reach = u => Pulse(u, 0.30f, 0.52f, 0.78f, 0.95f);
            Func<float, float> grab = u => Pulse(u, 0.55f, 0.60f, 0.78f, 0.92f);
            var spec = new HumanoidSpec(MixamoIdle, 3.0f, false);
            spec.BendForward(model, spine => 0.20f * reach(spine));
            spec.Add("Head Turn Left-Right", u => -0.9f * wrench(u) + 0.9f * snap(u));
            spec.Add("Neck Turn Left-Right", u => -0.6f * wrench(u) + 0.6f * snap(u));
            spec.Add(
                "Head Tilt Left-Right",
                u => 0.8f * wrench(u) - 0.7f * snap(u) + 0.1f * Mathf.Sin(u * 70f) * reach(u)
            );
            spec.Add("Neck Tilt Left-Right", u => 0.5f * wrench(u) - 0.4f * snap(u));
            spec.Add("Spine Twist Left-Right", u => 0.35f * wrench(u) - 0.25f * snap(u));
            ReachArms(spec, ArmPose.ChestGrab, reach);
            AddFingers(
                spec,
                u => 0.7f * reach(u) - 1.5f * grab(u),
                u => 0.9f * reach(u) - 0.9f * grab(u)
            );
            return spec.Save("TwistedHead_SnapGrab");
        }

        private static AnimationClip TwistedHeadCrawl(GameObject model)
        {
            var crawl = MixamoCrawl;
            var spec = new HumanoidSpec(crawl, crawl.length * 2f / 1.2f, true) { BaseCycles = 2f };
            spec.Add("Head Turn Left-Right", u => 0.85f);
            spec.Add(
                "Head Tilt Left-Right",
                u => 0.75f + 0.12f * Mathf.Sin(u * Mathf.PI * 2f * 4f)
            );
            spec.Add("Neck Turn Left-Right", u => 0.6f);
            spec.Add("Neck Tilt Left-Right", u => 0.5f);
            spec.Add("Spine Twist Left-Right", u => 0.25f * Mathf.Sin(u * Mathf.PI * 2f * 2f));
            // The Mixamo crawl sinks this body about 5 to 9 cm into the floor; lift it back above the ground.
            spec.Add("RootT.y", u => 0.08f);
            return spec.Save("TwistedHead_SpecialChase");
        }

        // ---------- FacilityStalker ----------

        private static AnimationClip FacilityStalkerEmbrace(GameObject model)
        {
            Func<float, float> open = u => Pulse(u, 0.05f, 0.35f, 0.48f, 0.60f);
            Func<float, float> wrap = u => Pulse(u, 0.48f, 0.64f, 0.80f, 0.95f);
            Func<float, float> grab = u => Pulse(u, 0.62f, 0.68f, 0.80f, 0.93f);
            var spec = new HumanoidSpec(MixamoIdle, 3.0f, false);
            spec.BendForward(model, spine => 0.30f * wrap(spine));
            spec.Add("Neck Nod Down-Up", u => -0.20f * wrap(u));
            spec.Add("Head Nod Down-Up", u => 0.40f * wrap(u));
            ReachArms(spec, ArmPose.WideOpen, open);
            ReachArms(spec, ArmPose.Wrap, wrap);
            AddFingers(
                spec,
                u => 0.8f * open(u) - 1.4f * grab(u),
                u => 0.9f * open(u) - 0.9f * grab(u)
            );
            return spec.Save("FacilityStalker_WideEmbrace");
        }

        private static AnimationClip FacilityStalkerKnuckleChase(GameObject model)
        {
            var walk = MixamoWalk;
            var spec = new HumanoidSpec(walk, walk.length * 2f / 1.1f, true) { BaseCycles = 2f };
            spec.BendForward(model, spine => 0.60f);
            spec.Add("Neck Nod Down-Up", u => 0.55f);
            spec.Add("Head Nod Down-Up", u => 0.45f);
            // Long arms swing down to the floor like front legs, opposite to the matching foot.
            spec.Blend("Left Arm Front-Back", -0.30f, u => 1f);
            spec.Blend("Right Arm Front-Back", -0.30f, u => 1f);
            spec.Add("Left Arm Front-Back", u => 0.30f * Mathf.Sin(u * Mathf.PI * 2f * 2f));
            spec.Add("Right Arm Front-Back", u => -0.30f * Mathf.Sin(u * Mathf.PI * 2f * 2f));
            AddBothArms(
                spec,
                side =>
                {
                    spec.Blend($"{side} Arm Down-Up", -0.55f, v => 1f);
                    spec.Blend($"{side} Forearm Stretch", 1f, v => 1f);
                    spec.Add($"{side} Hand Down-Up", v => 0.4f);
                }
            );
            return spec.Save("FacilityStalker_SpecialChase");
        }

        private enum ArmPose
        {
            LowReach,
            ChestGrab,
            PulledBack,
            WideOpen,
            Wrap,
        }

        // Absolute arm targets measured with HumanPoseHandler on OfficeGirl (hand relative to the shoulder):
        // LowReach puts the hands about 35 cm ahead and 15 cm below the shoulders; ChestGrab keeps them at
        // shoulder height without crossing (Front-Back below -0.7 swings the hands across the chest).
        private static void ReachArms(HumanoidSpec spec, ArmPose pose, Func<float, float> weight)
        {
            var (frontBack, downUp, stretch) = pose switch
            {
                ArmPose.LowReach => (-0.5f, -0.2f, 0.9f),
                ArmPose.ChestGrab => (-0.55f, 0.25f, 0.9f),
                ArmPose.PulledBack => (0.5f, -0.5f, 0.8f),
                ArmPose.WideOpen => (0.35f, 0.35f, 1.0f),
                _ => (-0.9f, 0.05f, 0.8f),
            };
            AddBothArms(
                spec,
                side =>
                {
                    spec.Blend($"{side} Arm Front-Back", frontBack, weight);
                    spec.Blend($"{side} Arm Down-Up", downUp, weight);
                    spec.Blend($"{side} Forearm Stretch", stretch, weight);
                }
            );
        }

        // ---------- SpiderCrab (Generic) ----------

        private static AnimationClip SpiderPincerStrike(GameObject model, AnimationClip attack)
        {
            Func<float, float> raise = u => Pulse(u, 0.05f, 0.35f, 0.55f, 0.70f);
            Func<float, float> strike = u => Pulse(u, 0.50f, 0.60f, 0.80f, 0.95f);
            var spec = new GenericSpec(model, attack, 2.2f, false, 0.53f);
            foreach (var side in new[] { "L", "R" })
            {
                spec.Bend($"Leg_{side}1_01", BendKind.Up, u => 40f * raise(u) + 10f * strike(u));
                spec.Bend($"Leg_{side}1_02", BendKind.Inward, u => 25f * strike(u));
                spec.Bend($"Leg_{side}1_03", BendKind.Down, u => 10f * raise(u) + 10f * strike(u));
                spec.Bend($"Leg_{side}2_01", BendKind.Up, u => 15f * raise(u));
            }

            spec.Bend("Body_Main", BendKind.PitchDown, u => -3f * raise(u) + 5f * strike(u));
            // The lunge stays above the floor: forward, slightly up, never down into it.
            spec.Shift(
                "Body_Main",
                u => new Vector3(0f, 0.06f * raise(u) + 0.02f * strike(u), 0.18f * strike(u))
            );
            return spec.Save("SpiderCrab_PincerStrike");
        }

        private static AnimationClip SpiderScuttle(GameObject model, AnimationClip chase)
        {
            var spec = new GenericSpec(model, chase, chase.length * 2f / 1.35f, true, 1f)
            {
                BaseCycles = 2f,
                LegAmplitude = 1.3f,
            };
            spec.Shift(
                "Body_Main",
                u => new Vector3(0.02f * Mathf.Sin(u * Mathf.PI * 2f * 4f), 0f, 0f)
            );
            return spec.Save("SpiderCrab_Scuttle");
        }

        // ---------- helpers ----------

        // Per unit of forward bend on Spine, Chest and UpperChest: the hips pitch it causes (degrees) and the
        // root position change (normalized RootT units) that puts the hips back where they were.
        private static (float DegreesPerUnit, Vector3 ShiftPerUnit) PelvisCompensation(
            GameObject model
        )
        {
            const float Bend = 0.3f;
            var instance = UnityEngine.Object.Instantiate(model);
            try
            {
                var animator = instance.GetComponentInChildren<Animator>();
                var handler = new HumanPoseHandler(animator.avatar, animator.transform);
                var hips = animator.GetBoneTransform(HumanBodyBones.Hips);
                var pose = new HumanPose();
                handler.GetHumanPose(ref pose);
                var bodyPosition = pose.bodyPosition;

                void Apply(float bend, float leanDegrees, Vector3 rootOffset)
                {
                    for (var i = 0; i < pose.muscles.Length; i++)
                    {
                        pose.muscles[i] = 0f;
                    }

                    foreach (
                        var muscle in new[]
                        {
                            "Spine Front-Back",
                            "Chest Front-Back",
                            "UpperChest Front-Back",
                        }
                    )
                    {
                        pose.muscles[Array.IndexOf(HumanTrait.MuscleName, muscle)] = -bend;
                    }

                    pose.bodyRotation = Quaternion.AngleAxis(leanDegrees, Vector3.right);
                    pose.bodyPosition = bodyPosition + rootOffset;
                    handler.SetHumanPose(ref pose);
                }

                float HipsPitch()
                {
                    var up = animator.transform.InverseTransformDirection(hips.up);
                    return Mathf.Atan2(-up.z, up.y) * Mathf.Rad2Deg;
                }

                Apply(0f, 0f, Vector3.zero);
                var restPitch = HipsPitch();
                var restHips = animator.transform.InverseTransformPoint(hips.position);
                Apply(Bend, 0f, Vector3.zero);
                var degreesPerUnit = (HipsPitch() - restPitch) / Bend;
                Apply(Bend, degreesPerUnit * Bend, Vector3.zero);
                var moved = animator.transform.InverseTransformPoint(hips.position) - restHips;
                var shift = -moved / animator.humanScale;
                return (degreesPerUnit, new Vector3(0f, shift.y, shift.z) / Bend);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(instance);
            }
        }

        private static void AddBothArms(HumanoidSpec spec, Action<string> perSide)
        {
            perSide("Left");
            perSide("Right");
        }

        private static void AddFingers(
            HumanoidSpec spec,
            Func<float, float> stretch,
            Func<float, float> spread
        )
        {
            AddHandFingers(spec, "LeftHand", stretch, spread);
            AddHandFingers(spec, "RightHand", stretch, spread);
        }

        private static void AddHandFingers(
            HumanoidSpec spec,
            string hand,
            Func<float, float> stretch,
            Func<float, float> spread
        )
        {
            foreach (var finger in new[] { "Thumb", "Index", "Middle", "Ring", "Little" })
            {
                for (var joint = 1; joint <= 3; joint++)
                {
                    spec.Add($"{hand}.{finger}.{joint} Stretched", stretch);
                }

                spec.Add($"{hand}.{finger}.Spread", spread);
            }
        }

        // 0 before start, eases to 1 by peakStart, holds, eases back to 0 by end.
        private static float Pulse(float u, float start, float peakStart, float peakEnd, float end)
        {
            if (u <= start || u >= end)
            {
                return 0f;
            }

            if (u < peakStart)
            {
                return Mathf.SmoothStep(0f, 1f, (u - start) / (peakStart - start));
            }

            return u <= peakEnd ? 1f : Mathf.SmoothStep(1f, 0f, (u - peakEnd) / (end - peakEnd));
        }

        // Holds each value, then jerks to the next one; the last value equals the first so the loop is seamless.
        private static float Stepped(float u, float[] values, float jerk)
        {
            var segments = values.Length - 1;
            var position = u * segments;
            var index = Mathf.Min(segments - 1, Mathf.FloorToInt(position));
            var local = position - index;
            var blend = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(1f - jerk, 1f, local));
            return Mathf.Lerp(values[index], values[index + 1], blend);
        }

        private static AnimationClip LoadClip(string path, string name)
        {
            return AssetDatabase
                .LoadAllAssetsAtPath(path)
                .OfType<AnimationClip>()
                .First(clip => clip.name == name);
        }

        private static void EnsureFolder()
        {
            if (!AssetDatabase.IsValidFolder(AnimationFolder))
            {
                AssetDatabase.CreateFolder(
                    "Assets/_Project/Sandbox/MonsterSixVariantsTest",
                    "Animations"
                );
            }
        }

        // Keeps the asset GUID stable across rebuilds so the scene and controllers keep their references.
        private static AnimationClip SaveClip(AnimationClip clip, string name)
        {
            var path = $"{AnimationFolder}/{name}.anim";
            clip.name = name;
            var existing = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
            if (existing == null)
            {
                AssetDatabase.CreateAsset(clip, path);
                return clip;
            }

            EditorUtility.CopySerialized(clip, existing);
            EditorUtility.SetDirty(existing);
            return existing;
        }

        private static string PathFrom(Transform root, Transform bone)
        {
            var names = new List<string>();
            for (var current = bone; current != null && current != root; current = current.parent)
            {
                names.Insert(0, current.name);
            }

            return string.Join("/", names);
        }

        // Samples every frame, then keeps only the keys needed to stay within KeyTolerance of the samples,
        // so the saved clips stay small (dense keys made them about 1 million text lines).
        private static AnimationCurve Sampled(int frames, float duration, Func<int, float> value)
        {
            var times = new float[frames];
            var values = new float[frames];
            for (var i = 0; i < frames; i++)
            {
                times[i] = duration * i / (frames - 1);
                values[i] = value(i);
            }

            var keep = new bool[frames];
            keep[0] = true;
            keep[frames - 1] = true;
            KeepSignificantKeys(times, values, 0, frames - 1, keep);
            var keys = Enumerable
                .Range(0, frames)
                .Where(i => keep[i])
                .Select(i => new Keyframe(times[i], values[i]))
                .ToArray();
            var curve = new AnimationCurve(keys);
            for (var i = 0; i < keys.Length; i++)
            {
                AnimationUtility.SetKeyLeftTangentMode(
                    curve,
                    i,
                    AnimationUtility.TangentMode.ClampedAuto
                );
                AnimationUtility.SetKeyRightTangentMode(
                    curve,
                    i,
                    AnimationUtility.TangentMode.ClampedAuto
                );
            }

            return curve;
        }

        private const float KeyTolerance = 0.005f;

        // Douglas-Peucker on one curve: keep the sample farthest from the straight line until all are within tolerance.
        private static void KeepSignificantKeys(
            float[] times,
            float[] values,
            int first,
            int last,
            bool[] keep
        )
        {
            if (last - first < 2)
            {
                return;
            }

            var worst = -1;
            var worstError = KeyTolerance;
            for (var i = first + 1; i < last; i++)
            {
                var t = (times[i] - times[first]) / (times[last] - times[first]);
                var error = Mathf.Abs(values[i] - Mathf.Lerp(values[first], values[last], t));
                if (error > worstError)
                {
                    worstError = error;
                    worst = i;
                }
            }

            if (worst < 0)
            {
                return;
            }

            keep[worst] = true;
            KeepSignificantKeys(times, values, first, worst, keep);
            KeepSignificantKeys(times, values, worst, last, keep);
        }

        private sealed class HumanoidSpec
        {
            private readonly AnimationClip _source;
            private readonly float _duration;
            private readonly bool _loop;
            private readonly Dictionary<string, List<Func<float, float>>> _offsets = new();
            private readonly Dictionary<string, float> _scales = new();
            private readonly Dictionary<string, float> _damps = new();
            private readonly Dictionary<
                string,
                List<(float Target, Func<float, float> Weight)>
            > _blends = new();
            private readonly List<(
                string Path,
                Quaternion RestRotation,
                Vector3 Axis,
                Func<float, float> Degrees
            )> _bones = new();

            public HumanoidSpec(AnimationClip source, float duration, bool loop)
            {
                _source = source;
                _duration = duration;
                _loop = loop;
            }

            public float BaseCycles { get; set; } = 1f;

            public Func<float, float> TimeWarp { get; set; } = u => u;

            // Forward pitch of the whole body in degrees, set by BendForward.
            private Func<float, float> Lean { get; set; } = u => 0f;

            // Bends the spine forward while the pelvis and legs keep the source pose. A Humanoid keeps its body
            // rotation and centre of mass, so spine muscles alone tip the hips back and push them backward;
            // both are measured on the model and cancelled through the root rotation and root position.
            public void BendForward(GameObject model, Func<float, float> amount)
            {
                var (degreesPerUnit, shiftPerUnit) = PelvisCompensation(model);
                foreach (
                    var muscle in new[]
                    {
                        "Spine Front-Back",
                        "Chest Front-Back",
                        "UpperChest Front-Back",
                    }
                )
                {
                    Add(muscle, u => -amount(u));
                }

                Lean = u => degreesPerUnit * amount(u);
                Add("RootT.y", u => shiftPerUnit.y * amount(u));
                Add("RootT.z", u => shiftPerUnit.z * amount(u));
            }

            // Moves a muscle from the source value toward an absolute target by weight (0..1).
            public void Blend(string muscle, float target, Func<float, float> weight)
            {
                if (!_blends.TryGetValue(muscle, out var list))
                {
                    list = new List<(float, Func<float, float>)>();
                    _blends[muscle] = list;
                }

                list.Add((target, weight));
            }

            public void Add(string muscle, Func<float, float> offset)
            {
                if (!_offsets.TryGetValue(muscle, out var list))
                {
                    list = new List<Func<float, float>>();
                    _offsets[muscle] = list;
                }

                list.Add(offset);
            }

            public void Scale(string muscle, float scale)
            {
                _scales[muscle] = scale;
            }

            public void Damp(string muscle, float factor)
            {
                _damps[muscle] = factor;
            }

            // Rotates extra (non-humanoid) bones so their tips swing toward the character's front.
            public void BendTowardForward(
                GameObject model,
                Func<string, bool> match,
                Func<float, float> degrees
            )
            {
                foreach (
                    var bone in model
                        .GetComponentsInChildren<Transform>(true)
                        .Where(t => match(t.name))
                )
                {
                    var tip =
                        bone.childCount > 0 ? bone.GetChild(0).position - bone.position : bone.up;
                    var axisWorld = Vector3.Cross(tip.normalized, Vector3.forward);
                    if (axisWorld.sqrMagnitude < 1e-4f)
                    {
                        axisWorld = Vector3.right;
                    }

                    var axisParent = bone.parent.InverseTransformDirection(axisWorld.normalized);
                    _bones.Add(
                        (PathFrom(model.transform, bone), bone.localRotation, axisParent, degrees)
                    );
                }
            }

            // Side-to-side wave along a chain of extra bones; whole cycles keep the loop seamless.
            public void SwayChain(
                GameObject model,
                Func<string, bool> match,
                float degrees,
                float cycles
            )
            {
                var chain = model
                    .GetComponentsInChildren<Transform>(true)
                    .Where(t => match(t.name))
                    .ToList();
                for (var i = 0; i < chain.Count; i++)
                {
                    var bone = chain[i];
                    var phase = i * 0.9f;
                    var axisParent = bone.parent.InverseTransformDirection(Vector3.up);
                    _bones.Add(
                        (
                            PathFrom(model.transform, bone),
                            bone.localRotation,
                            axisParent,
                            u => degrees * Mathf.Sin(u * Mathf.PI * 2f * cycles + phase)
                        )
                    );
                }
            }

            public AnimationClip Save(string name)
            {
                var frames = Mathf.Max(2, Mathf.RoundToInt(_duration * SampleRate) + 1);
                var clip = new AnimationClip { frameRate = SampleRate };
                var baseLength = _source.length;
                var bindings = AnimationUtility.GetCurveBindings(_source);
                var written = new HashSet<string>();
                var rootRotation = LeanedRootRotation(bindings, frames, baseLength);
                foreach (var binding in bindings)
                {
                    var curve = AnimationUtility.GetEditorCurve(_source, binding);
                    var property = binding.propertyName;
                    _scales.TryGetValue(property, out var scale);
                    var hasScale = _scales.ContainsKey(property);
                    _offsets.TryGetValue(property, out var offsets);
                    _blends.TryGetValue(property, out var blends);
                    var hasDamp = _damps.TryGetValue(property, out var damp);
                    var average = hasDamp
                        ? Enumerable.Range(0, 30).Average(k => curve.Evaluate(baseLength * k / 30f))
                        : 0f;
                    var rootComponent = property.StartsWith("RootQ.", StringComparison.Ordinal)
                        ? "xyzw".IndexOf(property[6])
                        : -1;
                    clip.SetCurve(
                        binding.path,
                        binding.type,
                        property,
                        Sampled(
                            frames,
                            _duration,
                            i =>
                            {
                                if (rootComponent >= 0)
                                {
                                    return rootRotation[i][rootComponent];
                                }

                                var u = (float)i / (frames - 1);
                                var value = curve.Evaluate(SourceTime(u, baseLength));
                                if (hasScale)
                                {
                                    value *= scale;
                                }

                                if (hasDamp)
                                {
                                    value = average + (value - average) * damp;
                                }

                                value += offsets?.Sum(offset => offset(u)) ?? 0f;
                                if (blends != null)
                                {
                                    foreach (var blend in blends)
                                    {
                                        value = Mathf.Lerp(
                                            value,
                                            blend.Target,
                                            Mathf.Clamp01(blend.Weight(u))
                                        );
                                    }
                                }

                                return value;
                            }
                        )
                    );
                    written.Add(property);
                }

                foreach (var pair in _offsets.Where(pair => !written.Contains(pair.Key)))
                {
                    clip.SetCurve(
                        string.Empty,
                        typeof(Animator),
                        pair.Key,
                        Sampled(
                            frames,
                            _duration,
                            i => pair.Value.Sum(offset => offset((float)i / (frames - 1)))
                        )
                    );
                }

                foreach (var bone in _bones)
                {
                    var rotations = Enumerable
                        .Range(0, frames)
                        .Select(i =>
                            Quaternion.AngleAxis(bone.Degrees((float)i / (frames - 1)), bone.Axis)
                            * bone.RestRotation
                        )
                        .ToArray();
                    SetRotationCurves(clip, bone.Path, rotations, _duration);
                }

                var settings = AnimationUtility.GetAnimationClipSettings(clip);
                settings.loopTime = _loop;
                settings.loopBlend = _loop;
                // Height stays in the pose so vertical offsets apply; chases keep XZ root motion for travel.
                settings.loopBlendPositionY = true;
                settings.keepOriginalPositionY = true;
                if (!_loop)
                {
                    // Attacks stay in place: bake the root into the pose so the pelvis compensation is kept
                    // instead of being split off as root motion.
                    settings.loopBlendOrientation = true;
                    settings.loopBlendPositionY = true;
                    settings.loopBlendPositionXZ = true;
                    settings.keepOriginalOrientation = true;
                    settings.keepOriginalPositionY = true;
                    settings.keepOriginalPositionXZ = true;
                }

                AnimationUtility.SetAnimationClipSettings(clip, settings);
                return SaveClip(clip, name);
            }

            private Quaternion[] LeanedRootRotation(
                EditorCurveBinding[] bindings,
                int frames,
                float baseLength
            )
            {
                var curves = bindings
                    .Where(binding =>
                        binding.propertyName.StartsWith("RootQ.", StringComparison.Ordinal)
                    )
                    .ToDictionary(
                        binding => binding.propertyName,
                        binding => AnimationUtility.GetEditorCurve(_source, binding)
                    );
                var rotations = new Quaternion[frames];
                for (var i = 0; i < frames; i++)
                {
                    var u = (float)i / (frames - 1);
                    var t = SourceTime(u, baseLength);
                    var source =
                        curves.Count == 4
                            ? new Quaternion(
                                curves["RootQ.x"].Evaluate(t),
                                curves["RootQ.y"].Evaluate(t),
                                curves["RootQ.z"].Evaluate(t),
                                curves["RootQ.w"].Evaluate(t)
                            ).normalized
                            : Quaternion.identity;
                    rotations[i] = source * Quaternion.AngleAxis(Lean(u), Vector3.right);
                }

                return rotations;
            }

            private float SourceTime(float u, float baseLength)
            {
                if (!_loop)
                {
                    // One-shot clips hold the source's opening pose span (Idle breathing) for their whole length.
                    return Mathf.Min(u * _duration, baseLength);
                }

                var cycles = TimeWarp(u) * BaseCycles;
                return Mathf.Repeat(cycles, 1f) * baseLength;
            }
        }

        private enum BendKind
        {
            Up,
            Down,
            Inward,
            PitchDown,
        }

        private sealed class GenericSpec
        {
            private readonly GameObject _model;
            private readonly AnimationClip _source;
            private readonly float _duration;
            private readonly bool _loop;
            private readonly float _sourceSpeed;
            private readonly Dictionary<
                string,
                List<(Vector3 Axis, Func<float, float> Degrees)>
            > _bends = new();
            private readonly Dictionary<string, Func<float, Vector3>> _shifts = new();

            public GenericSpec(
                GameObject model,
                AnimationClip source,
                float duration,
                bool loop,
                float sourceSpeed
            )
            {
                _model = model;
                _source = source;
                _duration = duration;
                _loop = loop;
                _sourceSpeed = sourceSpeed;
            }

            public float BaseCycles { get; set; } = 1f;

            public float LegAmplitude { get; set; } = 1f;

            public void Bend(string boneName, BendKind kind, Func<float, float> degrees)
            {
                var bone = Find(boneName);
                var tip =
                    bone.childCount > 0
                        ? (bone.GetChild(0).position - bone.position).normalized
                        : bone.up;
                var outward = Vector3.ProjectOnPlane(tip, Vector3.up).normalized;
                Vector3 axisWorld = kind switch
                {
                    BendKind.Up => Vector3.Cross(Vector3.up, outward),
                    BendKind.Down => Vector3.Cross(outward, Vector3.up),
                    BendKind.Inward => Vector3.up
                        * (Vector3.Dot(outward, Vector3.right) > 0f ? -1f : 1f),
                    _ => Vector3.right,
                };
                // Positive degrees about axis (up x outward) lifts the tip; the sign keeps "Up" meaning up on both sides.
                if (kind == BendKind.Up || kind == BendKind.Down)
                {
                    axisWorld = -axisWorld;
                }

                var axisParent = bone.parent.InverseTransformDirection(axisWorld.normalized);
                if (!_bends.TryGetValue(boneName, out var list))
                {
                    list = new List<(Vector3, Func<float, float>)>();
                    _bends[boneName] = list;
                }

                list.Add((axisParent, degrees));
            }

            public void Shift(string boneName, Func<float, Vector3> worldOffset)
            {
                _shifts[boneName] = worldOffset;
            }

            public AnimationClip Save(string name)
            {
                var frames = Mathf.Max(2, Mathf.RoundToInt(_duration * SampleRate) + 1);
                var clip = new AnimationClip { frameRate = SampleRate };
                var bindings = AnimationUtility.GetCurveBindings(_source);
                foreach (var group in bindings.GroupBy(binding => binding.path))
                {
                    var bone = _model.transform.Find(group.Key);
                    var rotation = group
                        .Where(b =>
                            b.propertyName.StartsWith("m_LocalRotation", StringComparison.Ordinal)
                        )
                        .ToArray();
                    var position = group
                        .Where(b =>
                            b.propertyName.StartsWith("m_LocalPosition", StringComparison.Ordinal)
                        )
                        .ToArray();
                    if (rotation.Length == 4)
                    {
                        var curves = rotation.ToDictionary(
                            b => b.propertyName,
                            b => AnimationUtility.GetEditorCurve(_source, b)
                        );
                        var mean = MeanRotation(curves);
                        var isLeg =
                            bone != null && bone.name.StartsWith("Leg_", StringComparison.Ordinal);
                        _bends.TryGetValue(bone != null ? bone.name : string.Empty, out var bends);
                        var rotations = Enumerable
                            .Range(0, frames)
                            .Select(i =>
                            {
                                var u = (float)i / (frames - 1);
                                var q = Read(curves, SourceTime(u));
                                if (isLeg && LegAmplitude != 1f)
                                {
                                    q = Quaternion.SlerpUnclamped(mean, q, LegAmplitude);
                                }

                                if (bends != null)
                                {
                                    foreach (var bend in bends)
                                    {
                                        q = Quaternion.AngleAxis(bend.Degrees(u), bend.Axis) * q;
                                    }
                                }

                                return q;
                            })
                            .ToArray();
                        SetRotationCurves(clip, group.Key, rotations, _duration);
                    }

                    foreach (var binding in group.Except(rotation))
                    {
                        var curve = AnimationUtility.GetEditorCurve(_source, binding);
                        var axis = "xyz".IndexOf(
                            binding.propertyName[binding.propertyName.Length - 1]
                        );
                        Func<float, Vector3> shift = null;
                        if (bone != null && position.Contains(binding))
                        {
                            _shifts.TryGetValue(bone.name, out shift);
                        }

                        clip.SetCurve(
                            binding.path,
                            binding.type,
                            binding.propertyName,
                            Sampled(
                                frames,
                                _duration,
                                i =>
                                {
                                    var u = (float)i / (frames - 1);
                                    var value = curve.Evaluate(SourceTime(u));
                                    if (shift != null)
                                    {
                                        value += bone.parent.InverseTransformVector(shift(u))[axis];
                                    }

                                    return value;
                                }
                            )
                        );
                    }
                }

                var settings = AnimationUtility.GetAnimationClipSettings(clip);
                settings.loopTime = _loop;
                AnimationUtility.SetAnimationClipSettings(clip, settings);
                return SaveClip(clip, name);
            }

            private Transform Find(string boneName)
            {
                return _model
                    .GetComponentsInChildren<Transform>(true)
                    .First(t => t.name == boneName);
            }

            private float SourceTime(float u)
            {
                var length = _source.length;
                return _loop
                    ? Mathf.Repeat(u * BaseCycles, 1f) * length
                    : Mathf.Min(u * _duration * _sourceSpeed, length);
            }

            private static Quaternion Read(Dictionary<string, AnimationCurve> curves, float time)
            {
                return new Quaternion(
                    curves["m_LocalRotation.x"].Evaluate(time),
                    curves["m_LocalRotation.y"].Evaluate(time),
                    curves["m_LocalRotation.z"].Evaluate(time),
                    curves["m_LocalRotation.w"].Evaluate(time)
                ).normalized;
            }

            private Quaternion MeanRotation(Dictionary<string, AnimationCurve> curves)
            {
                var first = Read(curves, 0f);
                var sum = Vector4.zero;
                for (var i = 0; i < 16; i++)
                {
                    var q = Read(curves, _source.length * i / 15f);
                    var v = new Vector4(q.x, q.y, q.z, q.w);
                    if (Quaternion.Dot(first, q) < 0f)
                    {
                        v = -v;
                    }

                    sum += v;
                }

                sum.Normalize();
                return new Quaternion(sum.x, sum.y, sum.z, sum.w);
            }
        }

        private static void SetRotationCurves(
            AnimationClip clip,
            string path,
            Quaternion[] rotations,
            float duration
        )
        {
            for (var i = 1; i < rotations.Length; i++)
            {
                if (Quaternion.Dot(rotations[i - 1], rotations[i]) < 0f)
                {
                    rotations[i] = new Quaternion(
                        -rotations[i].x,
                        -rotations[i].y,
                        -rotations[i].z,
                        -rotations[i].w
                    );
                }
            }

            var frames = rotations.Length;
            clip.SetCurve(
                path,
                typeof(Transform),
                "m_LocalRotation.x",
                Sampled(frames, duration, i => rotations[i].x)
            );
            clip.SetCurve(
                path,
                typeof(Transform),
                "m_LocalRotation.y",
                Sampled(frames, duration, i => rotations[i].y)
            );
            clip.SetCurve(
                path,
                typeof(Transform),
                "m_LocalRotation.z",
                Sampled(frames, duration, i => rotations[i].z)
            );
            clip.SetCurve(
                path,
                typeof(Transform),
                "m_LocalRotation.w",
                Sampled(frames, duration, i => rotations[i].w)
            );
        }
    }
}
