namespace Tide;

// Keep player corrections separate from observations. Automatic evidence is scoped to one fight.
internal sealed partial class SamiVariants {
    internal sealed record Manual(int First,int Extra,int Touched,int Broken,int Braced);
    internal bool ManualFirst,ManualExtra;
    internal int Held;
    internal bool Locked=>ManualFirst||ManualExtra||Held!=0;
    internal bool Seen;
    internal bool Paused;
    internal int AutoFirst=-1, AutoExtra=-1, AutoBroken, AutoBraced;
    int lastFirst=-1,lastExtra=-1,lastDamage,lastBroken,lastBrace,olderBroken,seenHurt;
    long lastMs=-1,splitAt=-1;
    internal string Evidence="";
    static int Bits(IEnumerable<string> names)=>names.Aggregate(0,(v,n)=>v|1<<Array.IndexOf(Walls,n));
    internal Manual Choices()=>new(ManualFirst?First:-1,ManualExtra?Extra:-1,Held,Bits(Down)&Held,Bits(Fixed)&Held);
    internal void Choose(bool secondary,int index){
        if(secondary)ManualExtra=index>=0;else ManualFirst=index>=0;
        Pick(secondary,index<0?(secondary?AutoExtra:AutoFirst):index);
    }
    internal void ChooseWall(string name){
        int i=Array.IndexOf(Walls,name);if(i<0)return;
        bool down=Down.Contains(name),fixedBefore=Fixed.Contains(name);
        Wall(name);
        if(down!=Down.Contains(name)||fixedBefore!=Fixed.Contains(name))Held|=1<<i;
    }
    internal void Restore(Manual m){
        if(m.First< -1||m.First>=Rule.First.Options.Length||m.Extra< -1||m.Extra>=(Rule.Extra?.Options.Length??0)
            ||(m.Touched&~127)!=0||((m.Broken|m.Braced)&~m.Touched)!=0||(m.Broken&m.Braced)!=0
            ||System.Numerics.BitOperations.PopCount((uint)m.Braced)>2)return;
        ManualFirst=m.First>=0;ManualExtra=m.Extra>=0;
        Held=Storm?m.Touched:0;
        First=ManualFirst?m.First:AutoFirst;Extra=ManualExtra?m.Extra:AutoExtra;
        Down.Clear();Fixed.Clear();
        for(int i=0;i<Walls.Length;i++){
            if((m.Braced&Held&(1<<i))!=0)Fixed.Add(Walls[i]);
            if((m.Broken&Held&(1<<i))!=0)Down.Add(Walls[i]);
        }
        Merge();Build();
    }
    internal void Follow(){Paused=false;Restore(new(-1,-1,0,0,0));}
    internal void SyncFrom(SamiVariants live){
        if(Stage.id!=live.Stage.id||Paused)return;
        var manual=Choices();
        Seen=live.Seen;AutoFirst=live.AutoFirst;AutoExtra=live.AutoExtra;
        AutoBroken=live.AutoBroken;AutoBraced=live.AutoBraced;
        Evidence=live.Evidence;
        Restore(manual);
    }
    internal void ClearDeskObservation(){
        if(!Seen)return;
        var manual=Choices();Reset();Restore(manual);
    }
    void Merge(){
        if(!ManualFirst)First=AutoFirst;
        if(!ManualExtra)Extra=AutoExtra;
        for(int i=0;i<Walls.Length;i++){
            int b=1<<i;if((Held&b)!=0)continue;
            if((AutoBroken&b)!=0&&!Fixed.Contains(Walls[i]))Down.Add(Walls[i]);
            if((AutoBraced&b)!=0&&Fixed.Count<2&&!Down.Contains(Walls[i]))Fixed.Add(Walls[i]);
        }
    }
    internal void BreakSequence(){
        lastFirst=lastExtra=-1;lastDamage=lastBroken=lastBrace=olderBroken=0;lastMs=splitAt=-1;
    }
    void ForgetReadings(){
        BreakSequence();Seen=ManualFirst=ManualExtra=Paused=false;Evidence="";
        AutoFirst=AutoExtra=-1;seenHurt=AutoBroken=AutoBraced=Held=0;
    }
    internal bool Observe(VariantSample s,long now){
        if(Paused||s.Id!=Stage.id)return false;
        if(lastMs>=0&&now-lastMs<180)return false;
        if(lastMs<0||now-lastMs>5500)BreakSequence();
        var before=(First,Extra,Bits(Down),Bits(Fixed),Evidence);
        var a=s.First;var b=s.Conflict?-1:s.Extra;
        if(Storm){
            // Several independent windward bars must agree. A unit passing in front of
            // one tile cannot flip a wind direction that has already been confirmed.
            if(AutoFirst<0&&a<0&&System.Numerics.BitOperations.PopCount((uint)s.Hurt)>=2)
                a=VariantSight.Wind(s.Hurt|lastDamage);
            int damage=s.Hurt&lastDamage;
            seenHurt|=damage;
            int fallen=s.Broken&((lastBroken&olderBroken)|((lastBroken|olderBroken)&seenHurt))&~(s.Hurt|s.Braced|AutoBraced);
            AutoBroken|=fallen;
            int secured=lastBrace&s.Braced&~(s.Hurt|s.Broken|AutoBroken);
            if(System.Numerics.BitOperations.PopCount((uint)(AutoBraced|secured))<=2)AutoBraced|=secured;
            olderBroken=lastBroken&~(s.Hurt|s.Braced);lastBroken=s.Broken;lastBrace=s.Braced;lastDamage=s.Hurt;
        }
        if(a>=0&&a==lastFirst&&a<Rule.First.Options.Length&&
            (AutoFirst<0||Stage.id=="ro3_b_6"&&AutoFirst==0&&a>0))AutoFirst=a;
        // Two matched formations may be separated by one obscured frame as
        // they cross the top row. A pause, lost HUD or conflicting pair resets it.
        bool support=Storm||Stage.id is "ro3_n_4_7" or "ro3_e_4_7";
        bool split=Stage.id=="ro3_b_6_b"||support;
        // A short occlusion is tolerable; opposing evidence never is.
        if(s.Conflict)splitAt=-1;
        if(b>=0&&b==lastExtra&&b<(Rule.Extra?.Options.Length??0)&&AutoExtra<0&&
            (!split||splitAt>=0&&now-splitAt<=2500))AutoExtra=b;
        if(split){
            if(b>=0)splitAt=now;
            else if(splitAt>=0&&lastMs==splitAt&&now-splitAt<2500&&(!support||lastExtra>0))b=lastExtra;
        }
        lastMs=now;lastFirst=a;lastExtra=b;Seen=true;
        Merge();
        Evidence=Storm?(AutoFirst>=0?"已核对迎风墙":"等迎风墙掉耐久"):
            AutoFirst>=0||AutoExtra>=0?"已按画面更新":"等待连续画面确认";
        if(support){
            if(!ManualExtra&&AutoExtra>0)Evidence+=" · "+(Storm?(AutoExtra==1?"补给无人机":"右侧双盾卫"):(AutoExtra==1?"左右盾卫":"上下盾卫"));
            else if(!ManualExtra&&s.Conflict)Evidence+=" · 支援信号冲突";
        }
        if(before==(First,Extra,Bits(Down),Bits(Fixed),Evidence))return false;
        Build();return true;
    }
}
internal sealed record VariantSample(string Id,int First=-1,int Extra=-1,int Hurt=0,int Broken=0,int Braced=0){
    internal bool Conflict;
    internal byte[]? Primary,Secondary;
}
