using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using static ScreenManager;

public sealed partial class OnlineDuel
{
    RectTransform spread,bookContent,farSpread;
    Bounds nearBounds;
    Camera bookCamera;
    Vector3 deskEye;
    Quaternion deskLook;
    bool readingBook,travelling;
    Coroutine glide,turnLeaf;
    TextMeshProUGUI farText;
    Material inkRevealMaterial;
    public bool BookCameraActive=>readingBook || travelling || HasVictoryCamera;

    RectTransform PageCanvas(Transform volume,float width,float height,string name,out Bounds bounds){
        var renderers=volume.GetComponentsInChildren<MeshRenderer>();
        bounds=renderers[0].bounds;
        foreach(var r in renderers)bounds.Encapsulate(r.bounds);
        var root=Box(transform,name,0,0,width,height);
        var canvas=root.gameObject.AddComponent<Canvas>();
        canvas.renderMode=RenderMode.WorldSpace;canvas.worldCamera=bookCamera;
        root.gameObject.AddComponent<GraphicRaycaster>();
        root.position=new Vector3(bounds.center.x,bounds.max.y+.012f,bounds.center.z);
        root.rotation=Quaternion.Euler(90,volume.eulerAngles.y,0);
        if(Vector3.Dot(root.right,Vector3.right)<0)root.rotation*=Quaternion.Euler(0,0,180);
        var mesh=volume.GetComponent<MeshFilter>().sharedMesh.bounds;
        float scale=Mathf.Min(mesh.size.x*Mathf.Abs(volume.lossyScale.x)/width,
            mesh.size.z*Mathf.Abs(volume.lossyScale.z)/height)*.90f;
        root.localScale=Vector3.one*scale;
        return root;
    }
    void SetupBooks(){
        bookCamera=table.View;
        spread=PageCanvas(nearCards[0].parent.Find("Story book"),1280,740,"Writing pages",out nearBounds);
        farSpread=PageCanvas(farCards[0].parent.Find("Story book"),520,300,"Opponent pages",out _);
        Art(farSpread,null,settings.parchment);
        farText=Label(farSpread,"",15,10,490,280,34,settings.ink);
        spread.gameObject.SetActive(false);farSpread.gameObject.SetActive(false);
        var inkShader=Resources.Load<Shader>("DuelInkReveal");
        if(inkShader)inkRevealMaterial=new Material(inkShader);
        store.Changed+=(old,s)=>{
            farSpread.gameObject.SetActive(s!=null && (s.phase=="Play" || s.phase=="Final"));
            if(s!=null)SetUiText(farText,"Opponent’s book\n"+string.Join("  ",s.otherWords??Array.Empty<string>())+
                "\n"+string.Join("\n",s.otherSentences??Array.Empty<string>())+"\n"+s.otherStory,true);
        };
    }
    readonly Vector3[] bookCorners=new Vector3[4];
    Button bookMarker;
    void BookMarker(){
        if(!state.ownBook || !spread || !bookCamera)return;
        bool ready=OwnHint(state,false)!=null || OwnHint(state,true)!=null;
        string text=state.phase=="Play"?(ready?(Arabic?"كلمة جاهزة · اضغطي للتلميح":"Word ready · tap for a hint"):(Arabic?"كتابي · عرض الحروف":"My book · view letters")):
            (Arabic?"اضغطي لفتح الكتاب":"Tap to open your book");
        bookMarker=Btn(panel,text,0,0,355,68,OpenBook,primary:ready || state.phase=="Final");
        bookMarker.name="Book shortcut";
        PositionBookMarker();
    }
    void PositionBookMarker(){
        if(!bookMarker || !bookCamera)return;
        var screen=bookCamera.WorldToScreenPoint(nearBounds.center);
        bookMarker.interactable=!busy && !rulesOverlay && !travelling;
        if(RectTransformUtility.ScreenPointToLocalPointInRectangle(panel,screen,null,out var p)){
            var rect=(RectTransform)bookMarker.transform;
            var center=p+new Vector2(panel.rect.width*.5f,-panel.rect.height*.5f);
            rect.anchoredPosition=center+new Vector2(-177,34);
            var corners=bookCorners;rect.GetWorldCorners(corners);
            var offset=new Vector3(Mathf.Max(0,10-corners[0].x)-Mathf.Max(0,corners[2].x-Screen.width+10),
                Mathf.Max(0,10-corners[0].y)-Mathf.Max(0,corners[2].y-Screen.height+10),0);
            rect.position+=offset;
        }
    }
    void PreviewBook(){
        bool won=OwnHint(state,false)!=null,lost=OwnHint(state,true)!=null;
        var prompt=won || lost?OwnClue(state,!won):(Arabic?"اجمعي حروف أكتر":Tr("Collect more letters"));
        Toast((Arabic?"بعد جولة الحروف · ":Tr("After the letter round")+" · ")+(won?(Arabic?"كوّني كلمة فوز":Tr("build a winning word")):lost?(Arabic?"كوّني كلمة خسارة وسجّليها":Tr("build and record a lost word")):string.Join(" ",state.won))+"\n"+prompt);
    }
    void OpenBook(){
        if(state!=null && state.ownBook && state.phase=="Play" && string.IsNullOrEmpty(state.kind)){PreviewBook();return;}
        if(state==null || !string.IsNullOrEmpty(state.kind) || (state.guided && ((!Mine && !Preparing) || state.phase!="Final")))return;
        if(state.ownBook){
            OpenChapter("words",state.practice.Length==0 && OwnHint(state,true)!=null && OwnHint(state,false)==null);
            return;
        }
        if(Learning || state.guided){chapter=BookStep(state);practicePool=false;chipOffset=0;}
        board=true;Show(Page.Table);
    }
    void BackFromBook(){board=false;Show(Page.Table);}
    void SetBookView(bool open){
        if(!spread || readingBook==open)return;
        if(glide!=null)StopCoroutine(glide);
        if(open && !travelling){deskEye=bookCamera.transform.position;deskLook=bookCamera.transform.rotation;}
        readingBook=open;travelling=true;spread.gameObject.SetActive(open);
        glide=StartCoroutine(BookFlight(open));
        if(open)PageFlip();
    }
    IEnumerator BookFlight(bool open){
        var from=bookCamera.transform.position;var rotation=bookCamera.transform.rotation;
        var look=open?spread.rotation:deskLook;
        float halfHeight=spread.sizeDelta.y*spread.lossyScale.y*.5f;
        float halfWidth=spread.sizeDelta.x*spread.lossyScale.x*.5f;
        float distance=Mathf.Max(halfHeight*1.37f,halfWidth*1.20f/bookCamera.aspect)/Mathf.Tan(bookCamera.fieldOfView*Mathf.Deg2Rad*.5f);
        var target=open?spread.position+spread.up*(halfHeight*.06f)-spread.forward*distance:deskEye;
        if(Visuals.ReduceMotion){
            bookCamera.transform.SetPositionAndRotation(target,look);
            travelling=false;
            yield break;
        }
        float start=Time.unscaledTime;
        do{
            float k=DuelTween.EaseInOutCubic(Mathf.Clamp01((Time.unscaledTime-start)/settings.bookGlide));
            bookCamera.transform.SetPositionAndRotation(Vector3.Lerp(from,target,k),Quaternion.Slerp(rotation,look,k));
            yield return null;
        }while(Time.unscaledTime-start<settings.bookGlide);
        bookCamera.transform.SetPositionAndRotation(target,look);travelling=false;glide=null;
    }
    RectTransform leaf;
    void PageFlip(){
        if(turnLeaf!=null)StopCoroutine(turnLeaf);
        if(leaf)Destroy(leaf.gameObject);
        Audio.Play(AudioManager.Cue.Page,settings.cardVolume);
        if(Visuals.ReduceMotion)return;
        turnLeaf=StartCoroutine(TurnPage());
    }
    IEnumerator TurnPage(){
        leaf=Box(spread,"Turning page",640,0,628,738);
        leaf.pivot=new Vector2(0,.5f);leaf.anchoredPosition=new Vector2(640,-369);
        Art(leaf,null,settings.parchment);float start=Time.unscaledTime;
        do{
            float k=DuelTween.EaseInOutCubic(Mathf.Clamp01((Time.unscaledTime-start)/settings.pageTurn));
            leaf.localRotation=Quaternion.Euler(0,180*k,0);leaf.SetAsLastSibling();yield return null;
        }while(Time.unscaledTime-start<settings.pageTurn);
        Destroy(leaf.gameObject);turnLeaf=null;
    }
    void TickBook(){
        if(!spread || state==null || screens.Current!=Page.Table || rulesOverlay)return;
        if(readingBook){
            if(!keyboardSubmit && Input.GetKeyDown(KeyCode.Escape)){BackFromBook();return;}
            if(!Learning || state.ownBook)BookKeys();return;
        }
        if(state.phase!="Play" && state.phase!="Final")return;
        if(!Input.GetMouseButtonDown(0) || !string.IsNullOrEmpty(state.kind))return;
        var es=EventSystem.current;
        if(es && (es.IsPointerOverGameObject() || (Input.touchCount>0 && es.IsPointerOverGameObject(Input.GetTouch(0).fingerId))))return;
        if(nearBounds.IntersectRay(bookCamera.ScreenPointToRay(Input.mousePosition)))OpenBook();
    }
}
