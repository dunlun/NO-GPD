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
        Check(list.Count == 3 && list.Remaining == 0);
        list.Toggle(1);
        list.Toggle(0);
        list.Place(40);
        Check(list.Selection(0) == 20 && list.Selection(1) == 10);
        int revision = list.Revision;
        Check(list.DeselectNumber(1) && list.Revision != revision);
        Check(!list.DeselectNumber(1) && !list.DeselectNumber(99));
        Check(list.Count == 4 && list.Remaining == 1 && list.SelectionNumber(0) == 2);
        list.Toggle(0);
        var frame = new PointBounds();
        frame.Add(-150, 100, -200);
        Check(frame.Size == 90 && frame.X == -150);
        frame.Add(150, 100, 200);
        frame.Add(135, 100, 90);
        Check(frame.Size == 500 && frame.X == 0 && frame.Y == 100 && frame.Z == 0);
        frame.Add(10, 300, 10);
        Check(frame.Y == 200 && frame.Size > 500);
        Check(list.Remaining == 2 && list[list.Active] == 20);
        list.Toggle(2);
        var salvo = new Salvo();
        Check(!salvo.Start(3,0,list.Revision));
        Check(salvo.Start(list.Remaining,8,list.Revision));
        Check(salvo.Limit == 3 && !salvo.RequestNext(list.Revision));
        foreach (int id in new int[]{2,1,3})
        {
            Check(salvo.Waiting && list.SelectionNumber(salvo.Index) == id);
            salvo.Confirm();
            salvo.Confirm();
            Check(salvo.RequestNext(list.Revision) == (id != 3));
        }
        Check(!salvo.Active && !salvo.Start(3,5,list.Revision));
        Check(list.Count == 4 && list.Remaining == 3 && list.Selection(0) == 20);
        salvo.ReleaseButton();
        Check(salvo.Start(3,2,list.Revision) && salvo.Index == 0 && salvo.Limit == 2);
        salvo.Confirm();
        list.DeselectLast();
        Check(!salvo.RequestNext(list.Revision) && !salvo.Active);
        Check(list.Remaining == 2 && list.Selected(1));
        list.Cancel();
        Check(list.Count == 4 && list.Remaining == 0);
        list.Next();
        list.RemoveActive();
        Check(list.Count == 3);
        list.Clear();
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
        Check(Compatibility.SupportsPoints("PAB-80LR") && Compatibility.SupportsPoints("PAB-125"));
        Check(Compatibility.SupportsPoints("AGR-24") && !Compatibility.SupportsPoints("AAM-29"));
        var watch = new ImpactWatch<object, int>();
        object first = new object(), second = new object();
        watch.Add(first, 4, 420, 0);
        watch.Add(second, 1, 120, 1);
        Check(watch.Latest(1,120).Object == second && watch.Latest(1,121) == null);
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
