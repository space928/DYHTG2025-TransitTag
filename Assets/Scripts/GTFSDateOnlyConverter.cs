using System;

#nullable enable

public class GTFSDateOnlySerializer : ICustomCSVSerializer
{
    public object? Deserialize(ReadOnlySpan<char> data, int lineNumber)
    {
        return DateOnly.ParseExact(data, "yyyyMMdd");
    }
}
