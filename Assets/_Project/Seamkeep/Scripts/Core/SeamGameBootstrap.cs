using Seamkeep.Core.Save;
using UnityEngine;

namespace Seamkeep.Core
{
    /// <summary>
    /// Single authoritative auto-bootstrap for SEAMKEEP (Phase 4R-1.5B -> Phase 10).
    /// Runs automatically via [RuntimeInitializeOnLoadMethod(BeforeSceneLoad)] so pressing Play
    /// in LookDev, Gym_MovementTest, Bedroom, or any House zone has zero missing-manager errors,
    /// and cleanly resets static state when Unity Domain Reload is disabled.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SeamGameBootstrap : MonoBehaviour
    {
        private static SeamGameBootstrap _instance;
        private static SeamSaveService _saveService;
        private static SeamWorldStateRegistry _worldState;
        private static bool _isInitialized;

        public static SeamGameBootstrap Instance => _instance;
        public static bool IsInitialized => _isInitialized;
        public static SeamSaveService SaveService => EnsureServicesReady()._save;
        public static SeamWorldStateRegistry WorldState => EnsureServicesReady()._world;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticStateForDomainReloadOff()
        {
            SeamEventBus.ClearAll();
            _instance = null;
            _saveService = null;
            _worldState = null;
            _isInitialized = false;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void AutoBootstrapBeforeSceneLoad()
        {
            EnsureInitialized();
        }

        /// <summary>
        /// Guarantees SeamkeepFrameRateConfig, SeamEventBus, SeamSaveService, and SeamWorldStateRegistry
        /// are live and ready (idempotent, safe in both PlayMode and EditMode diagnostics).
        /// </summary>
        public static void EnsureInitialized()
        {
            if (_isInitialized && (!Application.isPlaying || _instance != null))
            {
                return;
            }

            if (_saveService == null)
            {
                _saveService = new SeamSaveService();
            }

            if (_worldState == null)
            {
                _worldState = new SeamWorldStateRegistry();
            }

            // Initialize dynamic monitor-matched 144 Hz+ frame-rate policy from Resources asset first
            SeamkeepFrameRateConfig.InitializeFromResources();

            // Sync default Save settings & initial canon residents (Bulu) into WorldStateRegistry
            SeamPlayerSettingsData settings = _saveService.CurrentData.settings;
            settings.frameRateMode = SeamkeepFrameRateConfig.ActiveMode;
            settings.enableSubtleMotionBlur = SeamkeepFrameRateConfig.SubtleMotionBlurEnabled;
            _worldState.SetActiveZone(_saveService.CurrentData.activeHouseZoneId);
            _worldState.SyncResidentsFromSave(_saveService.CurrentData);

            if (Application.isPlaying && _instance == null)
            {
                SeamGameBootstrap existing = FindFirstObjectByType<SeamGameBootstrap>();
                if (existing != null)
                {
                    _instance = existing;
                }
                else
                {
                    GameObject host = new GameObject("SeamGameBootstrap");
                    _instance = host.AddComponent<SeamGameBootstrap>();
                }

                DontDestroyOnLoad(_instance.gameObject);
            }

            _isInitialized = true;
        }

        private static (SeamSaveService _save, SeamWorldStateRegistry _world) EnsureServicesReady()
        {
            if (!_isInitialized || _saveService == null || _worldState == null)
            {
                EnsureInitialized();
            }
            return (_saveService, _worldState);
        }

        private void Awake()
        {
            if (_instance != null && _instance != this)
            {
                Destroy(gameObject);
                return;
            }

            _instance = this;
            DontDestroyOnLoad(gameObject);
        }

        private void OnDestroy()
        {
            if (_instance == this)
            {
                _instance = null;
            }
        }
    }
}
