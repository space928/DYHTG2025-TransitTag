using NUnit.Framework;
using System;
using System.Collections.Generic;
using System.Linq;
using Unity.Burst.Intrinsics;
using Unity.Mathematics;
using UnityEngine;

[ExecuteInEditMode]
public class TransitSimulator : MonoBehaviour
{
    [SerializeField]
    private string gtfsAPIEndPoint;
    [SerializeField]
    private string gtfsPath;
    [SerializeField]
    private DateTime startTime;
    [SerializeField]
    private bool reload;

    public GTFSAPI API => api;

    private GTFSManager gtfsManager;
    private GTFSAPI api;

    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        Reload();
    }

    // Update is called once per frame
    void Update()
    {
        if (reload)
        {
            reload = false;
            Reload();
        }
    }

    public void Reload()
    {
        gtfsManager = new(gtfsPath);
        api = new(gtfsManager, gtfsAPIEndPoint);
    }

    public static Position? GetTripPos(TripDataResponse trip, DateTime time, out bool completed)
    {
        completed = false;
        if (trip?.Thermometer == null || trip.Thermometer.Count == 0)
            return null;

        int ind = trip.Thermometer.Select(x => x.DepartureTime).Count(x => x < time);

        if (ind == 0)
            return trip.Thermometer[0].Stop.position;
        if (ind == trip.Thermometer.Count)
        {
            completed = true;
            return trip.Thermometer[ind - 1].Stop.position;
        }

        var dep = trip.Thermometer[ind - 1].DepartureTime?.Ticks ?? 0;
        var arr = trip.Thermometer[ind].ArrivalTime?.Ticks ?? 0;
        float rawFraction = (float)(time.Ticks - dep) / (arr - dep);
        float easedFraction = math.smoothstep(0, 1, rawFraction);

        var shape = PolylineCodec.Decode(trip.Shape);

        /*float? distStart = trip.Thermometer[ind - 1].time.shapeDistanceTraveled;
        float? distEnd = trip.Thermometer[ind].time.shapeDistanceTraveled;
        float? distInterpolated = distStart + ((distEnd - distStart) * easedFraction);*/

        

        return CalculatePositionOnShape(easedFraction, shape);
    }

    private static Position? CalculatePositionOnShape(float? PositionOnLine, List<Position> Shape)
    {
        if (Shape == null || PositionOnLine == null)
            return null;

        if (PositionOnLine <= 0)
            return Shape[0];

        double totalLen = 0;
        for (int i = 1; i < Shape.Count; i++)
        {
            Position lastPoint = Shape[i - 1];
            Position point = Shape[i];
            totalLen += Helpers.ComputeHaversineDistance(lastPoint, point);
        }    

        PositionOnLine *= (float)totalLen;

        var cumulativeDist = 0.0;
        for (int i = 1; i < Shape.Count; i++)
        {
            Position lastPoint = Shape[i - 1];
            Position point = Shape[i];
            double segmentDistance = Helpers.ComputeHaversineDistance(lastPoint, point);
            if (cumulativeDist + segmentDistance >= PositionOnLine)
            {
                var remainingDist = PositionOnLine - cumulativeDist;
                var f = remainingDist / segmentDistance;
                return new Position((float)(lastPoint.lat + f * (point.lat - lastPoint.lat)), (float)(lastPoint.lon + f * (point.lon - lastPoint.lon)));
            }

            cumulativeDist += segmentDistance;
        }

        return Shape[^1];
    }
}
