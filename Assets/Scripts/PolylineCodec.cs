using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

/// <summary>
/// Decodes an encoded path string into a sequence of LatLngs.
/// See https://developers.google.com/maps/documentation/utilities/polylinealgorithm
/// </summary>
/// <remarks>
/// Ported from the original:
/// https://github.com/googlemaps/js-polyline-codec/blob/main/src/index.ts
/// </remarks>
public static class PolylineCodec
{
    /// <summary>
    /// Decodes a string and returns the properties as a list.
    /// See https://developers.google.com/maps/documentation/utilities/polylinealgorithm
    /// </summary>
    public static List<Position> Decode(string encodedPath, int precision = 5)
    {
        float factor = MathF.Pow(10, -precision);

        int len = encodedPath.Length;

        // Preallocate to an upper bound on the final length, then truncate before returning.
        var path = new List<Position>(len);
        int index = 0;
        int lat = 0;
        int lon = 0;

        while (index < len)
        {
            int result = 1;
            int shift = 0;
            int b;
            do
            {
                b = encodedPath[index++] - 63 - 1;
                result += b << shift;
                shift += 5;
            } while (b >= 0x1f);
            lat += (result & 1) != 0 ? ~(result >> 1) : result >> 1;

            result = 1;
            shift = 0;
            do
            {
                b = encodedPath[index++] - 63 - 1;
                result += b << shift;
                shift += 5;
            } while (b >= 0x1f);
            lon += (result & 1) != 0 ? ~(result >> 1) : result >> 1;

            path.Add(new (lat * factor, lon * factor));
        }

        return path;
    }

    /// <summary>
    /// Encodes an array of objects having lat and lng properties.
    /// See https://developers.google.com/maps/documentation/utilities/polylinealgorithm
    /// </summary>
    public static string Encode(IEnumerable<Position> path, StringBuilder sb, int precision = 5)
    {
        float factor = MathF.Pow(10, precision);

        return PolylineEncodeLine(path.Select(x => x * factor), sb);
    }

    // --------------------------------------------
    private static string PolylineEncodeLine(IEnumerable<Position> path, StringBuilder sb)
    {
        //var v = new List<string>();
        int prevLat = 0, prevLon = 0;

        foreach (var item in path)
        {
            int lat = (int)MathF.Round(item.lat, MidpointRounding.AwayFromZero);
            int lon = (int)MathF.Round(item.lon, MidpointRounding.AwayFromZero);

            PolylineEncodeSigned(lat - prevLat, sb); // lat
            PolylineEncodeSigned(lon - prevLon, sb); // lon

            prevLat = lat;
            prevLon = lon;
        }

        return sb.ToString();
    }

    //Encoded, Signed, Not so scary
    private static void PolylineEncodeSigned(int value, StringBuilder sb)
    {
        PolylineEncodeUnsigned(value < 0 ? ~(value << 1) : value << 1, sb);
    }

    //Unsigned, woah, scary
    private static void PolylineEncodeUnsigned(int value, StringBuilder sb)
    {
        while (value >= 0x20)
        {
            sb.Append((char)((0x20 | (value & 0x1f)) + '?'));
            value >>= 5;
        }
        sb.Append((char)(value + '?'));
    }
}
