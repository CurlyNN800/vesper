using UnityEngine;

namespace Vesper.Level
{
    public struct TrackTilt
    {
        public float pitch;
        public float roll;
        public float gradePitch;
        public float bumpPitch;
        public float heave;
        public float roughness;

        public override string ToString() => $"тангаж {pitch:+0.00;-0.00}° (неровности {bumpPitch:+0.00;-0.00}°), крен {roll:+0.00;-0.00}°";
    }

    public interface ITrackSurface
    {
        TrackTilt SampleTrack(float globalDistance);

        TrackTilt Tilt { get; }

        float LocalPitch { get; }

        float LocalRoll { get; }

        float GlobalDistance { get; }
    }

    public static class TrackSurface
    {
        public static ITrackSurface Active { get; private set; }

        public static void Register(ITrackSurface surface) => Active = surface;

        public static void Unregister(ITrackSurface surface)
        {
            if (ReferenceEquals(Active, surface))
                Active = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Active = null;
    }
}
