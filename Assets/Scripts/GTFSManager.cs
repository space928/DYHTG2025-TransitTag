using System.Collections.Concurrent;
using System.Collections.ObjectModel;
using System.Text;
using System.IO;
using System.Drawing;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Collections.Generic;
using System;
using System.Threading;
using UnityEngine;
using System.Linq;

#if true

// AHhhhhhhhhhHHhhH, this is a crused port
// original code, copyright Adam & Thomas Mathieson

public class GTFSManager
{
    private string DATA_PATH = "sbb-gtfs/";
    private bool cancel = false;

    #region Data
    private bool ready;
    private StringDict<Stop> stops;
    private HashSet<string> parents;
    private Trip[] trips;
    private StringDict<int> tripIndexes;
    private string[] destinations;
    private ReadOnlyDictionary<string, RealTimeUpdate> rtData;
    private StringDict<Position> estimatedPositions;
    private KDTree<Stop> stopPositions;
    private Dictionary<Agency, List<int>> agencyTrips;

    public bool Ready => ready;
    public StringDict<Stop> Stops => stops;
    public HashSet<string> Parents => parents;
    public Trip[] Trips => trips;
    public StringDict<int> TripIndexes => tripIndexes;
    public string[] Destinations => destinations;
    public ReadOnlyDictionary<string, RealTimeUpdate> RTData => rtData;
    public StringDict<Position> EstimatedPositions => estimatedPositions;
    public KDTree<Stop> StopPositions => stopPositions;
    private Dictionary<Agency, List<int>> AgencyTrips => agencyTrips;
    #endregion

    #region Not Data
    private long bytesToLoad;
    private long bytesLoaded;
    private readonly Timer? dataFetchTimer;
    private readonly Timer positionTimer;
    private readonly string? gtfsRTAPIKey;
    private readonly CSVSerializerOptions csvSerializerOptions;
    private readonly StringBuilder polylineSB = new();
    #endregion

    public GTFSManager(string dataPath)
    {
        this.ready = false;
        this.DATA_PATH = dataPath;

        stops = new();
        parents = new();
        trips = Array.Empty<Trip>();
        tripIndexes = new();
        destinations = Array.Empty<string>();
        estimatedPositions = new();
        stopPositions = KDTree<Stop>.Empty;
        agencyTrips = new();

        csvSerializerOptions = new()
        {
            DefaultEncoding = Encoding.UTF8,
            HandleSpeechMarks = true,
        };

        //ParseGTFSData();

        //positionTimer = new(ComputePositions, null, 0, 45000);
    }

    public void Cancel()
    {
        cancel = true;
    }

