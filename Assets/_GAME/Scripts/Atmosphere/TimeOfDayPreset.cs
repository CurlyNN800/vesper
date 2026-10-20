using UnityEngine;

namespace Vesper.Atmosphere
{
    [CreateAssetMenu(fileName = "TimeOfDay", menuName = "Vesper/Time Of Day Preset")]
    public class TimeOfDayPreset : ScriptableObject
    {
        public AtmosphereValues values = AtmosphereValues.Default;
    }
}
