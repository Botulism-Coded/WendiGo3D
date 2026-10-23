using UnityEngine;

public class Elevator : MonoBehaviour
{
    [Header("Travel")]
    public Transform floorPlatform;   // the moving floor
    public float travelHeight = 6f;    // how far UP from its placed position
    public float travelSpeed = 4f;     // units per second

    [Header("Pauses")]
    public float pauseAtBottom = 2f;
    public float pauseAtTop = 2f;
    public bool startAtBottom = true;

    private Vector3 bottomPos;   // captured from where YOU placed it
    private Vector3 topPos;
    private Vector3 currentTarget;
    private bool movingUp;
    private bool waiting;
    private float waitTimer;

    void Start()
    {
        // The floor's editor placement IS the bottom stop — no markers needed
        bottomPos = floorPlatform.position;
        topPos = bottomPos + Vector3.up * travelHeight;

        if (!startAtBottom)
            floorPlatform.position = topPos;

        movingUp = true;
        currentTarget = topPos;
    }

    void Update()
    {
        if (waiting)
        {
            waitTimer -= Time.deltaTime;
            if (waitTimer <= 0f)
            {
                waiting = false;
                movingUp = !movingUp;
                currentTarget = movingUp ? topPos : bottomPos;
            }
            return;
        }

        Vector3 dir = (currentTarget - floorPlatform.position);
        if (dir.magnitude < 0.1f)
        {
            floorPlatform.position = currentTarget;
            waiting = true;
            waitTimer = movingUp ? pauseAtTop : pauseAtBottom;
            return;
        }

        floorPlatform.position += dir.normalized * travelSpeed * Time.deltaTime;
    }

    void OnDrawGizmosSelected()
    {
        if (floorPlatform == null) return;
        Vector3 bottom = floorPlatform.position;
        Vector3 top = bottom + Vector3.up * travelHeight;
        Gizmos.color = Color.green;
        Gizmos.DrawWireCube(bottom + Vector3.up * 0.5f, new Vector3(2, 1, 2));
        Gizmos.DrawWireCube(top + Vector3.up * 0.5f, new Vector3(2, 1, 2));
        Gizmos.DrawLine(bottom, top);
    }
}
