using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

public sealed class ScreenManager
{
    public enum Page { MainMenu,Lobby,Table,Settings,Tutorial,Result,Profile,Languages }
    public Page Current {get;private set;}
    public readonly RectTransform root;
    readonly RectTransform canvas;
    readonly DuelSettings settings;
    readonly DuelTween tween;
    readonly AudioManager audio;
    readonly DuelVisuals visuals;
    CanvasGroup active;
    bool wasFull;
    public bool RightToLeft { get; set; }
    public bool TouchLayout { get; private set; }=Application.isMobilePlatform;
    public float InterfaceScale { get; set; }=1;
    public ScreenManager(Transform parent,DuelSettings settings,DuelTween tween,AudioManager audio,DuelVisuals visuals){
        this.settings=settings;this.tween=tween;this.audio=audio;this.visuals=visuals;
        canvas=Box(parent,"Duel canvas",0,0,1920,1080);
        var c=canvas.gameObject.AddComponent<Canvas>();
        c.renderMode=RenderMode.ScreenSpaceOverlay;c.sortingOrder=100;
        var scaler=canvas.gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution=new Vector2(1920,1080);scaler.matchWidthOrHeight=.5f;
        canvas.gameObject.AddComponent<GraphicRaycaster>();
        if(!EventSystem.current && !Object.FindAnyObjectByType<EventSystem>()){
#if ENABLE_INPUT_SYSTEM
            var events=new GameObject("Duel input",typeof(EventSystem),typeof(UnityEngine.InputSystem.UI.InputSystemUIInputModule));
#else
            var events=new GameObject("Duel input",typeof(EventSystem),typeof(StandaloneInputModule));
#endif
            events.GetComponent<EventSystem>().sendNavigationEvents=false;
            events.transform.SetParent(parent,false);
        }
        root=Box(canvas,"Safe area",0,0,1672,941);
        root.anchorMin=root.anchorMax=Vector2.one*.5f;
        Fit();
    }
    public void Fit(){
        Rect safe=Screen.safeArea;
        float unit=canvas.GetComponent<Canvas>().scaleFactor;
        if(unit<=0 || safe.width<=0)return;
        root.anchoredPosition=(safe.center-new Vector2(Screen.width,Screen.height)*.5f)/unit;
        root.localScale=Vector3.one*(Mathf.Min(safe.width/1672,safe.height/941)*Mathf.Min(1,InterfaceScale)/unit);
    }
    public static RectTransform Box(Transform parent,string name,float x,float y,float w,float h){
        var r=(RectTransform)new GameObject(name,typeof(RectTransform)).transform;
        r.SetParent(parent,false);
        r.anchorMin=r.anchorMax=Vector2.up;
        r.sizeDelta=new Vector2(w,h);r.anchoredPosition=new Vector2(x+w/2,-y-h/2);
        return r;
    }
    public RectTransform Show(Page page,bool full=false){
        bool replacing=active && (Current!=page || wasFull!=full);
        bool animate=(!active || replacing) && !visuals.ReduceMotion;
        if(replacing){
            audio.Play(AudioManager.Cue.PanelOut,.50f);
            audio.Play(AudioManager.Cue.PanelIn,.75f);
        }
        wasFull=full;
        visuals.SetFullPanel(full);
        if(active){active.gameObject.SetActive(false);Object.Destroy(active.gameObject);}
        Current=page;
        bool wideMenu=TouchLayout && page==Page.MainMenu;
        var panel=full?Box(root,"Phonics",0,0,1672,941):
            page==Page.Languages?Box(root,"Languages",376,121,920,700):
            wideMenu?Box(root,page.ToString(),276,75,1120,790):
            TouchLayout && page==Page.Table?Box(root,page.ToString(),RightToLeft?958:24,96,690,806):
            Box(root,page.ToString(),RightToLeft?1102:30,108,540,700);
        active=panel.gameObject.AddComponent<CanvasGroup>();
        var group=active;
        Vector2 end=panel.anchoredPosition;
        tween.Replace(this,(animate?settings.transition:0,t=>{
            if(!group)return;
            float k=animate?DuelTween.EaseInOutCubic(t):1;
            group.alpha=k;panel.anchoredPosition=end+(RightToLeft?Vector2.right:Vector2.left)*(settings.slide*(1-k));
        }));
        return panel;
    }
}

public sealed class DuelPress : MonoBehaviour,IPointerEnterHandler,IPointerExitHandler,IPointerDownHandler,IPointerUpHandler
{
    internal DuelButtonFace face;
    internal Button button;
    public bool chosen;
    public AudioManager Audio;
    bool hover,down;
    public void Paint(){if(face)face.SetState(hover || chosen,down,button && button.IsInteractable());}
    void LateUpdate()=>Paint();
    public void OnPointerEnter(PointerEventData e){hover=true;Paint();if(Audio && button && button.IsInteractable())Audio.Play(AudioManager.Cue.Hover);}
    public void OnPointerExit(PointerEventData e){hover=down=false;Paint();}
    public void OnPointerDown(PointerEventData e){if(e.button!=PointerEventData.InputButton.Left)return;down=true;Paint();}
    public void OnPointerUp(PointerEventData e){down=false;Paint();}
}