    private void ParseGTFSData()
    {
        Debug.Log("Starting GTFS Parser...");
        System.Diagnostics.Stopwatch stopWatch = new();
        stopWatch.Start();

        Debug.Log($"Loading stops...");
        Task<StopsResult> stopsLoader = Task.Run<StopsResult>(async () =>
        {
            StringDict<Stop> stopsDict = new();
            StringDict<List<Stop>> tmpParents = new();
            await ParseCSVRecords("stops.txt", (ref GTFSStop record) =>
            {
                var stop = new Stop(record.StopID, record.Name, new Position(record.Lat, record.Lon));
                stopsDict.Add(record.StopID, stop);
                if (tmpParents.TryGetValue(record.StopID, out List<Stop>? value))
                {
                    stop.children.Clear();
                    stop.children.AddRange(value);
                }
                //if (record.ParentStation != null)
                //{
                ref var stops = ref tmpParents.AddOrUpdate(record.ParentStation.Span);
                if (stops == null)
                    stops = new() { stop };
                else
                    stops.Add(stop);
                //}
            });

            Debug.Log("Loading stop times...");
            StringDict<List<TempStopTime>> tmpStopTimes = new();
            await ParseCSVRecords("stop_times.txt", (ref GTFSStopTime record) =>
            {
                ref var stopsTimes = ref tmpStopTimes.AddOrUpdate(record.TripID.Span);
                if (stopsTimes == null)
                    stopsTimes = new() { new(record, stopsDict) };
                else
                    stopsTimes.Add(new(record, stopsDict));
            });

            return new(stopsDict, tmpParents, tmpStopTimes);
        });

        Task<RoutesResult> routesLoader = Task.Run<RoutesResult>(async () =>
        {
            StringDict<Agency> tmpAgencies = new();
            StringDict<Route> tmpRoutes = new();
            Debug.Log($"Loading agencies...");
            await ParseCSVRecords("agency.txt", (ref GTFSAgency record) =>
            {
                tmpAgencies.Add(record.AgencyID, new Agency(record.Name));
            });

            Debug.Log($"Loading routes...");
            await ParseCSVRecords("routes.txt", (ref GTFSRoute record) =>
            {
                tmpRoutes.Add(record.RouteID, new(record.ShortName, tmpAgencies[record.AgencyID.Span], record.Type, record.Desc, record.TextColor, record.Color));
            });

            return new(tmpAgencies, tmpRoutes);
        });

        Debug.Log($"Loading shapes...");
        Task<ShapesResult> shapeLoader = Task.Run<ShapesResult>(async () =>
        {
            StringDict<List<Position>> tmpShapes = new();
            await ParseCSVRecords("shapes.txt", (ref GTFSShape record) =>
            {
                var pos = new Position(record.PtLat, record.PtLon);

                ref var shape = ref tmpShapes.AddOrUpdate(record.ShapeID.Span);
                if (shape == null)
                    shape = new() { pos };
                else
                    shape.Add(pos);
            });

            return new(tmpShapes);
        });

        var calendarLoader = Task.Run<CalendarDatesResult>(async () =>
        {
            Debug.Log($"Loading calendar dates...");
            StringDict<CalendarDates> tmpCalendarDates = new();
            await ParseCSVRecords("calendar.txt", (ref GTFSCalendar record) =>
            {
                CalendarDates dates = new(record.StartDate, record.EndDate);
                dates.validDates.Length = record.EndDate.DayNumber - record.StartDate.DayNumber + 1;
                var day = record.StartDate.DayOfWeek;
                for (int i = 0; i < dates.validDates.Length; i++)
                {
                    bool valid = ((int)(day + i) % 7) switch
                    {
                        0 => record.Sunday,
                        1 => record.Monday,
                        2 => record.Tuesday,
                        3 => record.Wednesday,
                        4 => record.Thursday,
                        5 => record.Friday,
                        6 => record.Saturday,
                        _ => false
                    };
                    dates.validDates.Set(i, valid);
                }

                tmpCalendarDates.Add(record.ServiceID, dates);
            });
            await ParseCSVRecords("calendar_dates.txt", (ref GTFSCalendarDate record) =>
            {
                if (tmpCalendarDates.TryGetValue(record.ServiceID.Span, out var val))
                {
                    if (record.Date.DayNumber < val.startDate.DayNumber || record.Date.DayNumber > val.endDate.DayNumber)
                        throw new Exception("Calendar Date outside of Calendar range");

                    val.validDates.Set(record.Date.DayNumber - val.startDate.DayNumber, record.ExceptionType == GTFSCalendarExceptionType.ADDED);
                }
                else
                {
                    CalendarDates dates = new(record.Date, record.Date);
                    dates.validDates.Length = 1;
                    dates.validDates.SetAll(true);
                    tmpCalendarDates.Add(record.ServiceID.ToString(), dates);
                }

            });

            return new(tmpCalendarDates);
        });

        var whenAllLoaded = Task.WhenAll(stopsLoader, routesLoader, shapeLoader, calendarLoader);
        var tripsLoader = whenAllLoaded.ContinueWith(async (_) =>
        {
            var tmpShapes = shapeLoader.Result.shapes;
            var (tmpStops, tmpParents, tmpStopTimes) = stopsLoader.Result;
            var (tmpAgencies, tmpRoutes) = routesLoader.Result;
            var tmpCalendarDates = calendarLoader.Result.calendarDates;

            Debug.Log($"Loaded {tmpStops.Count} stops");
            Debug.Log($"Loaded {tmpAgencies.Count} agencies");
            Debug.Log($"Loaded {tmpRoutes.Count} routes");
            Debug.Log($"Loaded {tmpCalendarDates.Count} Calendar Types");
            Debug.Log($"Loaded {tmpStopTimes.Count} Trips in StopTimes ");
            StringDict<Shape> tmpShapesArr = new();
            foreach (var v in tmpShapes)
            {
                tmpShapesArr.Add(v.Key, new Shape(v.Value.ToArray()));
                tmpShapes.Remove(v.Key);
            }
            tmpShapes.Clear();
            Debug.Log($"Loaded {tmpShapesArr.Count} shapes");

            Debug.Log($"Loading trips...");
            List<Trip> tmpTrips = new();
            StringDict<int> tmpTripIndexes = new();
            List<string> tmpDestinations = new();
            StringDict<int> tmpDestinationIndexes = new();
            using CachedSequence<StopList> stopLists = new(tmpStops.Keys);
            StopList? stopList = null;
            Dictionary<Agency, List<int>> tmpAgencyTrips = new();
            await ParseCSVRecords("trips.txt", (ref GTFSTrip record) =>
            {
                Shape? shapePnts = null;
                if (record.ShapeID.Length != 0)
                    shapePnts = tmpShapesArr[record.ShapeID.Span];

                int tripIndex = tmpTrips.Count;
                List<StopTime> stopTimes = new();

                if (!tmpStopTimes.TryGetValue(record.TripID, out var val))
                    return;

                stopLists.Start(val.Count);
                var route = tmpRoutes[record.RouteID.Span];
                for (int i = 0; i < val.Count; i++)
                {
                    var stopTime = val[i];
                    var stop = stopTime.stop;
                    // Temporarily disabled as this is a performance hog
                    // stop.agencies ??= [];
                    // stop.agencies.Add(tmpRoutes[record.RouteID].Agency);
                    stop.routes ??= new();
                    stop.routes.Add(route);
                    int hour = stopTime.departureTime.time / 3600;

                    stop.trips[hour].Add((tripIndex, i));
                    //if (!stop.trips.TryGetValue(hour, out var trips))
                    //    stop.trips.Add(hour, [new(tripIndex, i)]);
                    //else
                    //    trips.Add(new(tripIndex, i));

                    stopTimes.Add(new(stopTime.departureTime, stopTime.arrivalTime, stopTime.shapeDistTraveled));

                    stopLists.Add(stop.stopID);
                }

                stopList = stopLists.Finish(ids =>
                {
                    return new StopList(ids.Select(x => tmpStops[x]).ToArray());
                });

                //tmpStopTimes.Remove(record.TripID);

                if (!tmpDestinationIndexes.TryGetValue(record.HeadSign.Span, out int destInd))
                {
                    destInd = tmpDestinations.Count;
                    var headSign = record.HeadSign.ToString();
                    tmpDestinationIndexes.Add(headSign, destInd);
                    tmpDestinations.Add(headSign);
                }

                var trip = new Trip(record.TripID, destInd, tmpRoutes[record.RouteID.Span], shapePnts,
                    tmpCalendarDates[record.ServiceID.Span], stopTimes, stopList!);

                tmpTripIndexes.Add(record.TripID, tripIndex);
                tmpTrips.Add(trip);
                if (!tmpAgencyTrips.TryGetValue(trip.Route.Agency, out var agentTrips))
                {
                    agentTrips = new List<int>();
                    tmpAgencyTrips.Add(trip.Route.Agency, agentTrips);
                }
                agentTrips.Add(tripIndex);
            });
            Debug.Log($"Loaded {tmpTrips.Count} Trips");

            Debug.Log("Optimizing data structures...");
            this.tripIndexes = tmpTripIndexes;
            this.trips = tmpTrips.ToArray();
            this.destinations = tmpDestinations.ToArray();
            this.stops = tmpStops;
            this.parents = tmpParents.Keys.ToHashSet();
            this.agencyTrips = tmpAgencyTrips;
            this.stopPositions = new KDTree<Stop>(stops.Values.Select(x => new PositionalItem<Stop>(x.position, x)));

            /*Debug.Log($"Indexing Stops...");
            try
            {
                using (var writer = new IndexWriter(directory, analyzer, IndexWriter.MaxFieldLength.LIMITED))
                {
                    // Index each document in the dictionary
                    foreach (var key in parents)
                    {
                        if (key != "")
                        {
                            var doc = new Document();
                            doc.Add(new Field("id", key, Field.Store.YES, Field.Index.NOT_ANALYZED));
                            doc.Add(new Field("stop name", stops[key].name, Field.Store.YES, Field.Index.ANALYZED));
                            //doc.Add(new Field("stop name", "".Join(kvp.Value.routes), Field.Store.YES, Field.Index.ANALYZED));
                            writer.AddDocument(doc);
                        }
                    }

                    // Optimize and commit the writer
                    writer.Commit();
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine(ex);
            }*/

            stopWatch.Stop();
            // Get the elapsed requestTime as row TimeSpan value.
            TimeSpan ts = stopWatch.Elapsed;

            // Format and display the TimeSpan value.
            string elapsedTime = FormatTimeSpan(ts);
            this.ready = true;
            Debug.Log($"=====> Loaded static data in: {elapsedTime}");
        });

        var progressLogger = Task.Run(async () =>
        {
            while (!ready)
            {
                await Task.Delay(500);
                var loaded = PrettyPrintBytes(bytesLoaded);
                var toLoad = PrettyPrintBytes(bytesToLoad);

                if (loaded != toLoad)
                {
                    Debug.Log($"Loading static data {bytesLoaded / (float)bytesToLoad * 100:F2}%   ({loaded.val:F2} {loaded.unit}B / {toLoad.val:F2} {toLoad.unit}B)");
                } 
                else
                {
                    if (!ready)
                        Debug.Log($"Loading static data 100.00%   (Processing...)");
                    await Task.Delay(500);
                }
            }

            Debug.Log("Running GC...");
            GC.Collect(GC.MaxGeneration, GCCollectionMode.Forced, true, true);

            DeDupeShapes();
        });
    }

