

using System;
using System.ComponentModel;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using System.Xml.Serialization;
using Unity.Mathematics;
using UnityEngine;

public static class Helpers
{
    const double R = 6371000;
    public static double ComputeHaversineDistance(Position p1, Position p2)
    {
        var phi1 = p1.lat * Math.PI / 180.0;
        var phi2 = p2.lat * Math.PI / 180.0;
        var deltaPhi = (p2.lat - p1.lat) * Math.PI / 180.0;
        var deltaLambda = (p2.lon - p1.lon) * Math.PI / 180.0;

        double a = Math.Sin(deltaPhi / 2) * Math.Sin(deltaPhi / 2) +
                   Math.Cos(phi1) * Math.Cos(phi2) *
                   Math.Sin(deltaLambda / 2) * Math.Sin(deltaLambda / 2);
        double c = 2 * Math.Atan2(Math.Sqrt(a), Math.Sqrt(1 - a));
        return R * c;
    }

    public static float DistanceToLat(float dist)
    {
        return dist * 180 / MathF.PI / (float)R;
    }

    public const float WORLD_SCALE = 512;

    public static Vector3 LatLongToVec3(Position pos)
    {
        float n = WORLD_SCALE;//MathF.Pow(2, pos.z);
        float xtile = n * ((pos.lon + 180) / 360);
        float ytile = n * (1 - (math.log(math.tan(pos.lat * math.TORADIANS) + 1 / math.cos(pos.lat * math.TORADIANS)) / math.PI)) / 2;
        return new(-xtile, 0, ytile);
    }

    public static Position Vec3ToLatLong(Vector3 pos)
    {
        float n = WORLD_SCALE;
        float lon_deg = -pos.x / n * 360 - 180;
        float lat_rad = math.atan(math.sinh(math.PI * (1 - 2 * pos.z / n)));
        float lat_deg = lat_rad * 180 / math.PI;

        return new(lat_deg, lon_deg);
    }

    public static Vector3 TileToVec3(int x, int y, int z)
    {
        int n = 1 << z;
        float f = WORLD_SCALE / n;
        return new(-x * f, 0, y * f);
    }

    public static Vector3Int Vec3ToTile(Vector3 pos, int z)
    {
        int n = 1 << z;
        float f = n / WORLD_SCALE;
        return new((int)(-pos.x * f), (int)(pos.z * f), z);
    }

    public static Vector3Int LatLongToTile(Position pos, int zoom) 
    {
        int n = 1 << zoom;
        int xtile = n * (int)((pos.lon + 180) / 360);
        int ytile = (int)(n * (1 - (math.log(math.tan(pos.lat) + 1 / math.cos(pos.lat)) / math.PI)) / 2);

        return new(xtile, ytile, zoom);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static uint RoundUpToPowerOf2(uint value)
    {
        return math.ceilpow2(value);
    }

    public static T CreateDelegate<T>(this DynamicMethod meth)
        where T : Delegate
    {
        return (T)meth.CreateDelegate(typeof(T));
    }

    public static T CreateDelegate<T>(this MethodInfo meth)
        where T : Delegate
    {
        return (T)meth.CreateDelegate(typeof(T));
    }

    public static T CreateDelegate<T>(this MethodInfo meth, object target)
        where T : Delegate
    {
        return (T)meth.CreateDelegate(typeof(T), target);
    }

    public static void Sort<T>(this Span<T> span, Func<T, T, int> compare)
    {
        if (span.Length <= 1)
            return;

        int p = Partition(span, compare);

        Sort(span[0..p], compare);
        Sort(span[p..], compare);
    }

    private static int Partition<T>(Span<T> span, Func<T, T, int> compare)
    {
        var pivot = span[^1];
        int i = 0;
        for (int j = i; j < span.Length; j++)
        {
            if (compare(span[j], pivot) < 0)
            {
                (span[i], span[j]) = (span[j], span[i]);
                i++;
            }
        }
        (span[i], span[^1]) = (span[^1], span[i]);
        return i;
    }

    public static Vector3 WithX(this Vector3 vec, float x) => new(x, vec.y, vec.z);
    public static Vector3 WithY(this Vector3 vec, float y) => new(vec.x, y, vec.z);
    public static Vector3 WithZ(this Vector3 vec, float z) => new(vec.x, vec.y, z);
}

#if !NETSTANDARD
//[assembly: TypeForwardedTo(typeof(System.Range))]
#else
namespace System.Runtime.CompilerServices
{
#if !NET5_0_OR_GREATER

    [EditorBrowsable(EditorBrowsableState.Never)]
    internal static class IsExternalInit { }

#endif // !NET5_0_OR_GREATER

#if !NET7_0_OR_GREATER

    [AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct | AttributeTargets.Field | AttributeTargets.Property, AllowMultiple = false, Inherited = false)]
    internal sealed class RequiredMemberAttribute : Attribute { }

    [AttributeUsage(AttributeTargets.All, AllowMultiple = true, Inherited = false)]
    internal sealed class CompilerFeatureRequiredAttribute : Attribute
    {
        public string FeatureName => featureName;
        public bool IsOptional { get; init; }

        public const string RefStructs = nameof(RefStructs);
        public const string RequiredMembers = nameof(RequiredMembers);

        private readonly string featureName;

        public CompilerFeatureRequiredAttribute(string featureName)
        {
            this.featureName = featureName;
        }
    }

#endif // !NET7_0_OR_GREATER
}
#endif

