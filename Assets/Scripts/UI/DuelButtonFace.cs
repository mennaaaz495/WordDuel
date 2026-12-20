using UnityEngine;
using UnityEngine.UI;

// The surface is built in canvas units so it stays sharp on touch screens and high-DPI monitors.
public sealed class DuelButtonFace : RawImage
{
    public enum Style { Button, Primary, Panel, Field }
    const int CornerSegments=8;
    const int Points=4*(CornerSegments+1);
    static readonly Color ButtonTop=new(.13f,.17f,.24f,1), ButtonBottom=new(.085f,.11f,.17f,1);
    static readonly Color WarmTop=new(.27f,.20f,.13f,1), WarmBottom=new(.17f,.13f,.105f,1);
    static readonly Color NightTop=new(.08f,.11f,.16f,.99f), NightBottom=new(.043f,.062f,.095f,.99f);
    static readonly Color Bronze=new(.78f,.59f,.34f,1), Steel=new(.34f,.43f,.56f,1);
    Style style;
    bool lit,pressed,available=true;

    public override Texture mainTexture=>Texture2D.whiteTexture;

    public void Configure(Style value){style=value;SetVerticesDirty();}
    public void SetState(bool highlighted,bool down,bool enabled)
    {
        if(lit==highlighted && pressed==down && available==enabled)return;
        lit=highlighted;pressed=down;available=enabled;
        SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        Rect rect=GetPixelAdjustedRect();
        if(rect.width<2 || rect.height<2)return;
        bool warm=style==Style.Primary || lit;
        bool panel=style==Style.Panel || style==Style.Field;
        Color top=panel?NightTop:warm?WarmTop:ButtonTop;
        Color bottom=panel?NightBottom:warm?WarmBottom:ButtonBottom;
        Color edge=warm?Bronze:Steel;
        if(style==Style.Panel)edge=new Color(.42f,.34f,.24f,.9f);
        if(style==Style.Field)edge*=.75f;
        if(pressed){top*=.72f;bottom*=.84f;top.a=bottom.a=1;}
        if(!available){top=Color.Lerp(top,bottom,.65f);edge*=.48f;top.a=bottom.a=.76f;edge.a=.7f;}
        top*=color;bottom*=color;edge*=color;
        float radius=Mathf.Min(panel?23:15,Mathf.Min(rect.width,rect.height)*.29f);
        float border=warm?2.2f:1.5f;
        float feather=Mathf.Min(2,radius*.26f);
        mesh.AddVert(rect.center,Color.Lerp(bottom,top,.5f),Vector2.zero);
        for(int ring=0;ring<3;ring++){
            float inset=ring==0?border:0;
            float extra=ring==2?feather:0;
            Rect inner=Rect.MinMaxRect(rect.xMin+inset-extra,rect.yMin+inset-extra,rect.xMax-inset+extra,rect.yMax-inset+extra);
            float round=Mathf.Max(1,radius-inset+extra);
            for(int corner=0;corner<4;corner++){
                bool right=corner<2, upper=corner==0 || corner==3;
                Vector2 pivot=new(right?inner.xMax-round:inner.xMin+round,upper?inner.yMax-round:inner.yMin+round);
                for(int i=0;i<=CornerSegments;i++){
                    float angle=(90-corner*90-i*90f/CornerSegments)*Mathf.Deg2Rad;
                    Vector2 point=pivot+new Vector2(Mathf.Cos(angle),Mathf.Sin(angle))*round;
                    Color shade=ring==0?Color.Lerp(bottom,top,Mathf.InverseLerp(rect.yMin,rect.yMax,point.y)):edge;
                    if(ring==2)shade.a=0;
                    mesh.AddVert(point,shade,Vector2.zero);
                }
            }
        }
        for(int i=0;i<Points;i++){
            int a=1+i,b=1+(i+1)%Points;
            mesh.AddTriangle(0,a,b);
            for(int ring=0;ring<2;ring++){
                mesh.AddTriangle(a,a+Points,b+Points);mesh.AddTriangle(a,b+Points,b);
                a+=Points;b+=Points;
            }
        }
    }
}

