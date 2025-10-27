using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using UnityEngine;

#nullable enable

/*
 *   A simple KDTree for fast spatial indexing. 
 *   
 * The MIT License (MIT)
 * 
 * Copyright (c) 2024 Thomas Mathieson
 *  
 * Permission is hereby granted, free of charge, to any person obtaining a copy
 * of this software and associated documentation files (the "Software"), to deal
 * in the Software without restriction, including without limitation the rights
 * to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
 * copies of the Software, and to permit persons to whom the Software is
 * furnished to do so, subject to the following conditions:
 * 
 * The above copyright notice and this permission notice shall be included in all
 * copies or substantial portions of the Software.
 * 
 * THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
 * IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
 * FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
 * AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
 * LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
 * OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
 * SOFTWARE.
 * 
 */

/// <summary>
/// Represents a readonly k-d tree, allowing for fast spatial indexing and range searches of 2D data.
/// </summary>
/// <typeparam name="T">The type of the item stored within the tree.</typeparam>
public class KDTree<T> : IReadOnlyDictionary<Position, T>, IReadOnlyCollection<T>
{
    /// <summary>
    /// Constructs a new k-d tree from the given collection of items.
    /// </summary>
    /// <param name="nodes">The items to populate the tree with.</param>
    /// <param name="supportsIteration">Whether the tree should support iterating through all of 
    /// its items at the cost of extra memory usage.</param>
    public KDTree(IEnumerable<PositionalItem<T>> nodes, bool supportsIteration = false)
    {
        var latSorted = nodes.ToArray();
        //var lonSorted = nodes.ToArray();
        //Array.Sort(lonSorted, new LongitudeComparer());
        //Array.Sort(latSorted, LattitudeComparer.Shared);
        root = Build(latSorted);
        count = latSorted.Length;
        if (supportsIteration)
            items = latSorted;
    }

    private class LongitudeComparer : IComparer<PositionalItem<T>>
    {
        public int Compare(PositionalItem<T> x, PositionalItem<T> y) => x.pos.lon.CompareTo(y.pos.lon);

        private static LongitudeComparer instance = new();
        public static LongitudeComparer Shared => instance;
    }

    private class LattitudeComparer : IComparer<PositionalItem<T>>
    {
        public int Compare(PositionalItem<T> x, PositionalItem<T> y) => x.pos.lat.CompareTo(y.pos.lat);

        private static LattitudeComparer instance = new();
        public static LattitudeComparer Shared => instance;
    }

    private class KDNode
    {
        //public Position position;
        public T? value;
        public SplitDir splitDir;
        public Position pos;
        public (KDNode? left, KDNode? right) children;

        public KDNode() { }
        public KDNode(T? value, SplitDir split, Position pos)
        {
            this.value = value;
            this.splitDir = split;
            this.pos = pos;
        }

        public enum SplitDir
        {
            None,
            Lon,
            Lat
        }
    }

    private readonly KDNode? root;
    private readonly int count;
    private readonly PositionalItem<T>[]? items;

    private static KDNode? Build(in ArraySegment<PositionalItem<T>> nodes)
    {
        Stack<(KDNode parent, ArraySegment<PositionalItem<T>> nodes, int depth)> workStack = new();
        KDNode root = new();
        workStack.Push((root, nodes, 0));
        Span<Position> sorted = stackalloc Position[Math.Min(nodes.Count, 16)];

        while (workStack.TryPop(out var curr))
        {
            var subNodes = curr.nodes;
            var node = curr.parent;

            // Alternate between X and Y splits
            var splitDir = (KDNode.SplitDir)((curr.depth & 1) + 1);

            // Leaf node
            if (subNodes.Count == 0)
                continue; // Empty leaf
            if (subNodes.Count == 1)
            {
                var leaf = subNodes[0];
                node.value = leaf.val;
                node.splitDir = KDNode.SplitDir.None;
                node.pos = leaf.pos;
                continue;
            }

            // Construct node and children recursively
            Span<Position> sortedSpan = sorted[..Math.Min(sorted.Length, subNodes.Count)];
            if (subNodes.Count > 24)
            {
                // Pick 16 random nodes to compute the median of                
                for (int i = 0; i < sorted.Length; i++)
                    sorted[i] = subNodes[UnityEngine.Random.Range(0, subNodes.Count - 1)].pos;
            }
            else
            {
                for (int i = 0; i < sortedSpan.Length; i++)
                    sortedSpan[i] = subNodes[i].pos;
            }

            // Find the median and partition the nodes around it
            Position pos;
            int left = 0;
            int right = subNodes.Count - 1;
            if (splitDir == KDNode.SplitDir.Lon)
            {
                sortedSpan.Sort((a, b) => a.lon.CompareTo(b.lon));
                float median = sortedSpan[sortedSpan.Length / 2].lon;
                pos = new(0, median);
                for (; left <= right; left++)
                {
                    if (subNodes[left].pos.lon > median)
                    {
                        var tmp = subNodes[right];
                        subNodes[right--] = subNodes[left];
                        subNodes[left--] = tmp;
                    }
                }
            }
            else
            {
                sortedSpan.Sort((a, b) => a.lat.CompareTo(b.lat));
                float median = sortedSpan[sortedSpan.Length / 2].lat;
                pos = new(median, 0);
                for (; left <= right; left++)
                {
                    if (subNodes[left].pos.lat > median)
                    {
                        var tmp = subNodes[right];
                        subNodes[right--] = subNodes[left];
                        subNodes[left--] = tmp;
                    }
                }
            }

            node.splitDir = splitDir;
            node.pos = pos;
            node.children.left = new();
            node.children.right = new();
            left = Math.Clamp(left, 0, subNodes.Count - 1);
            workStack.Push((node.children.left, subNodes[..left], curr.depth + 1));
            workStack.Push((node.children.right, subNodes[left..], curr.depth + 1));
        }

        return root;
    }

