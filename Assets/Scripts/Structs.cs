using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Text;

[Serializable]
public record Stop
{
    //public readonly Dictionary<int, List<(int trip_id, int stop_index)>> trips;
    public readonly List<(int trip_id, int stop_index)>[] trips;
    public readonly List<Stop> children;
    public HashSet<Route> routes { get; set; }

    public string stopID { get; init; }
    public string name { get; init; }
    public Position position { get; init; }

    public Stop(string stopID, string name, Position position)
    {
        this.stopID = stopID;
        this.name = name;
        this.position = position;
        this.trips = Enumerable.Range(0, 48).Select(_ => new List<(int trip_id, int stop_index)>()).ToArray();
        this.children = new();
        routes = new();
    }
}

[Serializable]
public readonly struct Position : IEquatable<Position>
{
    public readonly float lat;
    public readonly float lon;

    public readonly float Lat => lat;
    public readonly float Lon => lon;

    public Position(float lat, float lon)
    {
        this.lat = lat;
        this.lon = lon;
    }

    public override bool Equals(object? obj)
    {
        return obj is Position position && Equals(position);
    }

    public bool Equals(Position other)
    {
        return lat == other.lat &&
               lon == other.lon;
    }

    public static bool operator ==(Position left, Position right)
    {
        return left.Equals(right);
    }

    public static bool operator !=(Position left, Position right)
    {
        return !(left == right);
    }

    public static Position operator +(Position left, Position right)
    {
        return new Position(left.lat + right.lat, left.lon + right.lon);
    }

    public static Position operator -(Position left, Position right)
    {
        return new Position(left.lat + right.lat, left.lon + right.lon);
    }

    public static Position operator *(Position left, Position right)
    {
        return new Position(left.lat * right.lat, left.lon * right.lon);
    }

    public static Position operator *(Position left, float right)
    {
        return new Position(left.lat * right, left.lon * right);
    }

    public static Position operator +(Position left, float right)
    {
        return new Position(left.lat + right, left.lon + right);
    }

    public static Position operator -(Position left, float right)
    {
        return new Position(left.lat - right, left.lon - right);
    }

    public override int GetHashCode() => HashCode.Combine(lat, lon);
}

public readonly struct Bounds
{
    public readonly Position min;
    public readonly Position max;

    public Bounds(Position min, Position max)
    {
        this.min = min;
        this.max = max;
    }

    public Bounds(float latMin, float lonMin, float latMax, float lonMax) : this(
        new Position(MathF.Min(latMin, latMax), MathF.Min(lonMin, lonMax)),
        new Position(MathF.Max(latMin, latMax), MathF.Max(lonMin, lonMax)))
    { }

    public bool Contains(Position pos)
    {
        return (pos.lat > min.lat && pos.lat < max.lat)
            && (pos.lon > min.lon && pos.lon < max.lon);
    }
}

public readonly struct Departure
{
    public readonly Trip trip;
    public readonly DateTime departure;
    public readonly DateTime arrival;
}

public record Agency(string name)
{
    public string name { get; init; } = name;
    //public string site { get; init; } = site;
}

[Serializable]
public readonly struct StopTime
{
    public readonly TransitTime departure;
    public readonly TransitTime arrival;
    public readonly float? shapeDistanceTraveled;

    // Properties used in Serializer for API responses
    public readonly TransitTime Departure => departure;
    public readonly TransitTime Arrival => departure;

    public StopTime(TransitTime departure, TransitTime arrival, float? shapeDistanceTraveled)
    {
        this.departure = departure;
        this.arrival = arrival;
        this.shapeDistanceTraveled = shapeDistanceTraveled;
    }
}

public readonly struct RealTimeUpdate
{
    public readonly ScheduleRelationship scheduleRelationship;
    public readonly Dictionary<uint, StopTimeUpdate> stopTimes;
    public readonly string vehicleID;
    public readonly Position vehiclePosition;

    public RealTimeUpdate(ScheduleRelationship scheduleRelationship, Dictionary<uint, StopTimeUpdate> stopTimes)
    {
        this.scheduleRelationship = scheduleRelationship;
        this.stopTimes = stopTimes;
        vehicleID = default;
        vehiclePosition = default;
    }
}

public readonly struct StopTimeUpdate
{
    public readonly int? departureDelay;
    public readonly int? arrivalDelay;
    public readonly ScheduleRelationship scheduleRelationship;

    public StopTimeUpdate(int? depDelay, int? arrDelay, ScheduleRelationship scheduleRelationship)
    {
        this.departureDelay = depDelay;
        arrivalDelay = arrDelay;
        this.scheduleRelationship = scheduleRelationship;
    }
}

