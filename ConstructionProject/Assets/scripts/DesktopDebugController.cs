using UnityEngine;
using UnityEngine.InputSystem;
using Unity.Netcode;

public class DesktopDebugController : NetworkBehaviour
{
    public float speed = 5f;
    public float lookSpeed = 2f;

    private float rotationX = 0f;
    private float rotationY = 0f;

    public override void OnNetworkSpawn()
    {
        Debug.Log("DesktopDebugController Spawned: " +
                  "IsOwner=" + IsOwner +
                  ", IsLocalPlayer=" + IsLocalPlayer +
                  ", IsServer=" + IsServer +
                  ", OwnerClientId=" + OwnerClientId +
                  ", LocalClientId=" + NetworkManager.Singleton.LocalClientId);

        if (!IsOwner)
        {
            enabled = false;
            return;
        }

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    void Update()
    {
        if (!IsOwner) return;

        // MOVEMENT (WASD)
        float horiz = 0f;
        float vert = 0f;

        if (Keyboard.current.wKey.isPressed) vert += 1;
        if (Keyboard.current.sKey.isPressed) vert -= 1;
        if (Keyboard.current.aKey.isPressed) horiz -= 1;
        if (Keyboard.current.dKey.isPressed) horiz += 1;

        Vector3 move = new Vector3(horiz, 0, vert).normalized * speed * Time.deltaTime;
        transform.Translate(move, Space.Self);

        // MOUSE LOOK (Right Mouse)
        if (Mouse.current.rightButton.isPressed)
        {
            Vector2 delta = Mouse.current.delta.ReadValue();
            rotationX += delta.x * lookSpeed * Time.deltaTime;
            rotationY -= delta.y * lookSpeed * Time.deltaTime;
            rotationY = Mathf.Clamp(rotationY, -80f, 80f);

            transform.localRotation = Quaternion.Euler(0, rotationX, 0);
        }
    }
}
