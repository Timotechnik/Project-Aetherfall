using UnityEngine;

namespace Aetherfall.Campaign
{
    /// <summary>
    /// Procedural locomotion for Lyra: relaxed idle, walk, run and turn with
    /// pelvis weight shift, counter-rotating torso, contralateral arm swing,
    /// heel-to-toe foot roll and two-bone leg IK with world-space foot planting.
    /// Drives the imported MPFB rig directly; no animation clips required.
    /// </summary>
    [DefaultExecutionOrder(50)]
    public sealed class LyraLocomotionAnimator : MonoBehaviour
    {
        public float walkSpeed = 1.4f;
        public float runSpeed = 4.2f;
        public float turnRate = 120f;
        public bool grounding = true;
        public LayerMask groundMask = ~0;
        public float strideWalk = 0.62f;
        public float strideRun = 1.18f;
        [Range(0f, 1f)] public float weight = 1f;
        public bool manualStep;

        private Transform hips, spine, chest, neck, head;
        private Transform thighL, calfL, footL, toeL, thighR, calfR, footR, toeR;
        private Transform upperArmL, upperArmR, lowerArmL, lowerArmR, handL, handR;

        private Quaternion restHips, restSpine, restChest, restNeck, restHead;
        private Quaternion restThighL, restCalfL, restFootL, restToeL;
        private Quaternion restThighR, restCalfR, restFootR, restToeR;
        private Quaternion restUpperArmL, restUpperArmR, restLowerArmL, restLowerArmR;
        private Quaternion restHandL, restHandR;
        private Quaternion restFootWorldL, restFootWorldR;
        private Quaternion restFootCorrectionL, restFootCorrectionR;
        private Vector3 restHipsPos;

        private float legL1, legL2, legR1, legR2;
        private float phase;
        private float speedSmooth;
        private float turnSmooth;
        private float idleTime;
        private Vector3 plantL, plantR;
        private bool stanceL, stanceR;
        private Vector3 characterForward = Vector3.forward;
        private float ankleHeight;
        private float facingSign = 1f;
        private float lateralL = -0.09f, lateralR = 0.09f;
        private Vector3 bodyForward = Vector3.forward;
        private Transform lookTarget;

        public Transform FootLeft => footL;
        public Transform FootRight => footR;
        public float FacingSign => facingSign;
        public bool StanceLeft => stanceL;
        public bool StanceRight => stanceR;
        public float Phase => phase;
        public float CurrentSpeed => speedSmooth;
        public Vector3 FacingForward => transform.forward * facingSign;

        private bool cached;
        private Aetherfall.Player.PlayerController player;
        private float specialBlend;
        private LyraRagdoll ragdoll;
        private bool ragdollAttempted;
        private bool impactConsumed;
        private Transform[] recoveryBones;
        private Quaternion[] recoveryRotations;
        private Vector3 recoveryHipPosition;
        private float recoveryPoseBlend;
        private float recoveryFacingUp;
        private Vector3 chestLocalForward;
        private Aetherfall.Player.KineticGlove glove;
        private float carryBlend;
        private Vector3 climbGripL, climbGripR;
        private bool climbGripValidL, climbGripValidR;
        private float climbCycle;
        private float swimCycle;
        private float swimBlend;
        private float swimPitch;
        private float shoreBlend;
        private float crouchBlend;
        private Vector3 climbFootL, climbFootR;
        private bool climbFootValidL, climbFootValidR;
        private readonly Transform[] gripFingers = new Transform[12];
        private readonly Quaternion[] gripRest = new Quaternion[12];
        private readonly Transform[] thumb = new Transform[3];
        private readonly Transform[] rightDigits = new Transform[15];
        private readonly Quaternion[] rightDigitRest = new Quaternion[15];
        private readonly Quaternion[] thumbRest = new Quaternion[3];

        private void Awake() => CacheRig();

        public void CacheRig()
        {
            if (cached) return;
            hips = Find("Hips"); spine = Find("Spine"); chest = Find("Chest");
            neck = Find("Neck"); head = Find("Head");
            thighL = Find("Thigh.Left"); calfL = Find("Calf.Left"); footL = Find("Foot.Left"); toeL = Find("Toe0.Left");
            thighR = Find("Thigh.Right"); calfR = Find("Calf.Right"); footR = Find("Foot.Right"); toeR = Find("Toe0.Right");
            upperArmL = Find("UpperArm.Left"); upperArmR = Find("UpperArm.Right");
            lowerArmL = Find("LowerArm.Left"); lowerArmR = Find("LowerArm.Right");
            handL = Find("Hand.Left"); handR = Find("Hand.Right");
            if (hips) restHipsPos = hips.localPosition;
            if (chest) chestLocalForward = chest.InverseTransformDirection(transform.forward);
            restHips = Rest(hips); restSpine = Rest(spine); restChest = Rest(chest);
            restNeck = Rest(neck); restHead = Rest(head);
            restThighL = Rest(thighL); restCalfL = Rest(calfL); restFootL = Rest(footL); restToeL = Rest(toeL);
            restThighR = Rest(thighR); restCalfR = Rest(calfR); restFootR = Rest(footR); restToeR = Rest(toeR);
            restUpperArmL = Rest(upperArmL); restUpperArmR = Rest(upperArmR);
            restLowerArmL = Rest(lowerArmL); restLowerArmR = Rest(lowerArmR);
            restHandL = Rest(handL); restHandR = Rest(handR);
            restFootWorldL = footL ? footL.rotation : Quaternion.identity;
            restFootWorldR = footR ? footR.rotation : Quaternion.identity;
            if (thighL && calfL && footL)
            {
                legL1 = Vector3.Distance(thighL.position, calfL.position);
                legL2 = Vector3.Distance(calfL.position, footL.position);
                ankleHeight = footL.position.y - transform.position.y;
            }
            if (thighR && calfR && footR)
            {
                legR1 = Vector3.Distance(thighR.position, calfR.position);
                legR2 = Vector3.Distance(calfR.position, footR.position);
            }
            if (footL && footR && toeL)
            {
                characterForward = Vector3.ProjectOnPlane(toeL.position - footL.position, Vector3.up).normalized;
                if (characterForward.sqrMagnitude < 0.1f) characterForward = Vector3.forward;
                facingSign = Vector3.Dot(characterForward, transform.forward) < 0f ? -1f : 1f;
            }
            Vector3 right = Vector3.Cross(Vector3.up, FacingForward).normalized;
            if (footL && footR)
            {
                Vector3 center = (footL.position + footR.position) * 0.5f;
                float authoredLeft = Vector3.Dot(footL.position - center, right);
                float authoredRight = Vector3.Dot(footR.position - center, right);
                // The authored A-pose puts the ankles 45 cm apart. Use
                // anatomical side but a natural ~20 cm walking stance.
                lateralL = Mathf.Sign(authoredLeft) * Mathf.Clamp(Mathf.Abs(authoredLeft) * 0.45f, 0.07f, 0.12f);
                lateralR = Mathf.Sign(authoredRight) * Mathf.Clamp(Mathf.Abs(authoredRight) * 0.45f, 0.07f, 0.12f);
            }
            Quaternion frame = Quaternion.LookRotation(FacingForward, Vector3.up);
            restFootCorrectionL = Quaternion.Inverse(frame) * restFootWorldL;
            restFootCorrectionR = Quaternion.Inverse(frame) * restFootWorldR;
            for (int finger = 2; finger <= 5; finger++)
                for (int joint = 1; joint <= 3; joint++)
                {
                    int i = (finger - 2) * 3 + joint - 1;
                    gripFingers[i] = Find("Finger" + finger + "_" + joint + ".Left");
                    gripRest[i] = Rest(gripFingers[i]);
                }
            for (int j = 0; j < 3; j++) { thumb[j] = Find("Finger1_" + (j+1) + ".Left"); thumbRest[j] = Rest(thumb[j]); }
            for (int digit = 1; digit <= 5; digit++)
                for (int joint = 1; joint <= 3; joint++)
                {
                    int i = (digit - 1) * 3 + joint - 1;
                    rightDigits[i] = Find("Finger" + digit + "_" + joint + ".Right");
                    rightDigitRest[i] = Rest(rightDigits[i]);
                }
            cached = true;
        }

