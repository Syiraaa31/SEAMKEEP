using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

namespace Seamkeep.Core.Save
{
    /// <summary>
    /// Versioned, corruption-safe JSON Save/Load service for SEAMKEEP.
    /// Writes atomically via slot_{n}.json.tmp -> rolling slot_{n}.json.bak -> slot_{n}.json,
    /// falls back cleanly to .bak if primary is corrupted, and maintains O(1) 0-GC flag queries.
    /// </summary>
    public sealed class SeamSaveService
    {
        private static readonly Encoding Utf8NoBom = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);

        private readonly string _saveDirectory;
        private readonly HashSet<string> _flagLookup = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<string> _perchLookup = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        public SeamSaveData CurrentData { get; private set; }
        public string SaveDirectory => _saveDirectory;
        public int ActiveSlotIndex { get; private set; } = 0;

        public SeamSaveService(string customSaveDirectory = null)
        {
            _saveDirectory = string.IsNullOrWhiteSpace(customSaveDirectory)
                ? Path.Combine(Application.persistentDataPath, "SeamkeepSaves")
                : customSaveDirectory;
            ResetInMemoryState();
        }

        public string GetSlotPath(int slot) => Path.Combine(_saveDirectory, $"slot_{slot}.json");
        public string GetSlotTempPath(int slot) => Path.Combine(_saveDirectory, $"slot_{slot}.json.tmp");
        public string GetSlotBackupPath(int slot) => Path.Combine(_saveDirectory, $"slot_{slot}.json.bak");

        public bool SaveSlot(int slot)
        {
            if (slot < 0)
            {
                Debug.LogError($"[SeamSaveService] Invalid save slot index: {slot}");
                return false;
            }

            try
            {
                Directory.CreateDirectory(_saveDirectory);
                CurrentData.schemaVersion = SeamSaveData.CurrentSchemaVersion;
                CurrentData.EnsureNonNullCollections();

                string json = JsonUtility.ToJson(CurrentData, prettyPrint: true);
                if (string.IsNullOrWhiteSpace(json))
                {
                    Debug.LogError("[SeamSaveService] JSON serialization produced empty output.");
                    return false;
                }

                string primaryPath = GetSlotPath(slot);
                string tempPath = GetSlotTempPath(slot);
                string backupPath = GetSlotBackupPath(slot);

                // 1. Atomic temp write
                File.WriteAllText(tempPath, json, Utf8NoBom);
                if (!File.Exists(tempPath) || new FileInfo(tempPath).Length == 0)
                {
                    Debug.LogError($"[SeamSaveService] Temp save file verification failed: '{tempPath}'");
                    return false;
                }

                // 2. Rotate existing primary -> .bak safely
                if (File.Exists(primaryPath))
                {
                    File.Copy(primaryPath, backupPath, overwrite: true);
                }

                // 3. Promote .tmp -> primary cleanly (works across Windows/POSIX without leaving gaps)
                if (File.Exists(primaryPath))
                {
                    File.Replace(tempPath, primaryPath, backupPath, ignoreMetadataErrors: true);
                }
                else
                {
                    File.Move(tempPath, primaryPath);
                }

                ActiveSlotIndex = slot;
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogError($"[SeamSaveService] Failed to save slot {slot}: {ex.Message}");
                return false;
            }
        }

        public bool LoadSlot(int slot)
        {
            if (slot < 0)
            {
                Debug.LogError($"[SeamSaveService] Invalid load slot index: {slot}");
                return false;
            }

            string primaryPath = GetSlotPath(slot);
            string backupPath = GetSlotBackupPath(slot);

            if (TryReadSaveFile(primaryPath, out SeamSaveData loadedPrimary))
            {
                AdoptLoadedData(loadedPrimary, slot);
                return true;
            }

            if (TryReadSaveFile(backupPath, out SeamSaveData loadedBackup))
            {
                Debug.LogWarning($"[SeamSaveService] Primary save slot {slot} unreadable/missing; recovered cleanly from backup '{backupPath}'.");
                AdoptLoadedData(loadedBackup, slot);
                return true;
            }

            ResetInMemoryState();
            ActiveSlotIndex = slot;
            return false;
        }

        public void DeleteSlotFiles(int slot)
        {
            TryDeleteFile(GetSlotPath(slot));
            TryDeleteFile(GetSlotTempPath(slot));
            TryDeleteFile(GetSlotBackupPath(slot));
        }

        public bool HasFlag(string id)
        {
            if (string.IsNullOrWhiteSpace(id)) return false;
            return _flagLookup.Contains(id.Trim());
        }

        public bool SetFlag(string id, bool value)
        {
            if (string.IsNullOrWhiteSpace(id)) return false;
            string normalized = id.Trim();

            if (value)
            {
                if (!_flagLookup.Add(normalized)) return false;
                CurrentData.completedWorldFlags.Add(normalized);
            }
            else
            {
                if (!_flagLookup.Remove(normalized)) return false;
                for (int i = CurrentData.completedWorldFlags.Count - 1; i >= 0; i--)
                {
                    if (string.Equals(CurrentData.completedWorldFlags[i], normalized, StringComparison.OrdinalIgnoreCase))
                    {
                        CurrentData.completedWorldFlags.RemoveAt(i);
                    }
                }
            }

            SeamEventBus.Publish(new SeamWorldFlagChangedEvent(normalized, value));
            return true;
        }

