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
        Check(list.ResolveTap(2, 1) == 1 && list.ResolveTap(2, -1) == 1);
        Check(list.ResolveTap(-1, 3) == 2 && list.ResolveTap(99, 2) == -1);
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
        foreach (int value in new int[]{10,20,30,40,50}) list.Place(value);
        list.Toggle(2);
        float[] distances = { 0, 10000, 25, 10001, float.PositiveInfinity };
        Check(list.SelectNearby(distances,100) == 2 && list.Remaining == 3);
        Check(list.Selection(0) == 30 && list.Selection(1) == 10 && list.Selection(2) == 20);
        int afterHold = list.Revision;
        Check(list.SelectNearby(distances,100) == 0 && list.Revision == afterHold);
        list.DeselectLast();
        Check(list.Remaining == 2 && !list.Selected(1));
        list.Cancel();
        Check(list.Remaining == 0 && list.Count == 5);
        var groups = new CaptionGroups();
        groups.Add(2,100,100,1);
        groups.Add(0,104,101,1);
        groups.Add(1,111,105,1);
        groups.Add(3,240,110,1);
        Check(groups.Label(2,3) == "G03 +2" && groups.Label(0,1) == null && groups.Label(3,4) == "G04");
        groups.Clear();
        Check(groups.Label(2,3) == null);
        Check(Compatibility.SupportsPoints("PAB-80LR") && Compatibility.SupportsPoints("PAB-125"));
        Check(Compatibility.SupportsPoints("AGR-24") && !Compatibility.SupportsPoints("AAM-29"));
        Check(Compatibility.SupportsPoints("AGM-48") && Compatibility.SupportsPoints("agm_48"));
        Check(Compatibility.Atlatl("AGM-76", "AGM-76 Atlatl"));
        Check(!Compatibility.Atlatl("AGM-76", "other") && !Compatibility.Atlatl("AGM-48", "AGM-76 Atlatl"));
        Check(!Readout.Valid(float.NaN) && !Readout.Valid(float.PositiveInfinity));
        Check(Readout.PointInfo(2,"15km") == "G02\n\n\n15km");
        Check(Readout.PointInfo(110,"750m") == "G110\n\n\n750m");
        Check(Compatibility.IsPab("PAB-80LR") && Compatibility.IsPab("PAB-250LR"));
        Check(Compatibility.IsPab("PAB-125") && Compatibility.IsPab("PAB-250"));
        Check(!Compatibility.IsPab("AGM-48") && !Compatibility.IsPab("AGR-24"));
        var level = BombSight.Sample(500,100,0,0);
        Check(level.Valid && Math.Abs(level.Range-100*level.Seconds)<.01f);
        Check(BombSight.Sample(500,100,0,.0001f).Range < level.Range);
        Check(BombSight.Sample(500,100,30,0).Seconds > level.Seconds);
        Check(!BombSight.Sample(500,-1,0,0).Valid && !BombSight.Sample(-100,100,0,0).Valid);
        Check(!BombSight.Sample(500,100,0,0,(x,y) => x > 200).Valid);
        BombSight preview;
        float wait = BombSight.PullCountdown(4000,500,100,0,100,0,25,3,0,0,out preview);
        Check(preview.Valid && wait > 0);
        float later = BombSight.PullCountdown(3900,500,100,0,100,0,25,3,0,0,out preview);
        Check(Math.Abs(wait-later-1)<.001f);
        // Fly the preview with small independent steps, then compare the live
        // sight to the countdown's prediction at the end of the pull.
        foreach (float drag in new float[] { 0, .0001f })
        {
            float start = BombSight.PullCountdown(4000,500,100,0,100,0,25,3,0,drag,out preview);
            float left = 4000-100*start, height = 500, vx = 0, vy = 0;
            for (int step=1; step<=300; step++)
            {
                double angle = step/300.0 * 25 * Math.PI/180;
                vx = 100*(float)Math.Cos(angle);
                vy = 100*(float)Math.Sin(angle);
                left -= vx*.01f;
                height += vy*.01f;
            }
            var live = BombSight.Sample(height,vx,vy,drag);
            Check(live.Valid && Math.Abs(live.Seconds-preview.Seconds)<.02f);
            Check(Math.Abs(left-live.Range)<1);
            Check(Readout.LoftCue(0,25,25,0,left,100,4000,true,true,(left-live.Range)/vx) == "RELEASE");
        }
        Check(float.IsNaN(BombSight.PullCountdown(600,300,0,0,100,0,25,3,0,0,out preview)));
        Check(Readout.LoftCue(0,0,25,2,600,100,500,true,true,0).StartsWith("PULL IN"));
        Check(Readout.LoftCue(0,0,25,0,600,100,500,true,true,0) == "PULL UP");
        Check(Readout.LoftCue(0,25,25,0,500,100,500,true,true,0) == "RELEASE");
        Check(Readout.LoftCue(0,25,25,0,500,100,500,true,true,4).StartsWith("REL IN"));
        Check(Readout.LoftCue(0,25,25,0,500,100,500,true,true,-4) == "LATE");
        Check(Readout.LoftCue(0,25,25,0,500,100,500,true,true,float.NaN) == "NO DATA");
        Check(Readout.LoftCue(0,25,25,0,501,100,500,true,true,0) == "OUT OF RANGE");
        Check(Readout.LoftCue(0,25,25,0,99,100,500,true,true,0) == "TOO CLOSE");
        Check(Readout.LoftCue(0,25,25,0,400,100,500,false,true,0) == "OUT OF ARC");
        Check(Readout.LoftCue(0,25,25,0,400,100,500,true,false,0) == "TOO SLOW");
        Check(Readout.LoftCue(-7,25,25,0,400,100,500,true,true,0) == "ALIGN");
        Check(Readout.LoftCue(150,25,25,float.NaN,400,100,500,true,true,0) == "TARGET BEHIND");
        Check(Readout.LoftCue(0,30,25,0,400,100,500,true,true,0) == "ABOVE CUE");
        Check(Readout.LoftCue(0,25,25,0,400,100,float.NaN,true,true,0) == "NO DATA");
        var watch = new ImpactWatch<object, int>();
        object first = new object(), second = new object();
        watch.Add(first, 4, 420, 0);
        watch.Add(second, 1, 120, 1, true);
        var observed = new Points<int>();
        observed.Place(120);
        observed.Toggle(0);
        Check(watch.ForSelection(observed).Object == second);
        observed.Cancel();
        Check(watch.ForSelection(observed) == null && watch.Cruise(second) != null);
        observed.Toggle(0);
        observed.RemoveActive();
        Check(watch.ForSelection(observed) == null && watch.First != null);
        Check(watch.Cruise(first) == null && watch.Cruise(second).Point == 120);
        watch.Cruise(second).Terminal = true;
        Check(watch.Cruise(second).Terminal);
        Check(watch.Latest(1,120).Object == second && watch.Latest(1,121) == null);
        Check(watch.End(new object(), 2) == null);
        var ended = watch.End(second, 3);
        Check(watch.ForSelection(observed) == null && ended.Point == 120);
        Check(watch.Cruise(second) == null);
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
        Console.WriteLine("Marker, selection, assignment, observation, LOFT approach, readout and compatibility tests passed");
    }
}
