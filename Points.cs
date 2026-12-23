using System.Collections.Generic;

internal sealed class Points<T>
{
    readonly List<T> items = new List<T>();
    public int Active { get; private set; }
    public int Remaining { get; private set; }
    public int Count { get { return items.Count; } }
    public T this[int index] { get { return items[index]; } }

    public Points() { Clear(); }
    public void Clear() { Cancel(); items.Clear(); Active = -1; }
    public void Cancel() { Remaining = 0; }
    public void Begin()
    {
        Remaining = Count;
        if (Count > 0) Active = 0;
    }
    public void SelectOne(int index)
    {
        if (index < 0 || index >= Count) return;
        Active = index;
        Remaining = 1;
    }
    public bool TryAssign(out T value)
    {
        value = default(T);
        if (Remaining == 0) return false;
        value = items[Active];
        if (--Remaining > 0) Active++;
        return true;
    }
    public void Place(T point, bool append)
    {
        Cancel();
        if (!append) Clear();
        items.Add(point);
        Active = Count - 1;
    }
    public void Next()
    {
        Cancel();
        if (Count > 0) Active = (Active + 1) % Count;
    }
    public void RemoveActive()
    {
        Cancel();
        if (Active < 0) return;
        items.RemoveAt(Active);
        if (Active == Count) Active--;
    }
}