    private static bool FindValue(in Position key, [MaybeNullWhen(false)] out T value, KDNode? node)
    {
        if (node == null)
        {
            value = default;
            return false;
        }

        if (node.splitDir == KDNode.SplitDir.None && node.pos == key)
        {
            value = node.value;
            return node.value != null;
        }

        if (node.splitDir == KDNode.SplitDir.Lat)
        {
            if (key.lat <= node.pos.lat)
                return KDTree<T>.FindValue(key, out value, node.children.left);
            else
                return KDTree<T>.FindValue(key, out value, node.children.right);
        }
        else
        {
            if (key.lon <= node.pos.lon)
                return KDTree<T>.FindValue(key, out value, node.children.left);
            else
                return KDTree<T>.FindValue(key, out value, node.children.right);
        }
    }

    private static void FindInRange(in Bounds range, KDNode? node, List<T> dst)
    {
        if (node == null)
            return;

        if (node.splitDir == KDNode.SplitDir.None && range.Contains(node.pos))
        {
            if (node.value != null)
                dst.Add(node.value);
            return;
        }

        if (node.splitDir == KDNode.SplitDir.Lat)
        {
            if (range.min.lat <= node.pos.lat)
                FindInRange(range, node.children.left, dst);
            if (range.max.lat > node.pos.lat)
                FindInRange(range, node.children.right, dst);
        }
        else
        {
            if (range.min.lon <= node.pos.lon)
                FindInRange(range, node.children.left, dst);
            if (range.max.lon > node.pos.lon)
                FindInRange(range, node.children.right, dst);
        }
    }

    public int Count => count;
    private readonly static KDTree<T> empty = new(Enumerable.Empty<PositionalItem<T>>());
    public static KDTree<T> Empty => empty;

    public T this[Position key]
    {
        get
        {
            if (KDTree<T>.FindValue(key, out var value, root))
                return value;
            else
                throw new KeyNotFoundException();
        }
    }
    /// <summary>
    /// Gets a list of items which fall within the given bounds.
    /// </summary>
    /// <param name="range">The bounds within which to search for items.</param>
    /// <returns>A list of items within the bounds or an empty list if no items were found.</returns>
    public ICollection<T> this[Bounds range]
    {
        get
        {
            List<T> res = new();
            FindInRange(range, root, res);
            return res;
        }
    }

    public bool ContainsKey(Position key) => KDTree<T>.FindValue(key, out _, root);

    public bool TryGetValue(Position key, [MaybeNullWhen(false)] out T value) => KDTree<T>.FindValue(key, out value, root);



    public IEnumerable<Position> Keys => items != null ? items.Select(x => x.pos) : throw new InvalidOperationException();
    public IEnumerable<T> Values => items != null ? items.Select(x => x.val) : throw new InvalidOperationException();

    public IEnumerator<KeyValuePair<Position, T>> GetEnumerator()
    {
        if (items == null)
            throw new InvalidOperationException();
        return items.Select(x => new KeyValuePair<Position, T>(x.pos, x.val)).GetEnumerator();
    }

    IEnumerator IEnumerable.GetEnumerator()
    {
        if (items == null)
            throw new InvalidOperationException();
        return items.Select(x => x.val).GetEnumerator();
    }

    IEnumerator<T> IEnumerable<T>.GetEnumerator()
    {
        if (items == null)
            throw new InvalidOperationException();
        return items.Select(x => x.val).GetEnumerator();
    }
}

/// <summary>
/// Represents an item with a 2D position.
/// </summary>
/// <typeparam name="T"></typeparam>
/// <param name="pos"></param>
/// <param name="val"></param>
public readonly struct PositionalItem<T>
{
    public readonly Position pos;
    public readonly T val;

    public PositionalItem(Position pos, T val)
    {
        this.pos = pos;
        this.val = val;
    }

    public static implicit operator (Position pos, T val)(PositionalItem<T> value)
    {
        return (value.pos, value.val);
    }

    public static implicit operator PositionalItem<T>((Position pos, T val) value)
    {
        return new PositionalItem<T>(value.pos, value.val);
    }

    public static implicit operator KeyValuePair<Position, T>(PositionalItem<T> value)
    {
        return new KeyValuePair<Position, T>(value.pos, value.val);
    }
}