        public void SetLookTarget(Transform target) => lookTarget = target;

        public void SetMotion(float forwardSpeed, float turnDegrees)
        {
            speedSmooth = forwardSpeed;
            turnSmooth = turnDegrees;
        }

        private void LateUpdate()
        {
            if (manualStep || Time.deltaTime <= 0f) return;
            if (!player) player = GetComponentInParent<Aetherfall.Player.PlayerController>();
            if (player && player.Controller)
            {
                Vector3 planar = Vector3.ProjectOnPlane(player.Controller.velocity, Vector3.up);
                speedSmooth = Mathf.MoveTowards(speedSmooth, planar.magnitude, Time.deltaTime * 12f);
            }
            Step(Time.deltaTime, false);
        }

        public void Step(float dt, bool advanceRoot = true)
        {
            if (!cached) CacheRig();
            if (!hips || !thighL || !footL || !thighR || !footR) return;
            dt = Mathf.Max(dt, 1e-4f);
            if (!player) player = GetComponentInParent<Aetherfall.Player.PlayerController>();
            if (player && !manualStep && !advanceRoot)
            {
                bool severeImpact = player.LandingStrength > .85f && player.LandingPhase < .45f && !player.IsSwimming && !player.IsInVehicle;
                if (!severeImpact && player.LandingPhase >= 1f) impactConsumed = false;
                if (severeImpact && !impactConsumed)
                {
                    impactConsumed = true;
                    if (!ragdollAttempted)
                    {
                        ragdollAttempted = true;
                        ragdoll = GetComponent<LyraRagdoll>();
                        if (!ragdoll) ragdoll = gameObject.AddComponent<LyraRagdoll>();
                        ragdoll.Configure(hips, chest, head, upperArmL, lowerArmL, handL, upperArmR, lowerArmR, handR, thighL, calfL, footL, thighR, calfR, footR);
                    }
                    if (ragdoll && ragdoll.Ready) ragdoll.Begin(player.Controller ? player.Controller.velocity : Vector3.zero);
                }
                if (ragdoll && ragdoll.Active)
                {
                    if (severeImpact) { stanceL = stanceR = false; return; }
                    recoveryBones = new[] { hips, spine, chest, neck, head, upperArmL, lowerArmL, handL, upperArmR, lowerArmR, handR, thighL, calfL, footL, thighR, calfR, footR };
                    recoveryRotations = new Quaternion[recoveryBones.Length];
                    for (int i = 0; i < recoveryBones.Length; i++)
                        if (recoveryBones[i]) recoveryRotations[i] = recoveryBones[i].localRotation;
                    recoveryHipPosition = hips.localPosition;
                    recoveryFacingUp = chest ? Vector3.Dot(chest.TransformDirection(chestLocalForward), Vector3.up) : 0f;
                    recoveryPoseBlend = 1f;
                    Vector3 fallenPelvis = ragdoll.Pelvis.position;
                    Vector3 fallenHipWorld = hips.position;
                    ragdoll.Stop();
                    if (player.TryRecoverAt(fallenPelvis))
                        recoveryHipPosition = hips.parent.InverseTransformPoint(fallenHipWorld);
                    stanceL = stanceR = false;
                }
            }
            float speed = speedSmooth;
            float turn = turnSmooth;
            float runBlend = Mathf.InverseLerp(walkSpeed, runSpeed, speed);
            crouchBlend = Mathf.MoveTowards(crouchBlend, player && player.IsCrouched ? 1f : 0f, dt * 5f);
            runBlend *= 1f - crouchBlend;
            float stride = Mathf.Lerp(strideWalk, strideRun, runBlend) * Mathf.Lerp(1f, .62f, crouchBlend);
            float cadence = speed > 0.05f ? speed / stride : 0f;
            if (Mathf.Abs(turn) > 12f) cadence = Mathf.Max(cadence, 0.85f);
            idleTime += dt;
            phase = Mathf.Repeat(phase + cadence * dt, 1f);

            if (advanceRoot && Mathf.Abs(turn) > 0.01f)
                transform.Rotate(0f, turn * dt, 0f, Space.World);
            Vector3 fwd = transform.forward * facingSign;
            bodyForward = fwd;
            Vector3 lat = Vector3.Cross(Vector3.up, fwd).normalized;
            if (advanceRoot && speed > 0.001f)
                transform.position += fwd * (speed * dt);
            // Set the root height before solving the feet, not afterwards.
            if (advanceRoot && grounding)
            {
                Vector3 root = transform.position;
                root.y = groundY(root);
                transform.position = root;
            }
            bool idle = speed <= 0.05f && Mathf.Abs(turn) <= 12f;
            if (idle) phase = 0f;
            float stanceFraction = Mathf.Lerp(Mathf.Lerp(0.62f, 0.40f, runBlend), .72f, crouchBlend);
            float activity = Mathf.Clamp01(speed / 0.4f);
            float crouch = Mathf.Lerp(0.012f, 0.06f, activity) + Mathf.Lerp(0f, 0.03f, runBlend) * activity;
            float bob = Mathf.Sin(phase * Mathf.PI * 4f) * Mathf.Lerp(0.012f, 0.03f, runBlend) * activity;
            float sway = Mathf.Sin(phase * Mathf.PI * 2f) * Mathf.Lerp(0.012f, 0.02f, runBlend) * activity;
            Vector3 hipsWorldOffset = new Vector3(0f, bob - crouch, 0f);
            hips.localPosition = restHipsPos + (hips.parent ? hips.parent.InverseTransformVector(hipsWorldOffset) : hipsWorldOffset);
            hips.localRotation = restHips * Quaternion.Euler(
                Mathf.Lerp(-1f, 7f, runBlend) * Mathf.Clamp01(speed),
                Mathf.Sin(phase * Mathf.PI * 2f) * Mathf.Lerp(5f, 9f, runBlend),
                -sway * 120f);
            if (spine) spine.localRotation = restSpine * Quaternion.Euler(
                Mathf.Lerp(2f, 6f, runBlend) * Mathf.Clamp01(speed),
                -Mathf.Sin(phase * Mathf.PI * 2f) * Mathf.Lerp(3f, 5f, runBlend), sway * 60f);
            if (chest) chest.localRotation = restChest * Quaternion.Euler(
                Mathf.Lerp(-1f, -3f, runBlend) * Mathf.Clamp01(speed),
                -Mathf.Sin(phase * Mathf.PI * 2f) * Mathf.Lerp(3f, 6f, runBlend), 0f);
            if (neck) neck.localRotation = restNeck * Quaternion.Euler(0f, Mathf.Sin(phase * Mathf.PI * 2f) * 1.5f, 0f);
            if (head) head.localRotation = restHead * Quaternion.Euler(
                1.2f * Mathf.Sin(idleTime * 1.7f) - Mathf.Lerp(0f, 4f, runBlend) * Mathf.Clamp01(speed),
                -Mathf.Sin(phase * Mathf.PI * 2f) * Mathf.Lerp(1f, 3f, runBlend), 0f);

            if (head && lookTarget)
            {
                Vector3 direction = lookTarget.position - head.position;
                if (direction.sqrMagnitude > 0.01f && direction.sqrMagnitude < 144f)
                {
                    Vector3 local = Quaternion.Inverse(Quaternion.LookRotation(fwd, Vector3.up)) * direction.normalized;
                    float yaw = Mathf.Clamp(Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg, -35f, 35f);
                    float pitch = Mathf.Clamp(-Mathf.Asin(Mathf.Clamp(local.y, -1f, 1f)) * Mathf.Rad2Deg, -20f, 20f);
                    head.rotation = Quaternion.AngleAxis(yaw, Vector3.up) *
                                    Quaternion.AngleAxis(pitch, lat) * head.rotation;
                }
            }

            if (!player) player = GetComponentInParent<Aetherfall.Player.PlayerController>();
            bool airborne = player && player.IsAirborne;
            bool swimming = player && player.IsSwimming;
            bool climbing = player && (player.IsClimbing || player.IsMantling);
            bool rolling = player && player.IsRolling;
            if (!swimming) { swimBlend = Mathf.MoveTowards(swimBlend, 0f, dt * 3f); swimPitch = Mathf.MoveTowards(swimPitch, 0f, dt * 65f); }
            if (!climbing) { climbGripValidL = climbGripValidR = climbFootValidL = climbFootValidR = false; climbCycle = 0f; }
            bool recovering = player && player.LandingPhase < 1f && player.LandingStrength > 0f && !rolling && !climbing && !swimming && !airborne;
            shoreBlend = Mathf.MoveTowards(shoreBlend, swimming ? 1f : 0f, dt * 2.5f);
            bool special = airborne || swimming || climbing || rolling || recovering;
            specialBlend = Mathf.MoveTowards(specialBlend, special ? 1f : 0f, dt * 8f);
            if (special)
            {
                stanceL = stanceR = false;
                AnimateSpecial(dt, fwd, lat, airborne, swimming, climbing, rolling);
                if (recovering) AnimateRecovery(fwd, lat);
                if (rolling)
                {
                    float t = Mathf.Clamp01(player.RollPhase);
                    float tuck = Mathf.Sin(Mathf.PI * t);
                    float rotation = 360f * (t*t*(3f-2f*t));
                    Vector3 axis = (lat + fwd * .22f).normalized;
                    hips.localPosition = restHipsPos + hips.parent.InverseTransformVector(Vector3.down * (.38f * tuck));
                    hips.rotation = Quaternion.AngleAxis(rotation, axis) * (hips.parent.rotation * restHips);
                    if (spine) spine.localRotation = restSpine * Quaternion.Euler(35f * tuck, 0f, 12f * tuck);
                    if (neck) neck.localRotation = restNeck * Quaternion.Euler(18f * tuck, 0f, 0f);
                    if (head) head.localRotation = restHead * Quaternion.Euler(20f * tuck, 0f, 0f);
                }
                BlendRecoveredPose(dt);
                return;
            }
            if (shoreBlend > .001f && !airborne)
            {
                hips.localRotation = Quaternion.Slerp(hips.localRotation, restHips * Quaternion.Euler(25f, 0f, 0f), shoreBlend);
                hips.localPosition += hips.parent.InverseTransformVector(Vector3.down * (.10f * shoreBlend));
                if (spine) spine.localRotation *= Quaternion.Euler(12f * shoreBlend, 0f, 0f);
            }
            if (crouchBlend > .001f)
            {
                hips.localPosition += hips.parent.InverseTransformVector(Vector3.down * (.32f * crouchBlend) - fwd * (.08f * crouchBlend));
                hips.localRotation *= Quaternion.Euler(12f * crouchBlend, 0f, 0f);
                if (spine) spine.localRotation *= Quaternion.Euler(18f * crouchBlend, 0f, 0f);
                if (head) head.localRotation *= Quaternion.Euler(-20f * crouchBlend, 0f, 0f);
            }
            AnimateArms(speed, runBlend, phase, dt);
            if (player && !glove) glove = player.GetComponentInChildren<Aetherfall.Player.KineticGlove>(true);
            bool holding = glove && glove.IsHoldingObject;
            carryBlend = Mathf.MoveTowards(carryBlend, holding ? 1f : 0f, dt * 5f);
            if (holding && upperArmL && lowerArmL && handL)
            {
                float load = glove.CarryLoad;
                Vector3 shoulder = upperArmL.position;
                Vector3 direction = glove.GrabWorldPoint - shoulder;
                float reach = Vector3.Distance(shoulder, lowerArmL.position) + Vector3.Distance(lowerArmL.position, handL.position);
                Vector3 target = shoulder + Vector3.ClampMagnitude(direction, reach * Mathf.Lerp(.88f,.72f,load));
                target = Vector3.Lerp(handL.position, target, carryBlend);
                if (chest) chest.localRotation *= Quaternion.Euler(-5f * load * carryBlend, -8f * carryBlend, 3f * load * carryBlend);
                ReachArm(upperArmL, lowerArmL, handL, target, -lat - Vector3.up * .4f);
            }
            for (int j = 0; j < thumb.Length; j++)
                if (thumb[j]) thumb[j].localRotation = thumbRest[j] * Quaternion.Euler((j == 0 ? 12f : 20f) * carryBlend, (j == 0 ? 18f : 0f) * carryBlend, 0f);
            for (int i = 0; i < gripFingers.Length; i++)
            {
                if (!gripFingers[i]) continue;
                float curl = (i % 3 == 0 ? 24f : i % 3 == 1 ? 36f : 20f) * carryBlend;
                gripFingers[i].localRotation = gripRest[i] * Quaternion.Euler(curl, 0f, 0f);
            }
            for (int i = 0; i < rightDigits.Length; i++)
                if (rightDigits[i]) rightDigits[i].localRotation = rightDigitRest[i];
            if (player && player.PhysicalCarry && player.PhysicalCarry.Held)
            {
                var carry = player.PhysicalCarry;
                float squat = HumanMotionRules.LiftSquat(carry.Phase, carry.Held.mass);
                hips.localPosition += hips.parent.InverseTransformVector(Vector3.down * (.28f * squat));
                if (spine) spine.localRotation *= Quaternion.Euler(22f * squat, 0f, 0f);
                if (chest) chest.localRotation *= Quaternion.Euler(-8f * carry.Load, 0f, 0f);
                var shape = carry.Held.GetComponentInChildren<Collider>();
                if (shape)
                {
                    Vector3 center = shape.bounds.center;
                    float halfWidth = Mathf.Clamp(Vector3.Dot(shape.bounds.extents, new Vector3(Mathf.Abs(lat.x), Mathf.Abs(lat.y), Mathf.Abs(lat.z))), .06f, .40f);
                    float grip = HumanMotionRules.PhysicalGrip(carry.Phase);
                    float curlScale = grip * Mathf.Lerp(1f, .55f, Mathf.InverseLerp(.06f, .40f, halfWidth));
                    for (int i = 0; i < gripFingers.Length; i++)
                        if (gripFingers[i]) gripFingers[i].localRotation = gripRest[i] * Quaternion.Euler((i % 3 == 0 ? 35f : i % 3 == 1 ? 50f : 30f) * curlScale, 0f, 0f);
                    for (int i = 0; i < rightDigits.Length; i++)
                        if (rightDigits[i]) rightDigits[i].localRotation = rightDigitRest[i] * Quaternion.Euler((i < 3 ? 18f : i % 3 == 0 ? 35f : i % 3 == 1 ? 50f : 30f) * curlScale, 0f, 0f);
                    for (int j = 0; j < thumb.Length; j++)
                        if (thumb[j]) thumb[j].localRotation = thumbRest[j] * Quaternion.Euler(18f * curlScale, (j == 0 ? 20f : 0f) * grip, 0f);
                    if (handL) ReachArm(upperArmL, lowerArmL, handL, Vector3.Lerp(handL.position, shape.ClosestPoint(center - lat * (halfWidth + .05f)), grip), -lat);
                    if (handR) ReachArm(upperArmR, lowerArmR, handR, Vector3.Lerp(handR.position, shape.ClosestPoint(center + lat * (halfWidth + .05f)), grip), lat);
                    AlignCarryWrist(handL, lowerArmL, center, grip);
                    AlignCarryWrist(handR, lowerArmR, center, grip);
                }
            }
            AnimateLeg(".Left", thighL, calfL, footL, toeL, legL1, legL2, phase, stride, stanceFraction, runBlend, dt, ref plantL, ref stanceL, fwd, lat, idle);
            AnimateLeg(".Right", thighR, calfR, footR, toeR, legR1, legR2, Mathf.Repeat(phase + 0.5f, 1f), stride, stanceFraction, runBlend, dt, ref plantR, ref stanceR, fwd, lat, idle);
            BlendRecoveredPose(dt);
        }

