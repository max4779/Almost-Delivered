using AlmostDelivered.Gameplay.Payload;
using UnityEngine;

namespace AlmostDelivered.Gameplay.Support
{
    public readonly struct MissionRewardBreakdown
    {
        public MissionRewardBreakdown(int delivery, int objectives, int evacuation)
        {
            Delivery = delivery;
            Objectives = objectives;
            Evacuation = evacuation;
        }

        public int Delivery { get; }
        public int Objectives { get; }
        public int Evacuation { get; }
        public int Total => Delivery + Objectives + Evacuation;
    }

    /// <summary>One team result, calculated independently for each participating account.</summary>
    public static class MissionRewardPolicy
    {
        public const int DeliveryCredits = 20;
        public const int ObjectiveCredits = 6;
        public const int MaximumEvacuationCredits = 8;
        public const int MaximumObjectives = 2;

        public static MissionRewardBreakdown Calculate(PayloadMissionPhase phase,
            int completedObjectives, float routeProgress)
        {
            if (phase == PayloadMissionPhase.Completed)
                return new MissionRewardBreakdown(DeliveryCredits,
                    Mathf.Clamp(completedObjectives, 0, MaximumObjectives) * ObjectiveCredits, 0);
            if (phase == PayloadMissionPhase.Escaped && routeProgress >= .5f)
                return new MissionRewardBreakdown(0, 0,
                    Mathf.Clamp(Mathf.FloorToInt(routeProgress * MaximumEvacuationCredits),
                        0, MaximumEvacuationCredits));
            return new MissionRewardBreakdown(0, 0, 0);
        }
    }
}
