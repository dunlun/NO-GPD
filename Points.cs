using System.Collections.Generic;

internal sealed class Points<T>
{
    readonly List<T> items = new List<T>();
    public int Active { get; private set; }
    public int Count { get { return items.Count; } }
    public T this[int index] { get { return items[index]; } }

    public Points() { Clear(); }
    public void Clear() { items.Clear(); Active = -1; }
    public void Place(T point, bool append)
    {
        if (!append) Clear();
        items.Add(point);
        Active = Count - 1;
    }
    public void Next()
    {
        if (Count > 0) Active = (Active + 1) % Count;
    }
    public void RemoveActive()
    {
        if (Active < 0) return;
        items.RemoveAt(Active);
        if (Active == Count) Active--;
    }
}
