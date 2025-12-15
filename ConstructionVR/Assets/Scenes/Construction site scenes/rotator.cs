using UnityEngine;

public class Rotator : MonoBehaviour
{
    // Adjust the rotation speed and axis in the Inspector
    public Vector3 rotationAmount = new Vector3(0, 50, 0); // Rotates around Y-axis at 50 degrees/sec

    // Update is called once per frame
    void Update()
    {
        // Rotate the object around its local axes
        transform.Rotate(rotationAmount * Time.deltaTime);
    }
}