    private (double val, char unit) PrettyPrintBytes(long bytes)
    {
        double val = bytes;
        int e = Math.Min(Math.Max((int)Math.Truncate(Math.Log10(bytes) / 3), 0), 6);
        val /= Math.Pow(1000, e);
        char unit = " KMGTPE"[e];
        return (val, unit);
    }

    private delegate void RowAction<T>(ref T row);

    private async Task ParseCSVRecords<T>(string fileName, RowAction<T> callback) where T : new()
    {
        await Task.Run(() =>
        {
            try
            {
                string path = Path.Combine(DATA_PATH, fileName);
                Interlocked.Add(ref bytesToLoad, new FileInfo(path).Length);
                using var reader = new FileStream(path, FileMode.Open);

                var csv = new CSVParser<T>(csvSerializerOptions);
                var header = csv.Initialise(reader);
                var row = new T();
                long lastPos = 0;
                while (csv.ParseRow(ref header, reader, ref row))
                {
                    callback(ref row);

                    if (reader.Position != lastPos)
                    {
                        Interlocked.Add(ref bytesLoaded, reader.Position - lastPos);
                        lastPos = reader.Position;
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.LogError(ex.Message);
            }
        });
    }

    public Stop? GetStopInfo(string? ID)
    {
        if (string.IsNullOrEmpty(ID))
            throw new ArgumentNullException();
        if (!ready)
            throw new NotReadyException();

        if (stops.TryGetValue(ID, out var stopInfo))
            return stopInfo;

        throw new KeyNotFoundException($"Stop not found '{ID}'!");
    }

    /// <summary>
    /// Gets The list of all stops, not including child stops.
    /// </summary>
    /// <returns>A list of all stops.</returns>
    /// <exception cref="NotReadyException"></exception>
    public List<Stop> GetStops(string? query)
    {
        // DISABLED SEEKING FOR ORPHAN STOPS - SBB SEEMS TO ALLWAYS ASSIGN PARENTS
        if (!ready)
            throw new NotReadyException();

        // TODO: This list could be cached. => Actually, what if parents was just a Set of Stops?
        List<Stop> stopList = new();
        List<string> IDs = new();

        /*if (query != null)
            using (var reader = IndexReader.Open(directory, true))
            {
                var searcher = new IndexSearcher(reader);

                // Perform a sample query
                var queryParser = new QueryParser(Lucene.Net.Util.Version.LUCENE_30, "stop name", analyzer);
                var luceneQuery = queryParser.Parse(query);

                var hits = searcher.Search(luceneQuery, 10);
                foreach (var hit in hits.ScoreDocs)
                {
                    var foundDoc = searcher.Doc(hit.Doc);
                    stopList.Add(stops[foundDoc.Get("id")]);
                }
            }

        else*/
            foreach (var stp in parents)
            {
                if (string.IsNullOrEmpty(stp))
                    continue;

                var stop = stops[stp];
                if (query == null || stop.name.Contains(query, StringComparison.OrdinalIgnoreCase))
                {
                    stopList.Add(stop);
                    IDs.Add(stp);
                    if (stop.routes == null)
                    {
                        foreach (var child in stop.children)
                        {
                            stop.routes ??= new();
                            stop.routes.UnionWith(child.routes);
                        }
                    }
                }
            }

        //foreach (var stp in this.stops)
        //{
        //    if (!IDs.Contains(stp.Key))
        //    {
        //        IDs.Add(stp.Key);
        //        stopList.Add(stp.Value);
        //    }
        //}

        return stopList;
    }

    /// <summary>
    /// Gets all the stops within a given radius (Manhattan distance) of a position.
    /// </summary>
    /// <param name="centre">The centre position around which to search for nearby stops.</param>
    /// <param name="radius">The Manhattan distance (in meters (approx)) to search for nearby stops.</param>
    /// <param name="includeChildren"></param>
    /// <returns>A list of all stops within the given radius.</returns>
    /// <exception cref="NotReadyException"></exception>
    public IEnumerable<Stop> GetNearbyStops(Position centre, float radius, bool includeChildren = true, bool includeParents = true)
    {
        if (!ready)
            throw new NotReadyException();
        if (!includeParents && !includeChildren)
            return Enumerable.Empty<Stop>();

        radius = Helpers.DistanceToLat(radius);
        Bounds bounds = new(centre - radius, centre + radius);
        var res = stopPositions[bounds];
        if (includeChildren && includeParents)
            return res;
        if (includeChildren)
            return res.Where(x => !parents.Contains(x.stopID));

        return res.Where(x => parents.Contains(x.stopID));
    }

    /// <summary>
    /// Get Departures from row stop & timestamp limited by n minutes.
    /// </summary>
    /// <param name="ID">The stop id to get departures for.</param>
    /// <param name="time">The time to get departures for.</param>
    /// <param name="limit">The time span in minutes to get departures for.</param>
    /// <returns>A list of departures for the given parameters.</returns>
    /// <exception cref="NotReadyException"></exception>
    /// <exception cref="ArgumentNullException"></exception>
    /// <exception cref="KeyNotFoundException"></exception>
    public List<DepartureResponse> GetDepartures(string? ID, DateTime time, int limit)
    {
        List<DepartureResponse> departureResponses = new();

        if (string.IsNullOrEmpty(ID))
            throw new ArgumentException();

        if (!ready)
            throw new NotReadyException();

        try
        {
            //var stop = stops.GetValueRefOrNullRef(ID);
            var stop = this.stops[ID];
            for (int hour = 47; hour > 0; hour--)
            {
                DateTime testTime;
                if (hour < 24)
                    testTime = new(time.Year, time.Month, time.Day, hour, 0, 0);
                else
                    testTime = new(time.Year, time.Month, time.Day - (hour / 24), hour % 24, 0, 0);


                departureResponses.AddRange(GetDeparturesForStop(stop, time, limit, testTime, hour));
                foreach (var child in stop.children)
                    departureResponses.AddRange(GetDeparturesForStop(child, time, limit, testTime, hour));
            }
        }
        catch (KeyNotFoundException)
        {
            throw;
        }
        departureResponses.Sort();
        return departureResponses;
    }

    private IEnumerable<DepartureResponse> GetDeparturesForStop(Stop stop, DateTime requestTime, int limit, DateTime testTime, int hour)
    {
        long minTime = requestTime.Ticks;
        long maxTime = requestTime.AddMinutes(limit).Ticks;
        DateOnly testDate = new(testTime.Year, testTime.Month, testTime.Day);

        var trips = stop.trips[hour];
        if (trips.Count == 0)
            yield break;

        foreach (var (tripID, stopIndex) in trips)
        {
            Trip trip = this.Trips[tripID];
            // Check it falls within the test range
            if (testDate < trip.CalendarDates.startDate || testDate > trip.CalendarDates.endDate)
                continue;

            DateTime tripTime = testDate.AsDateTime();
            tripTime = tripTime.AddSeconds(trip.StopTimes[stopIndex].departure.time);
            int depDelay = 0;
            int arrDelay = 0;
            // Apply any real-time update data if it exists
            if (RTData?.TryGetValue(trip.TripId, out RealTimeUpdate value) ?? false)
            {
                if (value.stopTimes.TryGetValue((uint)stopIndex, out var timeUpdate))
                {
                    tripTime.AddSeconds(timeUpdate.departureDelay ?? 0);
                    depDelay = timeUpdate.departureDelay ?? 0;
                    arrDelay = timeUpdate.arrivalDelay ?? 0;
                }
            }

            // Finally, check if the trip time falls within the search range
            if (tripTime.Ticks >= minTime && tripTime.Ticks <= maxTime)
            {
                // TODO: Should this check be done before getting RT data? It could be faster depending on the data. And checking the bit array is very fast.
                if (trip.CalendarDates.validDates.Get(testDate.DayNumber - trip.CalendarDates.startDate.DayNumber))
                {
                    yield return new DepartureResponse(this.Destinations[trip.Destination],
                        trip.Route, (tripTime - requestTime).TotalMinutes, tripTime, tripID, arrDelay, depDelay, stop, testDate, stopIndex);
                }
            }
        }
    }

    /// <summary>
    /// Gets the estimated positions of all vehicles within the given bounds.
    /// </summary>
    /// <param name="bounds">The area within which to get vehicle positions.</param>
    /// <returns>A GeoJSON collection of features representing the vehicle positions.</returns>
    /// <exception cref="NotReadyException"></exception>
    public GeoJsonCollection GetVehicleEstimatedPositions(Bounds? bounds)
    {
        if (!ready)
            throw new NotReadyException();

        List<GeoJsonFeature> features = new();
        foreach (KeyValuePair<string, Position> estimatedPosition in EstimatedPositions)
        {
            if (bounds is Bounds b)
            {
                if (b.Contains(estimatedPosition.Value))
                    features.Add(new GeoJsonFeature(new GeoJsonGeometrySinglePoint("Point", estimatedPosition.Value), new() { ["tripID"] = estimatedPosition.Key }));
            }
            else
            {
                features.Add(new GeoJsonFeature(new GeoJsonGeometrySinglePoint("Point", estimatedPosition.Value), new() { ["tripID"] = estimatedPosition.Key }));
            }
        }
        return new GeoJsonCollection(features);
    }

    private void ComputePositions(object? state)
    {
        if (!ready) return;

        var sw = System.Diagnostics.Stopwatch.StartNew();
        var now = DateTime.Now;
        ConcurrentDictionary<string, Position> tripPositions = new();
        Parallel.ForEach(Partitioner.Create(trips, true), (trip, _, tripIndex) =>
        {
            for (int i = 1; i < trip.StopTimes.Count; i++)
            {
                var dep = trip.StopTimes[i - 1].departure.ToDateTime(now);
                var arr = trip.StopTimes[i].arrival.ToDateTime(now);
                if (dep < now && now <= arr)
                {
                    var date = new DateOnly(dep.Year, dep.Month, dep.Day);
                    if (trip.CalendarDates.validDates.Get(date.DayNumber - trip.CalendarDates.startDate.DayNumber))
                    {
                        var position = CalculatePositionOnShape(
                                trip.StopTimes[i - 1].shapeDistanceTraveled +
                                (trip.StopTimes[i].shapeDistanceTraveled - trip.StopTimes[i - 1].shapeDistanceTraveled) /
                                ((arr - dep).Ticks * now.Ticks),
                                trip.Shape
                            );
                        if (position != null)
                            tripPositions.AddOrUpdate(trip.TripId, (Position)position, (_, __) => { return (Position)position; });
                    }
                    break;
                }
            }
        });

        this.estimatedPositions = new(tripPositions.ToArray());
        // Get the elapsed requestTime as row TimeSpan value.
        TimeSpan ts = sw.Elapsed;
        string elapsedTime = FormatTimeSpan(ts);
        Debug.Log($"Iterated over trip estimatedPosition in: {elapsedTime}");
    }

    private static string FormatTimeSpan(TimeSpan ts)
    {
        // Format and display the TimeSpan value.
        return string.Format("{0:00}:{1:00}:{2:00}.{3:00}",
            ts.Hours, ts.Minutes, ts.Seconds,
            ts.Milliseconds / 10);
    }

    private Position? CalculatePositionOnShape(float? PositionOnLine, Shape? Shape)
    {
        if (Shape == null || PositionOnLine == null)
            return null;

        if (PositionOnLine <= 0) return Shape.Points[0];

        var cumulativeDist = 0.0;
        for (int i = 1; i < Shape.Points.Length; i++)
        {
            Position last_point = Shape.Points[i - 1];
            Position point = Shape.Points[i];
            double segmentDistance = Helpers.ComputeHaversineDistance(last_point, point);
            if (cumulativeDist + segmentDistance >= PositionOnLine)
            {
                var remainingDist = PositionOnLine - cumulativeDist;
                var f = remainingDist / segmentDistance;
                return new Position((float)(last_point.lat + f * (point.lat - last_point.lat)), (float)(last_point.lon + f * (point.lon - last_point.lon)));
            }

            cumulativeDist += segmentDistance;
        }

        return Shape.Points[^1];
    }

    /// <summary>
    /// Gets the data relating to a specific trip on a specific date
    /// </summary>
    /// <param name="tripId"></param>
    /// <param name="date"></param>
    /// <returns></returns>
    /// <exception cref="NotReadyException"></exception>
    public TripDataResponse GetTripInfo(int tripId, DateOnly date)
    {
        if (!ready)
            throw new NotReadyException();
        var trip = this.trips[tripId];
        var stops = new List<ThermometerItem>();
        var nextStop = -1;
        DateTime currentTime = DateTime.Now;
        for (int i = 0; i < trip.StopTimes.Count; i++)
        {
            var st = trip.StopTimes[i];

            DateTime tripDTime = date.AsDateTime();
            tripDTime = tripDTime.AddSeconds(trip.StopTimes[i].departure.time);

            DateTime tripATime = date.AsDateTime();
            tripATime = tripATime.AddSeconds(trip.StopTimes[i].arrival.time);
            int depDelay = 0;
            int arrDelay = 0;
            // Apply any real-time update data if it exists
            if (RTData?.TryGetValue(trip.TripId, out RealTimeUpdate value) ?? false)
            {
                if (value.stopTimes.TryGetValue((uint)i, out var timeUpdate))
                {
                    tripDTime.AddSeconds(timeUpdate.departureDelay ?? 0);
                    tripATime.AddSeconds(timeUpdate.arrivalDelay ?? 0);
                    depDelay = timeUpdate.departureDelay ?? 0;
                    arrDelay = timeUpdate.arrivalDelay ?? 0;
                }
            }

            
            var ArrivalMinutes = (tripATime - currentTime).TotalMinutes;
            if (nextStop == -1 && ArrivalMinutes > 0)
            {
                nextStop = i;
            }


            stops.Add(new() { 
                Stop = trip.StopList.Stops[i],
                ArrivalTime = tripATime,
                DepartureTime = tripDTime,
                DepartureMinutes = (tripDTime - currentTime).TotalMinutes,
                ArrivalMinutes = ArrivalMinutes,
            });
        }
        var timeSince1stStop = (DateTime.Now - trip.StopTimes[0].departure.ToDateTime(date)).TotalSeconds;
        var currentTimePosition = Math.Max(timeSince1stStop, 0);
        var tripDuration = (trip.StopTimes[^1].arrival.time - trip.StopTimes[0].departure.time) - (int)Math.Min(0, timeSince1stStop);
        polylineSB.Clear();
        var shapeStr = trip.Shape != null ? PolylineCodec.Encode(trip.Shape.Points, polylineSB) : "";
        return new(stops, shapeStr, nextStop == -1 ? null : stops[nextStop], currentTimePosition, tripDuration, trip.Route, destinations[trip.Destination]);
    }

    public void DeDupeShapes()
    {
        Dictionary<(string, int), (Shape, StopList)> shapesHashSet = new();
        StringDict<int> shapeCounts = new();
        StringDict<string> tripShapes = new();
        foreach (var trip in trips)
        {
            if (trip.Shape == null)
                continue;
            var rt = ((int)trip.Route.RouteType);
            var hsh = CalculateHash(trip.StopList.Stops
            .Select(item => (item.stopID))
            .Aggregate((total, nextCode) => total + nextCode));
            var shp_id = $"{rt:X}{hsh:X}";
            bool found = false;
            if (!shapeCounts.TryGetValue(shp_id, out var count)) {
                count = 0;
                shapeCounts.Add(shp_id, 0);
            } else
            {
                for (int i = 0; i < count; i++)
                {
                    if (Enumerable.SequenceEqual(shapesHashSet[(shp_id, i)].Item2.Stops, trip.StopList.Stops))
                    {
                        found = true;
                        tripShapes[trip.TripId] = shp_id + 0;
                    }
                }
            }
            if (!found)
            {
                shapeCounts[shp_id] = count + 1;
                shapesHashSet.Add((shp_id, count), (trip.Shape, trip.StopList));

                tripShapes[trip.TripId] = shp_id + (count);
            }
        }
        Console.WriteLine($"Processed Shapes: ({shapesHashSet.Count} / {this.Trips.Length}) - {(1.0 - (shapesHashSet.Count / this.Trips.Length)) * 100.0}% Saving");
        string path = Path.Combine(DATA_PATH, "shapes_minified.txt");
        string path2 = Path.Combine(DATA_PATH, "shapes.txt");
        using (StreamWriter outputFile = new StreamWriter(path))
        {
            outputFile.WriteLine("shape_id,shape_pt_lat,shape_pt_lon,shape_pt_sequence,shape_dist_traveled");
            foreach (var shape in shapesHashSet)
            {
                var cumDist = 0.0;
                for (var i = 0; i < shape.Value.Item1.Points.Length; i++)
                {
                    var pnt = shape.Value.Item1.Points[i];
                    outputFile.WriteLine($"{shape.Key.Item1}{shape.Key.Item2},{pnt.lat},{pnt.lon},{i},{Math.Round(cumDist + Helpers.ComputeHaversineDistance(pnt, shape.Value.Item1.Points[Math.Max(i - 1, 0)]), 5)}");
                }
            }
        }
        var newLen = new FileInfo(path).Length;
        var oldLen = new FileInfo(path2).Length;
        Console.WriteLine($"Saved Shapes: ({PrettyPrintBytes(newLen)}) - {(1.0 - (newLen / oldLen)) * 100.0}% Saving");



        path = Path.Combine(DATA_PATH, "trips_minified.txt");
        path2 = Path.Combine(DATA_PATH, "trips.txt");

        // Regex to match CSV fields, handling quoted fields with commas
        string csvPattern = @"(?:^|,)(?:""(?<field>[^""]*)""|(?<field>[^,]*))";

        using (StreamReader reader = new StreamReader(path2))
        using (StreamWriter writer = new StreamWriter(path))
        {
            string line;
            bool isFirstLine = true;

            while ((line = reader.ReadLine()) != null)
            {
                // Write the header line without modification
                if (isFirstLine)
                {
                    writer.WriteLine(line);
                    isFirstLine = false;
                    continue;
                }

                // Use regex to match the CSV fields
                var matches = Regex.Matches(line, csvPattern);

                // Convert matches to a list of field values
                string[] fields = new string[matches.Count];
                for (int i = 0; i < matches.Count; i++)
                {
                    fields[i] = matches[i].Groups["field"].Value;
                }

                // Extract the trip_id (3rd field, index 2)
                string tripId = fields[2];

                // Check the current shape_id (8th field, index 7)
                string currentShapeId = fields[7];

                // If shape_id is empty (""), or you want to update it anyway, replace it
                if (tripShapes.ContainsKey(tripId))
                    fields[7] = tripShapes[tripId] ?? "";
                else
                    fields[7] = "";

                // Reconstruct the line, handling quotes properly
                string updatedLine = ReconstructCsvLine(fields);

                // Write the updated line to the output file
                writer.WriteLine(updatedLine);
            }
        }



        newLen = new FileInfo(path).Length;
        Console.WriteLine($"Saved Trips: ({PrettyPrintBytes(newLen)})");

    }

    static ulong CalculateHash(string read)
    {
        /*FarmHash32 hasher = new(10102020);
        return BitConverter.ToUInt32(hasher.ComputeHash(Encoding.ASCII.GetBytes(read)), 0);*/
        return (ulong)StringDict<int>.GetKeyHash(read);
    }


    // Helper method to find the index of the nth comma
    static int FindNthComma(string line, int n)
    {
        int commaCount = 0;
        for (int i = 0; i < line.Length; i++)
        {
            if (line[i] == ',')
            {
                commaCount++;
                if (commaCount == n)
                {
                    return i;
                }
            }
        }
        return -1; // Not enough commas
    }
    // Helper function to reconstruct a CSV line, quoting fields that need it
    static string ReconstructCsvLine(string[] fields)
    {
        for (int i = 0; i < fields.Length; i++)
        {
            // If a field contains a comma, wrap it in quotes
            if (fields[i].Contains(","))
            {
                fields[i] = $"\"{fields[i]}\"";
            }
        }
        return string.Join(",", fields);
    }
}

internal struct StopsResult
{
    public StringDict<Stop> stops;
    public StringDict<List<Stop>> parents;
    public StringDict<List<TempStopTime>> stopTimes;

    public StopsResult(StringDict<Stop> stops, StringDict<List<Stop>> parents, StringDict<List<TempStopTime>> stopTimes)
    {
        this.stops = stops;
        this.parents = parents;
        this.stopTimes = stopTimes;
    }

    internal void Deconstruct(out StringDict<Stop> stops, out StringDict<List<Stop>> parents, out StringDict<List<TempStopTime>> stopTimes)
    {
        stops = this.stops;
        parents = this.parents;
        stopTimes = this.stopTimes;
    }

    public static implicit operator (StringDict<Stop> stops, StringDict<List<Stop>> parents, StringDict<List<TempStopTime>> tmpStopTimes)(StopsResult value)
    {
        return (value.stops, value.parents, value.stopTimes);
    }

    public static implicit operator StopsResult((StringDict<Stop> stops, StringDict<List<Stop>> parents, StringDict<List<TempStopTime>> stopTimes) value)
    {
        return new StopsResult(value.stops, value.parents, value.stopTimes);
    }
}

internal struct RoutesResult
{
    public StringDict<Agency> agencies;
    public StringDict<Route> routes;

    public RoutesResult(StringDict<Agency> agencies, StringDict<Route> routes)
    {
        this.agencies = agencies;
        this.routes = routes;
    }

    internal void Deconstruct(out StringDict<Agency> agencies, out StringDict<Route> routes)
    {
        agencies = this.agencies;
        routes = this.routes;
    }

    public static implicit operator (StringDict<Agency> agencies, StringDict<Route> routes)(RoutesResult value)
    {
        return (value.agencies, value.routes);
    }

    public static implicit operator RoutesResult((StringDict<Agency> agencies, StringDict<Route> routes) value)
    {
        return new RoutesResult(value.agencies, value.routes);
    }
}

internal struct ShapesResult
{
    public StringDict<List<Position>> shapes;

    public ShapesResult(StringDict<List<Position>> shapes)
    {
        this.shapes = shapes;
    }
}

internal struct CalendarDatesResult
{
    public StringDict<CalendarDates> calendarDates;

    public CalendarDatesResult(StringDict<CalendarDates> calendarDates)
    {
        this.calendarDates = calendarDates;
    }
}

internal struct StopTimesResult
{
    public StringDict<List<GTFSStopTime>> stopTimes;

    public StopTimesResult(StringDict<List<GTFSStopTime>> stopTimes)
    {
        this.stopTimes = stopTimes;
    }
}

#endif