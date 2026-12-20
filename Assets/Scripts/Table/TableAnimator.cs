using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using State=OnlineDuel.State;

public sealed partial class TableAnimator : MonoBehaviour
{
    OnlineDuel duel;
    GameStateStore store;
    Material[][] faces;
    DuelSettings cfg;
    Camera cam;
    Vector3 seat;
    readonly List<Transform>[] hands={new List<Transform>(),new List<Transform>()};
    readonly List<Transform>[] piles={new List<Transform>(),new List<Transform>(),new List<Transform>(),new List<Transform>()};
    readonly Vector3[] centers=new Vector3[2], bases=new Vector3[4];
    readonly Quaternion[] rotations=new Quaternion[2];
    Vector3[] deckRest;
    Transform[] deck;
    Transform moving;
    MeshRenderer movingRenderer;
    TrailRenderer trail;
    Coroutine play;
    Action<string> toast;
    public event Action<int,string> Asking;
    public event Action<int,int> Scored;
    public event Action ResetEffects;
    public event Action<int,int> CountChanged;
    public readonly Transform[] zones=new Transform[4];
    public Camera View=>cam;
    public Vector3 Center=>deckRest[0]+Vector3.up*.86f;
    public bool IsAnimatingCards=>animating;
    public Vector3 DeckTop{
        get{
            for(int i=deck.Length-1;i>=0;i--)
                if(deck[i].gameObject.activeSelf)return deck[i].position;
            return deckRest[0];
        }
    }
    float opening=-1,impact=-10;
    bool animating;
    int changes,actor;
    string letter;
    enum Move { Win,Miss,Clear }
    Move move;

