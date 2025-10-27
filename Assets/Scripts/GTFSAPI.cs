using Newtonsoft.Json;
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.Rendering;

#nullable enable

public class GTFSAPI
{
    private readonly GTFSManager gtfs;
    private readonly string apiEndPoint;

    public GTFSAPI(GTFSManager gtfs, string apiEndPoint)
    {
        this.gtfs = gtfs;
        this.apiEndPoint = apiEndPoint;
    }

    public IEnumerator GetStops(string name, Action<Stop[]>? onComplete)
    {
        using var wr = UnityWebRequest.Get($"{apiEndPoint}/GetStops.json?query={name}");
        yield return wr.SendWebRequest();
        if (wr.result != UnityWebRequest.Result.Success)
        {
            Debug.LogWarning($"GetStops({name}) failed: {wr.error}");
            yield break;
        }

        var stops = JsonConvert.DeserializeObject<Stop[]>(wr.downloadHandler.text);

        //yield return new WaitForEndOfFrame();

        if (stops != null)
            onComplete?.Invoke(stops);
    }

    public IEnumerator GetNearbyStops(float lat, float lon, float radius, Action<Stop[]>? onComplete)
    {
        using var wr = UnityWebRequest.Get($"{apiEndPoint}/GetNearbyStops.json?lat={lat}&lon={lon}&radius={radius}");
        yield return wr.SendWebRequest();
        if (wr.result != UnityWebRequest.Result.Success)
        {
            Debug.LogWarning($"GetNearbyStops({lat}, {lon}, {radius}) failed: {wr.error}\n{wr.url}\n{wr.responseCode}\n{apiEndPoint}");
            yield break;
        }

        var stops = JsonConvert.DeserializeObject<Stop[]>(wr.downloadHandler.text);

        //yield return new WaitForEndOfFrame();
        if (stops != null)
            onComplete?.Invoke(stops);
    }

    public IEnumerator GetRoute(string start, string end, DateTime depTime, Action<RouteResponse[]>? onComplete)
    {
        using var wr = UnityWebRequest.Get($"{apiEndPoint}/GetRoute.json?start={start}&destination={end}&departureTime={Uri.EscapeUriString(depTime.ToString("O"))}");
        yield return wr.SendWebRequest();
        if (wr.result != UnityWebRequest.Result.Success)
        {
            Debug.LogWarning($"GetRoute({start}, {end}, {depTime:O}) failed: {wr.error}");
            yield break;
        }

        var routes = JsonConvert.DeserializeObject<RouteResponse[]>(wr.downloadHandler.text);

        //yield return new WaitForEndOfFrame();

        if (routes != null)
            onComplete?.Invoke(routes);
    }

    public IEnumerator GetDepartures(string stop, DateTime depTime, Action<DepartureResponse[]>? onComplete)
    {
        using var wr = UnityWebRequest.Get($"{apiEndPoint}/GetDeparturesAt.json?time={Uri.EscapeUriString(depTime.ToString("O"))}&stop_id={stop}");
        yield return wr.SendWebRequest();
        if (wr.result != UnityWebRequest.Result.Success)
        {
            Debug.LogWarning($"GetDeparturesAt({stop}, {depTime:O}) failed: {wr.error}\n{wr.url}");
            yield break;
        }

        var routes = JsonConvert.DeserializeObject<DepartureResponse[]>(wr.downloadHandler.text);

        //yield return new WaitForEndOfFrame();

        if (routes != null)
        onComplete?.Invoke(routes);
    }

    public IEnumerator GetTripInfo(int trip, DateOnly date, Action<TripResponse> onComplete)
    {
        using var wr = UnityWebRequest.Get($"{apiEndPoint}/GetTripInfo.json?trip_id={trip}&date={date}");
        yield return wr.SendWebRequest();
        if (wr.result != UnityWebRequest.Result.Success)
        {
            Debug.LogWarning($"GetTripInfo({trip}, {date}) failed: {wr.error}");
            yield break;
        }

        var tripInfo = JsonConvert.DeserializeObject<TripResponse>(wr.downloadHandler.text);

        //yield return new WaitForEndOfFrame();

        if (tripInfo != null)
            onComplete?.Invoke(tripInfo);
    }

    public IEnumerator GetDeparturesTrips(string stop, DateTime depTime, Action<TripDataResponse[]> onComplete)
    {
        using var wr = UnityWebRequest.Get($"{apiEndPoint}/GetDeparturesAt.json?time={Uri.EscapeUriString(depTime.ToString("s"))}&stop_id={stop}");
        yield return wr.SendWebRequest();
        if (wr.result != UnityWebRequest.Result.Success)
        {
            Debug.LogWarning($"GetDeparturesAt({stop}, {depTime:O}) failed: {wr.error}\n{wr.url}");
            yield break;
        }

        var deps = JsonConvert.DeserializeObject<DepartureResponse[]>(wr.downloadHandler.text);
        if (deps == null)
            yield break;

        var res = new TripDataResponse[deps.Length];
        for (int i = 0; i < deps.Length; i++)
        {
            DepartureResponse dep = deps[i];
            using var wr1 = UnityWebRequest.Get($"{apiEndPoint}/GetTripInfoAtTime.json?trip_id={dep.trip_id}&date={dep.date}&time={dep.Time:o}");
            yield return wr1.SendWebRequest();
            if (wr.result != UnityWebRequest.Result.Success)
            {
                Debug.LogWarning($"GetTripInfo({dep.trip_id}, {dep.date}) failed: {wr.error}");
                yield break;
            }

            //Debug.Log(wr1.url);
            Debug.Log(wr1.downloadHandler.text);
            res[i] = JsonConvert.DeserializeObject<TripDataResponse>(wr1.downloadHandler.text)!;
        }

        //yield return new WaitForEndOfFrame();

        onComplete?.Invoke(res);
    }
}
