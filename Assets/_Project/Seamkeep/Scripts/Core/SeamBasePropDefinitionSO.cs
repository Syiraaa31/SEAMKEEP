using Seamkeep.Core.Save;
using UnityEngine;

namespace Seamkeep.Core
{
    /// <summary>
    /// Authoritative ScriptableObject catalog entry for Freeform Base Building items
    /// placed inside SeamBaseBuildZone areas (Ajar-Drawer "MARKAS RAHASIA" Hideout & Center Rug).
    /// </summary>
    [CreateAssetMenu(fileName = "SeamBasePropDefinition", menuName = "Seamkeep/Base/Base Prop Definition")]
    public sealed class SeamBasePropDefinitionSO : ScriptableObject
    {
        [Header("Permanent ERD Identity")]
        [Tooltip("Permanent human-readable key (e.g. 'baseprop.sponge_bed', 'baseprop.button_lantern').")]
        public string propDefId = "baseprop.sponge_bed";
        public string displayName = "Sponge Quilt Bed";
        public string category = "Comfort";

        [Header("10x Toy-Scale Footprint & NavMesh Carving")]
        public Vector3 footprintSize = new Vector3(1.20f, 0.65f, 1.40f);
        public bool carvesNavMesh = true;
        public int comfortScoreBonus = 5;

        [Header("Visual Prefab & Household Scrap Recipe")]
        public GameObject prefab;
        public SeamScrapEntry[] scrapCosts;
    }
}