    public void Bind(OnlineDuel owner,GameStateStore source,Material[][] materials,Action<string> notify){
        duel=owner;store=source;faces=materials;cfg=owner.settings;toast=notify;
        cam=Camera.main;seat=cam.transform.position;
        deck=owner.stack;deckRest=Array.ConvertAll(deck,t=>t.position);
        for(int side=0;side<2;side++){
            var slots=side==0?owner.nearCards:owner.farCards;
            hands[side].AddRange(slots);
            foreach(var t in slots)centers[side]+=t.position/slots.Length;
            rotations[side]=Quaternion.Slerp(slots[1].rotation,slots[2].rotation,.5f);
            for(int k=0;k<2;k++){
                int index=side*2+k;
                var root=slots[0].parent;
                var card=root.Find(k==0?"Collected letter":"Penalty card");
                zones[index]=root.Find(k==0?"Winning zone":"Penalty zone");
                if(k==1){
                    card.rotation=piles[index-1][0].rotation;
                    card.position+=Vector3.up*.16f;
                }
                bases[index]=card.position;
                piles[index].Add(card);
            }
        }
        moving=Instantiate(owner.nearCards[0],transform);
        moving.name="Travelling letter";moving.gameObject.SetActive(false);
        movingRenderer=moving.GetComponent<MeshRenderer>();
        SetupMagic();
        SetupComputer();
        source.LetterWon+=Won;source.LetterLost+=Lost;source.LetterCleared+=Cleared;
        source.Changed+=Receive;
        // The scene contains preview hands. Hide them before the first rendered frame.
        HideUndealtTable();
    }
    void HideUndealtTable(){
        foreach(var list in hands)foreach(var t in list)t.gameObject.SetActive(false);
        for(int i=0;i<piles.Length;i++)Pile(i,Array.Empty<string>());
        Deck(0);
    }
    void Won(int who,string value)=>Record(Move.Win,who,value);
    void Lost(int who,string value)=>Record(Move.Miss,who,value);
    readonly List<(int side,string letter)> removals=new List<(int,string)>();
    void Cleared(int who,string value){
        Record(Move.Clear,who,value);
        removals.Add((actor,value));
    }
    void Record(Move type,int who,string value){
        changes++;move=type;actor=who==store.Current.seat?0:1;letter=value;
    }
    void Receive(State old,State s){
        int count=changes;changes=0;
        bool start=s?.phase=="Play" && (old==null || old.phase=="Waiting");
        if(s!=null && !start && old!=null && count==0 && s.remaining==old.remaining && s.phase==old.phase)return;
        if(play!=null)StopCoroutine(play);
        ResetEffects?.Invoke();ResetMagic();
        moving.gameObject.SetActive(false);opening=-1;animating=false;
        if(s==null || s.phase=="Waiting"){
            impact=-10;
            HideUndealtTable();return;
        }
        if(old!=null && old.remaining>0 && s.remaining==0)toast("Deck empty!");
        var cleared=removals.ToArray();removals.Clear();
        bool refill=old?.kind=="draw" && s.remaining<old.remaining;
        if(start || refill || count==1 || (count>0 && cleared.Length==count)){
            animating=true;
            play=StartCoroutine(Sequence(old,s,start,refill,cleared));
        }else Snap(s);
    }
    IEnumerator Sequence(State before,State after,bool start,bool refill,(int side,string letter)[] cleared){
        if(start)yield return Deal(after);
        else{
            Snap(before);
            if(refill){
                int side=before.turn==before.seat?1:0;
                Layout(after,side);
                yield return Draw(after,side,Size(after,side)-1,cfg.draw);
            }
            else if(move==Move.Clear){
                var pools=new[]{new List<string>(before.LossCards),new List<string>(before.opponentLosses??Repeat(before.opponentLost,before.otherLosses))};
                foreach(var removal in cleared){
                    actor=removal.side;letter=removal.letter;
                    yield return Banish();
                    pools[actor].Remove(letter);Pile(actor*2+1,pools[actor].ToArray());
                }
            }
            else yield return Answer(before,after);
        }
        Snap(after);animating=false;play=null;
    }
    void Snap(State s){
        Deck(s.remaining);
        Layout(s,0);Layout(s,1);
        Pile(0,s.won);Pile(1,s.LossCards);
        Pile(2,s.opponentWins??Repeat(s.opponentWon,s.otherWins));
        Pile(3,s.opponentLosses??Repeat(s.opponentLost,s.otherLosses));
        trail.emitting=false;moving.gameObject.SetActive(false);
    }
    static string[] Repeat(string value,int count){
        var result=new string[count];Array.Fill(result,value);return result;
    }
    static void Grow(List<Transform> list,int count){
        while(list.Count<count){
            var t=Instantiate(list[0],list[0].parent);
            t.name=list[0].name+" "+list.Count;list.Add(t);
        }
        for(int i=0;i<list.Count;i++)list[i].gameObject.SetActive(i<count);
    }
    void Face(Transform t,string value){
        bool localized=duel.Course!="en";
        int n=localized?0:value[0]-'A';
        t.GetComponent<MeshFilter>().sharedMesh=duel.alphabet[n].GetComponent<MeshFilter>().sharedMesh;
        var renderer=t.GetComponent<MeshRenderer>();
        renderer.sharedMaterials=localized?duel.LanguageFace(value):faces[n];renderer.SetPropertyBlock(null);
    }
    void Pile(int index,string[] values){
        var list=piles[index];
        // Compress very tall piles so their tops stay inside the zone beams.
        Grow(list,values.Length);
        for(int i=0;i<values.Length;i++){
            var t=list[i];Face(t,values[i]);
            t.position=bases[index]+Vector3.up*(Mathf.Min(cfg.pileStep,.36f/values.Length)*i)
                +Vector3.forward*(Mathf.Min(.008f,.24f/values.Length)*(values.Length-i-1));
            t.rotation=list[0].rotation*Quaternion.Euler(0,0,i%4*1.4f);
            if(index%2==1)Tint(t,cfg.red);
        }
        CountChanged?.Invoke(index,values.Length);
    }
    void Deck(int left){
        int count=Mathf.CeilToInt(deck.Length*left/44f);
        for(int i=0;i<deck.Length;i++){
            deck[i].gameObject.SetActive(i<count);
            var p=deckRest[i];
            p.y=Mathf.Lerp(deckRest[0].y,deckRest[deck.Length-1].y,left/44f*i/Mathf.Max(1,count-1));
            deck[i].position=p;
        }
    }
    int Size(State s,int side)=>side==0?s.hand.Length:s.opponentHand;
    void Pose(int side,int i,int count,out Vector3 pos,out Quaternion rot){
        float relative=i-(count-1)*.5f;
        float x=relative*Mathf.Min(side==0?.32f:.26f,cfg.fanWidth/Mathf.Max(1,count-1));
        pos=centers[side]+new Vector3(x,.028f-x*x*.12f,-i*.005f-x*.06f);
        rot=rotations[side]*Quaternion.Euler(0,0,(side==0?-1:1)*x*23);
    }
    void Layout(State s,int side){
        var list=hands[side];int count=Size(s,side);
        Grow(list,count);
        for(int i=0;i<count;i++){
            Pose(side,i,count,out var pos,out var rot);
            list[i].SetPositionAndRotation(pos,rot);
            if(side==0)Face(list[i],s.hand[i]);
        }
    }
    static IEnumerator Over(float duration,Action<float> draw){
        float start=Time.unscaledTime;
        while(Time.unscaledTime-start<duration){
            draw((Time.unscaledTime-start)/duration);yield return null;
        }
        draw(1);
    }
    IEnumerator Deal(State s){
        Snap(s);opening=Time.unscaledTime;
        foreach(var list in hands)foreach(var t in list)t.gameObject.SetActive(false);
        Soundscape.Play(AudioManager.Cue.Shuffle,cfg.cardVolume);
        yield return Over(Gentle?.12f:cfg.shuffle,t=>{
            for(int i=0;i<deck.Length;i++){
                float u=Mathf.Clamp01(t*2-i/(float)deck.Length);
                deck[i].position=deckRest[i]+Vector3.up*(Mathf.Sin(u*Mathf.PI)*cfg.hoverLift);
            }
        });
        for(int i=0;i<Mathf.Max(s.hand.Length,s.opponentHand);i++)
            for(int side=0;side<2;side++)if(i<Size(s,side))yield return Draw(s,side,i,cfg.deal);
    }
    IEnumerator Draw(State s,int side,int index,float duration){
        Transform t=hands[side][index];
        Pose(side,index,Size(s,side),out var pos,out var rot);
        var top=deck[0];
        foreach(var card in deck)if(card.gameObject.activeSelf)top=card;
        var from=top.position;
        var startRotation=top.rotation;
        t.gameObject.SetActive(true);
        Soundscape.Play(AudioManager.Cue.Deal,cfg.cardVolume);
        CardSound();
        bool flipped=false;
        yield return Over(Gentle?.09f:duration,u=>{
            if(!flipped && side==0 && u>=.5f){
                flipped=true;
                Soundscape.Play(AudioManager.Cue.Flip,cfg.cardVolume);
            }
            float k=DuelTween.EaseInOutCubic(u);
            var end=side==0?rot*Quaternion.Euler(0,(Gentle?0:180)*(1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.28f,.94f,u))),0):rot;
            t.SetPositionAndRotation(DuelTween.Arc(from,from+Vector3.up*(Gentle?0:cfg.arcHeight),pos,k),
                Quaternion.Slerp(startRotation,end,Mathf.Clamp01(u*2)));
        });
        Soundscape.Play(AudioManager.Cue.Land,cfg.cardVolume);
    }
    void OnDestroy(){
        StopAllCoroutines();
        Asking=null;Scored=null;ResetEffects=null;CountChanged=null;
        if(store==null)return;
        store.LetterWon-=Won;store.LetterLost-=Lost;store.LetterCleared-=Cleared;
        store.Changed-=Receive;
        if(cam)cam.transform.position=seat;
        DisposeComputer();
        DisposeVictory();
        DisposeMagic();
    }
}
