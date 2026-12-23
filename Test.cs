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
        Console.WriteLine("Point list tests passed");
    }
}
