using System.Collections.Generic;
using UnityEngine;

namespace AlmostDelivered.Gameplay
{
    /// <summary>Keeps the simulation paused while any local full-screen menu needs it.</summary>
    public static class MissionSimulationPause
    {
        private static readonly HashSet<object> Owners = new HashSet<object>();
        private static float previousScale = 1f;

        public static void Acquire(object owner)
        {
            if (owner == null || !Owners.Add(owner)) return;
            if (Owners.Count == 1) previousScale = Time.timeScale;
            Time.timeScale = 0f;
        }

        public static void Release(object owner)
        {
            if (owner == null || !Owners.Remove(owner) || Owners.Count != 0) return;
            Time.timeScale = previousScale;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset()
        {
            Owners.Clear();
            previousScale = 1f;
        }
    }
}
