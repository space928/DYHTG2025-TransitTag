
public record GTFSStop
{
    [CSVName("stop_id")] public string StopID { get; set; } = string.Empty;
    [CSVName("stop_code")] public string Code { get; set; } = string.Empty;
    [CSVName("stop_name")] public string Name { get; set; } = string.Empty;
    [CSVName("stop_desc")] public string Desc { get; set; } = string.Empty;
    [CSVName("stop_lat")] public float Lat { get; set; }
    [CSVName("stop_lon")] public float Lon { get; set; }
    [CSVName("zone_id")] public string ZoneID { get; set; } = string.Empty;
    [CSVName("stop_url")] public string URL { get; set; } = string.Empty;
    [CSVName("location_type")] public GTFSLocationType LocationType { get; set; }
    [CSVName("parent_station")] public PreAllocatedString ParentStation { get; set; } = new PreAllocatedString(128);
    [CSVName("stop_timezone")] public string Timezone { get; set; } = string.Empty;
    [CSVName("wheelchair_boarding")] public GTFSAccessibleBoarding WheelchairBoarding { get; set; }
    [CSVName("platform_code")] public string PlatformCode { get; set; } = string.Empty;
    [CSVName("level_id")] public string LevelID { get; set; } = string.Empty;

    public override string ToString()
    {
        return $"GTFSStop: {StopID} - '{Name}'";
    }

}

public record GTFSRoute
{
    [CSVName("route_id")] public string RouteID { get; set; } = string.Empty;
    [CSVName("agency_id")] public PreAllocatedString AgencyID { get; set; } = new(128);
    [CSVName("route_short_name")] public string ShortName { get; set; } = string.Empty;
    [CSVName("route_long_name")] public string LongName { get; set; } = string.Empty;
    [CSVName("route_desc")] public string Desc { get; set; } = string.Empty;
    [CSVName("route_type")] public GTFSRouteType Type { get; set; }
    [CSVName("route_url")] public string URL { get; set; } = string.Empty;
    [CSVName("route_color")] public string Color { get; set; } = string.Empty;
    [CSVName("route_text_color")] public string TextColor { get; set; } = string.Empty;
    //public int? route_sort_order { get; set; }
    //public GTFSPickupDropOffPattern? continuous_pickup { get; set; }
    //public GTFSPickupDropOffPattern? continuous_drop_off { get; set; }
}

public record GTFSAgency
{
    [CSVName("agency_id")] public string AgencyID { get; set; } = string.Empty;
    [CSVName("agency_name")] public string Name { get; set; } = string.Empty;
    //public string agency_url { get; set; }
    //public string agency_timezone { get; set; }
    //public string agency_lang { get; set; }
    //public string agency_phone { get; set; }
    //public string agency_fare_url { get; set; }
    //public string agency_email { get; set; }
}

public record GTFSShape
{
    // TODO: For all the pre-allocated strings, look at the data and pick a reasonable size.
    [CSVName("shape_id")] public PreAllocatedString ShapeID { get; set; } = new(128);
    [CSVName("shape_pt_lat")] public float PtLat { get; set; }
    [CSVName("shape_pt_lon")] public float PtLon { get; set; }
    [CSVName("shape_pt_sequence")] public int PtSequence { get; set; }
    [CSVName("shape_dist_traveled")] public float DistTraveled { get; set; }
}

public record GTFSCalendar
{
    [CSVName("service_id")] public string ServiceID { get; set; } = string.Empty;
    [CSVName("monday")] public bool Monday { get; set; }
    [CSVName("tuesday")] public bool Tuesday { get; set; }
    [CSVName("wednesday")] public bool Wednesday { get; set; }
    [CSVName("thursday")] public bool Thursday { get; set; }
    [CSVName("friday")] public bool Friday { get; set; }
    [CSVName("saturday")] public bool Saturday { get; set; }
    [CSVName("sunday")] public bool Sunday { get; set; }
    [CSVCustomSerializer(typeof(GTFSDateOnlySerializer))]
    [CSVName("start_date")] public DateOnly StartDate { get; set; }
    [CSVCustomSerializer(typeof(GTFSDateOnlySerializer))]
    [CSVName("end_date")] public DateOnly EndDate { get; set; }
}

public record GTFSCalendarDate
{
    [CSVName("service_id")] public PreAllocatedString ServiceID { get; set; } = new(128);

    [CSVCustomSerializer(typeof(GTFSDateOnlySerializer))]
    [CSVName("date")] public DateOnly Date { get; set; }
    [CSVName("exception_type")] public GTFSCalendarExceptionType ExceptionType { get; set; }
}

public record GTFSStopTime
{
    [CSVName("trip_id")] public PreAllocatedString TripID { get; init; } = new(128);
    [CSVName("arrival_time")] public TransitTime ArrivalTime { get; init; }
    [CSVName("departure_time")] public TransitTime DepartureTime { get; init; }
    [CSVName("stop_id")] public PreAllocatedString StopID { get; init; } = new(128);
    //public int stop_sequence { get; init; }
    //public string stop_headsign { get; init; }
    //public GTFSPickupDropOffPattern? pickup_type { get; init; }
    //public GTFSPickupDropOffPattern? drop_off_type { get; init; }
    [CSVName("shape_dist_traveled")] public float? ShapeDistTraveled { get; init; }
    //public GTFSTimepoint timepoint { get; init; }
    //public GTFSPickupDropOffPattern? continuous_pickup { get; init; }
    //public GTFSPickupDropOffPattern? continuous_drop_off { get; init; }

    public GTFSStopTime() { }

