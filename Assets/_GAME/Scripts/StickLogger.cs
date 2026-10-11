using UnityEngine;
using UnityEngine.InputSystem;

public class StickLogger : MonoBehaviour
{
    [SerializeField] private InputActionReference moveAction; 
    void Update()
    {
        Vector2 stick = moveAction.action.ReadValue<Vector2>();
        if(stick.magnitude > 0.1f)
            Debug.Log(stick);
    }
}
