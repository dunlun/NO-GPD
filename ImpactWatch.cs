using System;
using System.Collections.Generic;

// Keep observation independent of editable markers and their selection queue.
internal sealed class ImpactWatch<T, P> where T : class
{
    internal sealed class Shot
    {
        public T Object;
        public int Id;
        public string Weapon;
        public string Tag { get { return "shot=" + Id + "; weapon=" + Weapon; } }
        public int Number;
        public P Point;
        public float Started, Expires;
        public bool Ended;
        public bool Atlatl, Terminal, Glide, Laser;
        public int Refreshes;
        public float Offset;
    }

    readonly List<Shot> shots = new List<Shot>();
    int lastId;
    public event Action<Shot, string> TrackingLost;
    public Shot First { get { return shots.Count == 0 ? null : shots[0]; } }
    public Shot ForSelection(Points<P> points)
    {
        return points.Remaining == 1 ? Latest(points.SelectionNumber(0), points.Selection(0)) : null;
    }
    public Shot Latest(int number, P point)
    {
        for (int i = shots.Count - 1; i >= 0; i--)
            if (shots[i].Number == number && EqualityComparer<P>.Default.Equals(shots[i].Point, point))
                return shots[i];
        return null;
    }
    void Remove(int index, string reason)
    {
        Shot shot = shots[index];
        shots.RemoveAt(index);
        if (!shot.Ended && TrackingLost != null) TrackingLost(shot, reason);
    }
    public void Clear(string reason)
    {
        while (shots.Count != 0) Remove(shots.Count - 1, reason);
    }
    public Shot Cruise(T obj)
    {
        foreach (Shot shot in shots)
            if (!shot.Ended && shot.Atlatl && ReferenceEquals(shot.Object, obj)) return shot;
        return null;
    }
    public Shot Glide(T obj)
    {
        foreach (Shot shot in shots)
            if (shot.Glide && !shot.Ended && ReferenceEquals(shot.Object, obj)) return shot;
        return null;
    }
    public bool Laser(T obj)
    {
        foreach (Shot shot in shots)
            if (shot.Laser && !shot.Ended && ReferenceEquals(shot.Object, obj)) return true;
        return false;
    }
    // A pooled projectile can begin a new flight before the next cleanup pass.
    public void ForgetLive(T obj)
    {
        for (int i = shots.Count-1; i >= 0; i--)
            if (!shots[i].Ended && ReferenceEquals(shots[i].Object, obj)) Remove(i, "projectile reused");
    }
    public Shot Add(T obj, int number, P point, float now, bool atlatl = false, bool glide = false, bool laser = false, string weapon = null)
    {
        var shot = new Shot { Id = ++lastId, Weapon = weapon, Object = obj, Number = number, Point = point,
            Started = now, Expires = now + 300f, Atlatl = atlatl, Glide = glide, Laser = laser };
        shots.Add(shot);
        return shot;
    }
    public Shot End(T obj, float now)
    {
        foreach (Shot shot in shots)
        {
            if (shot.Ended || !ReferenceEquals(shot.Object, obj)) continue;
            shot.Ended = true;
            shot.Expires = now + 5f;
            return shot;
        }
        return null;
    }
    public void Expire(float now, Predicate<T> gone)
    {
        for (int i = shots.Count - 1; i >= 0; i--)
        {
            Shot shot = shots[i];
            if (now >= shot.Expires) Remove(i, "timeout");
            else if (!shot.Ended && gone(shot.Object)) Remove(i, "projectile gone");
        }
    }
}
