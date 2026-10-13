using System.Collections.Generic;
using UnityEngine;

namespace Vesper.Platform
{
    public class PlatformOutputBroadcaster : MonoBehaviour, IPlatformOutput
    {
        [SerializeField] private MonoBehaviour[] outputs = new MonoBehaviour[0];

        private readonly List<IPlatformOutput> resolved = new List<IPlatformOutput>();

        private void OnValidate()
        {
            for (int i = 0; i < outputs.Length; i++)
            {
                MonoBehaviour candidate = outputs[i];
                if (candidate == null || (candidate is IPlatformOutput && candidate != this))
                    continue;

                IPlatformOutput found = null;
                foreach (IPlatformOutput component in candidate.GetComponents<IPlatformOutput>())
                {
                    if (!ReferenceEquals(component, this))
                    {
                        found = component;
                        break;
                    }
                }

                outputs[i] = found as MonoBehaviour;
                if (outputs[i] == null)
                    Debug.LogWarning($"[PlatformOutputBroadcaster] Элемент {i}: на объекте нет выхода IPlatformOutput (кроме самой рассылки).", this);
            }
        }

        private void Awake()
        {
            resolved.Clear();
            foreach (MonoBehaviour candidate in outputs)
            {
                if (candidate == null)
                    continue;

                if (candidate == this || candidate is not IPlatformOutput output)
                {
                    Debug.LogWarning($"[PlatformOutputBroadcaster] Пропущен элемент {candidate.name}: это не выход платформы или сама рассылка.", this);
                    continue;
                }

                if (!resolved.Contains(output))
                    resolved.Add(output);
            }

            if (resolved.Count == 0)
                Debug.LogWarning("[PlatformOutputBroadcaster] Список выходов пуст: команды никуда не уйдут.", this);
        }

        public void SetTargetTilt(float pitchDegrees, float rollDegrees)
        {
            foreach (IPlatformOutput output in resolved)
            {
                if (output is MonoBehaviour behaviour && (behaviour == null || !behaviour.isActiveAndEnabled))
                    continue;

                output.SetTargetTilt(pitchDegrees, rollDegrees);
            }
        }
    }
}