        public int AddScrap(string id, int amount)
        {
            if (string.IsNullOrWhiteSpace(id) || amount == 0) return GetScrapCount(id);
            string normalized = id.Trim();

            SeamScrapEntry existing = null;
            for (int i = 0; i < CurrentData.scrapInventory.Count; i++)
            {
                if (string.Equals(CurrentData.scrapInventory[i].scrapId, normalized, StringComparison.OrdinalIgnoreCase))
                {
                    existing = CurrentData.scrapInventory[i];
                    break;
                }
            }

            if (existing == null)
            {
                int clamped = Mathf.Max(0, amount);
                existing = new SeamScrapEntry { scrapId = normalized, quantity = clamped };
                CurrentData.scrapInventory.Add(existing);
            }
            else
            {
                existing.quantity = Mathf.Max(0, existing.quantity + amount);
            }

            SeamEventBus.Publish(new SeamScrapCollectedEvent(normalized, existing.quantity));
            return existing.quantity;
        }

        public int GetScrapCount(string id)
        {
            if (string.IsNullOrWhiteSpace(id)) return 0;
            string normalized = id.Trim();
            for (int i = 0; i < CurrentData.scrapInventory.Count; i++)
            {
                if (string.Equals(CurrentData.scrapInventory[i].scrapId, normalized, StringComparison.OrdinalIgnoreCase))
                {
                    return CurrentData.scrapInventory[i].quantity;
                }
            }
            return 0;
        }

        public bool RecordQuietPerch(string id)
        {
            if (string.IsNullOrWhiteSpace(id)) return false;
            string normalized = id.Trim();
            if (!_perchLookup.Add(normalized)) return false;
            CurrentData.discoveredQuietPerches.Add(normalized);
            return true;
        }

        public bool HasDiscoveredQuietPerch(string id)
        {
            if (string.IsNullOrWhiteSpace(id)) return false;
            return _perchLookup.Contains(id.Trim());
        }

        public void SaveToyBlueprint(SeamToyBlueprintData bp)
        {
            if (bp == null || string.IsNullOrWhiteSpace(bp.toyId)) return;

            for (int i = 0; i < CurrentData.toyBlueprints.Count; i++)
            {
                if (string.Equals(CurrentData.toyBlueprints[i].toyId, bp.toyId, StringComparison.OrdinalIgnoreCase))
                {
                    CurrentData.toyBlueprints[i] = bp;
                    return;
                }
            }

            CurrentData.toyBlueprints.Add(bp);
        }

        public void ApplySettings(SeamPlayerSettingsData newSettings)
        {
            if (newSettings == null) return;
            CurrentData.settings = newSettings.Clone();
            ApplyRuntimeSettings(CurrentData.settings);
        }

        public void ResetInMemoryState()
        {
            CurrentData = new SeamSaveData();
            CurrentData.EnsureNonNullCollections();
            RebuildLookupCaches();
        }

        public static void ApplyRuntimeSettings(SeamPlayerSettingsData s)
        {
            if (s == null) return;
            SeamkeepFrameRateConfig.ApplyMode(s.frameRateMode);
            SeamkeepFrameRateConfig.SetSubtleMotionBlur(s.enableSubtleMotionBlur);
            AudioListener.volume = Mathf.Clamp01(s.masterVolume);

            SeamEventBus.Publish(new SeamSettingsChangedEvent(
                s.frameRateMode,
                s.dofMode,
                s.enableSubtleMotionBlur,
                s.masterVolume,
                s.musicVolume,
                s.sfxVolume));
        }

        private void AdoptLoadedData(SeamSaveData loaded, int slot)
        {
            loaded.EnsureNonNullCollections();
            CurrentData = loaded;
            ActiveSlotIndex = slot;
            RebuildLookupCaches();
            ApplyRuntimeSettings(CurrentData.settings);
        }

        private void RebuildLookupCaches()
        {
            _flagLookup.Clear();
            for (int i = 0; i < CurrentData.completedWorldFlags.Count; i++)
            {
                string f = CurrentData.completedWorldFlags[i];
                if (!string.IsNullOrWhiteSpace(f)) _flagLookup.Add(f.Trim());
            }

            _perchLookup.Clear();
            for (int i = 0; i < CurrentData.discoveredQuietPerches.Count; i++)
            {
                string p = CurrentData.discoveredQuietPerches[i];
                if (!string.IsNullOrWhiteSpace(p)) _perchLookup.Add(p.Trim());
            }
        }

        private static bool TryReadSaveFile(string path, out SeamSaveData data)
        {
            data = null;
            if (!File.Exists(path)) return false;

            try
            {
                string json = File.ReadAllText(path, Utf8NoBom);
                if (string.IsNullOrWhiteSpace(json) || json.TrimStart()[0] != '{')
                {
                    return false;
                }

                SeamSaveData parsed = JsonUtility.FromJson<SeamSaveData>(json);
                if (parsed == null || parsed.schemaVersion < 1)
                {
                    return false;
                }

                parsed.EnsureNonNullCollections();
                data = parsed;
                return true;
            }
            catch
            {
                return false;
            }
        }

        private static void TryDeleteFile(string path)
        {
            try
            {
                if (File.Exists(path)) File.Delete(path);
            }
            catch
            {
                // Best-effort cleanup for temp/test slots
            }
        }
    }
}
