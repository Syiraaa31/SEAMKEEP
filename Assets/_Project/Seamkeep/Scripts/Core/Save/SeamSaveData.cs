using System;
using System.Collections.Generic;
using UnityEngine;

namespace Seamkeep.Core
{
    /// <summary>
    /// Explicit player-controlled Depth of Field quality setting (zero jarring mid-gameplay auto-pop!).
    /// Default SoftGaussian delivers razor-sharp toy/midground clarity with gentle far-corner softening at 144 Hz.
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

    /// <summary>
    /// 4-Slot Modular Toy Workshop blueprint aligned strictly with SEAMKEEP_MASTER_BIBLE:
    /// Core + Chassis + Locomotion + Utility (+ player custom name, sticker & thread color).
    /// </summary>
    [Serializable]
    public sealed class SeamToyBlueprintData
    {
        public string toyId = string.Empty;
        public string customName = string.Empty;
        public string corePartId = string.Empty;
        public string chassisPartId = string.Empty;
        public string locomotionPartId = string.Empty;
        public string utilityPartId = string.Empty;
        public string cosmeticStickerId = string.Empty;
        public string threadColorHex = "#E5B454";
    }

    /// <summary>
    /// Freeform Base Building placed furniture/station entry inside a SeamBaseBuildZone.
    /// </summary>
    [Serializable]
    public sealed class SeamPlacedBaseItemData
    {
        public string instanceId = string.Empty;
        public string propDefId = string.Empty;
        public string zoneId = "zone.bedroom";
        public float posX;
        public float posY;
        public float posZ;
        public float rotY;
        public float scale = 1.0f;

        public Vector3 Position
        {
            get => new Vector3(posX, posY, posZ);
            set
            {
                posX = value.x;
                posY = value.y;
                posZ = value.z;
            }
        }
    }

    /// <summary>
    /// Persistent roster entry for Bulu ("toy.bulu"), rescued Broken Toys, and recruited companions.
    /// </summary>
    [Serializable]
    public sealed class SeamToyRosterEntry
    {
        public string toyId = string.Empty;
        public string displayName = string.Empty;
        public string archetype = string.Empty;
        public string homeZoneId = "zone.bedroom";
        public SeamToyRole assignedRole = SeamToyRole.Rest;
        public bool isBroken;
        public bool isRestored;
        public int trustLevel = 1;

        public SeamToyRosterEntry Clone()
        {
            return new SeamToyRosterEntry
            {
                toyId = toyId,
                displayName = displayName,
                archetype = archetype,
                homeZoneId = homeZoneId,
                assignedRole = assignedRole,
                isBroken = isBroken,
                isRestored = isRestored,
                trustLevel = trustLevel
            };
        }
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
    /// Canonical Master ERD versioned JSON Save Data schema (v2 — Phase 4R-2.5 -> Phase 10).
    /// Uses exclusively permanent human-readable string IDs (never Unity instance IDs or scene indices)
    /// and supports automatic lossless v1 -> v2 forward migration.
    /// </summary>
    [Serializable]
    public sealed class SeamSaveData
    {
        public const int CurrentSchemaVersion = 2;
        public const string CanonBuluToyId = "toy.bulu";

        public int schemaVersion = CurrentSchemaVersion;
        public string activeHouseZoneId = "zone.bedroom";

        // Chapter-Driven Story & Atmosphere Progression (Acts I-V)
        public int storyChapterIndex = 1;
        public List<string> discoveredStoryBeats = new List<string>();

        // Living House Time Metadata
        public int currentDayIndex = 1;
        public string currentTimeOfDay = "Afternoon";
        public string currentWeather = "Clear";

        // Persistent World Weaving & Broken-Toy Sidequests (permanent socketId / flagId keys)
        public List<string> completedWorldFlags = new List<string>();

        // QuietMomentPerch -> Memory Sketchbook
        public List<string> discoveredQuietPerches = new List<string>();

        // ScrapCatalogItem inventory
        public List<SeamScrapEntry> scrapInventory = new List<SeamScrapEntry>();

        // 4-Slot Modular Toy Workshop blueprints (Core / Chassis / Locomotion / Utility)
        public List<SeamToyBlueprintData> toyBlueprints = new List<SeamToyBlueprintData>();

        // Freeform Base Building placed items ("MARKAS RAHASIA" Ajar-Drawer Hideout & Center Rug)
        public List<SeamPlacedBaseItemData> placedBaseItems = new List<SeamPlacedBaseItemData>();

        // Creature Toy Collector, Broken Toys & Bulu ("toy.bulu")
        public List<SeamToyRosterEntry> toyRoster = new List<SeamToyRosterEntry>();

        // Explicit Player Settings
        public SeamPlayerSettingsData settings = new SeamPlayerSettingsData();

        public void EnsureNonNullCollections()
        {
            if (string.IsNullOrWhiteSpace(activeHouseZoneId)) activeHouseZoneId = "zone.bedroom";
            if (storyChapterIndex < 1) storyChapterIndex = 1;
            if (discoveredStoryBeats == null) discoveredStoryBeats = new List<string>();
            if (currentDayIndex < 1) currentDayIndex = 1;
            if (string.IsNullOrWhiteSpace(currentTimeOfDay)) currentTimeOfDay = "Afternoon";
            if (string.IsNullOrWhiteSpace(currentWeather)) currentWeather = "Clear";
            if (completedWorldFlags == null) completedWorldFlags = new List<string>();
            if (discoveredQuietPerches == null) discoveredQuietPerches = new List<string>();
            if (scrapInventory == null) scrapInventory = new List<SeamScrapEntry>();
            if (toyBlueprints == null) toyBlueprints = new List<SeamToyBlueprintData>();
            if (placedBaseItems == null) placedBaseItems = new List<SeamPlacedBaseItemData>();
            if (toyRoster == null) toyRoster = new List<SeamToyRosterEntry>();
            if (settings == null) settings = new SeamPlayerSettingsData();

            for (int i = 0; i < placedBaseItems.Count; i++)
            {
                if (placedBaseItems[i] != null && placedBaseItems[i].scale <= 0.001f)
                {
                    placedBaseItems[i].scale = 1.0f;
                }
            }

            EnsureCanonBuluSeeded();
        }

        public void EnsureCanonBuluSeeded()
        {
            if (toyRoster == null) toyRoster = new List<SeamToyRosterEntry>();
            for (int i = 0; i < toyRoster.Count; i++)
            {
                if (toyRoster[i] != null && string.Equals(toyRoster[i].toyId, CanonBuluToyId, StringComparison.OrdinalIgnoreCase))
                {
                    return;
                }
            }

            toyRoster.Add(CreateDefaultBuluRosterEntry());
        }

        public static SeamToyRosterEntry CreateDefaultBuluRosterEntry()
        {
            return new SeamToyRosterEntry
            {
                toyId = CanonBuluToyId,
                displayName = "Bulu",
                archetype = "PlushGuardian",
                homeZoneId = "zone.bedroom",
                assignedRole = SeamToyRole.Rest,
                isBroken = true,   // Loose seam awaiting Phase 4B-3 hand-stitching!
                isRestored = false,
                trustLevel = 1
            };
        }
    }
}
