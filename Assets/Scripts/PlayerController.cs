using UnityEngine;
using NaughtyAttributes;
using System;
using System.Collections.Generic;
using System.Collections;
using System.Linq;
using TMPro;

#nullable enable

[ExecuteInEditMode]
public class PlayerController : MonoBehaviour
{
    [SerializeField] public int coins;
    [SerializeField] private float apiUpdatePeriod = 1;
    [SerializeField] private float stopSearchRadius = 10;
    [SerializeField] private GameManager manager; 
    [SerializeField] private GameObject routePreviewPrefab;
    [SerializeField] private Transform routePreviewParent;
    [SerializeField] private Transform departureUIParent;
    [SerializeField] private GameObject departureUIPrefab;

    [ShowNativeProperty]
    public string CurrentTrip_dbg => currentTrip == null ? string.Empty : $"[{currentTrip?.Shape}] {currentTrip?.Route?.Name} -> {currentTrip?.Destination}";
    public TripDataResponse? CurrentTrip => currentTrip;
    [ShowNativeProperty]
    public string[] AvailableDepartures_dbg => availableDepartures.Select(x => $"[{x.Thermometer[0].DepartureTime:t}] {x.Route.Name} -> {x.Destination}").ToArray();
    public List<TripDataResponse> AvailableDepartures => availableDepartures;
    [ShowNativeProperty]
    public string NearestStop => (nearbyStops == null || nearbyStops.Length == 0) ? "NONE" : nearbyStops[0].name;

    private GTFSAPI api;
    private TripDataResponse? currentTrip;
    private float lastApiTime = -1;
    private Stop[]? nearbyStops;
    private List<TripDataResponse> availableDepartures = new();
    private Dictionary<Route, DepartureResponse> routePreviews = new();

    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        Reload();
    }

    public void Reload()
    {
        api = manager.TransitSimulator.API;
        currentTrip = null;
    }

    // Update is called once per frame
    void Update()
    {
        if (currentTrip != null)
        {
            // Move along the current trip
            //currentTrip.Shape.Points
            var pos = TransitSimulator.GetTripPos(currentTrip, manager.GameTime, out bool completed);
            if (completed)
                currentTrip = null;

            if (pos.HasValue)
                transform.position = Helpers.LatLongToVec3(pos.Value);
        }
        else
        {
            // We're near a stop, waiting to get on, see what's available

            // Throttle the api calls
            if (Time.unscaledTime - lastApiTime < apiUpdatePeriod)
                return;

            lastApiTime = Time.unscaledTime;

            var time = manager.GameTime;
            var pos = Helpers.Vec3ToLatLong(transform.position);
            StartCoroutine(api.GetNearbyStops(pos.lat, pos.lon, stopSearchRadius, stops =>
            {
                nearbyStops = stops;
                List<TripDataResponse> newDepartures = new();
                int complete = 0;
                foreach (var stop in stops)
                {
                    StartCoroutine(api.GetDeparturesTrips(stop.stopID, time, deps => 
                    {
                        newDepartures.AddRange(deps);
                        // All departures collected? Propagate up.
                        complete++;
                        if (complete == stops.Length)
                        {
                            availableDepartures = newDepartures;
                            StartCoroutine(UpdateRoutePreviews());
                        }
                    }));
                }
            }));
        }
    }

    IEnumerator UpdateRoutePreviews()
    {
        for (int i = 0; i < availableDepartures.Count; i++)
        {
            var departure = availableDepartures[i];
            RoutePreview rp;
            if (i < routePreviewParent.childCount)
                rp = routePreviewParent.GetChild(i).GetComponent<RoutePreview>();
            else
            {
                var go = Instantiate(routePreviewPrefab, routePreviewParent);
                rp = go.GetComponent<RoutePreview>();
            }
            rp.SetTrip(departure);

            GameObject child;
            if (i < departureUIParent.childCount)
                child = departureUIParent.GetChild(i).gameObject;
            else
            {
                child = Instantiate(departureUIPrefab, departureUIParent);
                var rt = child.GetComponent<RectTransform>();
                rt.offsetMax = new(0, i * 80);
            }
            var tmp = child.GetComponentInChildren<TextMeshProUGUI>();
            tmp.text = $"[{departure.NextStop.Value.DepartureTime.Value:t}] {departure.Route.Name} --> {departure.Destination}";

            yield return null;
        }
    }
}
