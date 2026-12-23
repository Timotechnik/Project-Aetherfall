using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Aetherfall.Editor
{
    /// <summary>
    /// Quantitative locomotion validation: foot-plant drift during stance,
    /// ground penetration, knee direction, step length, arm-swing amplitude
    /// and relaxed-idle arm distance. Renders nothing.
    /// </summary>
    public static class LyraLocomotionValidation
    {
        [MenuItem("Aetherfall/Lyra/Validate locomotion")]
        public static void Run()
        {
            int failures = 0;
            void Check(bool ok, string id, string detail)
            {
                if (ok) Debug.Log($"[LyraMotion] PASS {id}: {detail}");
                else { failures++; Debug.LogError($"[LyraMotion] FAIL {id}: {detail}"); }
            }

            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/Resources/Characters/Lyra/LyraMpfbPrefab.prefab");
            if (prefab == null) throw new Exception("Missing LyraMpfbPrefab");
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            inst.transform.position = Vector3.zero;
            inst.transform.rotation = Quaternion.identity;
            foreach (var c in inst.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (c is Aetherfall.Campaign.LyraLocomotionController ||
                    c is Aetherfall.Campaign.LyraHandIK ||
                    c is Aetherfall.Campaign.LyraHairPhysics ||
                    c is Aetherfall.Campaign.LyraClothController ||
                    c is Aetherfall.Campaign.LyraLodManager)
                    c.enabled = false;
            }
            var anim = inst.GetComponent<Aetherfall.Campaign.LyraLocomotionAnimator>();
            if (anim == null) anim = inst.AddComponent<Aetherfall.Campaign.LyraLocomotionAnimator>();
            anim.CacheRig();

            // The former studio-only test ran at origin. Exercise the same
            // imported body/garment/hair at a distant playable world coordinate.
            using (var integrity = new LyraMeshIntegrity(inst))
            {
                Vector3 originalPosition = inst.transform.position;
                Quaternion originalRotation = inst.transform.rotation;
                try
                {
                    inst.transform.SetPositionAndRotation(new Vector3(980f, 18f, -620f), Quaternion.Euler(0f, 127f, 0f));
                    integrity.CheckTranslationInvariant();
                    Check(true, "WORLD_SPACE_SKIN_INVARIANCE", "body, clothing and hair remain unchanged under world translation/yaw");
                }
                finally { inst.transform.SetPositionAndRotation(originalPosition, originalRotation); }
            }

            Transform footL = Find(inst, "Foot.Left");
            Transform footR = Find(inst, "Foot.Right");
            Transform kneeL = Find(inst, "Calf.Left");
            Transform hipL = Find(inst, "Thigh.Left");
            Transform handL = Find(inst, "Hand.Left");
            Transform handR = Find(inst, "Hand.Right");
            Transform chest = Find(inst, "Chest");
            Transform hips = Find(inst, "Hips");

            const float dt = 1f / 60f;

            // Idle: relaxed arms must be near the body, not an A-pose.
            anim.SetMotion(0f, 0f);
            for (int i = 0; i < 30; i++) anim.Step(dt);
            float idleArmL = LateralDistance(handL, hips, inst.transform.right);
            float idleArmR = LateralDistance(handR, hips, inst.transform.right);
            Check(idleArmL > 0.18f && idleArmL < 0.32f && idleArmR > 0.18f && idleArmR < 0.32f, "IDLE_ARMS_RELAXED",
                $"hand-to-hips lateral L={idleArmL:F3} m R={idleArmR:F3} m (A-pose would be larger)");

            // Walk: 4 s at 1.35 m/s.
            anim.SetMotion(1.35f, 0f);
            var footLPos = new List<Vector3>();
            var footRPos = new List<Vector3>();
            var stanceLFlags = new List<bool>();
            var stanceRFlags = new List<bool>();
            var handLVals = new List<float>();
            var handRVals = new List<float>();
            bool kneeForward = true;
            float minSole = 999f;
            for (int i = 0; i < 240; i++)
            {
                anim.Step(dt);
                footLPos.Add(footL.position);
                footRPos.Add(footR.position);
                stanceLFlags.Add(anim.StanceLeft);
                stanceRFlags.Add(anim.StanceRight);
                handLVals.Add(SignedForward(handL, chest));
                handRVals.Add(SignedForward(handR, chest));
                if (kneeL && hipL)
                    kneeForward &= Vector3.Dot(kneeL.position - hipL.position, inst.transform.forward) > 0f;
                minSole = Mathf.Min(minSole, Mathf.Min(footL.position.y, footR.position.y));
            }
            float driftL = MaxStanceDrift(footLPos, stanceLFlags);
            float driftR = MaxStanceDrift(footRPos, stanceRFlags);
            Check(driftL < 0.012f && driftR < 0.012f, "STANCE_FOOT_PLANT",
                $"max horizontal drift in stance L={driftL:F4} m R={driftR:F4} m");
            Check(kneeForward, "KNEE_BENDS_FORWARD", "calf stays forward of the hip line through the gait");
            float armL = Range(handLVals), armR = Range(handRVals);
            Check(armL > 0.10f && armR > 0.10f, "ARM_SWING",
                $"forward/back hand travel L={armL:F3} m R={armR:F3} m");
            float stepL = StepLength(footLPos, stanceLFlags);
            Check(stepL > 0.30f && stepL < 1.05f, "STEP_LENGTH", $"walk step length={stepL:F3} m");
            Check(minSole > -0.03f, "GROUND_PENETRATION", $"lowest foot joint y={minSole:F3} m");

            // Run: faster cadence, longer steps and a real flight phase.
            anim.SetMotion(3.4f, 0f);
            var runL = new List<Vector3>();
            var runR = new List<Vector3>();
            var runStL = new List<bool>();
            var runStR = new List<bool>();
            bool flight = false;
            float groundLimit = 0.087f + 0.03f;
            for (int i = 0; i < 240; i++)
            {
                anim.Step(dt);
                runL.Add(footL.position); runR.Add(footR.position);
                runStL.Add(anim.StanceLeft); runStR.Add(anim.StanceRight);
                if (!anim.StanceLeft && !anim.StanceRight) flight = true;
            }
            float runDriftL = MaxStanceDrift(runL, runStL);
            float runDriftR = MaxStanceDrift(runR, runStR);
            float runStep = StepLength(runL, runStL);
            Check(runDriftL < 0.02f && runDriftR < 0.02f, "RUN_STANCE_FOOT_PLANT",
                $"run stance drift L={runDriftL:F4} m R={runDriftR:F4} m");
            Check(runStep > stepL * 1.1f, "RUN_LONGER_STEP", $"run step={runStep:F3} m vs walk={stepL:F3} m");
            Check(flight, "RUN_FLIGHT_PHASE", "both feet leave the ground during the run cycle");

            // External movement uses pose-only mode rather than moving the
            // same root again. Repeated idle frames must settle both feet.
            Vector3 positionBefore = inst.transform.position;
            Quaternion rotationBefore = inst.transform.rotation;
            anim.SetMotion(1.35f, 60f);
            for (int i = 0; i < 30; i++) anim.Step(dt, false);
            Check(Vector3.Distance(positionBefore, inst.transform.position) < 0.0001f &&
                  Quaternion.Angle(rotationBefore, inst.transform.rotation) < 0.01f,
                "NO_DOUBLE_ROOT_MOTION", "external movement is not applied twice");
            anim.SetMotion(0f, 0f);
            for (int i = 0; i < 60; i++) anim.Step(dt);
            Check(anim.StanceLeft && anim.StanceRight &&
                  Mathf.Abs(footL.position.y - footR.position.y) < 0.035f,
                "IDLE_BOTH_FEET", "stop settles both feet rather than freezing one in swing");

            // Turn in place: yaw must change and the rig must stay finite.
            float yaw0 = inst.transform.eulerAngles.y;
            anim.SetMotion(0.6f, 95f);
            for (int i = 0; i < 90; i++) anim.Step(dt);
            float yawDelta = Mathf.Abs(Mathf.DeltaAngle(yaw0, inst.transform.eulerAngles.y));
            bool finite = !float.IsNaN(footL.position.x) && !float.IsNaN(footR.position.x);
            Check(yawDelta > 30f && finite, "TURN_IN_PLACE", $"yaw delta={yawDelta:F1} deg, rig finite={finite}");

            var lod = inst.GetComponent<Aetherfall.Campaign.LyraLodManager>();
            var lodGroup = inst.GetComponent<LODGroup>();
            if (lod && lodGroup)
            {
                lod.RebuildLods();
                var levels = lodGroup.GetLODs();
                int totalRenderers = inst.GetComponentsInChildren<Renderer>(true).Length;
                Check(levels.Length == 4, "LOD_LEVELS", $"LODGroup has {levels.Length} levels");
                Check(levels[0].renderers.Length == totalRenderers, "LOD0_FULL_DETAIL",
                    $"LOD0 renderers={levels[0].renderers.Length}/{totalRenderers}");
                Check(levels[1].renderers.Length < levels[0].renderers.Length, "LOD1_REDUCED",
                    $"LOD1 renderers={levels[1].renderers.Length} < LOD0={levels[0].renderers.Length}");
                bool keepsHairCloth = true;
                foreach (var lodLevel in levels)
                {
                    bool hair = false, cloth = false;
                    foreach (var r in lodLevel.renderers)
                    {
                        if (!r) continue;
                        if (r.gameObject.name.Contains("long01")) hair = true;
                        if (r.gameObject.name.Contains("casualsuit")) cloth = true;
                    }
                    keepsHairCloth &= hair && cloth;
                }
                Check(keepsHairCloth, "LOD_KEEPS_HAIR_CLOTH", "hair and clothing renderers exist in every LOD level");
                Check(lod.EvaluateAtDistance(2f) == 0 && lod.EvaluateAtDistance(5f) == 1 &&
                      lod.EvaluateAtDistance(12f) == 2 && lod.EvaluateAtDistance(25f) == 3,
                    "LOD_DISTANCE_MAPPING", "2m->0, 5m->1, 12m->2, 25m->3");
                lod.SetInDialogForValidation(true);
                Check(lod.EvaluateAtDistance(25f) == 1, "LOD_DIALOG_FLOOR", "dialog keeps level <= 1 at 25 m");
                lod.SetInDialogForValidation(false);
                lod.ApplyDistance(2f);
                lod.ApplyDistance(lod.nearDistance + 0.1f);
                Check(lod.CurrentLevel == 0, "LOD_HYSTERESIS_OUT", "small outward movement holds level");
                lod.ApplyDistance(5f);
                lod.ApplyDistance(lod.nearDistance - 0.1f);
                Check(lod.CurrentLevel == 1, "LOD_HYSTERESIS_IN", "small inward movement holds level");
                bool safeSkin = lodGroup.fadeMode == LODFadeMode.None;
                foreach (var skin in inst.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                    safeSkin &= skin.quality == SkinQuality.Bone4 && skin.forceMatrixRecalculationPerRender;
                Check(safeSkin, "GAMEPLAY_SKINNING_STABLE", "four influences, fresh matrices, no overlapping dither fade");
            }

            UnityEngine.Object.DestroyImmediate(inst);
            Debug.Log(failures == 0 ? "[LyraMotion] LOCOMOTION_VALIDATION_PASS" :
                $"[LyraMotion] LOCOMOTION_VALIDATION_FAIL failures={failures}");
            if (failures > 0) throw new Exception("Locomotion validation failed: " + failures);
        }

        private static float LateralDistance(Transform hand, Transform hips, Vector3 lateral)
        {
            if (!hand || !hips) return 999f;
            return Mathf.Abs(Vector3.Dot(hand.position - hips.position, lateral));
        }

        private static float SignedForward(Transform bone, Transform chest)
        {
            if (!bone || !chest) return 0f;
            return Vector3.Dot(bone.position - chest.position, chest.forward);
        }

        private static float Range(List<float> values)
        {
            float mn = 999f, mx = -999f;
            foreach (float v in values) { mn = Mathf.Min(mn, v); mx = Mathf.Max(mx, v); }
            return mx - mn;
        }

        private static float MaxStanceDrift(List<Vector3> positions, List<bool> stance)
        {
            float worst = 0f;
            Vector3 anchor = Vector3.zero;
            bool active = false;
            for (int i = 0; i < positions.Count; i++)
            {
                if (stance[i])
                {
                    if (!active) { anchor = positions[i]; active = true; }
                    Vector3 d = positions[i] - anchor; d.y = 0f;
                    worst = Mathf.Max(worst, d.magnitude);
                }
                else active = false;
            }
            return worst;
        }

        private static float StepLength(List<Vector3> positions, List<bool> stance)
        {
            var plants = new List<Vector3>();
            bool active = false;
            for (int i = 0; i < positions.Count; i++)
            {
                if (stance[i] && !active) { plants.Add(positions[i]); active = true; }
                else if (!stance[i]) active = false;
            }
            if (plants.Count < 2) return 0f;
            float sum = 0f;
            for (int i = 1; i < plants.Count; i++)
            {
                Vector3 d = plants[i] - plants[i - 1]; d.y = 0f;
                sum += d.magnitude;
            }
            return sum / (plants.Count - 1);
        }

        private static Transform Find(GameObject root, string name)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
                if (t.name == name) return t;
            return null;
        }
    }
}