public enum ScheduleRelationship
{
    SCHEDULED,
    ADDED,
    UNSCHEDULED,
    CANCELED,
    DUPLICATED,
    DELETED
}

public readonly struct CalendarDates
{
    public readonly DateOnly startDate;
    public readonly DateOnly endDate;
    public readonly BitArray validDates;

    public CalendarDates(DateOnly startDate, DateOnly endDate) : this()
    {
        this.startDate = startDate;
        this.endDate = endDate;
        this.validDates = new(0);
    }
}

[Serializable]
public readonly struct TransitTime
{
    public readonly int time;
    public string Time => ToString();

    public TransitTime(ReadOnlySpan<char> s)
    {
        int hour = int.Parse(s[..2]);
        int min = int.Parse(s[3..5]);
        int second = int.Parse(s[6..8]);
        this.time = hour * 3600 + min * 60 + second;
    }

    public override string ToString()
    {
        var h = (time / 3600); // = 25
        var m = (time / 60 - (h * 60)); // = 30
        var s = time % 60;
        return $"{h:D2}:{m:D2}:{s:D2}";
    }

    public int Serialize(Span<char> dst)
    {
        throw new NotImplementedException();
    }

    public DateTime ToDateTime(DateTime dt)
    {
        var days = time / (24 * 3600);
        return dt.Date.Subtract(new TimeSpan(days, 0, 0, 0)).AddSeconds(time);
    }

    public DateTime ToDateTime(DateOnly date)
    {
        return this.ToDateTime(date.AsDateTime());
    }
}

public record Route(string Name, Agency Agency, GTFSRouteType RouteType, string RoutePrefix, string fColour, string bColour);

public record Trip(string TripId, int Destination, Route Route, Shape? Shape, CalendarDates CalendarDates, List<StopTime> StopTimes, StopList StopList);

public record Shape(Position[] Points);

public record StopList(Stop[] Stops);

public class NotReadyException : Exception
{

}

[Serializable]
public record TripResponse(string Destination, Route Route, string TripID, Shape? Shape, (StopTime time, Stop stop)[] Thermometer);

[Serializable]
public record DepartureResponse(string Destination, Route Route, double Minutes, DateTime Time, int trip_id, int Arrival_delay, int Departure_delay, Stop Stop, DateOnly date, int tripStopIndex) : IComparable
{
    public int CompareTo(object? obj)
    {
        DepartureResponse? departureResponse = (obj as DepartureResponse);
        if (departureResponse == null) return -1;

        return (int)(Minutes - departureResponse.Minutes);
    }
}

public class VehicleTripPair : IComparable
{
    public double Distance { get; set; }
    public long LastNear { get; set; }
    public long FirstNear { get; init; }

    public VehicleTripPair(double Distance, long LastNear, long FirstNear)
    {
        this.Distance = Distance;
        this.LastNear = LastNear;
        this.FirstNear = FirstNear;
    }

    public int CompareTo(object? obj)
    {
        VehicleTripPair? departureResponse = (obj as VehicleTripPair);
        if (departureResponse == null) return -1;

        return (int)(Distance - departureResponse.Distance);
    }
}


public readonly struct GeoJsonCollection
{
    public string type => "FeatureCollection";
    public List<GeoJsonFeature> features { get; init; }

    public GeoJsonCollection(List<GeoJsonFeature> features)
    {
        this.features = features;
    }
}

public readonly struct GeoJsonFeature
{
    public string type => "Feature";
    public Dictionary<string, string>? properties { get; init; }
    public IGeoJsonGeometry geometry { get; init; }

    public GeoJsonFeature(IGeoJsonGeometry geometry, Dictionary<string, string>? properties)
    {
        this.properties = properties;
        this.geometry = geometry;
    }
}

public interface IGeoJsonGeometry
{
    public string type { get; init; }
    public object coordinates { get; init; }
}

public readonly struct GeoJsonGeometrySinglePoint : IGeoJsonGeometry
{
    public string type{ get; init; }
    public object coordinates { get; init; }
    public Position _coordinates { get; init; }

    public GeoJsonGeometrySinglePoint(string type, Position coordinates)
    {
        this.type = type;
        this.coordinates = coordinates;
        this._coordinates = coordinates;
    }
}
public readonly struct GeoJsonGeometryMultiPoint : IGeoJsonGeometry
{
    public string type { get; init; }
    public object coordinates { get; init; }
    public List<Position> _coordinates { get; init; }

    public GeoJsonGeometryMultiPoint(string type, List<Position> coordinates)
    {
        this.type = type;
        this.coordinates = coordinates;
        this._coordinates = coordinates;
    }
}

public readonly struct LSData
{
    public string Vehicle { get; init; }
    public float[] Coordinates { get; init; }
    public byte Online { get; init; }
}

