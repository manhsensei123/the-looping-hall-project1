using UnityEngine;

namespace TheLoopingHall.Environment
{
    /// <summary>
    /// Marks a distinct hospital wing/room for exploration, future looping mechanics,
    /// and automated spatial validation.
    /// </summary>
    public class HospitalZoneMarker : MonoBehaviour
    {
        public string zoneName;
        public string zoneType;
        public RectInt tileBounds;
        public bool isLoopingCandidate;
        public bool isRestricted;
    }
}
