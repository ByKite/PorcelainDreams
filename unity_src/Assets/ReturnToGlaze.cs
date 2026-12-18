using System;
using UnityEngine;
using ByteDance.PICO.SpatialAdapter;
using UnityEngine.InputSystem.EnhancedTouch;
using Touch = UnityEngine.InputSystem.EnhancedTouch.Touch;
using Phase = UnityEngine.InputSystem.TouchPhase;
using static UnityEngine.Mathf;

public class ReturnToGlaze : MonoBehaviour
{
    public Transform vessel, seam, reserve, west, closed, plate, selection;
    public Transform[] pieces, seats, captions, modes;
    public FishMotion fish;
    public Vector3[] edge;
    public AudioSource kilnSound;
    public AudioClip note, brush;
    public static Quaternion Home => Quaternion.Euler(-41,0,0);
    public static readonly Vector3 Origin=new(-.065f,.006f,.018f);
    public static Vector3 Centre(int i) => Quaternion.Euler(0,-60*i,0)*new Vector3(.198f,-.088f,0);
    static readonly Vector3 Spread=new(0,.064f,.016f);
    static readonly Quaternion High=Quaternion.Euler(-61,0,0);
    readonly KilnPuzzle game=new();
    enum Step { Waiting, Return, Seat, Seal, Swim, Done }
    Step step;
    bool Hard=>game.seed!=0;
    int pointer=-1, held=-1, selected=-1, active, targetId, moves, ticks;
    float started, began, seen, distance, maxInterval, lastFrame, tipUntil;
    Vector3 grab, from, originAtDrop, finalAtDrop, previousPosition;
    Quaternion view;
    int marker=-1, turning=-1;
    float turnStart;
    Quaternion turnFrom;
    Vector3 beforeSeal;
    bool departLeft,returnLeft,steered,releaseSample;
    float bowlTurn;
    int chosenPanel=-1;
    bool CanSteer => step==Step.Swim && Time.unscaledTime-started>=2.6f && Time.unscaledTime-started<8.9f;
    readonly float[] intervals=new float[2400];

    void OnEnable()=>EnhancedTouchSupport.Enable();
    void OnDisable(){Abort();EnhancedTouchSupport.Disable();}
    float pausedAt=-1;
    void OnApplicationPause(bool pause)
    {
        if(pause){ Abort();pausedAt=Time.unscaledTime; }
        else if(pausedAt>=0){
            started+=Time.unscaledTime-pausedAt;
            lastFrame=Time.realtimeSinceStartup;
            pausedAt=-1;
        }
    }
    void OnApplicationFocus(bool focus){if(!focus) Abort();}