        private void AnimateSpecial(float dt, Vector3 fwd, Vector3 lat, bool airborne, bool swimming, bool climbing, bool rolling)
        {
            float p = idleTime * 5f;
            float bend = rolling ? 65f : swimming ? 20f : climbing ? 25f : 18f;
            hips.localRotation = restHips * Quaternion.Euler(bend * specialBlend, 0f, 0f);
            if (spine) spine.localRotation = restSpine * Quaternion.Euler((rolling ? 35f : 8f) * specialBlend, 0f, 0f);
            AnimateArms(0f, 0f, phase, dt);
            PoseSpecialLeg(thighL, calfL, footL, restThighL, restCalfL, restFootL, p, swimming, climbing, rolling);
            PoseSpecialLeg(thighR, calfR, footR, restThighR, restCalfR, restFootR, p + Mathf.PI, swimming, climbing, rolling);
            if (climbing)
            {
                float transfer = Mathf.Sin(climbCycle * Mathf.PI * 2f);
                Vector3 offset = lat * (.045f * transfer) + Vector3.down * (.025f * Mathf.Abs(transfer));
                if (player.IsMantling)
                {
                    float m = player.MantleProgress;
                    float lift = Mathf.Sin(Mathf.PI * m);
                    offset += fwd * (.12f * lift) - Vector3.up * (.16f * lift);
                    hips.localRotation = restHips * Quaternion.Euler(45f * lift, 0f, 0f);
                    if (spine) spine.localRotation = restSpine * Quaternion.Euler(25f * lift, 0f, 0f);
                }
                else
                {
                    hips.localRotation = restHips * Quaternion.Euler(12f, 6f * transfer, -5f * transfer);
                    if (spine) spine.localRotation = restSpine * Quaternion.Euler(8f, -4f * transfer, 3f * transfer);
                }
                hips.localPosition = restHipsPos + hips.parent.InverseTransformVector(offset);
                Vector3 contact = player.ClimbContactPoint;
                Vector3 normal = player.ClimbSurfaceNormal;
                Vector3 tangent = Vector3.Cross(Vector3.up, normal).normalized;
                if (normal.sqrMagnitude < .01f) normal = -fwd;
                Vector3 leftFoot = contact - tangent * .15f - Vector3.up * .65f;
                Vector3 rightFoot = contact + tangent * .15f - Vector3.up * .85f;
                UpdateClimbFoot(thighL, calfL, footL, leftFoot, normal, climbCycle >= .5f && climbCycle < .85f, ref climbFootL, ref climbFootValidL, dt);
                UpdateClimbFoot(thighR, calfR, footR, rightFoot, normal, climbCycle < .35f, ref climbFootR, ref climbFootValidR, dt);
                Vector3 leftHand = contact - tangent * .23f + Vector3.up * .32f;
                Vector3 rightHand = contact + tangent * .23f + Vector3.up * .45f;
                climbCycle = Mathf.Repeat(climbCycle + dt * 1.6f, 1f);
                UpdateClimbGrip(upperArmL, lowerArmL, handL, leftHand, normal, -lat, climbCycle < .35f, ref climbGripL, ref climbGripValidL, dt);
                UpdateClimbGrip(upperArmR, lowerArmR, handR, rightHand, normal, lat, climbCycle >= .5f && climbCycle < .85f, ref climbGripR, ref climbGripValidR, dt);

            }
            else if (swimming && upperArmL && upperArmR)
            {
                float drive = player.Controller ? Mathf.Clamp01(Vector3.ProjectOnPlane(player.Controller.velocity, Vector3.up).magnitude / 3f) : 0f;
                swimBlend = Mathf.MoveTowards(swimBlend, player.IsDiving ? 1f : drive, dt * 2f);
                swimCycle = Mathf.Repeat(swimCycle + dt * Mathf.Lerp(.55f, 1.15f, drive), 1f);
                float roll = Mathf.Sin(swimCycle * Mathf.PI * 2f) * 18f * swimBlend;
                float vertical = player.Controller ? player.Controller.velocity.y : 0f;
                float targetPitch = player.IsDiving ? Mathf.Clamp(-vertical * 18f, -32f, 32f) : Mathf.Clamp(-vertical * 8f, -12f, 12f);
                swimPitch = Mathf.MoveTowards(swimPitch, targetPitch, dt * 65f);
                hips.localRotation = restHips * Quaternion.Euler((65f + swimPitch) * swimBlend * shoreBlend, 0f, roll);
                if (spine) spine.localRotation = restSpine * Quaternion.Euler(8f * swimBlend, 0f, -roll * .35f);
                SwimArm(upperArmL, lowerArmL, handL, fwd, -lat, swimCycle, swimBlend);
                SwimArm(upperArmR, lowerArmR, handR, fwd, lat, Mathf.Repeat(swimCycle + .5f, 1f), swimBlend);
                float kick = swimCycle * Mathf.PI * 6f;
                SwimKick(thighL, calfL, footL, restThighL, restCalfL, restFootL, kick, swimBlend);
                SwimKick(thighR, calfR, footR, restThighR, restCalfR, restFootR, kick + Mathf.PI, swimBlend);
                float breathTurn = player.IsDiving ? 0f : Mathf.Pow(Mathf.Max(0f, Mathf.Sin(swimCycle * Mathf.PI * 2f)), 3f) * swimBlend;
                if (head) head.localRotation = restHead * Quaternion.Euler(-20f * swimBlend, 32f * breathTurn, -12f * breathTurn);

            }
        }