    public GTFSStopTime(GTFSStopTime other)
    {
        TripID = new(other.TripID.Length);
        TripID.Update(other.TripID.Span);
        ArrivalTime = other.ArrivalTime;
        DepartureTime = other.DepartureTime;
        StopID = other.StopID;
        ShapeDistTraveled = other.ShapeDistTraveled;
    }
}

public struct TempStopTime
{
    public TransitTime arrivalTime;
    public TransitTime departureTime;
    public Stop stop;
    public float? shapeDistTraveled;

    public TempStopTime(GTFSStopTime stopTime, StringDict<Stop> stops)
    {
        arrivalTime = stopTime.ArrivalTime;
        departureTime = stopTime.DepartureTime;
        stop = stops[stopTime.StopID.Span];
        shapeDistTraveled = stopTime.ShapeDistTraveled;
    }
}

public record GTFSTrip
{
    [CSVName("route_id")] public PreAllocatedString RouteID { get; init; } = new(128);
    [CSVName("service_id")] public PreAllocatedString ServiceID { get; init; } = new(128);
    [CSVName("trip_id")] public string TripID { get; init; } = string.Empty;
    [CSVName("trip_headsign")] public PreAllocatedString HeadSign { get; init; } = new(128);
    [CSVName("trip_short_name")] public PreAllocatedString ShortName { get; init; } = new(128);
    [CSVName("direction_id")] public int DirectionID { get; init; }
    [CSVName("block_id")] public PreAllocatedString BlockID { get; init; } = new(128);
    [CSVName("shape_id")] public PreAllocatedString ShapeID { get; init; } = new(128);
    [CSVName("wheelchair_accessible")] public GTFSAccessibleBoarding WheelchairAccessible { get; init; }
    [CSVName("bikes_allowed")] public GTFSAccessibleBoarding BikesAllowed { get; init; }
}

public enum GTFSLocationType : int
{
    STOP_PLATFORM = 0,
    STATION = 1,
    ENTRANCE_EXIT = 2,
    GENERIC = 3,
    BOARDING_AREA = 4
}

public enum GTFSAccessibleBoarding : int
{
    NO_INFO = 0,
    SOME_AVAILABLE = 1,
    NONE_AVAILABLE = 2,
}

public enum GTFSRouteType : int
{
    LIGHT_RAIL = 0,
    METRO = 1,
    RAIL = 2,
    BUS = 3,
    FERRY = 4,
    CABLE_TRAM = 5,
    AREIAL_LIFT = 6,
    FUNICULAR = 7,
    TROLLEYBUS = 11,
    MONORAIL = 12,
    RailwayService = 100,
    HighSpeedRailService = 101,
    LongDistanceTrains = 102,
    InterRegionalRailService = 103,
    CarTransportRailService = 104,
    SleeperRailService = 105,
    RegionalRailService = 106,
    TouristRailwayService = 107,
    RailShuttleWithinComplex = 108,
    SuburbanRailway = 109,
    ReplacementRailService = 110,
    SpecialRailService = 111,
    LorryTransportRailService = 112,
    AllRailServices = 113,
    CrossCountryRailService = 114,
    VehicleTransportRailService = 115,
    RackAndPinionRailway = 116,
    AdditionalRailService = 117,
    CoachService = 200,
    InternationalCoachService = 201,
    NationalCoachService = 202,
    ShuttleCoachService = 203,
    RegionalCoachService = 204,
    SpecialCoachService = 205,
    SightseeingCoachService = 206,
    TouristCoachService = 207,
    CommuterCoachService = 208,
    AllCoachServices = 209,
    UrbanRailwayService = 400,
    MetroService = 401,
    UndergroundService = 402,
    UrbanRailwayService_403 = 403,
    AllUrbanRailwayServices = 404,
    Monorail = 405,
    BusService = 700,
    RegionalBusService = 701,
    ExpressBusService = 702,
    StoppingBusService = 703,
    LocalBusService = 704,
    NightBusService = 705,
    PostBusService = 706,
    SpecialNeedsBus = 707,
    MobilityBusService = 708,
    MobilityBusForRegisteredDisabled = 709,
    SightseeingBus = 710,
    ShuttleBus = 711,
    SchoolBus = 712,
    SchoolAndPublicServiceBus = 713,
    RailReplacementBusService = 714,
    DemandAndResponseBusService = 715,
    AllBusServices = 716,
    TrolleybusService = 800,
    TramService = 900,
    CityTramService = 901,
    LocalTramService = 902,
    RegionalTramService = 903,
    SightseeingTramService = 904,
    ShuttleTramService = 905,
    AllTramServices = 906,
    WaterTransportService = 1000,
    AirService = 1100,
    FerryService = 1200,
    AerialLiftService = 1300,
    TelecabinService = 1301,
    CableCarService = 1302,
    ElevatorService = 1303,
    ChairLiftService = 1304,
    DragLiftService = 1305,
    SmallTelecabinService = 1306,
    AllTelecabinServices = 1307,
    FunicularService = 1400,
    TaxiService = 1500,
    CommunalTaxiService = 1501,
    WaterTaxiService = 1502,
    RailTaxiService = 1503,
    BikeTaxiService = 1504,
    LicensedTaxiService = 1505,
    PrivateHireServiceVehicle = 1506,
    AllTaxiServices = 1507,
}

public enum GTFSPickupDropOffPattern : int
{
    CONTINUOUS = 0,
    NONE = 1,
    PHONE = 2,
    DRIVER = 3

}

public enum GTFSCalendarExceptionType : int
{
    ADDED = 1, REMOVED = 2,
}

public enum GTFSTimepoint : int
{
    APPROXIMATE = 0,
    EXACT = 1
}
