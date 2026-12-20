using UnityEngine;

public sealed partial class TableAnimator
{
    Transform quill,hoverHand;
    Vector3 handHome,writingPoint;
    Material feather,shaft;
    float nextInk;
    bool posing;

    void SetupComputer(){
        var far=duel.farCards[0].parent;
        foreach(Transform item in far){
            if(item.name=="Opponent hand" && (!hoverHand || item.position.x>hoverHand.position.x))hoverHand=item;
        }
        if(hoverHand)handHome=hoverHand.position;
        var book=far.Find("Story book");
        if(book){
            var b=BoundsOf(book);
            writingPoint=new Vector3(b.center.x-b.extents.x*.34f,b.max.y,b.center.z);
            quill=new GameObject("Computer quill").transform;quill.SetParent(transform);
            feather=new Material(ghost);feather.SetColor("_Color",cfg.inkSpark*2);
            shaft=new Material(ghost);shaft.SetColor("_Color",cfg.gold*2);
            void Part(PrimitiveType type,Vector3 scale,Vector3 position,Material material){
                var part=GameObject.CreatePrimitive(type);
                Destroy(part.GetComponent<Collider>());part.transform.SetParent(quill,false);
                part.transform.localPosition=position;part.transform.localScale=scale;
                part.GetComponent<Renderer>().sharedMaterial=material;
            }
            Part(PrimitiveType.Cylinder,new Vector3(.019f,.29f,.019f),Vector3.up*.29f,shaft);
            Part(PrimitiveType.Sphere,new Vector3(.105f,.45f,.035f),Vector3.up*.47f,feather);
            quill.gameObject.SetActive(false);
        }
    }
    public void VoiceBlip()=>Soundscape.Play(AudioManager.Cue.Recording,cfg.blipVolume);
    public void ComputerPose(string plan,float elapsed){
        if(plan=="" && !posing)return;
        posing=plan!="";
        bool writing=plan=="words" || plan=="sentences" || plan=="story";
        if(hoverHand){
            float k=Mathf.SmoothStep(0,1,elapsed/Mathf.Max(.01f,cfg.reflow));
            var lift=new Vector3(-cfg.handHover*(1+Mathf.Sin(elapsed*cfg.pulseSpeed)),cfg.handHover,-.1f);
            hoverHand.position=handHome+(posing?lift*k:Vector3.zero);
        }
        if(!quill)return;
        quill.gameObject.SetActive(writing);
        if(!writing)return;
        float stroke=elapsed*cfg.writingSpeed;
        quill.position=writingPoint+new Vector3(.22f*Mathf.Sin(stroke*.35f),.02f*Mathf.Abs(Mathf.Cos(stroke)),.065f*Mathf.Sin(stroke));
        quill.rotation=Quaternion.Euler(8,0,32+Mathf.Sin(stroke)*7);
        if(Time.unscaledTime>=nextInk){
            Emit(quill.position,cfg.inkSpark,3);nextInk=Time.unscaledTime+cfg.inkInterval;
        }
    }
    void DisposeComputer(){
        if(hoverHand)hoverHand.position=handHome;
        if(feather)Destroy(feather);
        if(shaft)Destroy(shaft);
    }
}
