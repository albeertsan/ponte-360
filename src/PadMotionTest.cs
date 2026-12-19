using System;
using Ponte;

static class PadMotionTest
{
    static void Check(bool ok, string name)
    {
        if (!ok) throw new Exception(name);
    }

    static void Main()
    {
        var p = new PadMotion();
        p.Set(new Frame { Keys = 0xfcff, LX = 32767, RY = -32768 });
        Check(!p.Step(.01) && p.Turn == 0 && p.Lift == 0, "other inputs");
        p.Set(new Frame { Keys = 0x300 });
        Check(p.Step(0) && p.Step(double.NaN) && p.Lift == 0, "no elapsed time");
        double prev = 0;
        for (int i = 0; i < 40; i++)
        {
            bool more = p.Step(1.0 / 60);
            Check(p.Lift >= prev && p.Lift <= 1 && p.Turn == 0, "symmetric rise");
            if (i == 0) Check(p.LB > p.Lift && p.LB < 1 && p.Lift > 0, "travel");
            prev = p.Lift;
            if (!more) break;
        }
        Check(p.Lift == 1 && p.RB == 1 && p.LT == 0 && !p.Step(.01), "settled");
        p.Set(new Frame { LT = 64, RT = 192 });
        p.Snap();
        Check(p.Turn > 0 && p.Right == p.RT && p.LT == 64/255.0 && p.LB == 0, "proportional");
        p.Set(new Frame { Keys = 0x100, LT = 32 });
        p.Snap();
        Check(p.Turn == -1 && p.Left == 1 && p.LT == 32/255.0 && p.RB == 0, "independent");
        p.Set(new Frame()); p.Snap();
        p.Set(new Frame { RT = 255 }); p.Set(new Frame());
        Check(p.Step(.033) && p.RT > .3 && p.Turn > .2, "subframe tap");
        Check(!p.Step(.5) && p.Turn == 0 && p.Lift == 0 && p.RT == 0, "exact release");
        var q = new PadMotion();
        var frame = new Frame { Keys = 0x200, LT = 200 };
        p.Set(frame); q.Set(frame);
        p.Step(.075);
        foreach (double t in new[] { .004, .021, .012, .038 }) q.Step(t);
        Check(Math.Abs(p.Turn - q.Turn) < 1e-12 && Math.Abs(p.LT - q.LT) < 1e-12, "frame rate");
        var rng = new Random(31);
        for (int i = 0; i < 2000; i++)
        {
            q.Set(new Frame { Keys = (ushort)rng.Next(1024), LT = (byte)rng.Next(256), RT = (byte)rng.Next(256) });
            q.Step(.002 + rng.NextDouble() * .06);
            foreach (double x in new[] { q.Left, q.Right, q.Lift, q.LB, q.RB, q.LT, q.RT, Math.Abs(q.Turn) })
                Check(x >= 0 && x <= 1, "bounds");
        }
        q.Set(new Frame());
        Check(!q.Step(10) && q.Lift == 0 && q.Turn == 0, "resume");
        Console.WriteLine("PASS PadMotion: symmetry, travel, taps, rest, rates, 2000 mixed samples");
    }
}
