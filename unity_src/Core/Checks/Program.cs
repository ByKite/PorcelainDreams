using System;
using System.Numerics;
using static SeamFit;
using static System.MathF;

static void Check(bool ok, string name)
{
    if (!ok) throw new InvalidOperationException(name);
}

Check(Accept(0, 0, 0, true), "zero");
Check(Accept(.012f, .020f, 15, true), "inclusive limits");
Check(Accept(.012f, .012f, 0, true), "max = rms");
Check(!Accept(.012f, BitDecrement(.012f), 0, true), "max < rms");
Check(!Accept(BitIncrement(.012f), .020f, 0, true), "rms limit");
Check(!Accept(0, BitIncrement(.020f), 0, true), "max limit");
Check(!Accept(0, 0, BitIncrement(15), true), "angle limit");
Check(!Accept(0, 0, 0, false), "no neighbour");

foreach (bool active in new[] { false, true })
{
    float distance = active ? .032f : .025f;
    float angle = active ? 35 : 25;
    Check(Hint(0, 0, active) && Hint(distance, angle, active), $"hint limits active={active}");
    Check(!Hint(BitIncrement(distance), 0, active), $"hint distance active={active}");
    Check(!Hint(0, BitIncrement(angle), active), $"hint angle active={active}");
    foreach (float bad in new[] { -0.001f, float.NaN, float.NegativeInfinity, float.PositiveInfinity })
    {
        Check(!Accept(bad, .01f, 0, true) && !Accept(0, bad, 0, true) &&
              !Accept(0, 0, bad, true), $"invalid fit {bad}");
        Check(!Hint(bad, 0, active) && !Hint(0, bad, active), $"invalid hint {bad}");
    }
}

const int seed = 20261216;
var random = new Random(seed);
int baseHits = 0, baseErrors = 0, hits = 0, errors = 0;
for (int i = 0; i < 1000; i++)
{
    // Label by pose before measuring five corresponding points on a 60 mm seam.
    bool near = i < 500;
    bool wrongSlot = i >= 500 && i < 625;
    bool flipped = i >= 625 && i < 750;
    bool tilted = i >= 750 && i < 875;
    float radius = i >= 875 ? .025f + .040f * random.NextSingle() : .009f * random.NextSingle();
    float angle = flipped ? 180 : tilted ? 20 + 40 * random.NextSingle() : 12 * random.NextSingle();
    float azimuth = 2 * PI * random.NextSingle();
    var offset = radius * new Vector3(Cos(azimuth), Sin(azimuth), 0);
    var rotation = Quaternion.CreateFromAxisAngle(flipped ? Vector3.UnitX : Vector3.UnitZ, angle * PI / 180);
    float sum = 0, max = 0;
    for (int j = -2; j <= 2; j++)
    {
        var point = new Vector3(j * .015f, 0, 0);
        float error = Vector3.Distance(point, Vector3.Transform(point, rotation) + offset);
        sum += error * error;
        max = Max(max, error);
    }

    bool baseline = radius <= .040f;
    bool accepted = Accept(Sqrt(sum / 5), max, angle, !wrongSlot);
    if (near)
    {
        if (baseline) baseHits++;
        if (accepted) hits++;
    }
    else
    {
        if (baseline) baseErrors++;
        if (accepted) errors++;
    }
}

Console.WriteLine($"Boundaries passed; seed={seed}; near=500; wrong slot/flip/tilt/far=125 each");
Console.WriteLine($"4 cm: hits={baseHits}/500 false snaps={baseErrors}/500");
Console.WriteLine($"SeamFit: hits={hits}/500 false snaps={errors}/500");
Check(hits == 500 && errors == 0, "synthetic poses");
var puzzle=new KilnPuzzle();
puzzle.Deal(0);
Check(puzzle.placed==62 && puzzle.TrySeat(0,0,0,0,0) && puzzle.Won,"prologue");
for(int round=1;round<=1000;round++){
    puzzle.Deal(round);
    Check(new System.Collections.Generic.HashSet<int>(puzzle.rack).Count==6,"duplicate shard");
    int[] order={3,1,0,5,2,4};
    foreach(int i in order){
        Check(!puzzle.TrySeat(i,i,0,0,0),"tilted");
        for(int k=0;k<3 && puzzle.turns[i]!=0;k++) puzzle.Turn(i);
        Check(!puzzle.TrySeat(i,(i+1)%6,0,0,0),"wrong socket");
        Check(!puzzle.TrySeat(i,i,.016f,.016f,0),"out of tolerance");
        Check(puzzle.TrySeat(i,i,.002f,.004f,0),"correct shard");
        Check(!puzzle.TrySeat(i,i,0,0,0),"duplicate seat");
        var loaded=new KilnPuzzle();
        loaded.Deal(round,puzzle.placed,puzzle.PackedTurns,puzzle.misses,puzzle.Order);
        Check(loaded.Order==puzzle.Order,"restore order");
        if(!loaded.Won){
            Check(loaded.Undo()==i&&!loaded.IsPlaced(i),"withdraw latest");
            Check(loaded.TrySeat(i,i,0,0,0)&&loaded.Order==puzzle.Order,"repeat");
        }else Check(loaded.Undo()==-1,"preserve finished bowl");
        Check(loaded.PackedTurns==puzzle.PackedTurns && loaded.placed==puzzle.placed && System.Linq.Enumerable.SequenceEqual(loaded.rack,puzzle.rack),"resume");
        puzzle=loaded;
    }
    Check(puzzle.Won && puzzle.misses==18,"score");
}
Console.WriteLine("1000 shuffles. 6000 seats/restores. 18000 wrong poses and 6000 duplicate attempts rejected.");
for(int n=1;n<=5;n++){
    puzzle.Deal(n);
    for(int i=0;i<n;i++){
        while(puzzle.turns[i]!=0)puzzle.Turn(i);
        Check(puzzle.TrySeat(i,i,0,0,0),"seat before undo");
    }
    for(int i=n-1;i>=0;i--) Check(puzzle.Undo()==i,"reverse order");
    Check(puzzle.placed==0 && puzzle.Undo()==-1,"empty undo");
}
Console.WriteLine("5000 undo and reseat checks, reverse order and empty stack passed.");
