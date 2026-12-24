using System;
class Test
{
    static void Check(bool ok) { if (!ok) throw new Exception("Point list check failed"); }
    static void Main()
    {
        var list = new Points<int>();
        list.RemoveActive();
        list.Next();
        list.Toggle(-1);
        Check(list.Active == -1);
        list.Place(10);
        list.Place(20);
        list.Place(30);
        list.ConfirmAssignment();
        Check(list.Count == 3 && list.Remaining == 0);
        list.Toggle(1);
        list.Toggle(0);
        list.Place(40);
        Check(list.Remaining == 2 && list[list.Active] == 20);
        list.ConfirmAssignment();
        Check(list.Count == 3 && list.Remaining == 1 && list[list.Active] == 10);
        Check(list.Number(1) == 3 && list.Number(2) == 4);
        list.ConfirmAssignment();
        Check(list.Remaining == 0 && list.Count == 2 && list[0] == 30);
        list.Toggle(0);
        list.Toggle(0);
        Check(list.Remaining == 0 && list.Count == 2);
        list.Toggle(1);
        list.Toggle(0);
        list.DeselectLast();
        Check(list.Remaining == 1 && list.Selected(1));
        list.Cancel();
        Check(list.Count == 2 && list.Remaining == 0);
        list.Next();
        list.RemoveActive();
        list.Toggle(0);
        list.ConfirmAssignment();
        Check(list.Active == -1 && list.Count == 0 && list.Remaining == 0);
        list.Place(50);
        Check(list.Number(0) == 1);
        list.Toggle(0);
        list.DeselectLast();
        Check(list.Count == 1 && list.Remaining == 0 && list[0] == 50);
        list.Toggle(0);
        list.Clear();
        Check(list.Count == 0 && list.Remaining == 0);
        Check(Compatibility.IsRevoker("FS-12 Revoker") && !Compatibility.IsRevoker("FS-20"));
        Check(Compatibility.IsPab80("PAB-80LR") && !Compatibility.IsPab80("PAB-125"));
        var watch = new ImpactWatch<object, int>();
        object first = new object(), second = new object();
        watch.Add(first, 4, 420, 0);
        watch.Add(second, 1, 120, 1);
        Check(watch.End(new object(), 2) == null);
        var ended = watch.End(second, 3);
        ended.Offset = 2.1f;
        Check(ended.Point == 120 && ended.Offset == 2.1f);
        Check(watch.End(second, 4) == null && watch.First.Number == 4);
        Check(watch.End(first, 5).Point == 420);
        watch.Expire(9, m => true);
        Check(watch.First.Number == 4);
        watch.Expire(10, m => false);
        Check(watch.First == null);
        watch.Add(first, 1, 10, 11);
        watch.Expire(12, m => true);
        Check(watch.First == null);
        watch.Add(second, 2, 20, 12);
        watch.Expire(313, m => false);
        Check(watch.First == null);
        Check(Readout.Eta(605, 10) == "01:01" && Readout.Eta(500, -2) == "--:--");
        Check(Readout.Eta(200, 0) == "--:--" && Readout.Eta(36000, 5) == "--:--");
        Check(Readout.Bearing(-1, 0) == "270\u00b0" && Readout.Bearing(0, 1) == "000\u00b0");
        Console.WriteLine("Marker, selection, assignment, observation, readout and compatibility tests passed");
    }
}
