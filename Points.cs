using System.Collections.Generic;

internal sealed class Points<T>
{
    sealed class Marker
    {
        public int Id;
        public T Value;
    }

    readonly List<Marker> items = new List<Marker>();
    readonly List<Marker> selected = new List<Marker>();
    int nextId = 1;
    int cursor = -1;

    public int Count { get { return items.Count; } }
    public int Remaining { get { return selected.Count; } }
    public int Active { get { return Remaining == 0 ? cursor : items.IndexOf(selected[0]); } }
    public T this[int index] { get { return items[index].Value; } }
    public int Number(int index) { return items[index].Id; }
    public bool Selected(int index) { return selected.Contains(items[index]); }
    public T Selection(int index) { return selected[index].Value; }

    public void Place(T value)
    {
        items.Add(new Marker { Id = nextId++, Value = value });
        cursor = Count - 1;
    }

    public void Toggle(int index)
    {
        if (index < 0 || index >= Count) return;
        cursor = index;
        if (!selected.Remove(items[index])) selected.Add(items[index]);
    }

    public void Cancel() { selected.Clear(); }
    public void DeselectLast()
    {
        if (Remaining > 0) selected.RemoveAt(Remaining - 1);
    }

    public void Clear()
    {
        Cancel();
        items.Clear();
        cursor = -1;
        nextId = 1;
    }

    public void Next()
    {
        if (Count == 0) return;
        cursor = (Active + 1) % Count;
        Cancel();
    }

    public void RemoveActive()
    {
        int index = Active;
        if (index < 0) return;
        selected.Remove(items[index]);
        items.RemoveAt(index);
        cursor = System.Math.Min(index, Count - 1);
        if (Count == 0) nextId = 1;
    }

    public void ConfirmAssignment()
    {
        if (Remaining > 0) RemoveActive();
    }
}
