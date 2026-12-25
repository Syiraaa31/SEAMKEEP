using Seamkeep.Core;
using Seamkeep.Core.Save;
using UnityEngine;

namespace Seamkeep.World
{
    /// <summary>
    /// Subtle 0 B/frame GC procedural life controller for Bulu ("toy.bulu" — Plush_BlueBunny):
    /// 1. Gentle drowsy chest breathing pulse (~0.26 Hz) anchored strictly to the floor base (zero floating/sinking).
    /// 2. Natural intermittent eye blink (every 4.0-7.0s) via pivot-compensated vertical squeeze on EyeL & EyeR.
    /// 3. Warm curiosity lean/turn toward Player_SeamDoll whenever the 14 cm doll approaches within 8.0 UU.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SeamLivingPlushNpc : MonoBehaviour
    {
        [Header("Canon Plush Identity")]
        [SerializeField] private string toyId = SeamSaveData.CanonBuluToyId;
        [SerializeField] private string displayName = "Bulu";

        [Header("Grouped Plush Sub-Meshes")]
        [SerializeField] private Transform eyeLeftTransform;
        [SerializeField] private Transform eyeRightTransform;

        [Header("Gentle Breathing (~0.26 Hz)")]
        [SerializeField] private float breathFrequencyHz = 0.26f;
        [SerializeField] private float breathVerticalAmplitude = 0.015f;
        [SerializeField] private float breathRadialAmplitude = 0.011f;

        [Header("Intermittent Soft Eye Blink (4-7s)")]
        [SerializeField] private float blinkMinIntervalSec = 4.0f;
        [SerializeField] private float blinkMaxIntervalSec = 7.0f;
        [SerializeField] private float blinkDurationSec = 0.19f;

        [Header("Warm Curiosity Lean Toward SK_SeamDoll (< 8 UU)")]
        [SerializeField] private float curiosityRadiusUu = 8.0f;
        [SerializeField] private float maxCuriosityYawDeg = 7.5f;
        [SerializeField] private float maxCuriosityPitchDeg = 3.8f;
        [SerializeField] private float curiositySmoothSpeed = 2.6f;

        private Transform _playerTransform;
        private Vector3 _baseLocalPos;
        private Quaternion _baseLocalRot;
        private Vector3 _baseLocalScale;

        private Vector3 _eyeLBaseLocalPos;
        private Vector3 _eyeLBaseLocalScale;
        private Vector3 _eyeLMeshLocalCenter;

        private Vector3 _eyeRBaseLocalPos;
        private Vector3 _eyeRBaseLocalScale;
        private Vector3 _eyeRMeshLocalCenter;

        private float _breathPhase;
        private float _blinkCooldown;
        private float _blinkElapsed = -1f;
        private float _currentYawDeg;
        private float _currentPitchDeg;
        private bool _cachedBaseState;

        public string ToyId => toyId;
        public string DisplayName => displayName;
        public float CurrentCuriosityYawDeg => _currentYawDeg;

        public void ConfigureSubParts(Transform eyeL, Transform eyeR)
        {
            eyeLeftTransform = eyeL;
            eyeRightTransform = eyeR;
        }

        private void Awake()
        {
            AutoBindEyesIfMissing();
            CacheRestTransforms();
            ScheduleNextBlink();
        }

        private void Start()
        {
            GameObject playerGo = GameObject.FindWithTag("Player");
            if (playerGo != null)
            {
                _playerTransform = playerGo.transform;
            }

            if (SeamGameBootstrap.IsInitialized && !string.IsNullOrWhiteSpace(toyId))
            {
                if (!SeamGameBootstrap.SaveService.TryGetToyRosterEntry(toyId, out SeamToyRosterEntry existing))
                {
                    existing = SeamSaveData.CreateDefaultBuluRosterEntry();
                    existing.toyId = toyId;
                    existing.displayName = displayName;
                    SeamGameBootstrap.SaveService.UpsertToyRosterEntry(existing);
                }
                SeamGameBootstrap.WorldState.RegisterOrUpdateResident(existing);
            }
        }

        private void OnDisable()
        {
            if (!_cachedBaseState) return;
            transform.localPosition = _baseLocalPos;
            transform.localRotation = _baseLocalRot;
            transform.localScale = _baseLocalScale;
            RestoreEyeRestTransforms();
        }

        private void LateUpdate()
        {
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            if (dt <= 0f) return;

            if (!_cachedBaseState)
            {
                CacheRestTransforms();
            }

            // 1. Gentle drowsy breathing anchored at Bulu's bottom pivot (transform.position sits at floor base)
            _breathPhase += dt * breathFrequencyHz * (Mathf.PI * 2f);
            if (_breathPhase > Mathf.PI * 200f) _breathPhase -= Mathf.PI * 200f;

            float breathWave = Mathf.Sin(_breathPhase);
            float scaleY = 1.0f + breathWave * breathVerticalAmplitude;
            float scaleXZ = 1.0f - breathWave * (breathRadialAmplitude * 0.55f) + Mathf.Max(0f, breathWave) * breathRadialAmplitude;
            transform.localScale = new Vector3(
                _baseLocalScale.x * scaleXZ,
                _baseLocalScale.y * scaleY,
                _baseLocalScale.z * scaleXZ);

            // 2. Warm curiosity lean/turn toward Player_SeamDoll when < 8 UU
            float targetYaw = 0f;
            float targetPitch = 0f;
            if (_playerTransform != null)
            {
                Vector3 toPlayer = _playerTransform.position - transform.position;
                float distSq = toPlayer.sqrMagnitude;
                float maxR = Mathf.Max(1f, curiosityRadiusUu);
                if (distSq < maxR * maxR && distSq > 0.04f)
                {
                    float dist = Mathf.Sqrt(distSq);
                    float proximity = Mathf.SmoothStep(0f, 1f, 1.0f - Mathf.Clamp01((dist - 1.6f) / Mathf.Max(0.5f, maxR - 1.6f)));

                    Quaternion invBaseWorld = Quaternion.Inverse(
                        transform.parent != null ? transform.parent.rotation * _baseLocalRot : _baseLocalRot);
                    Vector3 localDir = invBaseWorld * toPlayer;
                    Vector3 flatDir = new Vector3(localDir.x, 0f, localDir.z);
                    if (flatDir.sqrMagnitude > 1e-4f)
                    {
                        // Bulu's forward gaze points toward -Z/+X depending on room placement; measure relative to forward
                        // and clamp gently so Bulu leans with soft curiosity without spinning unnaturally!
                        float rawYaw = Mathf.Atan2(flatDir.x, Mathf.Abs(flatDir.z) + 0.35f) * Mathf.Rad2Deg;
                        targetYaw = Mathf.Clamp(rawYaw * 0.35f, -maxCuriosityYawDeg, maxCuriosityYawDeg) * proximity;
                        targetPitch = maxCuriosityPitchDeg * proximity;
                    }
                }
            }

            float smooth = 1.0f - Mathf.Exp(-curiositySmoothSpeed * dt);
            _currentYawDeg = Mathf.Lerp(_currentYawDeg, targetYaw, smooth);
            _currentPitchDeg = Mathf.Lerp(_currentPitchDeg, targetPitch, smooth);

            transform.localPosition = _baseLocalPos;
            transform.localRotation = _baseLocalRot * Quaternion.Euler(_currentPitchDeg, _currentYawDeg, 0f);

            // 3. Intermittent soft eye blink (pivot-compensated so eyes squeeze cleanly in place!)
            UpdateEyeBlink(dt);
        }

        private void UpdateEyeBlink(float dt)
        {
            if (_blinkElapsed >= 0f)
            {
                _blinkElapsed += dt;
                float u = Mathf.Clamp01(_blinkElapsed / Mathf.Max(0.06f, blinkDurationSec));
                float squeeze = Mathf.Sin(Mathf.PI * u);
                float sy = Mathf.Lerp(1.0f, 0.14f, squeeze);
                float sxz = Mathf.Lerp(1.0f, 1.06f, squeeze);
                ApplyEyeSqueeze(sxz, sy);

                if (u >= 1.0f)
                {
                    _blinkElapsed = -1f;
                    RestoreEyeRestTransforms();
                    ScheduleNextBlink();
                }
            }
            else
            {
                _blinkCooldown -= dt;
                if (_blinkCooldown <= 0f)
                {
                    _blinkElapsed = 0f;
                }
            }
        }

        private void ApplyEyeSqueeze(float sxz, float sy)
        {
            if (eyeLeftTransform != null)
            {
                Vector3 s = new Vector3(_eyeLBaseLocalScale.x * sxz, _eyeLBaseLocalScale.y * sy, _eyeLBaseLocalScale.z * sxz);
                eyeLeftTransform.localScale = s;
                // Compensate if mesh center is non-zero in local space so eye center stays 100% locked
                Vector3 c = _eyeLMeshLocalCenter;
                eyeLeftTransform.localPosition = _eyeLBaseLocalPos + new Vector3(
                    c.x * (_eyeLBaseLocalScale.x - s.x),
                    c.y * (_eyeLBaseLocalScale.y - s.y),
                    c.z * (_eyeLBaseLocalScale.z - s.z));
            }

            if (eyeRightTransform != null)
            {
                Vector3 s = new Vector3(_eyeRBaseLocalScale.x * sxz, _eyeRBaseLocalScale.y * sy, _eyeRBaseLocalScale.z * sxz);
                eyeRightTransform.localScale = s;
                Vector3 c = _eyeRMeshLocalCenter;
                eyeRightTransform.localPosition = _eyeRBaseLocalPos + new Vector3(
                    c.x * (_eyeRBaseLocalScale.x - s.x),
                    c.y * (_eyeRBaseLocalScale.y - s.y),
                    c.z * (_eyeRBaseLocalScale.z - s.z));
            }
        }

        private void RestoreEyeRestTransforms()
        {
            if (eyeLeftTransform != null)
            {
                eyeLeftTransform.localScale = _eyeLBaseLocalScale;
                eyeLeftTransform.localPosition = _eyeLBaseLocalPos;
            }

            if (eyeRightTransform != null)
            {
                eyeRightTransform.localScale = _eyeRBaseLocalScale;
                eyeRightTransform.localPosition = _eyeRBaseLocalPos;
            }
        }

        private void ScheduleNextBlink()
        {
            float lo = Mathf.Max(1.5f, blinkMinIntervalSec);
            float hi = Mathf.Max(lo + 0.5f, blinkMaxIntervalSec);
            _blinkCooldown = Random.Range(lo, hi);
        }

        private void CacheRestTransforms()
        {
            _baseLocalPos = transform.localPosition;
            _baseLocalRot = transform.localRotation;
            _baseLocalScale = transform.localScale;

            if (eyeLeftTransform != null)
            {
                _eyeLBaseLocalPos = eyeLeftTransform.localPosition;
                _eyeLBaseLocalScale = eyeLeftTransform.localScale;
                MeshFilter mf = eyeLeftTransform.GetComponent<MeshFilter>();
                _eyeLMeshLocalCenter = mf != null && mf.sharedMesh != null ? mf.sharedMesh.bounds.center : Vector3.zero;
            }

            if (eyeRightTransform != null)
            {
                _eyeRBaseLocalPos = eyeRightTransform.localPosition;
                _eyeRBaseLocalScale = eyeRightTransform.localScale;
                MeshFilter mf = eyeRightTransform.GetComponent<MeshFilter>();
                _eyeRMeshLocalCenter = mf != null && mf.sharedMesh != null ? mf.sharedMesh.bounds.center : Vector3.zero;
            }

            _cachedBaseState = true;
        }

        private void AutoBindEyesIfMissing()
        {
            if (eyeLeftTransform != null && eyeRightTransform != null) return;
            for (int i = 0; i < transform.childCount; i++)
            {
                Transform c = transform.GetChild(i);
                if (eyeLeftTransform == null && c.name.IndexOf("EyeL", System.StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    eyeLeftTransform = c;
                }
                else if (eyeRightTransform == null && c.name.IndexOf("EyeR", System.StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    eyeRightTransform = c;
                }
            }
        }
    }
}