        private static void SwimKick(Transform thigh, Transform calf, Transform foot, Quaternion thighRest, Quaternion calfRest, Quaternion footRest, float phase, float blend)
        {
            float wave = Mathf.Sin(phase);
            if (thigh) thigh.localRotation = thighRest * Quaternion.Euler(Mathf.Lerp(18f, 15f * wave, blend), 0f, 0f);
            if (calf) calf.localRotation = calfRest * Quaternion.Euler(Mathf.Lerp(35f, 8f + 22f * Mathf.Max(0f, Mathf.Sin(phase - .65f)), blend), 0f, 0f);
            if (foot) foot.localRotation = footRest * Quaternion.Euler(-18f * blend + 8f * wave * blend, 0f, 0f);
        }

        private static void SwimArm(Transform upper, Transform lower, Transform hand, Vector3 forward, Vector3 side, float phase, float blend)
        {
            if (!upper || !lower || !hand) return;
            float a = phase * Mathf.PI * 2f;
            Vector3 tread = side * (.28f + .10f * Mathf.Sin(a)) + Vector3.down * .18f;
            Vector3 stroke = forward * (.48f * Mathf.Cos(a)) + side * (.18f + .16f * Mathf.Abs(Mathf.Sin(a))) + Vector3.up * (.24f * Mathf.Sin(a));
            ReachArm(upper, lower, hand, upper.position + Vector3.Lerp(tread, stroke, blend), side);
        }

