using UnityEngine;
using NaughtyAttributes;
using System.Buffers;
using System.Linq;
using System;

#nullable enable

[ExecuteInEditMode]
public class RoutePreview : MonoBehaviour
{
    [SerializeField] private Material highlightMat;
    [SerializeField] private float highlightWidth;

    private LineRenderer lineRenderer;
    private TripDataResponse? trip;
    private Material initialMat;
    private float initialWidth;

    [ShowNativeProperty]
    public TripDataResponse? Trip => trip;

    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        lineRenderer = GetComponent<LineRenderer>();
        initialMat = lineRenderer.sharedMaterial;
        initialWidth = lineRenderer.widthMultiplier;
    }

    // Update is called once per frame
    void Update()
    {
        
    }

    public void Highlight()
    {
        lineRenderer.widthMultiplier = highlightWidth;
        lineRenderer.sharedMaterial = highlightMat;
    }

    public void UnHighlight()
    {
        lineRenderer.widthMultiplier = initialWidth;
        lineRenderer.sharedMaterial = initialMat;
    }

    public void SetTrip(TripDataResponse? trip)
    {
        this.trip = trip;

        if (trip?.Shape == null)
        {
            lineRenderer.SetPositions(Array.Empty<Vector3>());
            return;
        }

        var points = PolylineCodec.Decode(trip.Shape).Select(x => Helpers.LatLongToVec3(x).WithY(0.5f));

        lineRenderer.SetPositions(points.ToArray());
        name = $"RoutePreview - {trip.Route.Name}";
    }
}
