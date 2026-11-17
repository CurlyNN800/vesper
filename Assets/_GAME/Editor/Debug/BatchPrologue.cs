using System;
using UnityEditor;
using UnityEngine;
using Vesper.Cutscenes;

namespace Vesper.EditorDebug
{
    [InitializeOnLoad]
    internal static class BatchPrologue
    {
        public static bool WithPrologue => Array.IndexOf(Environment.GetCommandLineArgs(), "-withPrologue") >= 0;

        static BatchPrologue()
        {
            if (!Application.isBatchMode)
                return;
            EditorApplication.playModeStateChanged += change =>
            {
                if (change == PlayModeStateChange.EnteredPlayMode)
                    VideoCutscene.SkipOnStart = !WithPrologue;
            };
        }
    }
}