public readonly struct VehicleTripPosition
{
    public string Vehicle { get; init; }
    public string TripID { get; init; }
    public string RouteName { get; init; }
    public Position Coordinates { get; init; }
}

[Serializable]
public record TripDataResponse
{
    private List<ThermometerItem> thermometer;
    private string shape;
    private ThermometerItem? nextStop;
    private double currentProgressTime;
    private int tripLength;
    private Route route;
    private string destination;

    public List<ThermometerItem> Thermometer => thermometer;
    public string Shape => shape;
    public ThermometerItem? NextStop => nextStop;
    public double CurrentProgressTime => currentProgressTime;
    public int TripLength => tripLength;
    public Route Route => route;
    public string Destination => destination;

    public TripDataResponse(List<ThermometerItem> thermometer, string shape, ThermometerItem? nextStop, double currentProgressTime, int tripLength, Route route, string destination)
    {
        this.thermometer = thermometer;
        this.shape = shape;
        this.nextStop = nextStop;
        this.currentProgressTime = currentProgressTime;
        this.tripLength = tripLength;
        this.route = route;
        this.destination = destination;
    }
}

[Serializable]
public readonly struct ThermometerItem
{
    public Stop Stop { get; init; }
    public double ArrivalMinutes { get; init; }
    public DateTime? ArrivalTime { get; init; }
    public double DepartureMinutes { get; init; }
    public DateTime? DepartureTime { get; init; }
}

public class RouteStop
{
    public readonly Stop stop;
    public int connections;
    public int departureIndex;
    public int arrivalIndex;
    public TransitTime arrivalTime;
    public TransitTime departureTime;
    public string? incomingTrip;
    public Trip? incomingTripObj;
    public RouteStop? previous;

    public RouteStop(Stop stop)
    {
        this.stop = stop;
    }

    override public int GetHashCode()
    {
        return stop.GetHashCode();
    }

    public override bool Equals(object? obj)
    {
        // Check if obj is a RouteStop and compare the properties
        if (obj is RouteStop other)
        {
            return stop == other.stop;
        }

        return false;
    }
}

public enum RouteStepMode
{
    TRANSIT,
    WALK,
    DEMATERIALIZE // Beam me up
}

[Serializable]
public readonly struct RouteResponse : IComparable<RouteResponse>
{
    public TransitTime DepartureTime { get; init; }
    public TransitTime ArrivalTime { get; init; }
    public Stop DepartureStop { get; init; }
    public Stop ArrivalStop { get; init; }
    public List<RouteStep> Steps { get; init; }

    public readonly int CompareTo(RouteResponse other)
    {
        return ArrivalTime.time.CompareTo(other.ArrivalTime.time);
    }

    public override readonly string ToString()
    {
        return $"{{\n\tDeparture: {DepartureTime}\n\tArrival: {ArrivalTime}\n\t{DepartureStop.name} --> {ArrivalStop.name}\n\tSteps:\n{GetRouteStepString()}\n}}";
    }

    private string GetRouteStepString()
    {
        var sb = new StringBuilder();
        int indent = 8;
        string indentStr = string.Join("", Enumerable.Repeat(' ', indent));

        foreach (var step in Steps)
        {
            foreach (var passedStop in step.Passing)
            {
                sb.Append(indentStr);
                sb.Append($"[{passedStop.departure}] [{step.Route?.Name}] [{(step.Mode == RouteStepMode.TRANSIT ? 'T' : 'W')}] {passedStop.stop.name}\n");
            }
            sb.AppendLine(indentStr);
        }

        return sb.ToString();
    }
}

[Serializable]
public readonly struct RouteStep
{
    public RouteStepMode Mode { get; init; }
    public Route? Route { get; init; }
    public string Destination { get; init; }
    public List<PassedStop> Passing { get; init; }
}

[Serializable]
[DebuggerDisplay("{DebuggerDisplay,nq}")]
public struct PassedStop
{
    public readonly TransitTime arrival;
    public readonly TransitTime departure;
    public readonly Stop stop;

    public PassedStop(TransitTime arrival, TransitTime departure, Stop stop)
    {
        this.arrival = arrival;
        this.departure = departure;
        this.stop = stop;
    }

    public static implicit operator (TransitTime Arrival, TransitTime Departure, Stop stop)(PassedStop value)
    {
        return (value.arrival, value.departure, value.stop);
    }

    public static implicit operator PassedStop((TransitTime Arrival, TransitTime Departure, Stop stop) value)
    {
        return new PassedStop(value.Arrival, value.Departure, value.stop);
    }

    private readonly string DebuggerDisplay => $"Stop: {stop.name}; arrival: {arrival}; departure: {departure}";
}
