using UnityEditor;
using UnityEngine;

namespace Vesper.EditorDebug
{
    [InitializeOnLoad]
    internal static class BatchMute
    {
        static BatchMute()
        {
            if (!Application.isBatchMode)
                return;
            AudioListener.volume = 0f;
            EditorApplication.playModeStateChanged += _ => AudioListener.volume = 0f;
            EditorApplication.update += () => AudioListener.volume = 0f;
        }
    }
}
