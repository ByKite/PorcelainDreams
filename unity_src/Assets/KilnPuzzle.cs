using System;

// Location in the rack and twist are independent. A correct slot is not enough.
public sealed class KilnPuzzle
{
    public const int Count=6, All=63;
    public readonly int[] rack = new int[Count];
    public readonly int[] turns = new int[Count];
    public int placed, misses, seed;
    public int Order {get;private set;}
    public bool IsPlaced(int i) => (placed & (1<<i))!=0;
    public bool Won => placed==All;
    public int PackedTurns
    {
        get { int n=0;for(int i=0;i<Count;i++) n|=turns[i]<<(2*i);return n; }
    }

    public void Deal(int newSeed,int mask=0,int savedTurns=-1,int errors=0,int order=0)
    {
        if(newSeed<0 || mask<0 || mask>All || savedTurns< -1 || savedTurns>4095 || errors<0)
            throw new ArgumentOutOfRangeException();
        seed=newSeed;
        var rng=new Random(seed);
        for(int i=0;i<Count;i++)
        {
            int j=rng.Next(i+1);
            rack[i]=rack[j];rack[j]=i;
        }
        placed=seed==0 ? All-1:mask;
        misses=errors;
        Order=0;
        if(seed!=0){
            int seen=0;
            for(int shift=15;shift>=0;shift-=3){
                int seat=(order>>shift)&7;
                if(seat>0 && seat<=Count && IsPlaced(seat-1) && (seen&(1<<seat))==0){
                    Order=(Order<<3)|seat;
                    seen|=1<<seat;
                }
            }
            for(int i=0;i<Count;i++)if(IsPlaced(i) && (seen&(2<<i))==0)
                Order=(Order<<3)|(i+1);
        }
        for(int i=0;i<Count;i++)
            turns[i]=IsPlaced(i)||seed==0 ? 0 : savedTurns>=0 ? (savedTurns>>(2*i))&3 : 1+rng.Next(3);
    }
    public int Undo()
    {
        if(Order==0||Won||seed==0)return -1;
        int i=(Order&7)-1;
        placed&=~(1<<i);
        Order>>=3;
        return i;
    }
    public void Turn(int i)
    {
        if(seed>0 && !IsPlaced(i)) turns[i]=(turns[i]+1)&3;
    }
    public bool TrySeat(int i,int slot,float rms,float max,float angle)
    {
        if(IsPlaced(i)) return false;
        if(!SeamFit.Accept(rms,max,angle,slot==i && turns[i]==0))
        {
            misses++;
            return false;
        }
        if(seed!=0)Order=(Order<<3)|(i+1);
        placed|=1<<i;
        return true;
    }
}
