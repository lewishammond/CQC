using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;

[DefaultExecutionOrder(-1000)]
public class PlayerMovement : MonoBehaviour
{

    private Rigidbody rb;
    private Vector3 moveDirection;
    private float moveSpeed = 4f;

    void Awake()
    {
        StandaloneInputModule[] legacyModules = FindObjectsByType<StandaloneInputModule>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        foreach (StandaloneInputModule legacyModule in legacyModules)
        {
            EventSystem eventSystem = legacyModule.GetComponent<EventSystem>();
            Destroy(legacyModule);
            if (eventSystem != null && eventSystem.GetComponent<InputSystemUIInputModule>() == null)
            {
                eventSystem.gameObject.AddComponent<InputSystemUIInputModule>();
            }
        }
    }

    // Use this for initialization
    void Start()
    {
        rb = GetComponent<Rigidbody>();
    }
    // Update is called once per frame
    void Update()
    {
        Vector2 keyboardInput = Vector2.zero;
        if (Keyboard.current != null)
        {
            keyboardInput = new Vector2(
                (Keyboard.current.dKey.isPressed ? 1f : 0f) - (Keyboard.current.aKey.isPressed ? 1f : 0f),
                (Keyboard.current.wKey.isPressed ? 1f : 0f) - (Keyboard.current.sKey.isPressed ? 1f : 0f));
        }

        Vector2 gamepadInput = Gamepad.current != null ? Gamepad.current.leftStick.ReadValue() : Vector2.zero;
        Vector2 input = gamepadInput.sqrMagnitude > keyboardInput.sqrMagnitude ? gamepadInput : keyboardInput;
        moveDirection = new Vector3(input.x, 0, input.y);

        if (moveDirection == Vector3.zero)
        {
            rb.linearVelocity = new Vector3(0, Mathf.Clamp(rb.linearVelocity.y, -5, 5), 0);
            return;
        }

        transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(moveDirection), 0.15F);
        moveDirection = new Vector3(moveDirection.x * moveSpeed, Mathf.Clamp(rb.linearVelocity.y, -5, 5), moveDirection.z * moveSpeed);
        rb.linearVelocity = moveDirection;

    }
}
