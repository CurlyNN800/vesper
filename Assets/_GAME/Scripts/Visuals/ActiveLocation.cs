using UnityEngine;
using UnityEngine.SceneManagement;

namespace Vesper.Visuals
{
    internal static class ActiveLocation
    {
        private static Scene scene;
        private static string name;

        public static string Name
        {
            get
            {
                var active = SceneManager.GetActiveScene();
                if (name == null || active != scene)
                {
                    scene = active;
                    name = active.name ?? "";
                }

                return name;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            scene = default;
            name = null;
        }
    }
}
