using UnityEngine;
namespace Vesper.Level
{
    public class LeverPump : MonoBehaviour
    {
        [SerializeField] private Transform pivot;
        [SerializeField] private float minAngle = -20f;
        [SerializeField] private float maxAngle = 20f;
        [SerializeField] private float nowAngle;
        private void Update()
        {
            nowAngle = Mathf.Clamp(nowAngle, minAngle, maxAngle);
            pivot.localRotation = Quaternion.Euler(nowAngle, 0f, 0f);
        }
    }
}