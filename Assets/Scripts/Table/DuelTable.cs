using System;
using System.Collections;
using UnityEngine;
using State=OnlineDuel.State;

public sealed partial class TableAnimator
{
    IEnumerator Answer(State before,State after){
        bool win=move==Move.Win;
        int giver=1-actor, index=actor*2+(win?0:1);
        int match=giver==0?Array.IndexOf(before.hand,letter):before.opponentHand/2;
        Transform source=win && match>=0 && match<Size(before,giver)?hands[giver][match]:null;
        Asking?.Invoke(actor,letter);
        Burst(Center,cfg.gold);
        Vector3 rest=source?source.position:Center;
        yield return Over(Gentle?.08f:cfg.askPop,t=>{
            if(!source || giver!=0)return;
            source.position=rest+Vector3.up*(cfg.hoverLift*Mathf.SmoothStep(0,1,t));
            Tint(source,Gentle?cfg.gold:Color.Lerp(Color.white,cfg.gold*2,.5f+.5f*Mathf.Sin(t*Mathf.PI*4)));
        });
        Face(moving,letter);moving.gameObject.SetActive(true);
        moving.localScale=hands[0][0].localScale;
        if(source){
            moving.SetPositionAndRotation(source.position,source.rotation);
            source.gameObject.SetActive(false);
        }else{
            moving.SetPositionAndRotation(Center,rotations[0]);
            Ghost(moving,cfg.red,0,.5f);
            yield return Over(cfg.dissolve,t=>{
                Ghost(moving,Color.Lerp(Color.white,cfg.red,t),t*.75f,.5f+t*.5f);
                if(t>.4f)Emit(moving.position,cfg.red,2);
            });
        }
        var pile=piles[index];
        int total=index==0?after.won.Length:index==1?after.LossCards.Length:index==2?after.otherWins:after.otherLosses;
        var end=bases[index]+Vector3.up*Mathf.Min(.36f,(total-1)*cfg.pileStep);
        var start=moving.position;var rotation=moving.rotation;var scale=moving.localScale;
        trail.startColor=win?duel.WinningZoneColor:cfg.red;trail.endColor=Color.clear;trail.Clear();trail.emitting=!Gentle && Visuals.CurrentQuality!=DuelVisuals.Quality.Low;
        CardSound();
        yield return Over(Gentle?.13f:cfg.capture,u=>{
            float k=DuelTween.EaseInOutCubic(u);
            var control=(start+end)*.5f+Vector3.up*(Gentle?0:win?cfg.arcHeight:cfg.arcHeight*.35f);
            moving.SetPositionAndRotation(DuelTween.Arc(start,control,end,k),
                Quaternion.Slerp(rotation,pile[0].rotation,k)*Quaternion.Euler(0,win && !Gentle?360*k:0,0));
            moving.localScale=Vector3.Lerp(scale,pile[0].localScale,k);
            if(!win)Ghost(moving,cfg.red,.75f*(1-k),1);
        });
        trail.emitting=false;moving.gameObject.SetActive(false);
        var values=index==0?after.won:index==1?after.LossCards:index==2?after.opponentWins:after.opponentLosses;
        Pile(index,values??Repeat(letter,total));
        Soundscape.Play(AudioManager.Cue.Land,cfg.cardVolume);
        Flare(index,win?duel.WinningZoneColor:cfg.red);
        if(win){
            StarBurst(bases[index]+Vector3.up*.12f);
            Chime(after.combo);
            Scored?.Invoke(actor,after.keep && after.turn==(actor==0?after.seat:1-after.seat) && after.phase=="Play"?after.combo:0);
        }else{
            impact=Time.unscaledTime;Thud();Soundscape.Play(AudioManager.Cue.Penalty,.58f);
        }
        bool drawn=after.remaining<before.remaining;
        int side=win?giver:actor;
        int retained=Size(after,side)-(drawn?1:0);
        // A grant or a combined update may change the pile without removing a hand card.
        // Only replay the reflow if the old hand supplies exactly the retained cards.
        if(retained<0 || retained!=Size(before,side)-(win?1:0) || (win && !source)){
            Layout(after,side);
            yield break;
        }
        var from=new Vector3[retained];var angles=new Quaternion[retained];
        for(int i=0;i<retained;i++){
            var original=hands[side][win && i>=match?i+1:i];
            from[i]=original.position;angles[i]=original.rotation;
        }
        Layout(after,side);
        if(drawn)hands[side][retained].gameObject.SetActive(false);
        yield return Over(cfg.reflow,t=>{
            for(int i=0;i<retained;i++){
                Pose(side,i,Size(after,side),out var p,out var q);
                float k=DuelTween.EaseInOutCubic(t);
                hands[side][i].SetPositionAndRotation(Vector3.Lerp(from[i],p,k),Quaternion.Slerp(angles[i],q,k));
            }
        });
        if(drawn){
            yield return Draw(after,side,retained,cfg.draw);
            if(after.remaining==0){
                Burst(deckRest[0],cfg.gold);
                yield return Over(cfg.deckFade,t=>Ghost(deck[0],Color.white,0,1-t));
                RestoreDeck();
            }
        }
    }
    IEnumerator Banish(){
        int index=actor*2+1;
        var list=piles[index];
        var top=list.FindLast(t=>t.gameObject.activeSelf);
        if(!top)yield break;
        top.gameObject.SetActive(false);
        Face(moving,letter);moving.gameObject.SetActive(true);
        moving.localScale=top.localScale;
        var end=top.position+Vector3.up*cfg.arcHeight+Vector3.right*.32f;
        yield return Over(cfg.banish,t=>{
            moving.position=DuelTween.Arc(top.position,end+Vector3.up*.25f,end,t);
            moving.rotation=Quaternion.Slerp(top.rotation,rotations[0],t);
            Ghost(moving,Color.Lerp(cfg.green,cfg.banishColor,t),t*t,1-t*t);
            Emit(moving.position,cfg.banishColor,2);
        });
        Burst(end,cfg.banishColor);
    }
}
