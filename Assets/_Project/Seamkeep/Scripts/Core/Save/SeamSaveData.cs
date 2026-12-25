using System;
using System.Collections.Generic;
using UnityEngine;

namespace Seamkeep.Core
{
    /// <summary>
    /// Explicit player-controlled Depth of Field quality setting (zero jarring mid-gameplay auto-pop!).
    /// Default SoftGaussian delivers smooth, flicker-free miniature depth at 144 Hz on RTX 2050.
    /// </summary>
    public enum SeamDofQualityMode
    {
        Off = 0,
        SoftGaussian = 1,
        PhotoBokeh = 2
    }
}

namespace Seamkeep.Core.Save
{
    [Serializable]
    public sealed class SeamScrapEntry
    {
        public string scrapId = string.Empty;
        public int quantity;
    }

    [Serializable]
    public sealed class SeamToyBlueprintData
    {
        public string toyId = string.Empty;
        public string customName = string.Empty;
        public string chassisPartId = string.Empty;
        public string locomotionPartId = string.Empty;
        public string powerPartId = string.Empty;
        public string toolPartId = string.Empty;
        public string cosmeticStickerId = string.Empty;
        public string threadColorHex = "#E5B454";
    }

    [Serializable]
    public sealed class SeamPlayerSettingsData
    {
        public SeamkeepFrameRateMode frameRateMode = SeamkeepFrameRateMode.MatchMonitor;
        public SeamDofQualityMode dofMode = SeamDofQualityMode.SoftGaussian;
        public bool enableSubtleMotionBlur = false;
        public float masterVolume = 1.0f;
        public float musicVolume = 0.85f;
        public float sfxVolume = 1.0f;

        public SeamPlayerSettingsData Clone()
        {
            return new SeamPlayerSettingsData
            {
                frameRateMode = frameRateMode,
                dofMode = dofMode,
                enableSubtleMotionBlur = enableSubtleMotionBlur,
                masterVolume = masterVolume,
                musicVolume = musicVolume,
                sfxVolume = sfxVolume
            };
        }
    }

    /// <summary>
    /// Canonical Master ERD versioned JSON Save Data schema (Phase 4R-1.5B -> Phase 10).
    /// Uses exclusively permanent human-readable string IDs (never Unity instance IDs or scene indices).
    /// </summary>
    [Serializable]
    public sealed class SeamSaveData
    {
        public const int CurrentSchemaVersion = 1;

        public int schemaVersion = CurrentSchemaVersion;
        public string activeHouseZoneId = "zone.bedroom";

        // DailyHouseEvent & Living Ecology
        public int currentDayIndex = 1;
        public string currentTimeOfDay = "Afternoon";
        public string currentWeather = "Clear";

        // Persistent World Weaving & Micro-Stories (permanent socketId / flagId keys)
        public List<string> completedWorldFlags = new List<string>();

        // QuietMomentPerch -> Memory Sketchbook
        public List<string> discoveredQuietPerches = new List<string>();

        // ScrapCatalogItem inventory
        public List<SeamScrapEntry> scrapInventory = new List<SeamScrapEntry>();

        // 4-Slot Modular Toy Workshop blueprints & cosmetics
        public List<SeamToyBlueprintData> toyBlueprints = new List<SeamToyBlueprintData>();

        // Explicit Player Settings
        public SeamPlayerSettingsData settings = new SeamPlayerSettingsData();

        public void EnsureNonNullCollections()
        {
            if (string.IsNullOrWhiteSpace(activeHouseZoneId)) activeHouseZoneId = "zone.bedroom";
            if (currentDayIndex < 1) currentDayIndex = 1;
            if (string.IsNullOrWhiteSpace(currentTimeOfDay)) currentTimeOfDay = "Afternoon";
            if (string.IsNullOrWhiteSpace(currentWeather)) currentWeather = "Clear";
            if (completedWorldFlags == null) completedWorldFlags = new List<string>();
            if (discoveredQuietPerches == null) discoveredQuietPerches = new List<string>();
            if (scrapInventory == null) scrapInventory = new List<SeamScrapEntry>();
            if (toyBlueprints == null) toyBlueprints = new List<SeamToyBlueprintData>();
            if (settings == null) settings = new SeamPlayerSettingsData();
        }
    }
}
