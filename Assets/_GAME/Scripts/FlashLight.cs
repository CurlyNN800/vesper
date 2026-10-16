using UnityEngine;

public class FlashLight: MonoBehaviour
{
    [SerializeField] private Light beam;
    public void Toggle()
    {
        beam.enabled = !beam.enabled;
    }
}