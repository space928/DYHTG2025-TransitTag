using UnityEngine;

[ExecuteInEditMode]
public class CameraController : MonoBehaviour
{
    [SerializeField] private float zoomSpeed;
    [SerializeField] private Vector2 zoomRange;
    [SerializeField] private float panSpeed;
    [SerializeField] private float groundDist;
    [SerializeField] private float friction;
    [SerializeField] private Vector2 dbg_latlon;
    [SerializeField] private bool gotoLatLon;

    private Vector3 vel;
    private Camera m_camera;
    //private Transform transform;

    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        m_camera = transform.GetComponent<Camera>();
    }

    // Update is called once per frame
    void Update()
    {
        if (gotoLatLon)
        {
            transform.position = Helpers.LatLongToVec3(new(dbg_latlon.x, dbg_latlon.y));
        }

        vel = vel * (1 - friction);
        if (Input.GetMouseButtonUp(0))
        {
            var dp = Input.mousePositionDelta * panSpeed;
            vel += new Vector3(dp.x, 0, dp.y);
        }
        if (Input.GetMouseButton(0))
        {
            var dp = Input.mousePositionDelta * panSpeed;
            transform.position += new Vector3(dp.x, 0, dp.y);
        }
        else
        {
            transform.position += vel;
        }
    }
}
