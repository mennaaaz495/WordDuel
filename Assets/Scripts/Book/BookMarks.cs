using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public sealed class BookOwlBlink : MonoBehaviour {
    void Update(){
        float phase=Time.unscaledTime%3.6f;
        float height=phase<.18f?1-.92f*Mathf.Sin(phase*Mathf.PI/.18f):1;
        for(int i=1;i<=4;i++)transform.GetChild(i).localScale=new Vector3(1,height,1);
    }
}
// The TMP link identifies the original issue even after line wrapping.
public sealed class BookMarks : MonoBehaviour, IPointerClickHandler, IPointerMoveHandler, IPointerExitHandler {
    public TextMeshProUGUI label;
    public LanguageIssue[] issues;
    public Action<int> selected;
    int hover=-1;
    void Start(){
        label.ForceMeshUpdate();
        var lines=new GameObject("Proofreading marks",typeof(RectTransform),typeof(BookUnderlines));
        var rect=(RectTransform)lines.transform;rect.SetParent(transform,false);rect.anchorMin=Vector2.zero;rect.anchorMax=Vector2.one;rect.offsetMin=rect.offsetMax=Vector2.zero;
        var ink=lines.GetComponent<BookUnderlines>();ink.label=label;ink.issues=issues;ink.raycastTarget=false;
    }
    void Pick(PointerEventData e,bool force){
        int link=TMP_TextUtilities.FindIntersectingLink(label,e.position,e.enterEventCamera);
        if(link>=0 && int.TryParse(label.textInfo.linkInfo[link].GetLinkID(),out var id) && (force || hover!=id)){hover=id;selected?.Invoke(id);}
    }
    public void OnPointerExit(PointerEventData e){hover=-1;}
    public void OnPointerMove(PointerEventData e)=>Pick(e,false);
    public void OnPointerClick(PointerEventData e)=>Pick(e,true);
}
[RequireComponent(typeof(CanvasRenderer))]
public sealed class BookUnderlines : MaskableGraphic {
    public TMP_Text label;public LanguageIssue[] issues;
    protected override void OnPopulateMesh(VertexHelper vh){
        vh.Clear();if(!label)return;
        var info=label.textInfo;
        for(int i=0;i<info.linkCount;i++){
            var link=info.linkInfo[i];if(!int.TryParse(link.GetLinkID(),out var id))continue;
            var type=issues[id].type;
            for(int j=0;j<link.linkTextLength;j++){
                var c=info.characterInfo[link.linkTextfirstCharacterIndex+j];if(!c.isVisible)continue;
                float y=c.baseLine-2,x=c.bottomLeft.x,limit=c.topRight.x;
                float step=type=="agreement"?3:type=="tense"?7:4;
                for(int n=0;x<limit;n++,x+=step){
                    float to=Mathf.Min(x+step,limit);if(type!="spelling")to=Mathf.Max(x,to-1.5f);
                    float rise=type=="spelling"?(n%2==0?1.5f:-1.5f):0;int a=vh.currentVertCount;
                    vh.AddVert(new Vector3(x,y-rise),c.color,Vector2.zero);vh.AddVert(new Vector3(to,y+rise),c.color,Vector2.zero);
                    vh.AddVert(new Vector3(to,y+rise+1.4f),c.color,Vector2.zero);vh.AddVert(new Vector3(x,y-rise+1.4f),c.color,Vector2.zero);
                    vh.AddTriangle(a,a+1,a+2);vh.AddTriangle(a,a+2,a+3);
                }
            }
        }
    }
}
[RequireComponent(typeof(CanvasRenderer))]
public sealed class BookRibbon : MaskableGraphic {
    protected override void OnPopulateMesh(VertexHelper mesh){
        mesh.Clear();var r=rectTransform.rect;
        Vector2[] border={new Vector2(r.xMin,r.yMax),new Vector2(r.xMax,r.yMax),new Vector2(r.xMax,r.yMin),
            new Vector2(r.center.x,r.yMin+7),new Vector2(r.xMin,r.yMin)};
        foreach(var p in border)mesh.AddVert(p,color,Vector2.zero);
        mesh.AddTriangle(0,1,3);mesh.AddTriangle(1,2,3);mesh.AddTriangle(0,3,4);
    }
}
