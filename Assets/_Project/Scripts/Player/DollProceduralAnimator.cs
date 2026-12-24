using BedroomDoll.Interactions;
using UnityEngine;

namespace BedroomDoll.Player
{
    /// <summary>
    /// Zero-GC procedural character animation for the 2-bone articulated handmade cloth doll (CHAR_PlayerDoll).
    /// Uses critically/softly damped second-order springs (zero snappy linear lerps) to drive:
    /// - Analytic Law-of-Cosines 2-bone crouch & crouch-walk with strictly grounded shoe soles (Y >= 0.0, 0% floor clipping)
    /// - Step-by-step 4-phase gait cycle (Lift -> Reach -> Contact/Plant -> Push-off) with weight shift & counter-twist
    /// - Natural bent-elbow arm swing, smooth start/stop velocity ramping, and gentle idle breathing
    /// - Expressive jump anticipation/stretch, airborne knee trail/tuck, and ~0.26s soft landing crouch-cushion recovery
    /// - Thread-swing pose reaching toward the active anchor with acceleration-reactive trailing legs
    /// - Spring-lagged secondary follow-through (0.08-0.14s delay) on Head, BeaniePomPom, and ScarfTail_01 -> ScarfTail_02
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class DollProceduralAnimator : MonoBehaviour
    {
        // Exact 2-bone leg constants authored in Tools/Blender/build_player_doll.py
        public const float DefaultStandingHipHeight = 0.440f; // H0
        public const float DefaultUpperLegLength = 0.220f;    // L1
        public const float DefaultLowerLegLength = 0.220f;    // L2

        // Conservative bootie sole/hull sample points in LowerLeg local space (pivot at knee, flat sole at Y = -0.220).
        private static readonly Vector3[] BootieHullPoints =
        {
            new Vector3(-0.044f, -0.220f,  0.105f), // Flat sole front-left
            new Vector3( 0.044f, -0.220f,  0.105f), // Flat sole front-right
            new Vector3(-0.044f, -0.220f, -0.022f), // Flat sole rear-left
            new Vector3( 0.044f, -0.220f, -0.022f), // Flat sole rear-right
            new Vector3( 0.000f, -0.217f,  0.142f), // Toe-cap tip underside
            new Vector3( 0.000f, -0.198f, -0.058f), // Heel rear curve
            new Vector3(-0.077f, -0.168f,  0.042f), // Bootie outer-left edge
            new Vector3( 0.077f, -0.168f,  0.042f)  // Bootie outer-right edge
        };

        private struct DampedSpring
        {
            public float Value;
            public float Velocity;

            public void Reset(float value)
            {
                Value = value;
                Velocity = 0f;
            }

            public float Step(float target, float frequency, float dampingRatio, float dt)
            {
                float clampedDt = dt > 0.05f ? 0.05f : dt;
                float f = 1f + 2f * clampedDt * dampingRatio * frequency;
                float oo = frequency * frequency;
                float hoo = clampedDt * oo;
                float hhoo = clampedDt * hoo;
                float detInv = 1f / (f + hhoo);
                float nextVal = (f * Value + clampedDt * Velocity + hhoo * target) * detInv;
                float nextVel = (Velocity + hoo * (target - Value)) * detInv;
                Value = nextVal;
                Velocity = nextVel;
                return Value;
            }
        }

        [Header("Gameplay References")]
        [SerializeField] private DollMotor motor;
        [SerializeField] private DollSwingController swingController;
        [SerializeField] private PlayerInteractor playerInteractor;

        [Header("2-Bone Articulated Doll Pivots")]
        [SerializeField] private Transform visualRoot;
        [SerializeField] private Transform hips;
        [SerializeField] private Transform torso;
        [SerializeField] private Transform head;
        [SerializeField] private Transform beaniePomPom;
        [SerializeField] private Transform upperArmL;
        [SerializeField] private Transform lowerArmL;
        [SerializeField] private Transform upperArmR;
        [SerializeField] private Transform lowerArmR;
        [SerializeField] private Transform upperLegL;
        [SerializeField] private Transform lowerLegL;
        [SerializeField] private Transform upperLegR;
        [SerializeField] private Transform lowerLegR;
        [SerializeField] private Transform scarfTail01;
        [SerializeField] private Transform scarfTail02;

        [Header("2-Bone Leg Geometry (From CHAR_PlayerDoll.fbx)")]
        [Min(0.1f)] [SerializeField] private float standingHipHeight = DefaultStandingHipHeight;
        [Min(0.05f)] [SerializeField] private float upperLegLength = DefaultUpperLegLength;
        [Min(0.05f)] [SerializeField] private float lowerLegLength = DefaultLowerLegLength;
        [Range(40f, 94f)] [SerializeField] private float maxKneeBendDeg = 92f;

        [Header("Step-by-Step 4-Phase Gait")]
        [Min(0.1f)] [SerializeField] private float walkCycleRate = 1.48f;
        [Min(0.1f)] [SerializeField] private float sprintCycleRate = 1.24f;
        [Min(0.1f)] [SerializeField] private float crouchCycleRate = 2.05f;
        [Range(0.04f, 0.24f)] [SerializeField] private float walkStrideHalfLength = 0.145f;
        [Range(0.06f, 0.28f)] [SerializeField] private float sprintStrideHalfLength = 0.195f;
        [Range(0.03f, 0.16f)] [SerializeField] private float crouchStrideHalfLength = 0.095f;
        [Range(0.02f, 0.18f)] [SerializeField] private float walkStepLiftHeight = 0.092f;
        [Range(0.04f, 0.22f)] [SerializeField] private float sprintStepLiftHeight = 0.132f;
        [Range(0.02f, 0.12f)] [SerializeField] private float crouchStepLiftHeight = 0.055f;
        [Range(0f, 0.08f)] [SerializeField] private float weightShiftSwayX = 0.028f;
        [Range(0f, 18f)] [SerializeField] private float hipTwistDeg = 8.5f;
        [Range(0f, 18f)] [SerializeField] private float sprintForwardLeanDeg = 13f;
        [Range(0f, 22f)] [SerializeField] private float turnBankMaxDeg = 12f;

        [Header("Grounded 2-Bone Crouch & Idle")]
        [Range(45f, 92f)] [SerializeField] private float fullCrouchKneeDeg = 86f;
        [Range(35f, 82f)] [SerializeField] private float crouchWalkBaseKneeDeg = 72f;
        [Range(0f, 45f)] [SerializeField] private float crouchTorsoPitchDeg = 32f;
        [Range(0f, 16f)] [SerializeField] private float crouchKneeSplayDeg = 7.5f;
        [Range(0f, 0.04f)] [SerializeField] private float idleBreathAmp = 0.010f;
        [Min(0.2f)] [SerializeField] private float idleBreathSpeed = 1.95f;

        [Header("Jump, Landing Cushion & Squash-Stretch")]
        [Range(0f, 0.28f)] [SerializeField] private float jumpStretchImpulse = 0.16f;
        [Range(0f, 0.25f)] [SerializeField] private float minLandSquashImpulse = 0.08f;
        [Range(0f, 0.30f)] [SerializeField] private float maxLandSquashImpulse = 0.17f;
        [Range(0f, 0.18f)] [SerializeField] private float minLandKneeDrop = 0.055f;
        [Range(0f, 0.20f)] [SerializeField] private float maxLandKneeDrop = 0.135f;

        [Header("Head Look & Secondary Motion")]
        [Range(0f, 55f)] [SerializeField] private float maxHeadLookYawDeg = 40f;
        [Range(0f, 30f)] [SerializeField] private float maxHeadLookPitchDeg = 18f;

        // Cached rest pose (local space, 0 allocations)
        private Vector3 m_RestVisualScale = Vector3.one;
        private Vector3 m_RestHipsPos;
        private Vector3 m_RestTorsoPos;
        private Vector3 m_RestUpperLegLPos;
        private Vector3 m_RestLowerLegLPos;
        private Vector3 m_RestUpperLegRPos;
        private Vector3 m_RestLowerLegRPos;
        private Quaternion m_RestHipsRot = Quaternion.identity;
        private Quaternion m_RestTorsoRot = Quaternion.identity;
        private Quaternion m_RestHeadRot = Quaternion.identity;
        private Quaternion m_RestPomRot = Quaternion.identity;
        private Quaternion m_RestUpperArmLRot = Quaternion.identity;
        private Quaternion m_RestLowerArmLRot = Quaternion.identity;
        private Quaternion m_RestUpperArmRRot = Quaternion.identity;
        private Quaternion m_RestLowerArmRRot = Quaternion.identity;
        private Quaternion m_RestUpperLegLRot = Quaternion.identity;
        private Quaternion m_RestLowerLegLRot = Quaternion.identity;
        private Quaternion m_RestUpperLegRRot = Quaternion.identity;
        private Quaternion m_RestLowerLegRRot = Quaternion.identity;
        private Quaternion m_RestScarf01Rot = Quaternion.identity;
        private Quaternion m_RestScarf02Rot = Quaternion.identity;
        private bool m_RestPoseCached;

        // Continuous phases
        private float m_StridePhase;
        private float m_IdleTime;
        private float m_ScarfPhase;
        private float m_PrevYawDeg;
        private Vector3 m_PrevLocalSwingVel;

        // Critically/softly damped second-order springs (zero snapping, 0 GC)
        private DampedSpring m_MoveBlendSpring;      // ~0.16s ramp on walk start/stop
        private DampedSpring m_SprintBlendSpring;    // ~0.22s ramp into sprint
        private DampedSpring m_CrouchSpring;         // ~0.24s plush settle into/out of crouch
        private DampedSpring m_AirBlendSpring;       // ~0.14s smooth transition to airborne
        private DampedSpring m_SwingBlendSpring;     // ~0.14s smooth transition to thread swing
        private DampedSpring m_TurnBankSpring;       // ~0.18s smooth lean into turns
        private DampedSpring m_SquashSpring;         // Volume-preserving squash & stretch
        private DampedSpring m_LandCushionSpring;    // ~0.26s soft knee-bend landing recovery
        private DampedSpring m_TakeoffSpring;        // Brief takeoff launch anticipation/release

        // Secondary lagged follow-through springs (0.08-0.14s delay)
        private DampedSpring m_HeadYawSpring;
        private DampedSpring m_HeadPitchSpring;
        private DampedSpring m_HeadRollSpring;
        private DampedSpring m_PomPitchSpring;
        private DampedSpring m_PomRollSpring;
        private DampedSpring m_Scarf01PitchSpring;
        private DampedSpring m_Scarf01RollSpring;
        private DampedSpring m_Scarf02PitchSpring;
        private DampedSpring m_Scarf02RollSpring;
        private DampedSpring m_SwingPitchSpring;
        private DampedSpring m_SwingArmPitchSpring;
        private DampedSpring m_SwingArmYawSpring;

        // Smoothed joint angles for buttery transitions between grounded IK and airborne/swing
        private DampedSpring m_UpperLegLXSpring;
        private DampedSpring m_LowerLegLXSpring;
        private DampedSpring m_UpperLegRXSpring;
        private DampedSpring m_LowerLegRXSpring;
        private DampedSpring m_LegSplaySpring;

        private float m_PrevHipY;

        private void Awake()
        {
            ResolveMissingReferences();
            CacheRestPose();
            ResetRuntimeSprings();
            m_PrevYawDeg = transform.eulerAngles.y;
        }

        private void OnEnable()
        {
            ResolveMissingReferences();
            if (!m_RestPoseCached)
            {
                CacheRestPose();
                ResetRuntimeSprings();
            }

            if (motor != null)
            {
                motor.Jumped += HandleJumped;
                motor.Landed += HandleLanded;
            }

            m_PrevYawDeg = transform.eulerAngles.y;
        }

        private void OnDisable()
        {
            if (motor != null)
            {
                motor.Jumped -= HandleJumped;
                motor.Landed -= HandleLanded;
            }
        }

        private void LateUpdate()
        {
            if (motor == null || hips == null || torso == null)
            {
                return;
            }

            float dt = Time.deltaTime;
            if (dt <= 0f)
            {
                return;
            }

            // 1. Sample locomotion state (0 GC).
            bool isGrounded = motor.IsGrounded;
            bool isSwinging = swingController != null && swingController.IsSwinging;
            bool isSprinting = motor.IsSprinting;
            float rawCrouch = motor.CrouchBlend;
            float planarSpeed = motor.PlanarSpeed;
            float verticalVel = motor.VerticalVelocity;
            float walkSpeed = Mathf.Max(0.5f, motor.WalkSpeed);
            float sprintSpeed = Mathf.Max(walkSpeed, motor.SprintSpeed);

            float rawMoveRatio = isGrounded ? Mathf.Clamp01(planarSpeed / walkSpeed) : 0f;
            float rawSprintRatio = isGrounded && isSprinting
                ? Mathf.Clamp01((planarSpeed - walkSpeed * 0.72f) / Mathf.Max(0.5f, sprintSpeed - walkSpeed * 0.72f))
                : 0f;

            // Step critically/softly damped locomotion springs (smooth ~0.16-0.26s transitions).
            float moveBlend = Mathf.Clamp01(m_MoveBlendSpring.Step(rawMoveRatio, 13.5f, 1.0f, dt));
            float sprintBlend = Mathf.Clamp01(m_SprintBlendSpring.Step(rawSprintRatio, 10.0f, 1.0f, dt));
            // Crouch settles smoothly over ~0.24s with subtle soft cushion (dampingRatio 0.88).
            float crouch = Mathf.Clamp01(m_CrouchSpring.Step(rawCrouch, 11.2f, 0.88f, dt));
            float airBlend = Mathf.Clamp01(m_AirBlendSpring.Step((!isGrounded && !isSwinging) ? 1f : 0f, 15.0f, 0.96f, dt));
            float swingBlend = Mathf.Clamp01(m_SwingBlendSpring.Step(isSwinging ? 1f : 0f, 14.0f, 0.95f, dt));

            // Turn banking from yaw velocity.
            float currentYaw = transform.eulerAngles.y;
            float yawRate = Mathf.DeltaAngle(m_PrevYawDeg, currentYaw) / dt;
            m_PrevYawDeg = currentYaw;
            float targetBank = Mathf.Clamp(-yawRate * 0.038f, -turnBankMaxDeg, turnBankMaxDeg)
                * Mathf.Clamp01(moveBlend + swingBlend);
            float turnBank = m_TurnBankSpring.Step(targetBank, 11.0f, 0.92f, dt);

            // Landing crouch-cushion & takeoff recovery springs (~0.26s natural settle).
            float landCushion = Mathf.Max(0f, m_LandCushionSpring.Step(0f, 11.5f, 0.80f, dt));
            float takeoffPulse = m_TakeoffSpring.Step(0f, 16.0f, 0.78f, dt);

            // Advance gait, breathing, and scarf phases with smooth cadence scaling.
            m_IdleTime += dt;
            if (moveBlend > 0.015f)
            {
                float standingRate = Mathf.Lerp(walkCycleRate, sprintCycleRate, sprintBlend);
                float rate = Mathf.Lerp(standingRate, crouchCycleRate, crouch);
                float effectiveSpeed = Mathf.Max(planarSpeed, moveBlend * 0.85f);
                m_StridePhase += dt * effectiveSpeed * rate;
                if (m_StridePhase > Mathf.PI * 200f)
                {
                    m_StridePhase -= Mathf.PI * 200f;
                }
            }
            else
            {
                // Glide stride phase softly to neutral double-stance on stop.
                float nearestNeutral = Mathf.Round(m_StridePhase / Mathf.PI) * Mathf.PI;
                m_StridePhase = Mathf.Lerp(m_StridePhase, nearestNeutral, 1f - Mathf.Exp(-7f * dt));
            }

            float windSpeed = 1.8f + planarSpeed * 1.1f + (isSwinging ? 4.8f : 0f);
            m_ScarfPhase += dt * windSpeed;
            if (m_ScarfPhase > Mathf.PI * 200f)
            {
                m_ScarfPhase -= Mathf.PI * 200f;
            }

            // 2. Volume-preserving squash & stretch spring on visualRoot (feet anchored at Y = 0).
            UpdateSquashSpring(dt);

            // 3. Evaluate grounded vs airborne vs swing full-body pose.
            float groundedFactor = Mathf.Clamp01(1f - airBlend) * Mathf.Clamp01(1f - swingBlend);
            float groundMove = moveBlend * groundedFactor;
            float idleWeight = Mathf.Clamp01(groundedFactor * (1f - moveBlend));
            float breath = Mathf.Sin(m_IdleTime * idleBreathSpeed);

            EvaluateGroundedLocomotionAndCrouch(
                crouch,
                groundMove,
                sprintBlend,
                landCushion,
                idleWeight,
                turnBank,
                out Vector3 groundedHipOffset,
                out Vector3 groundedHipEuler,
                out float gUpperLX,
                out float gLowerLX,
                out float gUpperRX,
                out float gLowerRX,
                out float gLegSplay,
                out float strideSin,
                out float strideCos);

            // 4. Airborne & Thread-Swing hip + 2-bone leg targets.
            float airRise = Mathf.Clamp(verticalVel * 2.2f, -24f, 24f);
            // Rising: subtle knee trail back; apex/falling: playful knee tuck preparing to land.
            float fallTuck = Mathf.Clamp01((-verticalVel + 2.5f) / 11f);
            float airUpperLX = Mathf.Lerp(-8f, -34f, fallTuck) - Mathf.Max(0f, airRise) * 0.25f;
            float airLowerLX = Mathf.Lerp(36f, 68f, fallTuck);
            float airUpperRX = Mathf.Lerp(14f, -18f, fallTuck) - Mathf.Max(0f, airRise) * 0.15f;
            float airLowerRX = Mathf.Lerp(26f, 54f, fallTuck);

            Vector3 localSwingVel = Vector3.zero;
            Vector3 localSwingAccel = Vector3.zero;
            if (swingBlend > 0.01f && swingController != null)
            {
                localSwingVel = transform.InverseTransformDirection(swingController.SwingVelocity);
                localSwingAccel = (localSwingVel - m_PrevLocalSwingVel) / Mathf.Max(0.004f, dt);
                m_PrevLocalSwingVel = localSwingVel;
            }
            else
            {
                m_PrevLocalSwingVel = Vector3.zero;
            }

            float targetSwingPitch = Mathf.Clamp(localSwingVel.z * 2.0f - localSwingAccel.z * 0.28f, -24f, 28f);
            float swingPitch = m_SwingPitchSpring.Step(targetSwingPitch * swingBlend, 10.5f, 0.82f, dt);

            float swingTrail = Mathf.Clamp(localSwingVel.z * 2.4f, -20f, 32f);
            float swingUpperLX = 18f + swingTrail * 0.65f + Mathf.Sin(m_IdleTime * 3.8f) * 6f;
            float swingLowerLX = 46f + Mathf.Max(0f, swingTrail) * 0.75f;
            float swingUpperRX = 4f + swingTrail * 0.45f - Mathf.Sin(m_IdleTime * 3.8f) * 5f;
            float swingLowerRX = 34f + Mathf.Max(0f, swingTrail) * 0.55f;

            // Blend grounded 2-bone IK angles with airborne & swing targets smoothly via springs.
            float targetUpperLX = Mathf.Lerp(gUpperLX, airUpperLX, airBlend);
            float targetLowerLX = Mathf.Lerp(gLowerLX, airLowerLX, airBlend);
            float targetUpperRX = Mathf.Lerp(gUpperRX, airUpperRX, airBlend);
            float targetLowerRX = Mathf.Lerp(gLowerRX, airLowerRX, airBlend);
            float targetSplay = Mathf.Lerp(gLegSplay, 5.5f, airBlend);

            targetUpperLX = Mathf.Lerp(targetUpperLX, swingUpperLX, swingBlend);
            targetLowerLX = Mathf.Lerp(targetLowerLX, swingLowerLX, swingBlend);
            targetUpperRX = Mathf.Lerp(targetUpperRX, swingUpperRX, swingBlend);
            targetLowerRX = Mathf.Lerp(targetLowerRX, swingLowerRX, swingBlend);
            targetSplay = Mathf.Lerp(targetSplay, 4f, swingBlend);

            // When grounded, apply exact IK immediately for zero-lag floor contact; soften transitions via high-freq spring when airborne/swinging.
            float upperLX;
            float lowerLX;
            float upperRX;
            float lowerRX;
            float legSplay;
            if (groundedFactor > 0.96f)
            {
                upperLX = targetUpperLX;
                lowerLX = targetLowerLX;
                upperRX = targetUpperRX;
                lowerRX = targetLowerRX;
                legSplay = targetSplay;
                m_UpperLegLXSpring.Reset(upperLX);
                m_LowerLegLXSpring.Reset(lowerLX);
                m_UpperLegRXSpring.Reset(upperRX);
                m_LowerLegRXSpring.Reset(lowerRX);
                m_LegSplaySpring.Reset(legSplay);
            }
            else
            {
                upperLX = m_UpperLegLXSpring.Step(targetUpperLX, 22f, 0.92f, dt);
                lowerLX = m_LowerLegLXSpring.Step(targetLowerLX, 22f, 0.92f, dt);
                upperRX = m_UpperLegRXSpring.Step(targetUpperRX, 22f, 0.92f, dt);
                lowerRX = m_LowerLegRXSpring.Step(targetLowerRX, 22f, 0.92f, dt);
                legSplay = m_LegSplaySpring.Step(targetSplay, 18f, 0.95f, dt);
            }

            // Apply Hips & 2-Bone Legs
            Vector3 finalHipPos = m_RestHipsPos + groundedHipOffset * groundedFactor + new Vector3(0f, takeoffPulse * 0.035f, 0f);
            Quaternion finalHipRot = m_RestHipsRot * Quaternion.Euler(
                groundedHipEuler.x * groundedFactor + swingPitch,
                groundedHipEuler.y * groundedFactor,
                groundedHipEuler.z * groundedFactor + turnBank * 0.30f * (1f - groundedFactor));

            Quaternion qUpperL = m_RestUpperLegLRot * Quaternion.Euler(upperLX, 0f, -legSplay);
            Quaternion qLowerL = m_RestLowerLegLRot * Quaternion.Euler(Mathf.Clamp(lowerLX, 0f, maxKneeBendDeg), 0f, 0f);
            Quaternion qUpperR = m_RestUpperLegRRot * Quaternion.Euler(upperRX, 0f, legSplay);
            Quaternion qLowerR = m_RestLowerLegRRot * Quaternion.Euler(Mathf.Clamp(lowerRX, 0f, maxKneeBendDeg), 0f, 0f);

            // Ironclad grounded sole safety clamp (0% floor penetration guarantee across idle, walk, crouch, crouch-walk, landing).
            if (groundedFactor > 0.5f)
            {
                float minSoleY = ComputeMinGroundedSoleY(finalHipPos, finalHipRot, qUpperL, qLowerL, qUpperR, qLowerR);
                if (minSoleY < 0f)
                {
                    finalHipPos.y -= minSoleY;
                }
            }

            hips.localPosition = finalHipPos;
            hips.localRotation = finalHipRot;
            if (upperLegL != null) upperLegL.localRotation = qUpperL;
            if (lowerLegL != null) lowerLegL.localRotation = qLowerL;
            if (upperLegR != null) upperLegR.localRotation = qUpperR;
            if (lowerLegR != null) lowerLegR.localRotation = qLowerR;

            float hipVelY = (finalHipPos.y - m_PrevHipY) / Mathf.Max(0.004f, dt);
            m_PrevHipY = finalHipPos.y;

            // 5. Torso (idle breathing, forward run lean, counter-twist, turn bank, crouch tuck, landing cushion bob).
            float torsoBreathY = breath * idleBreathAmp * idleWeight;
            float runPitch = (4.5f + sprintForwardLeanDeg * sprintBlend) * groundMove * (1f - crouch * 0.55f);
            float airPitch = Mathf.Clamp(-verticalVel * 1.0f, -12f, 15f) * airBlend;
            float landTorsoPitch = landCushion * 48f;
            float torsoPitch = runPitch + crouch * crouchTorsoPitchDeg + airPitch + landTorsoPitch + 8f * swingBlend;
            float torsoYaw = -strideCos * (hipTwistDeg * 0.72f) * groundMove * (1f + 0.35f * sprintBlend);
            float torsoRoll = turnBank * 0.62f + strideSin * 2.4f * groundMove;

            torso.localPosition = m_RestTorsoPos + new Vector3(0f, torsoBreathY, 0f);
            torso.localRotation = m_RestTorsoRot * Quaternion.Euler(torsoPitch, torsoYaw, torsoRoll);

            // 6. 2-Bone Arms (relaxed natural elbow bend in idle, dynamic counter-swing + elbow flex in walk/sprint, anchor reach in swing).
            UpdateTwoBoneArms(
                dt,
                crouch,
                groundMove,
                sprintBlend,
                airBlend,
                swingBlend,
                verticalVel,
                breath,
                idleWeight,
                strideCos,
                landCushion);

            // 7. Head + BeaniePomPom + 2-Segment Scarf secondary spring follow-through (0.08-0.14s lag).
            UpdateHeadAndPomPom(dt, crouch, groundMove, breath, idleWeight, turnBank, hipVelY, landCushion, swingBlend);
            UpdateTwoSegmentScarf(dt, planarSpeed, sprintSpeed, airBlend, swingBlend, turnBank, hipVelY);
        }

        /// <summary>
        /// Deterministic EditMode/QA evaluation helper used by PipelineSelfCheck to audit crouched
        /// foot grounding and capture QA_Reports/unity_Doll_Crouch_Check.png using the exact same
        /// 2-bone analytic crouch math as runtime LateUpdate.
        /// </summary>
        public void ApplyStaticPoseForAudit(float crouchBlend, float stridePhase = 0f, float speedRatio = 0f)
        {
            ResolveMissingReferences();
            if (!m_RestPoseCached)
            {
                CacheRestPose();
            }

            float crouch = Mathf.Clamp01(crouchBlend);
            float groundMove = Mathf.Clamp01(speedRatio);
            float savedPhase = m_StridePhase;
            m_StridePhase = stridePhase;

            EvaluateGroundedLocomotionAndCrouch(
                crouch,
                groundMove,
                sprintBlend: 0f,
                landCushion: 0f,
                idleWeight: 1f - groundMove,
                turnBank: 0f,
                out Vector3 hipOffset,
                out Vector3 hipEuler,
                out float upperLX,
                out float lowerLX,
                out float upperRX,
                out float lowerRX,
                out float legSplay,
                out float strideSin,
                out float strideCos);

            m_StridePhase = savedPhase;

            if (visualRoot != null)
            {
                visualRoot.localScale = m_RestVisualScale;
            }

            Vector3 finalHipPos = m_RestHipsPos + hipOffset;
            Quaternion finalHipRot = m_RestHipsRot * Quaternion.Euler(hipEuler);
            Quaternion qUpperL = m_RestUpperLegLRot * Quaternion.Euler(upperLX, 0f, -legSplay);
            Quaternion qLowerL = m_RestLowerLegLRot * Quaternion.Euler(Mathf.Clamp(lowerLX, 0f, maxKneeBendDeg), 0f, 0f);
            Quaternion qUpperR = m_RestUpperLegRRot * Quaternion.Euler(upperRX, 0f, legSplay);
            Quaternion qLowerR = m_RestLowerLegRRot * Quaternion.Euler(Mathf.Clamp(lowerRX, 0f, maxKneeBendDeg), 0f, 0f);

            float minSoleY = ComputeMinGroundedSoleY(finalHipPos, finalHipRot, qUpperL, qLowerL, qUpperR, qLowerR);
            if (minSoleY < 0f)
            {
                finalHipPos.y -= minSoleY;
            }

            if (hips != null)
            {
                hips.localPosition = finalHipPos;
                hips.localRotation = finalHipRot;
            }

            if (upperLegL != null) upperLegL.localRotation = qUpperL;
            if (lowerLegL != null) lowerLegL.localRotation = qLowerL;
            if (upperLegR != null) upperLegR.localRotation = qUpperR;
            if (lowerLegR != null) lowerLegR.localRotation = qLowerR;

            if (torso != null)
            {
                float torsoPitch = crouch * crouchTorsoPitchDeg + 4.5f * groundMove * (1f - crouch * 0.55f);
                float torsoYaw = -strideCos * (hipTwistDeg * 0.72f) * groundMove;
                float torsoRoll = strideSin * 2.4f * groundMove;
                torso.localPosition = m_RestTorsoPos;
                torso.localRotation = m_RestTorsoRot * Quaternion.Euler(torsoPitch, torsoYaw, torsoRoll);
            }

            // Relaxed bent-elbow arms in crouch/stance
            float armPitch = -18f * crouch;
            float armAbduct = 4f + 10f * crouch;
            float elbowFlex = -16f - 28f * crouch;
            if (upperArmL != null) upperArmL.localRotation = m_RestUpperArmLRot * Quaternion.Euler(armPitch, 0f, -armAbduct);
            if (lowerArmL != null) lowerArmL.localRotation = m_RestLowerArmLRot * Quaternion.Euler(elbowFlex, 0f, 0f);
            if (upperArmR != null) upperArmR.localRotation = m_RestUpperArmRRot * Quaternion.Euler(armPitch, 0f, armAbduct);
            if (lowerArmR != null) lowerArmR.localRotation = m_RestLowerArmRRot * Quaternion.Euler(elbowFlex, 0f, 0f);

            if (head != null)
            {
                head.localRotation = m_RestHeadRot * Quaternion.Euler(-crouch * (crouchTorsoPitchDeg * 0.72f), 0f, 0f);
            }

            if (beaniePomPom != null) beaniePomPom.localRotation = m_RestPomRot;
            if (scarfTail01 != null) scarfTail01.localRotation = m_RestScarf01Rot * Quaternion.Euler(10f + 8f * crouch, 0f, 0f);
            if (scarfTail02 != null) scarfTail02.localRotation = m_RestScarf02Rot * Quaternion.Euler(8f + 6f * crouch, 0f, 0f);
        }

        /// <summary>
        /// Restores the doll cleanly to its exact standing rest pose.
        /// </summary>
        public void ResetToRestPose()
        {
            if (!m_RestPoseCached)
            {
                return;
            }

            if (visualRoot != null) visualRoot.localScale = m_RestVisualScale;
            if (hips != null) { hips.localPosition = m_RestHipsPos; hips.localRotation = m_RestHipsRot; }
            if (torso != null) { torso.localPosition = m_RestTorsoPos; torso.localRotation = m_RestTorsoRot; }
            if (head != null) head.localRotation = m_RestHeadRot;
            if (beaniePomPom != null) beaniePomPom.localRotation = m_RestPomRot;
            if (upperArmL != null) upperArmL.localRotation = m_RestUpperArmLRot;
            if (lowerArmL != null) lowerArmL.localRotation = m_RestLowerArmLRot;
            if (upperArmR != null) upperArmR.localRotation = m_RestUpperArmRRot;
            if (lowerArmR != null) lowerArmR.localRotation = m_RestLowerArmRRot;
            if (upperLegL != null) upperLegL.localRotation = m_RestUpperLegLRot;
            if (lowerLegL != null) lowerLegL.localRotation = m_RestLowerLegLRot;
            if (upperLegR != null) upperLegR.localRotation = m_RestUpperLegRRot;
            if (lowerLegR != null) lowerLegR.localRotation = m_RestLowerLegRRot;
            if (scarfTail01 != null) scarfTail01.localRotation = m_RestScarf01Rot;
            if (scarfTail02 != null) scarfTail02.localRotation = m_RestScarf02Rot;
            ResetRuntimeSprings();
        }

        /// <summary>
        /// Analytic 2-bone crouch + 4-phase gait solver (Lift -> Reach -> Contact/Plant -> Push-off).
        /// </summary>
        private void EvaluateGroundedLocomotionAndCrouch(
            float crouch,
            float groundMove,
            float sprintBlend,
            float landCushion,
            float idleWeight,
            float turnBank,
            out Vector3 hipOffset,
            out Vector3 hipEuler,
            out float upperLX,
            out float lowerLX,
            out float upperRX,
            out float lowerRX,
            out float legSplay,
            out float strideSin,
            out float strideCos)
        {
            float l1 = upperLegLength;
            float l2 = lowerLegLength;
            float h0 = standingHipHeight;

            // Phase signals for pelvis weight shift, double-beat contact compression, and torso counter-twist.
            strideSin = Mathf.Sin(m_StridePhase);
            strideCos = Mathf.Cos(m_StridePhase);

            // 1. Compute base crouched hip geometry so upright shins keep both shoe soles flat at Y = 0.
            // During crouch-walk we slightly ease knee angle from 86 deg to 72 deg to give room for sneaky steps.
            float targetCrouchKneeDeg = Mathf.Lerp(fullCrouchKneeDeg, crouchWalkBaseKneeDeg, groundMove * crouch);
            float crouchKneeRad = (targetCrouchKneeDeg * crouch) * Mathf.Deg2Rad;
            float crouchHipDrop = l1 * (1f - Mathf.Cos(crouchKneeRad));
            float crouchKneeForwardZ = l1 * Mathf.Sin(crouchKneeRad);

            // Hips tuck naturally backward in a squat while feet stay centered beneath the doll's torso & head.
            float crouchHipShiftZ = -0.76f * crouchKneeForwardZ;
            float crouchFootBaseZ = 0.24f * crouchKneeForwardZ;

            // 2. Standing walk/sprint hip height drops gently as stride widens so legs never snap straight.
            float standingStrideHalf = Mathf.Lerp(walkStrideHalfLength, sprintStrideHalfLength, sprintBlend);
            float activeStrideHalf = Mathf.Lerp(standingStrideHalf, crouchStrideHalfLength, crouch) * groundMove;

            float standingLift = Mathf.Lerp(walkStepLiftHeight, sprintStepLiftHeight, sprintBlend);
            float activeLift = Mathf.Lerp(standingLift, crouchStepLiftHeight, crouch) * groundMove;

            // Double-beat contact compression: hip dips right after each foot plant (cos(2*phase - 0.35)), lifts at mid-stance.
            float walkBaseDrop = Mathf.Lerp(0.032f, 0.056f, sprintBlend) * groundMove * (1f - crouch);
            float weightBounceY = -Mathf.Cos(m_StridePhase * 2f - 0.35f) * Mathf.Lerp(0.017f, 0.026f, sprintBlend) * groundMove * (1f - crouch * 0.45f);

            // Soft idle weight breathing on hips
            float idleWeightSwayX = Mathf.Sin(m_IdleTime * 0.92f) * 0.008f * idleWeight * (1f - crouch * 0.5f);

            // Combine crouch drop + walk drop + landing crouch-cushion (clamped safely inside 2-bone reach).
            float totalDrop = crouchHipDrop + walkBaseDrop + landCushion * (1f - crouch * 0.55f) - weightBounceY;
            float minReachableHipY = l2 + l1 * Mathf.Cos(maxKneeBendDeg * Mathf.Deg2Rad) + 0.006f;
            float hipY = Mathf.Clamp(h0 - totalDrop, minReachableHipY, h0);

            // Extra landing cushion hip-back shift so landing squat keeps shins vertical and flat-footed!
            float cushionKneeRad = Mathf.Acos(Mathf.Clamp((h0 - landCushion - l2) / Mathf.Max(0.05f, l1), 0f, 1f));
            float cushionShiftZ = -0.60f * l1 * Mathf.Sin(cushionKneeRad) * (1f - crouch);
            float cushionFootZ = 0.40f * l1 * Mathf.Sin(cushionKneeRad) * (1f - crouch);

            float hipZ = crouchHipShiftZ + cushionShiftZ;
            float footBaseZ = crouchFootBaseZ + cushionFootZ;

            // Pelvis lateral weight shift over the planted stance leg (Left=-X when sin>0, Right=+X when sin<0)
            // + synchronized hip yaw twist (cos>0 = Left leg forward -> +Y yaw) + subtle swing-side hip dip roll.
            float swayAmp = weightShiftSwayX * Mathf.Lerp(1.0f, 1.32f, crouch);
            float hipSwayX = -strideSin * swayAmp * groundMove + idleWeightSwayX;
            float hipYaw = strideCos * hipTwistDeg * groundMove * (1f + 0.30f * sprintBlend);
            float hipRoll = -strideSin * Mathf.Lerp(3.6f, 5.0f, crouch) * groundMove + turnBank * 0.32f;

            hipOffset = new Vector3(hipSwayX, hipY - h0, hipZ);
            hipEuler = new Vector3(0f, hipYaw, hipRoll);

            // 3. Evaluate 4-phase foot trajectories for Left (phase) and Right (phase + PI).
            EvaluateFourPhaseFoot(m_StridePhase, activeStrideHalf, activeLift, out float footLZ, out float footLY);
            EvaluateFourPhaseFoot(m_StridePhase + Mathf.PI, activeStrideHalf, activeLift, out float footRZ, out float footRY);

            // 4. Exact analytic Law-of-Cosines 2-bone solve for both legs!
            SolveTwoBoneLeg(hipY, hipZ, footLY, footBaseZ + footLZ, l1, l2, maxKneeBendDeg, out upperLX, out lowerLX);
            SolveTwoBoneLeg(hipY, hipZ, footRY, footBaseZ + footRZ, l1, l2, maxKneeBendDeg, out upperRX, out lowerRX);

            legSplay = crouchKneeSplayDeg * crouch + 3.5f * Mathf.Clamp01(landCushion * 8f);
        }

        /// <summary>
        /// Evaluates a true 4-phase step trajectory for one leg:
        ///   [0.00 .. 0.52) Contact/Plant -> Mid-Stance -> Push-off (foot sweeps smoothly at Y = 0)
        ///   [0.52 .. 0.74) Lift / Pass (brisk knee flexion clears foot cleanly above the oak floor)
        ///   [0.74 .. 1.00) Reach -> Contact (shin extends forward and lowers gently to plant)
        /// </summary>
        private static void EvaluateFourPhaseFoot(float phaseRad, float strideHalf, float liftHeight, out float footZ, out float footY)
        {
            if (strideHalf <= 0.0005f && liftHeight <= 0.0005f)
            {
                footZ = 0f;
                footY = 0f;
                return;
            }

            const float twoPi = Mathf.PI * 2f;
            float u = (phaseRad % twoPi) / twoPi;
            if (u < 0f)
            {
                u += 1f;
            }

            const float stanceEnd = 0.52f;
            if (u < stanceEnd)
            {
                // Grounded stance: smooth constant-speed backward sweep with soft plant & push-off endpoints.
                float s = u / stanceEnd;
                float eased = s + 0.04f * Mathf.Sin(s * twoPi) / twoPi;
                footZ = Mathf.Lerp(strideHalf, -strideHalf, Mathf.Clamp01(eased));
                // Tiny heel peel only at the very end of push-off.
                float peel = s > 0.85f ? ((s - 0.85f) / 0.15f) : 0f;
                footY = peel * peel * liftHeight * 0.14f;
            }
            else
            {
                // Swing phase: Lift -> Pass -> Reach -> Contact.
                float w = (u - stanceEnd) / (1f - stanceEnd);
                // Smooth quintic-like reach forward (slow lift start, lively swing through, gentle plant).
                float smoothW = w * w * w * (w * (w * 6f - 15f) + 10f);
                footZ = Mathf.Lerp(-strideHalf, strideHalf, smoothW);

                // Skewed lift bell peaks around w ~ 0.42 (crisp knee lift) then descends smoothly into reach & plant.
                float skewed = Mathf.Pow(Mathf.Clamp01(w), 0.78f);
                footY = Mathf.Sin(skewed * Mathf.PI) * liftHeight;
            }
        }

        /// <summary>
        /// Exact analytic Law-of-Cosines 2-bone IK solver in the sagittal (Y-Z) plane.
        /// Unity left-handed X rotation: negative X pitches hanging thigh forward (+Z); positive X bends knee backward (-Z).
        /// </summary>
        private static void SolveTwoBoneLeg(
            float hipY,
            float hipZ,
            float footY,
            float footZ,
            float l1,
            float l2,
            float maxKneeDeg,
            out float upperLegPitchX,
            out float lowerLegPitchX)
        {
            float dy = hipY - footY;
            float dz = footZ - hipZ;
            float distSq = dy * dy + dz * dz;
            float dist = Mathf.Sqrt(Mathf.Max(1e-6f, distSq));

            // Clamp reach between max knee flexion distance and full extension (avoiding NaN in Acos).
            float cosMaxInterior = Mathf.Cos((180f - maxKneeDeg) * Mathf.Deg2Rad);
            float minDist = Mathf.Sqrt(Mathf.Max(0.0025f, l1 * l1 + l2 * l2 - 2f * l1 * l2 * cosMaxInterior));
            float maxDist = (l1 + l2) - 0.0002f;
            dist = Mathf.Clamp(dist, minDist, maxDist);

            float cosGamma = Mathf.Clamp((l1 * l1 + dist * dist - l2 * l2) / (2f * l1 * dist), -1f, 1f);
            float cosPsi = Mathf.Clamp((l1 * l1 + l2 * l2 - dist * dist) / (2f * l1 * l2), -1f, 1f);

            float gammaDeg = Mathf.Acos(cosGamma) * Mathf.Rad2Deg;
            float kneeBendDeg = (Mathf.PI - Mathf.Acos(cosPsi)) * Mathf.Rad2Deg;
            float targetPitchDeg = Mathf.Atan2(dz, dy) * Mathf.Rad2Deg;

            float thighForwardDeg = targetPitchDeg + gammaDeg;
            upperLegPitchX = -thighForwardDeg;
            lowerLegPitchX = Mathf.Clamp(kneeBendDeg, 0f, maxKneeDeg);
        }

        /// <summary>
        /// Computes the exact lowest bootie hull vertex Y in CHAR_PlayerDoll local space (Y = 0 is floor).
        /// Zero allocations, zero Transform hierarchy flushes.
        /// </summary>
        private float ComputeMinGroundedSoleY(
            Vector3 hipsPos,
            Quaternion hipsRot,
            Quaternion qUpperL,
            Quaternion qLowerL,
            Quaternion qUpperR,
            Quaternion qLowerR)
        {
            float minL = ComputeSingleBootieMinY(hipsPos, hipsRot, m_RestUpperLegLPos, qUpperL, m_RestLowerLegLPos, qLowerL);
            float minR = ComputeSingleBootieMinY(hipsPos, hipsRot, m_RestUpperLegRPos, qUpperR, m_RestLowerLegRPos, qLowerR);
            return minL < minR ? minL : minR;
        }

        private static float ComputeSingleBootieMinY(
            Vector3 hipsPos,
            Quaternion hipsRot,
            Vector3 upperLocalPos,
            Quaternion upperLocalRot,
            Vector3 lowerLocalPos,
            Quaternion lowerLocalRot)
        {
            Vector3 upperWorld = hipsPos + hipsRot * upperLocalPos;
            Quaternion upperRot = hipsRot * upperLocalRot;
            Vector3 lowerWorld = upperWorld + upperRot * lowerLocalPos;
            Quaternion lowerRot = upperRot * lowerLocalRot;

            float minY = float.PositiveInfinity;
            for (int i = 0; i < BootieHullPoints.Length; i++)
            {
                float y = lowerWorld.y + (lowerRot * BootieHullPoints[i]).y;
                if (y < minY)
                {
                    minY = y;
                }
            }

            return minY;
        }

        private void UpdateTwoBoneArms(
            float dt,
            float crouch,
            float groundMove,
            float sprintBlend,
            float airBlend,
            float swingBlend,
            float verticalVel,
            float breath,
            float idleWeight,
            float strideCos,
            float landCushion)
        {
            // Counter-swing opposite legs (cos>0 = Left leg forward -> Left arm back [+X], Right arm forward [-X]).
            float walkSwingAmp = Mathf.Lerp(26f, 48f, sprintBlend) * (1f - crouch * 0.42f);
            float walkUpperL = strideCos * walkSwingAmp * groundMove;
            float walkUpperR = -strideCos * walkSwingAmp * groundMove;

            // Natural elbow bend: relaxed -16 deg at idle, deepens smoothly on forward arm swing (-22..-78 deg).
            float idleElbow = -16f - breath * 2.5f * idleWeight;
            float walkElbowL = idleElbow - Mathf.Lerp(10f, 34f, sprintBlend) * groundMove
                - Mathf.Max(0f, -strideCos) * Mathf.Lerp(16f, 30f, sprintBlend) * groundMove;
            float walkElbowR = idleElbow - Mathf.Lerp(10f, 34f, sprintBlend) * groundMove
                - Mathf.Max(0f, strideCos) * Mathf.Lerp(16f, 30f, sprintBlend) * groundMove;

            // Cozy sneaky crouch arm poise + landing cushion balance
            float crouchUpperPitch = -18f * crouch - landCushion * 85f;
            float crouchElbowFlex = -28f * crouch - landCushion * 70f;

            // Expressive airborne balance pose
            float airUpperL = -42f - Mathf.Clamp(verticalVel * 1.8f, -16f, 22f);
            float airUpperR = -36f - Mathf.Clamp(verticalVel * 1.8f, -16f, 22f);
            float airElbowL = -36f;
            float airElbowR = -32f;
            float airAbduct = 28f;

            // Swing pose: Right arm reaches dynamically toward the active anchor thread direction!
            float targetSwingArmPitch = -124f;
            float targetSwingArmYaw = 0f;
            if (swingBlend > 0.01f && swingController != null && swingController.ActiveAnchor != null && upperArmR != null)
            {
                Vector3 toAnchorLocal = transform.InverseTransformDirection(
                    (swingController.ActiveAnchorPosition - upperArmR.position).normalized);
                float pitchFromDown = Mathf.Atan2(toAnchorLocal.z, -toAnchorLocal.y) * Mathf.Rad2Deg;
                targetSwingArmPitch = Mathf.Clamp(-pitchFromDown, -162f, -68f);
                targetSwingArmYaw = Mathf.Clamp(toAnchorLocal.x * 26f, -24f, 24f);
            }

            float swingArmPitchR = m_SwingArmPitchSpring.Step(targetSwingArmPitch, 14f, 0.90f, dt);
            float swingArmYawR = m_SwingArmYawSpring.Step(targetSwingArmYaw, 14f, 0.90f, dt);

            float finalUpperLX = Mathf.Lerp(walkUpperL + crouchUpperPitch, airUpperL, airBlend);
            float finalUpperRX = Mathf.Lerp(walkUpperR + crouchUpperPitch, airUpperR, airBlend);
            finalUpperLX = Mathf.Lerp(finalUpperLX, -34f, swingBlend);
            finalUpperRX = Mathf.Lerp(finalUpperRX, swingArmPitchR, swingBlend);

            float finalLowerLX = Mathf.Lerp(walkElbowL + crouchElbowFlex, airElbowL, airBlend);
            float finalLowerRX = Mathf.Lerp(walkElbowR + crouchElbowFlex, airElbowR, airBlend);
            finalLowerLX = Mathf.Lerp(finalLowerLX, -44f, swingBlend);
            finalLowerRX = Mathf.Lerp(finalLowerRX, -24f, swingBlend);

            float idleAbduct = (4.5f + breath * 2.2f) * idleWeight;
            float groundAbduct = idleAbduct + 6f * groundMove + 10f * crouch + landCushion * 65f;
            float abductL = Mathf.Lerp(Mathf.Lerp(groundAbduct, airAbduct, airBlend), 38f, swingBlend);
            float abductR = Mathf.Lerp(Mathf.Lerp(groundAbduct, airAbduct, airBlend), 18f, swingBlend);

            if (upperArmL != null)
            {
                upperArmL.localRotation = m_RestUpperArmLRot * Quaternion.Euler(finalUpperLX, 0f, -abductL);
            }

            if (lowerArmL != null)
            {
                lowerArmL.localRotation = m_RestLowerArmLRot * Quaternion.Euler(Mathf.Clamp(finalLowerLX, -92f, -4f), 0f, 0f);
            }

            if (upperArmR != null)
            {
                upperArmR.localRotation = m_RestUpperArmRRot * Quaternion.Euler(finalUpperRX, swingArmYawR * swingBlend, abductR);
            }

            if (lowerArmR != null)
            {
                lowerArmR.localRotation = m_RestLowerArmRRot * Quaternion.Euler(Mathf.Clamp(finalLowerRX, -92f, -4f), 0f, 0f);
            }
        }

        private void UpdateHeadAndPomPom(
            float dt,
            float crouch,
            float groundMove,
            float breath,
            float idleWeight,
            float turnBank,
            float hipVelY,
            float landCushion,
            float swingBlend)
        {
            if (head == null)
            {
                return;
            }

            // Counter-pitch on crouch so doll looks warmly forward + curious look toward interactables.
            float targetYaw = -turnBank * 1.10f;
            float targetPitch = -crouch * (crouchTorsoPitchDeg * 0.72f)
                + Mathf.Sin(m_IdleTime * idleBreathSpeed * 0.52f) * 2.0f * idleWeight
                + landCushion * 26f
                - 6f * swingBlend;

            if (playerInteractor != null && playerInteractor.CurrentTarget is Component targetComp && targetComp != null)
            {
                Vector3 toTargetWorld = targetComp.transform.position - head.position;
                if (toTargetWorld.sqrMagnitude > 0.04f)
                {
                    Vector3 toTargetLocal = transform.InverseTransformDirection(toTargetWorld.normalized);
                    float rawYaw = Mathf.Atan2(toTargetLocal.x, toTargetLocal.z) * Mathf.Rad2Deg;
                    float rawPitch = -Mathf.Asin(Mathf.Clamp(toTargetLocal.y, -1f, 1f)) * Mathf.Rad2Deg;

                    if (Mathf.Abs(rawYaw) < 115f)
                    {
                        targetYaw = Mathf.Clamp(rawYaw, -maxHeadLookYawDeg, maxHeadLookYawDeg);
                        targetPitch = Mathf.Clamp(
                            rawPitch - crouch * (crouchTorsoPitchDeg * 0.65f),
                            -maxHeadLookPitchDeg,
                            maxHeadLookPitchDeg);
                    }
                }
            }

            // ~0.10s secondary spring lag on head for plush organic weight.
            float bobTarget = Mathf.Cos(m_StridePhase * 2f) * 2.5f * groundMove - Mathf.Clamp(hipVelY * 3.5f, -8f, 8f);
            float headYaw = m_HeadYawSpring.Step(targetYaw, 10.5f, 0.85f, dt);
            float headPitch = m_HeadPitchSpring.Step(targetPitch + bobTarget + breath * 1.1f * idleWeight, 11.5f, 0.82f, dt);
            float targetRoll = Mathf.Sin(m_IdleTime * 0.82f) * 2.8f * idleWeight - turnBank * 0.35f;
            float headRoll = m_HeadRollSpring.Step(targetRoll, 9.5f, 0.82f, dt);

            head.localRotation = m_RestHeadRot * Quaternion.Euler(headPitch, headYaw, headRoll);

            // BeaniePomPom plush underdamped secondary bounce (~0.09s follow-through).
            if (beaniePomPom != null)
            {
                float pomTargetPitch = Mathf.Clamp(-hipVelY * 14f + landCushion * 45f, -22f, 24f)
                    + Mathf.Sin(m_StridePhase * 2f - 0.8f) * 5.5f * groundMove;
                float pomTargetRoll = Mathf.Clamp(-turnBank * 1.15f, -18f, 18f)
                    + Mathf.Cos(m_StridePhase - 0.7f) * 4.0f * groundMove;

                float pomPitch = m_PomPitchSpring.Step(pomTargetPitch, 13.5f, 0.46f, dt);
                float pomRoll = m_PomRollSpring.Step(pomTargetRoll, 12.5f, 0.48f, dt);
                beaniePomPom.localRotation = m_RestPomRot * Quaternion.Euler(pomPitch, 0f, pomRoll);
            }
        }

        private void UpdateTwoSegmentScarf(
            float dt,
            float planarSpeed,
            float sprintSpeed,
            float airBlend,
            float swingBlend,
            float turnBank,
            float hipVelY)
        {
            if (scarfTail01 == null)
            {
                return;
            }

            float speedFactor = Mathf.Clamp01(planarSpeed / Mathf.Max(1f, sprintSpeed));
            float velLift = Mathf.Clamp(-hipVelY * 7f, -12f, 18f);

            // Upper scarf segment (~0.08s spring lag)
            float target01Pitch = 7f + speedFactor * 30f + airBlend * 24f + swingBlend * 38f + velLift * 0.45f
                + Mathf.Sin(m_ScarfPhase) * (3.5f + speedFactor * 8f + swingBlend * 10f);
            float target01Roll = Mathf.Cos(m_ScarfPhase * 0.73f) * (2.5f + speedFactor * 6f) + turnBank * 0.95f;

            float s01Pitch = m_Scarf01PitchSpring.Step(target01Pitch, 13.0f, 0.72f, dt);
            float s01Roll = m_Scarf01RollSpring.Step(target01Roll, 12.0f, 0.74f, dt);
            scarfTail01.localRotation = m_RestScarf01Rot * Quaternion.Euler(s01Pitch, 0f, s01Roll);

            // Lower scarf segment chained with extra ~0.06s delayed whip & phase lag!
            if (scarfTail02 != null)
            {
                float target02Pitch = s01Pitch * 0.36f + velLift * 0.55f
                    + Mathf.Sin(m_ScarfPhase - 1.15f) * (4.5f + speedFactor * 11f + swingBlend * 14f);
                float target02Roll = s01Roll * 0.48f
                    + Mathf.Cos(m_ScarfPhase * 0.73f - 1.05f) * (3.5f + speedFactor * 8f);

                float s02Pitch = m_Scarf02PitchSpring.Step(target02Pitch, 10.5f, 0.62f, dt);
                float s02Roll = m_Scarf02RollSpring.Step(target02Roll, 10.0f, 0.64f, dt);
                scarfTail02.localRotation = m_RestScarf02Rot * Quaternion.Euler(s02Pitch, 0f, s02Roll);
            }
        }

        private void UpdateSquashSpring(float dt)
        {
            if (visualRoot == null)
            {
                return;
            }

            float squash = Mathf.Clamp(m_SquashSpring.Step(0f, 13.5f, 0.62f, dt), -0.22f, 0.24f);
            float scaleY = Mathf.Max(0.76f, 1f + squash);
            float scaleXZ = 1f / Mathf.Sqrt(scaleY);
            visualRoot.localScale = new Vector3(
                m_RestVisualScale.x * scaleXZ,
                m_RestVisualScale.y * scaleY,
                m_RestVisualScale.z * scaleXZ);
        }

        private void HandleJumped()
        {
            m_SquashSpring.Value = Mathf.Max(m_SquashSpring.Value, jumpStretchImpulse * 0.65f);
            m_SquashSpring.Velocity = 1.65f;
            m_TakeoffSpring.Value = -0.35f;
            m_TakeoffSpring.Velocity = 6.5f;
            m_PomPitchSpring.Velocity += 110f;
            m_Scarf01PitchSpring.Velocity -= 80f;
        }

        private void HandleLanded(float impactSpeed)
        {
            float t = Mathf.InverseLerp(3.5f, 17f, impactSpeed);
            float squash = Mathf.Lerp(minLandSquashImpulse, maxLandSquashImpulse, t);
            m_SquashSpring.Value = Mathf.Min(m_SquashSpring.Value, -squash * 0.70f);
            m_SquashSpring.Velocity = -1.35f * (0.6f + 0.4f * t);

            // Real 2-bone knee-bend landing cushion (~0.26s plush recovery, zero floor clipping).
            float kneeDrop = Mathf.Lerp(minLandKneeDrop, maxLandKneeDrop, t);
            m_LandCushionSpring.Value = Mathf.Max(m_LandCushionSpring.Value, kneeDrop * 0.55f);
            m_LandCushionSpring.Velocity = kneeDrop * 9.5f;

            // Secondary head, pom-pom, and scarf landing follow-through.
            m_HeadPitchSpring.Velocity += 95f * (0.5f + 0.5f * t);
            m_PomPitchSpring.Velocity += 170f * (0.5f + 0.5f * t);
            m_Scarf01PitchSpring.Velocity += 120f * (0.5f + 0.5f * t);
        }

        private void ResolveMissingReferences()
        {
            if (motor == null) motor = GetComponent<DollMotor>();
            if (swingController == null) swingController = GetComponent<DollSwingController>();
            if (playerInteractor == null) playerInteractor = GetComponent<PlayerInteractor>();
            if (visualRoot == null) visualRoot = transform.Find("Visual");

            Transform searchRoot = visualRoot != null ? visualRoot : transform;
            if (hips == null) hips = FindChildByName(searchRoot, "Hips");
            if (torso == null) torso = FindChildByName(searchRoot, "Torso");
            if (head == null) head = FindChildByName(searchRoot, "Head");
            if (beaniePomPom == null) beaniePomPom = FindChildByName(searchRoot, "BeaniePomPom");
            if (upperArmL == null) upperArmL = FindChildByName(searchRoot, "UpperArm_L");
            if (lowerArmL == null) lowerArmL = FindChildByName(searchRoot, "LowerArm_L");
            if (upperArmR == null) upperArmR = FindChildByName(searchRoot, "UpperArm_R");
            if (lowerArmR == null) lowerArmR = FindChildByName(searchRoot, "LowerArm_R");
            if (upperLegL == null) upperLegL = FindChildByName(searchRoot, "UpperLeg_L");
            if (lowerLegL == null) lowerLegL = FindChildByName(searchRoot, "LowerLeg_L");
            if (upperLegR == null) upperLegR = FindChildByName(searchRoot, "UpperLeg_R");
            if (lowerLegR == null) lowerLegR = FindChildByName(searchRoot, "LowerLeg_R");
            if (scarfTail01 == null) scarfTail01 = FindChildByName(searchRoot, "ScarfTail_01");
            if (scarfTail02 == null) scarfTail02 = FindChildByName(searchRoot, "ScarfTail_02");
        }

        private void CacheRestPose()
        {
            if (visualRoot != null) m_RestVisualScale = visualRoot.localScale;
            if (hips != null)
            {
                m_RestHipsPos = hips.localPosition;
                m_RestHipsRot = hips.localRotation;
                if (m_RestHipsPos.y > 0.1f)
                {
                    standingHipHeight = m_RestHipsPos.y;
                }
            }

            if (torso != null) { m_RestTorsoPos = torso.localPosition; m_RestTorsoRot = torso.localRotation; }
            if (head != null) m_RestHeadRot = head.localRotation;
            if (beaniePomPom != null) m_RestPomRot = beaniePomPom.localRotation;
            if (upperArmL != null) m_RestUpperArmLRot = upperArmL.localRotation;
            if (lowerArmL != null) m_RestLowerArmLRot = lowerArmL.localRotation;
            if (upperArmR != null) m_RestUpperArmRRot = upperArmR.localRotation;
            if (lowerArmR != null) m_RestLowerArmRRot = lowerArmR.localRotation;

            if (upperLegL != null)
            {
                m_RestUpperLegLPos = upperLegL.localPosition;
                m_RestUpperLegLRot = upperLegL.localRotation;
            }

            if (lowerLegL != null)
            {
                m_RestLowerLegLPos = lowerLegL.localPosition;
                m_RestLowerLegLRot = lowerLegL.localRotation;
                float measuredL1 = Mathf.Abs(m_RestLowerLegLPos.y);
                if (measuredL1 > 0.05f)
                {
                    upperLegLength = measuredL1;
                    lowerLegLength = Mathf.Max(0.05f, standingHipHeight - measuredL1);
                }
            }

            if (upperLegR != null)
            {
                m_RestUpperLegRPos = upperLegR.localPosition;
                m_RestUpperLegRRot = upperLegR.localRotation;
            }

            if (lowerLegR != null)
            {
                m_RestLowerLegRPos = lowerLegR.localPosition;
                m_RestLowerLegRRot = lowerLegR.localRotation;
            }

            if (scarfTail01 != null) m_RestScarf01Rot = scarfTail01.localRotation;
            if (scarfTail02 != null) m_RestScarf02Rot = scarfTail02.localRotation;

            m_PrevHipY = m_RestHipsPos.y;
            m_RestPoseCached = true;
        }

        private void ResetRuntimeSprings()
        {
            m_MoveBlendSpring.Reset(0f);
            m_SprintBlendSpring.Reset(0f);
            m_CrouchSpring.Reset(0f);
            m_AirBlendSpring.Reset(0f);
            m_SwingBlendSpring.Reset(0f);
            m_TurnBankSpring.Reset(0f);
            m_SquashSpring.Reset(0f);
            m_LandCushionSpring.Reset(0f);
            m_TakeoffSpring.Reset(0f);
            m_HeadYawSpring.Reset(0f);
            m_HeadPitchSpring.Reset(0f);
            m_HeadRollSpring.Reset(0f);
            m_PomPitchSpring.Reset(0f);
            m_PomRollSpring.Reset(0f);
            m_Scarf01PitchSpring.Reset(7f);
            m_Scarf01RollSpring.Reset(0f);
            m_Scarf02PitchSpring.Reset(3f);
            m_Scarf02RollSpring.Reset(0f);
            m_SwingPitchSpring.Reset(0f);
            m_SwingArmPitchSpring.Reset(-110f);
            m_SwingArmYawSpring.Reset(0f);
            m_UpperLegLXSpring.Reset(0f);
            m_LowerLegLXSpring.Reset(0f);
            m_UpperLegRXSpring.Reset(0f);
            m_LowerLegRXSpring.Reset(0f);
            m_LegSplaySpring.Reset(0f);
        }

        private static Transform FindChildByName(Transform root, string targetName)
        {
            if (root == null)
            {
                return null;
            }

            for (int i = 0; i < root.childCount; i++)
            {
                Transform child = root.GetChild(i);
                if (string.Equals(child.name, targetName, System.StringComparison.OrdinalIgnoreCase))
                {
                    return child;
                }

                Transform nested = FindChildByName(child, targetName);
                if (nested != null)
                {
                    return nested;
                }
            }

            return null;
        }
    }
}
