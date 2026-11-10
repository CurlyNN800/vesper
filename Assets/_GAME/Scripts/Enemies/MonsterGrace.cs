using UnityEngine;

namespace Vesper.Enemies
{
    public static class MonsterGrace
    {
        public const float Seconds = 8f;
        public const float Radius = 10f;

        private static float until = float.NegativeInfinity;

        public static bool Active => Time.time < until;

        public static float Remaining => Mathf.Max(0f, until - Time.time);

        public static void Arm(float seconds = Seconds)
        {
            until = Mathf.Max(until, Time.time + seconds);
            Debug.Log($"[MonsterGrace] {seconds:0} с без атак, монстры не ближе {Radius:0} м");
        }

        public static void Clear() => until = float.NegativeInfinity;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => until = float.NegativeInfinity;
    }
}
