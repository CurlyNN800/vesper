using UnityEngine;
using Vesper.Level;
using UnityEngine.InputSystem;

public class Draisine : MonoBehaviour, ITrackProgress
{
    [SerializeField] private float PowerPush = 1f;
    [SerializeField] private float SimpleFriction = 0.3f;
    [SerializeField] private float BrakeFriction = 3f;
    [SerializeField] private float MaxSpeed = 13f;



    private float distance;
    public float GlobalDistance => distance;
    private float speed;
    public float Speed => speed;
    public void PlaceAt(float newDistance)
    {

    }
    public void Push()
    {
        speed += PowerPush;
    }
    private void Update()
    {
        if (Keyboard.current.pKey.wasPressedThisFrame) Push(); 
        float friction;
        if (Keyboard.current.endKey.isPressed)
            friction = BrakeFriction;
        else friction = SimpleFriction;

        speed -= friction * Time.deltaTime;
        speed = Mathf.Clamp(speed, 0, MaxSpeed);
        Debug.Log(speed);
    }
}
