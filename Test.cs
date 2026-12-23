using System;
class Test
{
    static void Check(bool ok) { if (!ok) throw new Exception("Point list check failed"); }
    static void Main()
    {
        var list = new Points<int>();
        list.Next();
        list.RemoveActive();
        Check(list.Active == -1);
        list.Place(10,false);
        list.Place(20,true);
        list.Place(30,true);
        Check(list.Count == 3 && list.Active == 2);
        list.Next();
        Check(list.Active == 0);
        list.Next();
        list.RemoveActive();
        Check(list.Active == 1 && list[1] == 30 && list[0] == 10);
        list.RemoveActive();
        Check(list.Active == 0);
        list.Place(40,false);
        Check(list.Count == 1 && list[0] == 40);
        list.Clear();
        Check(list.Count == 0 && list.Active == -1);
        int point;
        list.Begin();
        Check(!list.TryAssign(out point));
        list.Place(1, false);
        list.Begin();
        Check(list.TryAssign(out point) && point == 1 && list.Remaining == 0);
        list.Place(2, true);
        list.Place(3, true);
        list.SelectOne(1);
        Check(list.Remaining == 1 && list.TryAssign(out point) && point == 2);
        Check(!list.TryAssign(out point) && list.Count == 3);
        list.SelectOne(-1);
        Check(list.Remaining == 0);
        list.Begin();
        for (int i = 1; i <= 3; i++)
            Check(list.TryAssign(out point) && point == i && list.Remaining == 3-i);
        Check(!list.TryAssign(out point) && list.Count == 3);
        list.Begin();
        list.Next();
        Check(!list.TryAssign(out point));
        list.Begin();
        list.RemoveActive();
        Check(!list.TryAssign(out point));
        list.Begin();
        list.Place(4, true);
        Check(!list.TryAssign(out point));
        list.Begin();
        list.Clear();
        Check(!list.TryAssign(out point));
        Check(Compatibility.IsRevoker("FS-12 Revoker") && !Compatibility.IsRevoker("FS-20"));
        Check(Compatibility.IsPab80("PAB-80LR") && !Compatibility.IsPab80("PAB-125"));
        Console.WriteLine("Point list, queue and compatibility tests passed");
    }
}
