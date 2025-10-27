using System;
using System.Buffers;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// An automatically de-duplicating list of strings.
/// </summary>
public class CachedSequence<T> : IDisposable //CachedSequence<F, T> where F : notnull
{
    private readonly StringDict<int> valuesToInds = new();
    private readonly List<string> indsToValues = new();
    //private readonly Lookup<int, (int[] inds, T seq)> sequenceCache = [];
    private readonly Dictionary<int, List<(int[] inds, T seq)>> sequenceCache = new();
    private int[] currSequence;
    private int currSequenceIndex = 0;

    public CachedSequence(IEnumerable<string> values)
    {
        int i = 0;
        foreach (var value in values)
        {
            valuesToInds.Add(value, i++);
            indsToValues.Add(value);
        }
        currSequence = ArrayPool<int>.Shared.Rent(16);
    }

    public void Start(int capacity = 16)
    {
        currSequenceIndex = 0;
        if (currSequence.Length < capacity || capacity > currSequence.Length * 4)
        {
            ArrayPool<int>.Shared.Return(currSequence);
            currSequence = ArrayPool<int>.Shared.Rent(capacity);
        }
    }

    private void Grow()
    {
        int nCapacity = currSequence.Length << 1;
        var oldSeq = currSequence;
        currSequence = ArrayPool<int>.Shared.Rent(nCapacity);
        oldSeq.CopyTo(currSequence, 0);
        ArrayPool<int>.Shared.Return(oldSeq);
    }

    /*public void Add(ReadOnlySpan<char> value)
    {

    }*/

    public void Add(string value)
    {
        if (currSequenceIndex >= currSequence.Length)
            Grow();

        int ind = valuesToInds[value];
        currSequence[currSequenceIndex++] = ind;
    }

    public T Finish(Func<IEnumerable<string>, T> onCreate)
    {
        int hash = 0;
        for (int i = 0; i < currSequenceIndex; i++)
        {
            hash = HashCode.Combine(hash, currSequence[i]);
        }

        if (!sequenceCache.TryGetValue(hash, out var bucket))
        {
            bucket = new();
            sequenceCache.Add(hash, bucket);
        }

        foreach (var seq in bucket)
        {
            if (seq.inds.AsSpan().SequenceEqual(new ArraySegment<int>(currSequence, 0, currSequenceIndex)))
            {
                // Found a cached sequence
                return seq.seq;
            }
        }

        // Make a new entry
        (int[] inds, T seq) newSeq;
        newSeq.inds = currSequence[..currSequenceIndex];
        newSeq.seq = onCreate(newSeq.inds.Select(x => indsToValues[x]));
        bucket.Add(newSeq);

        return newSeq.seq;
    }

    public void Dispose()
    {
        // sequenceCache.Clear();
        // valuesToInds.Clear();
        // indsToValues.Clear();
        ArrayPool<int>.Shared.Return(currSequence);
    }
}
