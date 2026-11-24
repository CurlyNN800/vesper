using System.Collections;
using UnityEditor;
using UnityEngine;
using Vesper.Audio;

namespace Vesper.EditorDebug
{
    [InitializeOnLoad]
    internal static class SmokeAudio
    {
        private static readonly string[] Ids =
        {
            "amb_forest", "amb_metro", "amb_base", "amb_dark", "draisine_roll", "rail_joint", "lever", "draisine_hit",
            "growl", "mutant_attack", "mutant_die", "mutant_hit", "hit", "struggle", "paper", "paper_close",
            "step_gravel", "step_concrete", "overheat", "weapon_switch", "turret_ready", "flashlight", "radio_dock",
            "mount", "dismount", "tree_creak", "howl", "owl", "distant_metal", "distant_growl", "dark_start", "fail", "siren"
        };

        static SmokeAudio() => SmokeProbe.Register(Sounds);

        private static IEnumerator Sounds(SmokeProbe.SmokeContext c)
        {
            foreach (var id in Ids)
            {
                var clip = AudioManager.Has(id) ? AudioManager.ClipFor(id) : null;
                c.Check(clip != null && clip.length > 0.05f && clip.frequency >= 44100, $"Звук {id}: {(clip != null ? $"{clip.length:0.00} с, {clip.frequency} Гц, каналов {clip.channels}" : "нет файла")}");
            }

            var scape = Object.FindFirstObjectByType<Soundscape>();
            c.Check(scape != null && scape.Joints > 0, $"Soundscape: стыков {(scape != null ? scape.Joints : -1)}, шагов {(scape != null ? scape.Steps : -1)}, фон {(scape != null ? scape.CurrentBed : "нет")}");
            yield return null;
        }
    }
}
