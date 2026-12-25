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
        Check(!list.Selected(0) && list.Selected(1));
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
        for (int i = 0; i < list.Count; i++) Check(!list.Selected(i));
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
        Check(Points<int>.WithinRadius(new float[]{10000},100));
        Check(!Points<int>.WithinRadius(new float[]{10001,float.PositiveInfinity},100));
        Check(!Points<int>.WithinRadius(new float[0],100));
        Check(list.ResolveTap(-1,-1) == -1);
        Check(list.SelectNearby(distances,100) == 2 && list.Remaining == 3);
        Check(list.Selection(0) == 30 && list.Selection(1) == 10 && list.Selection(2) == 20);
        int afterHold = list.Revision;
        Check(list.SelectNearby(distances,100) == 0 && list.Revision == afterHold);
        Check(Points<int>.WithinRadius(distances,100));
        var many = new Points<int>();
        for (int i = 0; i < 512; i++) many.Place(i);
        Check(many.SelectNearby(new float[512], 100) == 512);
        for (int i = 0; i < 512; i += 2) many.Toggle(i);
        many.RemoveActive();
        Check(many.Remaining == 255);
        for (int i = 0; i < many.Count; i++)
            Check(many.Selected(i) == (many[i] % 2 == 1));
        many.Cancel();
        Check(many.SelectNearby(new float[511],100) == 511);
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
        // The first leader wins even when a later one is in an earlier grid cell.
        groups.Add(100,140,100,1);
        groups.Add(1,40,100,1);
        groups.Add(2,90,100,1);
        Check(groups.Label(100,101) == "G101 +1" && groups.Label(1,2) == "G02");
        groups.Clear();
        groups.Add(1,40,100,1,2);
        groups.Add(100,40,180,1,2);
        Check(groups.Label(1,7) == "G07 +1" && groups.Label(100,101) == null);
        groups.Clear();
        groups.Add(1,40,100,1);
        groups.Add(100,40,180,1);
        Check(groups.Label(1,8) == "G08" && groups.Label(100,101) == "G101");
        var rng = new Random(713);
        foreach (float scale in new[] {.75f,1f,1.5f,2f})
        {
            groups.Clear();
            var xs = new int[512];
            var ys = new int[512];
            var counts = new int[512];
            for (int i = 0; i < counts.Length; i++)
            {
                xs[i] = rng.Next(1920);
                ys[i] = rng.Next(1080);
                int j = 0;
                for (; j < i; j++)
                    if (counts[j] > 0 && Math.Abs(xs[i]-xs[j]) < 70*scale && Math.Abs(ys[i]-ys[j]) < 64*scale) break;
                counts[j]++;
                groups.Add(i,xs[i],ys[i],scale);
            }
            for (int i = 0; i < counts.Length; i++)
                Check(groups.Label(i,i+1) == (counts[i] == 0 ? null :
                    "G" + (i+1).ToString("00") + (counts[i] > 1 ? " +" + (counts[i]-1) : "")));
        }
        foreach (float y in new[] {0f, 10f, 540f, 1079f, 1080f})
        {
            float nameY = MarkerDisplay.CaptionY(y,1080,30,18,false);
            float rangeY = MarkerDisplay.CaptionY(y,1080,30,18,true);
            Check(nameY >= 9 && nameY <= 1071 && rangeY >= 9 && rangeY <= 1071);
            Check(Math.Abs(nameY-rangeY) >= 18 && Math.Abs(nameY-y) >= 39 && Math.Abs(rangeY-y) >= 39);
        }
        Check(MarkerDisplay.Visible(MarkerMode.All, false) && MarkerDisplay.Visible(MarkerMode.All, true));
        Check(!MarkerDisplay.Visible(MarkerMode.Selected, false) && MarkerDisplay.Visible(MarkerMode.Selected, true));
        Check(!MarkerDisplay.Visible(MarkerMode.Hidden, false) && !MarkerDisplay.Visible(MarkerMode.Hidden, true));
        Check(MarkerDisplay.Next(MarkerMode.All) == MarkerMode.Selected &&
              MarkerDisplay.Next(MarkerMode.Selected) == MarkerMode.Hidden &&
              MarkerDisplay.Next(MarkerMode.Hidden) == MarkerMode.All);
        Check(MarkerDisplay.Size(float.NaN) == 1f && MarkerDisplay.Size(float.PositiveInfinity) == 1f);
        Check(MarkerDisplay.Size(-1) == .5f && MarkerDisplay.Size(3) == 2f && MarkerDisplay.Size(1.25f) == 1.25f);
        var preview = new MarkerSettings(MarkerMode.All, MarkerMode.Selected, 1f, 100f);
        preview.Adjust(-1);
        Check(preview.Cockpit == MarkerMode.Hidden && preview.Map == MarkerMode.Selected);
        preview.Move(1);
        preview.Adjust(1);
        Check(preview.Map == MarkerMode.Hidden);
        preview.Move(1);
        preview.Adjust(-1);
        Check(preview.Size == .95f);
        for (int i = 0; i < 50; i++) preview.Adjust(1);
        Check(preview.Size == 2f);
        preview.Move(1);
        preview.Adjust(1);
        Check(preview.Radius == 104f);
        preview.Move(1);
        Check(preview.Row == 0);
        preview.Move(-1);
        Check(preview.Row == 3);
        for (int i = 0; i < 100; i++) preview.Adjust(-1);
        Check(preview.Radius == 16f && MarkerSettings.ClampRadius(500) == 300f);
        Check(MarkerSettings.ClampRadius(float.NaN) == 100f);
        Check(Compatibility.SupportsPoints("PAB-80LR") && Compatibility.SupportsPoints("PAB-125"));
        foreach (string code in new[]{"PAB-80LR","PAB-250LR","GBM-500LR","AGM-48","AGM-68",
            "Eyeball Mk.II","ATP-1","Tusko-B","AT-145","AGM-27","PGM-400LR","P3KLR"})
            Check(Compatibility.OpticalTiming(code,null) && !Compatibility.LaserTiming(code));
        Check(Compatibility.OpticalTiming(null,"Precision Aerial Bomb 80 Long Range"));
        foreach (string code in new[]{"AGR-18","AGR-24","AGR-37"})
            Check(Compatibility.LaserTiming(code) && !Compatibility.OpticalTiming(code,null));
        foreach (string code in new[]{"PAB-125","PAB-125HD","PAB-250","CBO-400","GPO-500",
            "GPO-2P","DEMO BOMB","AGM-76","HSM-750","AGM-111","ARAD-45","AIR-2","Tusko_N","HSM-N"})
            Check(!Compatibility.OpticalTiming(code,null) && !Compatibility.LaserTiming(code));
        foreach (string code in new[]{"GS25","TIOD","ASD-16","TNK","???"})
            Check(Compatibility.ExcludedPayload(code) && !Compatibility.OpticalTiming(code,null));
        Check(!Compatibility.ExcludedPayload("PAB-80LR"));
        Check(Compatibility.SupportsPoints("AGR-24") && !Compatibility.SupportsPoints("AAM-29"));
        Check(Compatibility.SupportsPoints("AGM-48") && Compatibility.SupportsPoints("agm_48"));
        Check(Compatibility.Atlatl("AGM-76", "AGM-76 Atlatl"));
        Check(!Compatibility.Atlatl("AGM-76", "other") && !Compatibility.Atlatl("AGM-48", "AGM-76 Atlatl"));
        Check(!Readout.Valid(float.NaN) && !Readout.Valid(float.PositiveInfinity));
        Check(Readout.PointInfo(2,"15km") == "G02\n\n\n15km");
        Check(Readout.PointInfo(110,"750m") == "G110\n\n\n750m");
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
        watch.Add(first, 3, 300, 314, glide:true);
        watch.Add(second, 4, 400, 315, glide:true);
        Check(watch.Glide(first).Point == 300 && watch.Glide(second).Point == 400 && !watch.Laser(first));
        Check(watch.Glide(new object()) == null && watch.Cruise(first) == null);
        watch.Glide(first).Refreshes++;
        Check(watch.End(first, 317).Refreshes == 1 && watch.Glide(first) == null);
        Check(watch.Glide(second).Refreshes == 0);
        watch.ForgetLive(second);
        Check(watch.Glide(second) == null && watch.End(second, 318) == null);
        watch.Add(second, 5, 500, 319);
        Check(watch.Glide(second) == null && watch.End(second,320).Point == 500);
        watch.Add(first, 6, 600, 321, glide:true);
        watch.Expire(622, m => false);
        Check(watch.Glide(first) == null);
        watch.Add(first, 7, 700, 623, laser:true);
        Check(watch.Laser(first) && !watch.Laser(second) && watch.Glide(first) == null);
        watch.End(first,624);
        Check(!watch.Laser(first));
        watch.Add(first, 8, 800, 625, laser:true);
        watch.ForgetLive(first);
        Check(!watch.Laser(first));
        // Same marker, mixed stations, out-of-order impacts and a pooled object.
        watch.Clear("reset");
        int losses = 0, lostId = 0;
        string reason = null;
        watch.TrackingLost += (s, why) => { losses++; lostId = s.Id; reason = why; };
        var auger = watch.Add(first, 1, 120, 630, weapon:"GPO-2P");
        var bomb = watch.Add(second, 1, 120, 631, weapon:"GPO-500");
        Check(bomb.Id != auger.Id && watch.End(second,635).Tag == "shot=" + bomb.Id + "; weapon=GPO-500");
        watch.Expire(640, m => m == first);
        Check(losses == 1 && lostId == auger.Id && reason == "projectile gone");
        Check(watch.End(first,641) == null && watch.First == null);
        var pooled = watch.Add(first, 1, 120, 642, weapon:"PAB-125");
        watch.ForgetLive(first);
        Check(losses == 2 && lostId == pooled.Id && reason == "projectile reused");
        watch.Add(first, 1, 120, 643);
        watch.Expire(943, m => false);
        Check(losses == 3 && reason == "timeout");
        var live = watch.Add(first, 1, 120, 944);
        watch.Add(second, 1, 120, 945);
        watch.End(second,946);
        watch.Clear("aircraft changed");
        Check(losses == 4 && lostId == live.Id && reason == "aircraft changed");
        Check(watch.Add(first, 1, 120, 0).Id > live.Id);
        Check(Readout.Eta(605, 10) == "01:01" && Readout.Eta(500, -2) == "--:--");
        Check(Readout.Eta(200, 0) == "--:--" && Readout.Eta(36000, 5) == "--:--");
        Check(Readout.Bearing(-1, 0) == "270\u00b0" && Readout.Bearing(0, 1) == "000\u00b0");
        Console.WriteLine("Marker, selection, assignment, observation, readout and compatibility tests passed");
    }
}
