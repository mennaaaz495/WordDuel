using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(CanvasRenderer))]
public sealed class PhonicsGraphic : MaskableGraphic
{
    public enum Style {Disc,Ring,Mouth,Star}
    public Style style;
    float fraction=1;
    public float Fraction { set { if(!Mathf.Approximately(fraction,value)){fraction=value;SetVerticesDirty();} } }
    protected override void OnPopulateMesh(VertexHelper mesh){
        mesh.Clear();
        var rect=rectTransform.rect;
        if(style==Style.Star){
            mesh.AddVert(rect.center,color,Vector2.zero);
            for(int i=0;i<10;i++){
                float angle=Mathf.PI*.5f-i*Mathf.PI*.2f;
                float radius=i%2==0?.49f:.225f;
                Vector2 point=rect.center+Vector2.Scale(new Vector2(Mathf.Cos(angle),Mathf.Sin(angle)),rect.size)*radius;
                mesh.AddVert(point,color,Vector2.zero);
                mesh.AddTriangle(0,i+1,(i+1)%10+1);
            }
            return;
        }
        const int segments=64;
        float inner=style==Style.Disc?0:style==Style.Mouth?.67f:.92f;
        for(int i=0;i<=segments;i++){
            float a=Mathf.PI*.5f-2*Mathf.PI*fraction*i/segments;
            var offset=Vector2.Scale(new Vector2(Mathf.Cos(a),Mathf.Sin(a)),rect.size*.5f);
            mesh.AddVert(rect.center+offset,color,Vector2.zero);
            mesh.AddVert(rect.center+inner*offset,color,Vector2.zero);
            if(i==0)continue;
            int j=i*2;
            mesh.AddTriangle(j-2,j,j-1);mesh.AddTriangle(j,j+1,j-1);
        }
    }
}
