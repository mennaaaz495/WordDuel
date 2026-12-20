using UnityEngine;
using TMPro;
using static ScreenManager;

public sealed partial class OnlineDuel
{
    readonly TextMeshProUGUI[] zoneLabels=new TextMeshProUGUI[4];
    readonly int[] zoneCounts=new int[4];
    void PaintZone(int index){
        var label=zoneLabels[index];
        if(!label)return;
        label.color=index%2==0?WinningZoneColor:settings.red;
        SetUiText(label,Tr(index%2==0?"Winning Zone x{0}":"Penalty Zone x{0}",zoneCounts[index]));
    }
    void BuildTableHud(TableAnimator animator){
        for(int i=0;i<4;i++){
            var r=Box(transform,"Zone caption",0,0,230,42);
            var canvas=r.gameObject.AddComponent<Canvas>();
            canvas.renderMode=RenderMode.WorldSpace;canvas.worldCamera=animator.View;
            r.localScale=Vector3.one*(i<2?.0024f:.00295f);
            var target=r.gameObject.AddComponent<DuelZoneCaption>();
            target.target=animator.zones[i];target.sceneCamera=animator.View;
            target.billboard=true;target.worldOffset=new Vector3(0,.7f,-.1f);
            Art(r,null,settings.ink);
            zoneLabels[i]=Label(r,"",4,1,222,40,28,i%2==0?settings.gold:settings.red);
            r.gameObject.SetActive(false);
        }
        animator.CountChanged+=(i,count)=>{
            zoneLabels[i].transform.parent.gameObject.SetActive(state!=null && state.phase!="Waiting");
            zoneCounts[i]=count;
            PaintZone(i);
        };
        var bubble=Box(overlay,"Ask bubble",0,0,180,106);
        Art(bubble,lit);
        var glyph=Label(bubble,"",12,6,156,92,74,settings.gold);
        var scorePopup=Box(overlay,"Point",0,0,250,88);
        var backing=Art(scorePopup,key);
        var points=Label(scorePopup,"",0,0,250,88,39,settings.gold);
        points.fontStyle=FontStyles.Bold;
        points.outlineWidth=.2f;points.outlineColor=settings.ink;
        bubble.gameObject.SetActive(false);scorePopup.gameObject.SetActive(false);
        Vector2 Project(Vector3 p){
            RectTransformUtility.ScreenPointToLocalPointInRectangle(overlay,animator.View.WorldToScreenPoint(p),null,out var local);
            return local+overlay.sizeDelta*new Vector2(.5f,-.5f);
        }
        animator.ResetEffects+=()=>{
            bubble.gameObject.SetActive(false);scorePopup.gameObject.SetActive(false);
        };
        animator.Asking+=(side,value)=>{
            bubble.gameObject.SetActive(true);SetUiText(glyph,value,true);
            var from=new Vector2(side==0?586:895,-78);
            tween.Replace(bubble,(settings.askPop,t=>{
                bubble.anchoredPosition=Vector2.Lerp(from,Project(animator.Center),DuelTween.EaseInOutCubic(Mathf.Min(1,t*1.8f)));
                bubble.localScale=Vector3.one*DuelTween.EaseOutBack(Mathf.Min(1,t*1.6f));
                if(t>=1)bubble.gameObject.SetActive(false);
            }));
        };
        animator.Scored+=(side,combo)=>{
            scorePopup.gameObject.SetActive(true);
            points.text="+1"+(combo>0?"\nAgain!"+(combo>1?"  x"+combo:""):"");
            tween.Replace(scorePopup,(settings.flare,t=>{
                scorePopup.anchoredPosition=Project(animator.Center+Vector3.up*(t*.28f));
                backing.color=new Color(1,1,1,1-t*t);
                points.alpha=1-t*t;
                if(t>=1)scorePopup.gameObject.SetActive(false);
            }));
        };
        store.TurnChanged+=seat=>{
            float sign=seat==state.seat?1:-1;
            tween.Replace(turn,(settings.reflow,t=>turn.transform.localRotation=
                Quaternion.Euler(0,0,sign*24*Mathf.Sin(2*Mathf.PI*t)*(1-t))));
        };
    }
}
