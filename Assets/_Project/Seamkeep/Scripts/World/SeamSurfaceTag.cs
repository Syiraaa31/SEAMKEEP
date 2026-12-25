using UnityEngine;

namespace Seamkeep.World
{
    public enum SeamSurfaceKind
    {
        Wood = 0,
        Rug = 1,
        Cardboard = 2,
        Cloth = 3,
        Paper = 4
    }

    public enum SeamkeepMoodKind
    {
        Morning = 0,
        Evening = 1,
        Night = 2,
        Rain = 3
    }

    /// <summary>
    /// Lightweight surface material marker attached to walkable Bedroom/House colliders
    /// so SeamDollFoleyAudio resolves surface-matched footsteps with 0 B/frame GC.
    /// </summary>
    public sealed class SeamSurfaceTag : MonoBehaviour
    {
        [SerializeField] private SeamSurfaceKind surfaceKind = SeamSurfaceKind.Wood;

        public SeamSurfaceKind SurfaceKind
        {
            get => surfaceKind;
            set => surfaceKind = value;
        }
    }
}