        private void AnimateRecovery(Vector3 fwd, Vector3 lat)
        {
            float t = Mathf.Clamp01(player.LandingPhase);
            float impact = Mathf.Clamp01(player.LandingStrength);
            float compression = HumanMotionRules.LandingCompression(t, impact);
            float depth = HumanMotionRules.FallDepth(t, impact);
            float support = HumanMotionRules.GetUpSupport(t, impact);
            float turnToSide = Mathf.Sin(Mathf.PI * Mathf.Clamp01((t-.35f)/.5f)) * Mathf.Max(0f, recoveryFacingUp);
            float sideBias = Mathf.Clamp(recoveryFacingUp, -1f, 1f);
            float kneel = Mathf.Sin(Mathf.PI * Mathf.Clamp01((t - .35f) / .55f)) * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.55f, .9f, impact));
            float crouchedRecovery = player.IsCrouched ? Mathf.SmoothStep(0f, 1f, t) : 0f;
            hips.localPosition = restHipsPos + hips.parent.InverseTransformVector(Vector3.down * (.18f * compression + .36f * depth + .12f * kneel + .20f * crouchedRecovery) + fwd * (.08f * depth));
            hips.localRotation = restHips * Quaternion.Euler(25f * compression + 35f * depth, 20f * turnToSide, 40f * turnToSide);
            if (spine) spine.localRotation = restSpine * Quaternion.Euler(20f * compression + 25f * depth, -12f * turnToSide, 20f * turnToSide);
            if (thighL && calfL && footL)
            {
                thighL.localRotation = restThighL; calfL.localRotation = restCalfL; footL.localRotation = restFootL;
                Vector3 p = transform.position - lat * .13f + fwd * (.12f * depth + .18f * kneel);
                SolveLeg(thighL, calfL, footL, new Vector3(p.x, groundY(p)+ankleHeight,p.z));
            }
            if (thighR && calfR && footR)
            {
                thighR.localRotation = restThighR; calfR.localRotation = restCalfR; footR.localRotation = restFootR;
                Vector3 p = transform.position + lat * .13f - fwd * (.20f * depth + .20f * kneel);
                SolveLeg(thighR, calfR, footR, new Vector3(p.x, groundY(p)+ankleHeight,p.z));
            }
            support = Mathf.Max(support, kneel * .65f);
            if (support > .01f)
            {
                SupportHand(upperArmL, lowerArmL, handL, transform.position + fwd * (.45f - .22f * Mathf.Max(0f, sideBias)) - lat * .28f, -lat, support);
                SupportHand(upperArmR, lowerArmR, handR, transform.position + fwd * (.45f - .22f * Mathf.Max(0f, sideBias)) + lat * .28f, lat, support);
            }
        }

        private void SupportHand(Transform upper, Transform lower, Transform hand, Vector3 point, Vector3 pole, float blend)
        {
            if (!upper || !lower || !hand || !TrySupport(point, out RaycastHit hit)) return;
            ReachArm(upper, lower, hand, Vector3.Lerp(hand.position, hit.point + hit.normal * .045f, blend), pole);
        }

        private void PoseSpecialLeg(Transform thigh, Transform calf, Transform foot, Quaternion rt, Quaternion rc, Quaternion rf, float p, bool swim, bool climb, bool roll)
        {
            if (!thigh || !calf || !foot) return;
            float angle = roll ? 65f : climb ? 35f + 20f * Mathf.Sin(p) : swim ? 22f * Mathf.Sin(p) : 25f;
            thigh.localRotation = rt * Quaternion.Euler(-angle, 0f, 0f);
            calf.localRotation = rc * Quaternion.Euler(roll ? 95f : climb ? 55f : swim ? 18f : 40f, 0f, 0f);
            foot.localRotation = rf;
        }

        private void BlendRecoveredPose(float dt)
        {
            if (recoveryPoseBlend <= 0f || recoveryBones == null) return;
            recoveryPoseBlend = Mathf.MoveTowards(recoveryPoseBlend, 0f, dt * 2.5f);
            float blend = Mathf.SmoothStep(0f, 1f, recoveryPoseBlend);
            for (int i = 0; i < recoveryBones.Length; i++)
                if (recoveryBones[i]) recoveryBones[i].localRotation = Quaternion.Slerp(recoveryBones[i].localRotation, recoveryRotations[i], blend);
            hips.localPosition = Vector3.Lerp(hips.localPosition, recoveryHipPosition, blend);
        }

        private static void AlignCarryWrist(Transform hand, Transform forearm, Vector3 center, float grip)
        {
            if (!hand || !forearm) return;
            Vector3 axis = hand.position - forearm.position;
            if (axis.sqrMagnitude < .00001f) return;
            axis.Normalize();
            Vector3 toward = Vector3.ProjectOnPlane(center - hand.position, axis);
            Vector3 palm = Vector3.ProjectOnPlane(-hand.up, axis);
            if (toward.sqrMagnitude < .00001f || palm.sqrMagnitude < .00001f) return;
            float twist = Mathf.Clamp(Vector3.SignedAngle(palm, toward, axis), -55f, 55f);
            hand.rotation = Quaternion.AngleAxis(twist * Mathf.Clamp01(grip), axis) * hand.rotation;
        }

        private void UpdateClimbFoot(Transform thigh, Transform calf, Transform foot, Vector3 desired, Vector3 normal, bool swing, ref Vector3 anchor, ref bool valid, float dt)
        {
            if (!thigh || !calf || !foot) return;
            float reach = Vector3.Distance(thigh.position, calf.position) + Vector3.Distance(calf.position, foot.position);
            if (valid && Vector3.Distance(thigh.position, anchor) > reach * .98f) valid = false;
            if ((!valid || swing) && TryWallContact(desired, normal, out Vector3 next))
            {
                next += normal * .055f;
                if (Vector3.Distance(thigh.position, next) < reach * .98f)
                {
                    anchor = valid ? Vector3.MoveTowards(anchor, next, dt * 2f) : next;
                    valid = true;
                }
            }
            if (valid) SolveLeg(thigh, calf, foot, anchor);
        }

        private void UpdateClimbGrip(Transform upper, Transform lower, Transform hand, Vector3 desired, Vector3 normal, Vector3 pole, bool swing, ref Vector3 grip, ref bool valid, float dt)
        {
            if (!upper || !lower || !hand) return;
            float reach = Vector3.Distance(upper.position, lower.position) + Vector3.Distance(lower.position, hand.position);
            if (valid && Vector3.Distance(upper.position, grip) > reach * .98f) valid = false;
            if ((!valid || swing) && TryWallContact(desired, normal, out Vector3 next))
            {
                if (Vector3.Distance(upper.position, next) < reach * .98f)
                {
                    grip = valid ? Vector3.MoveTowards(grip, next, dt * 2.4f) : next;
                    valid = true;
                }
            }
            if (valid) ReachArm(upper, lower, hand, grip, pole);
        }

        private bool TryWallContact(Vector3 point, Vector3 normal, out Vector3 grip)
        {
            grip = point;
            int count = Physics.RaycastNonAlloc(point + normal * .35f, -normal, supportHits, .75f, groundMask, QueryTriggerInteraction.Ignore);
            float best = float.PositiveInfinity;
            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = supportHits[i];
                if (!hit.collider || hit.collider.transform.IsChildOf(transform) ||
                    (player && hit.collider.transform.IsChildOf(player.transform)) ||
                    Vector3.Dot(hit.normal, normal) < .5f || hit.distance >= best) continue;
                best = hit.distance;
                grip = hit.point + hit.normal * .035f;
            }
            return !float.IsPositiveInfinity(best);
        }

        private static void ReachArm(Transform upper, Transform lower, Transform hand, Vector3 target, Vector3 pole)
        {
            if (!upper || !lower || !hand) return;
            Vector3 origin = upper.position;
            float a = Vector3.Distance(origin, lower.position), b = Vector3.Distance(lower.position, hand.position);
            Vector3 delta = target - origin;
            if (a < .01f || b < .01f || delta.sqrMagnitude < .000001f) return;
            Vector3 dir = delta.normalized;
            float d = Mathf.Clamp(delta.magnitude, Mathf.Abs(a-b)+.003f, a+b-.008f);
            float x = (a*a-b*b+d*d)/(2f*d);
            Vector3 bend = Vector3.ProjectOnPlane(pole, dir).normalized;
            if (bend.sqrMagnitude < .01f) bend = Vector3.ProjectOnPlane(lower.position - origin, dir).normalized;
            if (bend.sqrMagnitude < .01f) bend = Vector3.ProjectOnPlane(Vector3.down, dir).normalized;
            if (bend.sqrMagnitude < .01f) bend = Vector3.ProjectOnPlane(upper.right, dir).normalized;
            if (bend.sqrMagnitude < .01f) bend = Vector3.ProjectOnPlane(upper.forward, dir).normalized;
            if (bend.sqrMagnitude < .01f) return;
            Vector3 elbow = origin + dir*x + bend*Mathf.Sqrt(Mathf.Max(0f,a*a-x*x));
            upper.rotation = Quaternion.FromToRotation(lower.position-origin, elbow-origin)*upper.rotation;
            lower.rotation = Quaternion.FromToRotation(hand.position-lower.position, origin+dir*d-lower.position)*lower.rotation;
        }

        private void AnimateArms(float speed, float runBlend, float p, float dt)
        {
            float moving = Mathf.Clamp01(speed / walkSpeed);
            float swing = Mathf.Sin(p * Mathf.PI * 2f) * Mathf.Lerp(16f, 34f, runBlend) * moving;
            float idleSway = Mathf.Sin(idleTime * 1.3f) * 1.5f * (1f - moving);
            float wave = Mathf.Sin(idleTime * 2.1f) * 2.5f * (1f - moving);
            if (upperArmL)
                upperArmL.localRotation = restUpperArmL * Quaternion.Euler(-swing + idleSway, 0f, 38f + wave);
            if (upperArmR)
                upperArmR.localRotation = restUpperArmR * Quaternion.Euler(swing + idleSway, 0f, -38f - wave);
            float elbow = Mathf.Lerp(8f, 32f, runBlend) + Mathf.Abs(swing) * 0.6f;
            if (lowerArmL)
                lowerArmL.localRotation = restLowerArmL * Quaternion.Euler(-elbow, 0f, 0f);
            if (lowerArmR)
                lowerArmR.localRotation = restLowerArmR * Quaternion.Euler(-elbow, 0f, 0f);
            if (handL) handL.localRotation = restHandL * Quaternion.Euler(0f, 0f, Mathf.Sin(p * Mathf.PI * 4f) * 3f);
            if (handR) handR.localRotation = restHandR * Quaternion.Euler(0f, 0f, -Mathf.Sin(p * Mathf.PI * 4f) * 3f);
        }

        private void AnimateLeg(string side, Transform thigh, Transform calf, Transform foot, Transform toe,
            float l1, float l2, float legPhase, float stride, float stanceFraction, float runBlend, float dt,
            ref Vector3 plant, ref bool wasStance, Vector3 fwd, Vector3 lat, bool idle)
        {
            if (!thigh || !calf || !foot || l1 <= 1e-4f || l2 <= 1e-4f) return;
            // Determine sides from the rig, never from a previously twisted foot.
            float lateral = side == ".Left" ? lateralL : lateralR;
            bool stance = idle || legPhase < stanceFraction;
            float lift = 0f;
            float roll = 0f;
            float toeBend = 0f;
            Vector3 target;
            if (idle)
            {
                // Both feet return underneath the hips on stopping, rather than
                // retaining a lifted swing pose at a frozen cycle phase.
                Vector3 rest = transform.position + lat * lateral;
                Vector3 settled = Vector3.MoveTowards(foot.position, rest + Vector3.up * ankleHeight, dt * 1.4f);
                plant = new Vector3(settled.x, transform.position.y, settled.z);
                target = new Vector3(plant.x, groundY(plant) + ankleHeight, plant.z);
            }
            else if (stance)
            {
                if (!wasStance)
                {
                    float u0 = legPhase / stanceFraction;
                    float reach = Mathf.Min(stride * 0.32f, Mathf.Lerp(0.20f, 0.30f, runBlend));
                    Vector3 local = new Vector3(lateral, 0f, Mathf.Lerp(reach, -stride * 0.5f, u0));
                    plant = transform.position + fwd * local.z + lat * local.x;
                }
                float u = legPhase / stanceFraction;
                roll = u < 0.18f ? Mathf.Lerp(-16f, 0f, u / 0.18f) : (u > 0.72f ? Mathf.Lerp(0f, 22f, (u - 0.72f) / 0.28f) : 0f);
                toeBend = u > 0.78f ? Mathf.Lerp(0f, 28f, (u - 0.78f) / 0.22f) : 0f;
                target = new Vector3(plant.x, groundY(plant) + ankleHeight, plant.z);
            }
            else
            {
                float u = (legPhase - stanceFraction) / (1f - stanceFraction);
                float reach = Mathf.Min(stride * 0.32f, Mathf.Lerp(0.20f, 0.30f, runBlend));
                float zStart = reach - stride * stanceFraction;
                float z = Mathf.Lerp(zStart, reach, u * u * (3f - 2f * u));
                lift = Mathf.Sin(u * Mathf.PI) * Mathf.Lerp(0.075f, 0.17f, runBlend);
                roll = Mathf.Lerp(18f, -12f, u);
                Vector3 local = new Vector3(lateral, 0f, z);
                Vector3 guess = transform.position + fwd * local.z + lat * local.x;
                target = new Vector3(guess.x, groundY(guess) + ankleHeight + lift, guess.z);
            }
            wasStance = stance;
            // Solve from authored rest rotations every frame, not yesterday's
            // IK twist. This keeps the skin's bind matrices and knee pole stable.
            bool left = side == ".Left";
            thigh.localRotation = left ? restThighL : restThighR;
            calf.localRotation = left ? restCalfL : restCalfR;
            foot.localRotation = left ? restFootL : restFootR;
            SolveLeg(thigh, calf, foot, target);
            if (foot)
            {
                Quaternion corr = left ? restFootCorrectionL : restFootCorrectionR;
                Vector3 normal = GroundNormal(foot.position);
                Vector3 forwardOnGround = Vector3.ProjectOnPlane(bodyForward, normal).normalized;
                if (forwardOnGround.sqrMagnitude < 1e-5f) forwardOnGround = bodyForward;
                // Pitch is expressed in the anatomical facing frame, before
                // converting to the FBX bone-local basis.
                foot.rotation = Quaternion.LookRotation(forwardOnGround, normal) *
                                Quaternion.Euler(roll, 0f, 0f) * corr;
            }
            if (toe) toe.localRotation = (left ? restToeL : restToeR) * Quaternion.Euler(toeBend, 0f, 0f);
        }

        private void SolveLeg(Transform thigh, Transform calf, Transform foot, Vector3 target)
        {
            Vector3 hip = thigh.position;
            float l1 = Vector3.Distance(hip, calf.position);
            float l2 = Vector3.Distance(calf.position, foot.position);
            if (l1 < .005f || l2 < .005f) return;
            Vector3 toTarget = target - hip;
            float maxReach = l1 + l2 - .004f;
            float minReach = Mathf.Abs(l1 - l2) + .002f;
            Vector3 dir = toTarget.sqrMagnitude > 1e-8f ? toTarget.normalized : -transform.up;
            float d = Mathf.Clamp(toTarget.magnitude, minReach, maxReach);
            target = hip + dir * d;
            float a = (l1 * l1 - l2 * l2 + d * d) / (2f * d);
            float h = Mathf.Sqrt(Mathf.Max(0f, l1 * l1 - a * a));
            Vector3 pole = Vector3.ProjectOnPlane(bodyForward, dir).normalized;
            if (pole.sqrMagnitude < .01f) pole = Vector3.ProjectOnPlane(calf.position - hip, dir).normalized;
            if (pole.sqrMagnitude < .01f) pole = Vector3.ProjectOnPlane(transform.right, dir).normalized;
            if (pole.sqrMagnitude < .01f) pole = Vector3.ProjectOnPlane(transform.up, dir).normalized;
            Vector3 knee = hip + dir * a + pole * h;
            Vector3 cur1 = (calf.position - thigh.position).normalized;
            Vector3 tgt1 = (knee - thigh.position).normalized;
            thigh.rotation = Quaternion.FromToRotation(cur1, tgt1) * thigh.rotation;
            Vector3 cur2 = (foot.position - calf.position).normalized;
            Vector3 tgt2 = (target - calf.position).normalized;
            calf.rotation = Quaternion.FromToRotation(cur2, tgt2) * calf.rotation;
        }

        private readonly RaycastHit[] supportHits = new RaycastHit[16];

        private bool TrySupport(Vector3 p, out RaycastHit support)
        {
            int count = Physics.RaycastNonAlloc(new Vector3(p.x, p.y + 1f, p.z), Vector3.down, supportHits, 5f, groundMask, QueryTriggerInteraction.Ignore);
            support = default;
            float best = float.PositiveInfinity;
            for (int i = 0; i < count; i++)
            {
                var hit = supportHits[i];
                if (!hit.collider || hit.collider.transform.IsChildOf(transform) || (player && hit.collider.transform.IsChildOf(player.transform)) || hit.normal.y < 0.55f || hit.distance >= best) continue;
                best = hit.distance; support = hit;
            }
            return support.collider;
        }

        private float groundY(Vector3 p)
        {
            if (!grounding) return transform.position.y;
            if (TrySupport(p, out RaycastHit hit))
                return hit.point.y;
            return transform.position.y;
        }

        private Vector3 GroundNormal(Vector3 p)
        {
            if (grounding && TrySupport(p, out RaycastHit hit))
                return hit.normal;
            return Vector3.up;
        }

        private Transform Find(string n)
        {
            foreach (var t in GetComponentsInChildren<Transform>(true))
                if (t.name == n || t.name.EndsWith("." + n)) return t;
            return null;
        }

        private static Quaternion Rest(Transform t) => t ? t.localRotation : Quaternion.identity;

    }
}
