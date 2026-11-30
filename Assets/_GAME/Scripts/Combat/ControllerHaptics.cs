using System;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Haptics;
using Vesper.Cutscenes;
using Vesper.Enemies;
using Vesper.Level;
using Vesper.Turret;

namespace Vesper.Combat
{
    public class ControllerHaptics : MonoBehaviour
    {
        public enum Kind
        {
            TurretShot,
            PlayerHit,
            MutantDeath,
            LeverPush,
            FinaleShot,
            Heartbeat,
            DarkHour,
            Brake,
            PistolShot
        }

        [Serializable]
        private struct Pulse
        {
            [Range(0f, 1f)] public float amplitude;
            [Min(0.01f)] public float duration;
        }

        [SerializeField] private Pulse turretShot = new Pulse { amplitude = 0.35f, duration = 0.05f };
        [SerializeField] private Pulse playerHit = new Pulse { amplitude = 0.9f, duration = 0.25f };
        [SerializeField] private Pulse mutantDeath = new Pulse { amplitude = 0.6f, duration = 0.15f };
        [SerializeField] private Pulse leverPush = new Pulse { amplitude = 0.4f, duration = 0.12f };
        [SerializeField] private Pulse finaleShot = new Pulse { amplitude = 1f, duration = 0.5f };
        [SerializeField] private Pulse heartbeat = new Pulse { amplitude = 0.12f, duration = 0.09f };
        [SerializeField] private Pulse darkHour = new Pulse { amplitude = 0.8f, duration = 0.5f };
        [SerializeField] private Pulse brake = new Pulse { amplitude = 0.15f, duration = 0.06f };
        [SerializeField] private Pulse pistolShot = new Pulse { amplitude = 0.7f, duration = 0.07f };

        [Tooltip("Дальше этого расстояния смерть мутанта не ощущается, м")]
        [SerializeField, Min(0.5f)] private float mutantRadius = 6f;

        private readonly int[] counts = new int[Enum.GetValues(typeof(Kind)).Length];

        public static ControllerHaptics Instance { get; private set; }

        public float LastAmplitude { get; private set; }

        public int CountOf(Kind kind) => counts[(int)kind];

        private void Awake() => Instance = this;

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }

        private void OnEnable()
        {
            DraisineTurret.TurretFired += OnTurretFired;
            PlayerHealth.PlayerHit += OnPlayerHit;
            Mutant.Died += OnMutantDied;
            DrivingEvents.LeverPushed += OnLeverPushed;
            CutsceneEvents.FinaleShot += OnFinaleShot;
            CutsceneEvents.Heartbeat += OnHeartbeat;
            Pistol.PistolFired += OnPistolFired;
        }

        private void OnDisable()
        {
            DraisineTurret.TurretFired -= OnTurretFired;
            PlayerHealth.PlayerHit -= OnPlayerHit;
            Mutant.Died -= OnMutantDied;
            DrivingEvents.LeverPushed -= OnLeverPushed;
            CutsceneEvents.FinaleShot -= OnFinaleShot;
            CutsceneEvents.Heartbeat -= OnHeartbeat;
            Pistol.PistolFired -= OnPistolFired;
        }

        private void OnTurretFired(TurretShot shot) => Send(Kind.TurretShot, turretShot, 1f);

        private void OnPlayerHit(PlayerHitInfo hit) => Send(Kind.PlayerHit, playerHit, Mathf.Lerp(0.5f, 1f, hit.strength));

        private void OnMutantDied(Mutant mutant)
        {
            var camera = Camera.main;
            if (camera == null)
                return;
            var distance = Vector3.Distance(camera.transform.position, mutant.transform.position);
            if (distance <= mutantRadius)
                Send(Kind.MutantDeath, mutantDeath, Mathf.Lerp(1f, 0.3f, distance / mutantRadius));
        }

        private void OnPistolFired(PistolShot shot)
        {
            var hand = shot.hand == GloveHand.Left ? HapticsUtility.Controller.Left : shot.hand == GloveHand.Right ? HapticsUtility.Controller.Right : HapticsUtility.Controller.Both;
            Send(Kind.PistolShot, pistolShot, 1f, hand);
        }

        private void OnLeverPushed(float impulse) => Send(Kind.LeverPush, leverPush, Mathf.Clamp(impulse, 0.5f, 1f));

        private void OnFinaleShot(string id) => Send(Kind.FinaleShot, finaleShot, 1f);

        private void OnHeartbeat(string id) => Send(Kind.Heartbeat, heartbeat, 1f);

        public void Rumble(float strength) => Send(Kind.DarkHour, darkHour, strength);

        public void Brake(float strength) => Send(Kind.Brake, brake, strength);

        private void Send(Kind kind, Pulse pulse, float scale, HapticsUtility.Controller hand = HapticsUtility.Controller.Both)
        {
            var amplitude = Mathf.Clamp01(pulse.amplitude * scale * HapticsSettings.Strength);
            if (amplitude <= 0f)
                return;
            counts[(int)kind]++;
            LastAmplitude = amplitude;
            HapticsUtility.SendHapticImpulse(amplitude, pulse.duration, hand);
        }
    }
}
