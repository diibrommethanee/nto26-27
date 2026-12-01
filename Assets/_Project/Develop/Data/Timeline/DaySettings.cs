using UnityEngine;

namespace _Project.Develop.Data.Timeline
{
    [CreateAssetMenu(menuName = "Configs/Timeline/Day Settings")]
    public class DaySettings : ScriptableObject
    {
        [Min(1)] public int startingMinutes = 660;
        [Min(1)] public int minutesPerPhase = 120;
        [Min(1)] public int dialogueCostMinutes = 35;
        [Min(1)] public int abilityCostMinutes = 18;
        [Min(1)] public int pickupCostMinutes = 5;
        [Min(1)] public int traceCostMinutes = 8;
    }
}
