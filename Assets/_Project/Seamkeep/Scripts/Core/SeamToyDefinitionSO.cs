using UnityEngine;

namespace Seamkeep.Core
{
    /// <summary>
    /// Authoritative ScriptableObject catalog definition for a canon plush/toy companion (e.g. Bulu)
    /// or rescued Broken Toy ("1 broken toy = 1 unique story = 1 roster recruitment").
    /// </summary>
    [CreateAssetMenu(fileName = "SeamToyDefinition", menuName = "Seamkeep/Toys/Toy Definition")]
    public sealed class SeamToyDefinitionSO : ScriptableObject
    {
        [Header("Permanent ERD Identity")]
        [Tooltip("Permanent human-readable key (e.g. 'toy.bulu', 'toy.clockwork_beetle').")]
        public string toyId = "toy.bulu";
        public string displayName = "Bulu";
        public string archetype = "PlushGuardian";
        public string homeZoneId = "zone.bedroom";

        [Header("Initial Story & Routine State")]
        public SeamToyRole defaultRole = SeamToyRole.Rest;
        public bool startsBroken = true;
        [Min(0)]
        public int initialTrustLevel = 1;

        [Header("Default 4-Slot Modular Loadout (Optional for Crafted/Hybrid Toys)")]
        public string defaultCorePartId = string.Empty;
        public string defaultChassisPartId = string.Empty;
        public string defaultLocomotionPartId = string.Empty;
        public string defaultUtilityPartId = string.Empty;

        [Header("10x Toy-Scale Locomotion & Interdependence")]
        [Min(0.1f)]
        public float moveSpeed = 2.20f;
        [Min(0.1f)]
        public float stoppingDistance = 0.85f;
        [Min(0)]
        public int scrapCarryCapacity = 3;
    }
}
