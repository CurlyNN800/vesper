using UnityEngine;

namespace Vesper.Level
{
    // Углы в градусах, знаки как у платформы: + нос вверх, + крен вправо (правый рельс ниже).
    public struct TrackTilt
    {
        // Полный тангаж: уклон пути + неровности.
        public float pitch;
        public float roll;
        // Только уклон трассы (подъём к базе ≈ +3–4°).
        public float gradePitch;
        // Только неровности (просадки, горбы, стыки), обычно в пределах ±1–2°.
        public float bumpPitch;
        // Вертикальное смещение от неровностей, м (+ вверх).
        public float heave;
        // Сила неровностей в этом месте, 0–1.
        public float roughness;

        public override string ToString() => $"тангаж {pitch:+0.00;-0.00}° (неровности {bumpPitch:+0.00;-0.00}°), крен {roll:+0.00;-0.00}°";
    }

    public interface ITrackSurface
    {
        // Путь в точке: тангаж и крен рельсов на глобальной дистанции.
        TrackTilt SampleTrack(float globalDistance);

        // Дрезина сейчас: как она легла на рельсы двумя осями.
        TrackTilt Tilt { get; }

        // Наклон дрезины только от неровностей, без уклона трассы.
        float LocalPitch { get; }

        float LocalRoll { get; }

        float GlobalDistance { get; }
    }

    // Точка входа для слоя «событие → наклон»: TrackSurface.Active.Tilt и т.д. Сюда ничего не отправляют — только читают.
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
