using UnityEngine;
namespace Vesper.Level
{
    public class LeverPump : MonoBehaviour
    {
        [SerializeField] private Transform pivot;
        [SerializeField] private float minAngle = -20f;
        [SerializeField] private float maxAngle = 20f;
        [SerializeField] private float nowAngle;
        [SerializeField] private Transform hand;

        private void Update()
        {
            var toHand = hand.position - pivot.position;
            if (pivot.parent != null) 
                toHand = pivot.parent.InverseTransformDirection(toHand);


            nowAngle = Mathf.Atan2(toHand.y, toHand.z) * Mathf.Rad2Deg;

            nowAngle = Mathf.Clamp(nowAngle, minAngle, maxAngle);
            pivot.localRotation = Quaternion.Euler(nowAngle, 0f, 0f);
            
        }
    }
}