    void Start()
    {
        Application.targetFrameRate=60;
        // SpatialAdapter supplies indirect pinch independently of XR hand joint poses.
        var hands=UnityEngine.XR.Management.XRGeneralSettings.Instance?.Manager?.activeLoader?.GetLoadedSubsystem<UnityEngine.XR.Hands.XRHandSubsystem>();
        if(hands!=null && hands.running) hands.Stop();
        int resume=PlayerPrefs.GetInt("inPuzzle",0);
        Deal(resume!=0,resume==2);
        Debug.Log($"GUIYU ready version={Application.version} joints={hands?.running} time={Time.realtimeSinceStartup:F2}");
    }
    void Save()
    {
        PlayerPrefs.SetInt("inPuzzle",Hard?(game.Won?2:1):0);
        if(Hard){
            PlayerPrefs.SetInt("facing",game.Won && returnLeft?1:0);
            PlayerPrefs.SetInt("board",game.seed);
            PlayerPrefs.SetInt("mask",game.placed);
            PlayerPrefs.SetInt("order",game.Order);
            PlayerPrefs.SetInt("turns",game.PackedTurns);
            PlayerPrefs.SetInt("faults",game.misses);
        }
        PlayerPrefs.Save();
    }
    void Deal(bool hard,bool restore=false)
    {
        if(hard){
            int board=Clamp(PlayerPrefs.GetInt("board",1),1,10000000);
            int mask=Clamp(PlayerPrefs.GetInt("mask",0),0,63);
            if(mask==63&&!restore) game.Deal(board+1);
            else game.Deal(board,mask,Clamp(PlayerPrefs.GetInt("turns",-1),-1,4095),Max(0,PlayerPrefs.GetInt("faults",0)),PlayerPrefs.GetInt("order",0));
        }else game.Deal(0);
        departLeft=returnLeft=game.Won && PlayerPrefs.GetInt("facing",0)==1;
        west.gameObject.SetActive(returnLeft);
        step=Step.Waiting;pointer=held=selected=turning=-1;tipUntil=0;
        vessel.localPosition=Hard?Spread:Origin;
        vessel.localRotation=Hard?High:Home;
        fish.gameObject.SetActive(false);
        reserve.gameObject.SetActive(false);
        for(int i=0;i<6;i++){
            seam.GetChild(i).gameObject.SetActive(false);
            seats[i].gameObject.SetActive(Hard&&!game.IsPlaced(i));
            Place(i);
        }
        if(game.Won){
            vessel.localPosition=Origin; vessel.localRotation=Home;
            seam.gameObject.SetActive(true);
            foreach(Transform vein in seam) vein.gameObject.SetActive(true);
            step=Step.Done;
        }
        ShowWhole(game.Won);
        Refresh(); Save();
        Debug.Log($"GUIYU tray seed={game.seed} mask={game.placed} rack={string.Join(",",game.rack)} twist={string.Join(",",game.turns)}");
    }
    // One set of visible surfaces at a time. The stand and the two pigment layers are separate.
    void ShowWhole(bool whole)
    {
        closed.gameObject.SetActive(whole);
        foreach(var part in pieces) part.gameObject.SetActive(!whole);
        foreach(Transform part in plate)
            if(part.name.StartsWith("Bowl_rest_",StringComparison.Ordinal))part.gameObject.SetActive(!whole);
        seam.gameObject.SetActive(!whole);
    }
    static void Only(Transform[] group,int n)
    {
        for(int i=0;i<group.Length;i++)
            if(group[i].gameObject.activeSelf!=(i==n)) group[i].gameObject.SetActive(i==n);
    }
    void Refresh(int hint=-1)
    {
        if(hint>=0) tipUntil=Time.unscaledTime+1.7f;
        bool end=step==Step.Done;
        Only(captions,hint>=0?hint:end?(Hard && game.misses==0?8:6):Hard?(selected<0?(game.placed==0?2:12):3):(selected<0?0:1));
        Only(modes,end&&Hard?2:Hard?1:0);
        selection.gameObject.SetActive(selected>=0 && Hard && held<0);
        if(selected>=0) selection.localPosition=Tray(selected)+Vector3.forward*.086f;
    }
    Vector3 Tray(int i)
    {
        if(!Hard) return Origin+Home*Centre(i)+new Vector3(.158f,.048f,0);
        int j=game.rack[i];
        return new Vector3(j<3?-.382f:.382f,.278f-.234f*(j%3),-.065f);
    }
    Vector3 Slot(int i)=>vessel.localPosition+vessel.localRotation*Centre(i);
    void Pose(int i,Vector3 point,float scale)
    {
        Transform tr=pieces[i];
        tr.localScale=Vector3.one*scale;
        var baseTurn=Quaternion.Euler(0,-90*game.turns[i],0);
        if(Hard && scale<1){
            // Show the glazed side in the rack, then follow the bowl tangent on approach.
            Vector3 c=Centre(i);
            Vector3 n=baseTurn*new Vector3(-3.18f*c.x,1,-3.18f*c.z).normalized;
            Quaternion lift=Quaternion.FromToRotation(n,Quaternion.Inverse(vessel.localRotation)*Vector3.back);
            baseTurn=Quaternion.Slerp(Quaternion.identity,lift,InverseLerp(1f,Small,scale))*baseTurn;
        }
        tr.localRotation=baseTurn;
        tr.localPosition=Quaternion.Inverse(vessel.localRotation)*(point-vessel.localPosition)-tr.localRotation*Centre(i)*scale;
    }
    float Small=>Hard?.57f:1;
    void Place(int i)
    {
        if(game.IsPlaced(i)) pieces[i].SetLocalPositionAndRotation(Vector3.zero,Quaternion.identity);
        else Pose(i,Tray(i),Small);
        if(game.IsPlaced(i)) pieces[i].localScale=Vector3.one;
    }
    void StepTo(Step next)
    {
        step=next;
        started=Time.unscaledTime;
        Debug.Log($"GUIYU step={next} time={Time.realtimeSinceStartup:F3}");
    }
    void Abort()
    {
        if(pointer<0)return;
        pointer=-1;
        if(held<0)return;
        int i=held;held=-1;selected=-1;
        Place(i); Preview(-1);Refresh();
        Debug.Log($"GUIYU cancel piece={i} moves={moves}");
        StepTo(Step.Waiting);
    }
    int Identify(Transform tr)
    {
        if(tr.IsChildOf(closed))return 20;
        for(int i=0;i<6;i++){
            if(tr.IsChildOf(pieces[i])){
                return game.IsPlaced(i)?20:i;
            }
            if(tr.IsChildOf(seats[i]))return 10+i;
        }
        if(tr.IsChildOf(plate))return 20;
        foreach(var t in captions) if(tr.IsChildOf(t))return 21;
        foreach(var t in modes) if(tr.IsChildOf(t))return 22;
        return -1;
    }
    void Update()
    {
        if(turning>=0){
            float u=SmoothStep(0,1,(Time.unscaledTime-turnStart)/.20f);
            Place(turning);
            var item=pieces[turning];
            item.localRotation=Quaternion.Slerp(turnFrom,item.localRotation,u);
            item.localPosition=Quaternion.Inverse(vessel.localRotation)*(Tray(turning)-vessel.localPosition)
                -item.localRotation*Centre(turning)*Small;
            if(u>=1) turning=-1;
        }
        bool steering=CanSteer;
        if(step==Step.Waiting||step==Step.Done||steering)
        foreach(var t in Touch.activeTouches)
        {
            if(step!=Step.Waiting&&step!=Step.Done&&!steering) break;
            if(t.touchId<1||t.touchId>2) continue;
            if(t.phase==Phase.Began && pointer<0){
                var input=SpatialInputSupport.GetInputState(t);
                if(!input.targetObject||!float.IsFinite(input.currentPosition.sqrMagnitude))continue;
                targetId=Identify(input.targetObject.transform);
                if(targetId<0||steering&&targetId!=20)continue;
                if(turning>=0){Place(turning);turning=-1;}
                pointer=t.touchId;
                held=targetId<6?targetId:-1;
                view=vessel.localRotation;
                grab=input.currentPosition;distance=maxInterval=0;moves=0;releaseSample=false;
                seen=began=Time.unscaledTime;
                if(held>=0){
                    from=previousPosition=Tray(held);
                    selection.gameObject.SetActive(false);
                }
                Debug.Log($"GUIYU grab target={targetId} input={input.type} pos={grab:F4} chip={held>=0}");
            }
            if(pointer<0||t.touchId!=pointer) continue;
            if(t.phase==Phase.Canceled){Abort(); continue;}
            if(t.phase==Phase.Stationary) seen=Time.unscaledTime;
            // EnhancedTouch can coalesce the last movement into Ended. A cleared spatial
            // pointer has no usable release coordinate, so retain the last preview in that case.
            bool last=t.phase==Phase.Ended;
            if(t.phase==Phase.Moved||last){
                var input=SpatialInputSupport.GetInputState(t);
                Vector3 p=input.currentPosition;
                if(!last && !float.IsFinite(p.sqrMagnitude)){Abort();continue;}
                if(!last || (float.IsFinite(p.sqrMagnitude) && p.sqrMagnitude>1e-10f)){
                    if(last) releaseSample=true;
                    else {
                        maxInterval=Max(maxInterval,Time.unscaledTime-seen);
                        seen=Time.unscaledTime;moves++;
                    }
                    var d=transform.InverseTransformVector(p-grab);
                    d.z=0;distance=Max(distance,d.magnitude);
                    if(steering && Abs(d.x)>.026f){
                        bool left=d.x<0;
                        if(!steered||left!=returnLeft){
                            kilnSound.PlayOneShot(note,.28f);
                            Debug.Log($"GUIYU steer left={left} dx={d.x:F4}");
                            steered=true;returnLeft=left;
                            if(Hard) Save();
                        }
                    }
                    else if(held>=0 && distance>.006f) MovePiece(d);
                    else if(targetId==20 && step==Step.Done && distance>=.017f){
                        var e=view.eulerAngles;
                        vessel.localRotation=Quaternion.Euler(Clamp(DeltaAngle(0,e.x)-d.y*210,-80,-8),
                            Clamp(DeltaAngle(0,e.y)-d.x*235,-60,60),0);
                    }
                }
                if(pointer<0)continue;
            }
            if(last){
                pointer=-1;
                int i=held;held=-1;
                if(i>=0){
                    if(distance>.008f) Drop(i,previousPosition,false);
                    else SelectPiece(i);
                }else if(!steering && distance<.017f){
                    Tap(targetId);
                }
            }
        }
        if(pointer>=0 && Time.unscaledTime-seen>2.5f)Abort();
        if(tipUntil>0&&Time.unscaledTime>tipUntil && step==Step.Waiting){tipUntil=0;Refresh();}
        if(step!=Step.Waiting&&step!=Step.Done)Animate(Time.unscaledTime-started);
    }
    void SelectPiece(int i)
    {
        Preview(-1);
        if(selected==i && Hard && Time.unscaledTime-began<.85f){
            turnFrom=pieces[i].localRotation;turnStart=Time.unscaledTime;turning=i;
            game.Turn(i);Save();kilnSound.PlayOneShot(brush,.13f);
        }
        selected=i;
        if(turning!=i)Place(i);
        Refresh();
        Debug.Log($"GUIYU select={i} turn={game.turns[i]} moves={moves}");
    }
    void Tap(int id)
    {
        if(id==22){Deal(!Hard||step==Step.Done);return;}
        if(step==Step.Done){
            if(id==21){ShowWhole(false);view=vessel.localRotation;beforeSeal=vessel.localPosition;StepTo(Step.Seal);Only(captions,-1);Only(modes,-1);}
            else if(id==20&&!Hard) Deal(false);
            return;
        }
        if(id==21){
            if(Hard && selected<0 && game.placed!=0 && captions[12].gameObject.activeSelf){
                int i=game.Undo();
                if(i>=0){
                    seats[i].gameObject.SetActive(true);
                    Place(i);Save();kilnSound.PlayOneShot(brush,.2f);
                    Debug.Log($"GUIYU undo={i} mask={game.placed}");
                }
            }
            selected=-1;tipUntil=0;Refresh();return;
        }
        if(id>=10&&id<16 && selected>=0) Drop(selected,Slot(id-10),true);
        else if(id==20 && selected==0 && !Hard)Drop(0,Slot(0),true);
        else if(id==20 && Hard) {selected=-1;Refresh();}
    }
    static float Flat(Vector3 p){p.z=0;return p.magnitude;}
    void MovePiece(Vector3 d)
    {
        var next=from+d;
        if(Abs(next.x)>.484f||Abs(next.y)>.44f || (!Hard && Flat(next-Slot(held))>.235f)){
            Abort();return;
        }
        Vector3 aim=Slot(held);
        float gap=Flat(next-aim);
        float near=1-SmoothStep(0,1,InverseLerp(.03f,.15f,gap));
        next.z=Lerp(from.z,aim.z,near);
        previousPosition=next;
        bool ok=game.turns[held]==0;
        float attraction=ok?1-SmoothStep(0,1,InverseLerp(.024f,.059f,gap)):0;
        Pose(held,Vector3.Lerp(next,aim,.78f*attraction),Lerp(Small,1,near));
        var (rms,worst,angle)=Measure(held);
        Preview(SeamFit.Accept(rms,worst,angle,ok)?held:-1);
    }
    (float rms,float worst,float angle) Measure(int i)
    {
        var tr=pieces[i];
        Vector3 position=tr.localPosition;
        Quaternion rotation=tr.localRotation;
        float sum=0,worst=0,scale=tr.localScale.x;
        for(int j=0;j<9;j++){
            Vector3 a=edge[9*i+j];
            float e=(position+rotation*(a*scale)-a).magnitude;
            sum+=e*e;worst=Max(worst,e);
        }
        float rms=Sqrt(sum/9);
        float angle=Quaternion.Angle(rotation,Quaternion.identity);
        return (rms,Max(rms,worst),angle);
    }
    void Preview(int i)
    {
        if(i==marker)return;
        if(marker>=0)seam.GetChild(marker).gameObject.SetActive(false);
        marker=i;
        if(i>=0)seam.GetChild(i).gameObject.SetActive(true);
    }
    void Drop(int i,Vector3 point,bool tapped)
    {
        Preview(-1);
        selected=-1;active=i;
        int closest=-1;float best=1;
        for(int j=0;j<6;j++) if(!game.IsPlaced(j)){
            float d=Flat(point-Slot(j));
            if(d<best){best=d;closest=j;}
        }
        Vector3 goal=Slot(i);
        float raw=Flat(point-goal);
        var tr=pieces[i];
        if(tapped) Pose(i,point,1);
        var (rms,worst,angle)=Measure(i);
        bool ok=game.TrySeat(i,closest,rms,worst,angle);
        originAtDrop=tapped?Tray(i):vessel.localPosition+vessel.localRotation*(tr.localPosition+tr.localRotation*Centre(i)*tr.localScale.x);
        finalAtDrop=ok?goal:Tray(i);
        dropScale=tapped?Small:tr.localScale.x;
        if(ok){
            seats[i].gameObject.SetActive(false);
            kilnSound.PlayOneShot(note,.65f);
        }else{
            if(Hard)selected=i;
            Refresh(closest==i&&game.turns[i]!=0?4:5);
        }
        Debug.Log($"GUIYU release id={i} slot={closest} tap={tapped} ok={ok} mask={game.placed} raw={raw:F5} rms={rms:F5} angle={angle:F1} release_sample={releaseSample} moves={moves} peak={distance:F4} gap_ms={maxInterval*1000:F1}");
        if(Hard) Save();
        StepTo(ok?Step.Seat:Step.Return);
    }
    float dropScale;
    void Animate(float t)
    {
        if(step==Step.Seat||step==Step.Return){
            bool yes=step==Step.Seat;
            float u=SmoothStep(0,1,t/(yes?.20f:.32f));
            Pose(active,Vector3.Lerp(originAtDrop,finalAtDrop,u),Lerp(dropScale,yes?1:Small,u));
            if(u<1)return;
            Place(active);
            if(game.Won){
                view=vessel.localRotation;
                Only(captions,-1);Only(modes,-1);
                beforeSeal=vessel.localPosition;StepTo(Step.Seal);
            }else{
                StepTo(Step.Waiting);
                if(yes||tipUntil==0) Refresh();
                else selection.gameObject.SetActive(selected>=0);
            }
            return;
        }
        if(step==Step.Seal){
            float u=SmoothStep(0,1,t/.88f);
            if(vessel.localPosition!=Origin) vessel.localPosition=Vector3.Lerp(beforeSeal,Origin,u);
            if(vessel.localRotation!=Home) vessel.localRotation=Quaternion.Slerp(view,Home,u);
            int k=Clamp(FloorToInt((t-.12f)*5)+1,0,6);
            for(int i=0;i<6;i++) if(seam.GetChild(i).gameObject.activeSelf!=(i<k)) seam.GetChild(i).gameObject.SetActive(i<k);
            if(t>=1.48f){
                kilnSound.PlayOneShot(brush,.52f);
                StepTo(Step.Swim); ticks=0;lastFrame=Time.realtimeSinceStartup;
                ShowWhole(true);
                departLeft=returnLeft;
                steered=false;bowlTurn=0;chosenPanel=-1;
                Fly(0);
                reserve.gameObject.SetActive(true);
                west.gameObject.SetActive(false);
                fish.gameObject.SetActive(true);
            }
            return;
        }
        int panel=CanSteer?(steered?(returnLeft?10:11):9):-1;
        if(panel!=chosenPanel){ Only(captions,panel); chosenPanel=panel; }
        if(t>=8.9f)pointer=-1;
        // Rotate the bowl under the free fish. Restore the alignment before descent.
        if(steered && t<9.66f){
            bowlTurn=MoveTowards(bowlTurn,returnLeft?28:-28,145*Time.unscaledDeltaTime);
            float home=SmoothStep(0,1,InverseLerp(8.9f,9.6f,t));
            var desired=Home*Quaternion.Euler(0,bowlTurn*(1-home),0);
            if(vessel.localRotation!=desired)vessel.localRotation=desired;
        }else if(steered && vessel.localRotation!=Home) vessel.localRotation=Home;
        float now=Time.realtimeSinceStartup;
        if(ticks<intervals.Length)intervals[ticks++]=(now-lastFrame)*1000;
        lastFrame=now;
        Fly(Min(t,11.8f));
        if(t>=11.8f){
            fish.gameObject.SetActive(false);
            west.gameObject.SetActive(returnLeft);
            reserve.gameObject.SetActive(false);
            if(Hard) Save();
            kilnSound.PlayOneShot(note,.35f);
            Array.Sort(intervals,0,ticks);
            Debug.Log($"GUIYU complete ticks={ticks} elapsed={t:F3} p50={intervals[ticks/2]:F1} p95={intervals[CeilToInt(ticks*.95f)-1]:F1} max={intervals[ticks-1]:F1} misses={game.misses} left={returnLeft}");
            StepTo(Step.Done);
            Refresh();
        }
    }
    // The orbit stays in stage space after lift-off.
    Vector3 Arc(float time)
    {
        float u=time*.64f;
        float sweep=1.09f-u;
        float x=.244f*Cos(sweep);
        float y=.345f+.025f*Sin(u*1.5f+.32f);
        float z=-.245f*Sin(sweep);
        return new Vector3(x,y,z);
    }
    public void Fly(float t)
    {
        float rise=SmoothStep(0,1,t/2.55f);
        float settle=SmoothStep(0,1,InverseLerp(9.66f,11.8f,t));
        float free=rise*(1-settle);
        float d=Clamp(t-2.55f,0f,7.11f);
        Vector3 path=Arc(d);
        Vector3 tangent=(Arc(d+.02f)-Arc(d-.02f)).normalized;
        var side=Vector3.Cross(tangent,Vector3.up).normalized;
        var upright=Quaternion.LookRotation(side,Vector3.Cross(side,tangent));
        var bank=upright*Quaternion.AngleAxis(12*Sin(t*2.25f)+7,Vector3.right);
        var local=vessel.localRotation;
        bool left=t<6f?departLeft:returnLeft;
        var painted=vessel.localPosition+local*new Vector3(left?-.002f:.002f,-.106f,-.006f);
        // The asymmetric tail on the far side needs a little more room. Offset along the viewing ray.
        if(left)painted+=Vector3.back*.007f;
        Vector3 pos=Vector3.Lerp(painted,path,free);
        pos+=local*Vector3.up*(.098f*Sin(free*PI));
        // Give the upstream turn vertical clearance before the head crosses the inner slope.
        if(left) pos+=local*Vector3.up*(.034f*SmoothStep(0,1,Min(t,11.8f-t)/.39f)*(1-free));
        var still=local*Quaternion.Euler(90,0,0);
        if(left) still*=Quaternion.Euler(0,180,0);
        var rot=Quaternion.Slerp(still,bank,free);
        float bend=Sin(PI*free);
        rot*=Quaternion.Euler(0,(t<6f?66f:-67f)*bend,(t<6f?23f:-34f)*bend);
        var tr=fish.transform;
        tr.localPosition=pos;
        tr.localRotation=rot;
        float volume=SmoothStep(0,1,Min(t,11.8f-t)/1f);
        var size=new Vector3(.389f,.378f,.388f*Lerp(.56f,1f,volume));
        if(tr.localScale!=size) tr.localScale=size;
        fish.Swim(t,.1f+.8f*volume);
        fish.FollowGlaze(volume,left);
    }

#if UNITY_EDITOR
    public void TestFacing(bool left) => departLeft=returnLeft=left;
    public void CheckTray()
    {
        vessel.localPosition=Spread;
        vessel.localRotation=High;
        float largest=0;
        if(seats.Length!=6||seam.childCount!=6)throw new InvalidOperationException("Incomplete board");
        for(int i=0;i<6;i++){
            var meshes=pieces[i].GetComponentsInChildren<MeshFilter>();
            game.Deal(1);
            for(int j=0;j<6;j++){
                game.rack[i]=j;
                for(int t=0;t<4;t++){
                    game.turns[i]=t;
                    Place(i);
                    Vector3 spot=pieces[i].TransformPoint(Centre(i));
                    if(Vector3.Distance(spot,Tray(i))>.0001f)throw new InvalidOperationException("Moved grip");
                    foreach(var mesh in meshes){
                        var matrix=mesh.transform.localToWorldMatrix;
                        foreach(var vertex in mesh.sharedMesh.vertices){
                            Vector3 p=matrix.MultiplyPoint3x4(vertex);
                            largest=Max(largest,Max(Abs(p.x),Max(Abs(p.y),Abs(p.z))));
                        }
                    }
                }
            }
        }
        Debug.Log($"GUIYU tray-check poses=144 extent={largest:F5}");
        if(largest>=.5f)throw new InvalidOperationException("Rack clipped");
        // Verify the actual preview and drop thresholds on exported-scale transforms.
        game.Deal(31);
        for(int i=0;i<6;i++){
            held=i;from=Tray(i);
            for(int k=0;k<4;k++){
                game.turns[i]=k;
                foreach(float miss in new[]{0f,.018f,.038f,.066f}){
                    Vector3 d=Slot(i)-from+Vector3.right*miss; d.z=0;
                    MovePiece(d);
                    bool hit=k==0&&miss<=.018f;
                    if((marker==i)!=hit)throw new InvalidOperationException($"Guide mismatch {i}, turn {k}, miss {miss}");
                }
            }
        }
        held=-1;
        Debug.Log("GUIYU placement tests=96");
    }
#endif
}
