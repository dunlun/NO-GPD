using System.Collections.Generic;

internal sealed class Points<T>
{
    sealed class Marker
    {
        public int Id;
        public bool Selected;
        public T Value;
    }

    readonly List<Marker> items = new List<Marker>();
    readonly List<Marker> selected = new List<Marker>();
    int nextId = 1;
    int cursor = -1;

    public int Count { get { return items.Count; } }
    public int Remaining { get { return selected.Count; } }
    public int Revision { get; private set; }
    public int SelectionNumber(int index) { return selected[index].Id; }
    public int Active { get { return Remaining == 0 ? cursor : items.IndexOf(selected[0]); } }
    public T this[int index] { get { return items[index].Value; } }
    public int Number(int index) { return items[index].Id; }
    public int ResolveTap(int pressed, int released)
    {
        int id = pressed > 0 ? pressed : released;
        if (id > 0)
            for (int i = 0; i < items.Count; i++)
                if (items[i].Id == id) return i;
        return -1;
    }
    public static bool WithinRadius(float[] distancesSquared, float radius)
    {
        foreach (float d in distancesSquared)
            if (d <= radius * radius) return true;
        return false;
    }
    public bool Selected(int index) { return items[index].Selected; }
    public T Selection(int index) { return selected[index].Value; }

    public void Place(T value)
    {
        items.Add(new Marker { Id = nextId++, Value = value });
        cursor = Count - 1;
    }

    public void Toggle(int index)
    {
        if (index < 0 || index >= Count) return;
        Revision++;
        cursor = index;
        var marker = items[index];
        if (marker.Selected) selected.Remove(marker);
        else selected.Add(marker);
        marker.Selected = !marker.Selected;
    }

    // Holding Select adds points in placement order, without toggling prior selections.
    public int SelectNearby(float[] distancesSquared, float radius)
    {
        int added = 0;
        for (int i = 0; i < Count; i++)
        {
            if (distancesSquared[i] > radius * radius || Selected(i)) continue;
            Toggle(i);
            added++;
        }
        return added;
    }

    public void Cancel()
    {
        if (Remaining == 0) return;
        Revision++;
        foreach (var marker in selected) marker.Selected = false;
        selected.Clear();
    }
    public bool DeselectNumber(int number)
    {
        int index = selected.FindIndex(marker => marker.Id == number);
        if (index < 0) return false;
        cursor = items.IndexOf(selected[index]);
        selected[index].Selected = false;
        selected.RemoveAt(index);
        Revision++;
        return true;
    }
    public void DeselectLast()
    {
        if (Remaining == 0) return;
        Revision++;
        selected[Remaining - 1].Selected = false;
        selected.RemoveAt(Remaining - 1);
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
        if (selected.Remove(items[index])) Revision++;
        items.RemoveAt(index);
        cursor = System.Math.Min(index, Count - 1);
        if (Count == 0) nextId = 1;
    }

}

// Each press has a separate cursor. A release must be confirmed before the next.
internal sealed class Salvo
{
    public int Index { get; private set; }
    public int Limit { get; private set; }
    public int Revision { get; private set; }
    public bool Waiting { get; private set; }
    public bool Latched { get; private set; }
    public bool Active { get { return Index < Limit; } }
    public void ReleaseButton() { Latched = false; }
    public void Stop() { Limit = Index; Waiting = false; }
    public bool Start(int count, int loaded, int revision)
    {
        if (Latched || Active || count <= 0 || loaded <= 0) return false;
        Latched = true;
        Index = 0;
        Limit = System.Math.Min(count, loaded);
        Revision = revision;
        Waiting = true;
        return true;
    }
    public bool RequestNext(int revision)
    {
        if (revision != Revision) Stop();
        if (!Active || Waiting) return false;
        Waiting = true;
        return true;
    }
    public void Confirm()
    {
        if (!Waiting) return;
        Waiting = false;
        Index++;
    }
}
