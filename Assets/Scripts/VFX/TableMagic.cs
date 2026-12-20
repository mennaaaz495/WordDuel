using UnityEngine;
using System.Collections.Generic;

public sealed partial class TableAnimator
{
    Material soft,ghost,pageMaterial,starMaterial;
    Material[] deckMaterials;
    MaterialPropertyBlock block;
    ParticleSystem sparks,stars;
    readonly Light[] beams=new Light[4];
    readonly float[] flashed={-100,-100,-100,-100};
    readonly List<(Light light,float strength)> candles=new List<(Light,float)>();
    Transform page;
    Quaternion pageRest;
    int hovered=-1;
    string highlightedLetter;
    void SetupMagic(){
        block=new MaterialPropertyBlock();
        ghost=new Material(Resources.Load<Shader>("DuelMagic"));
        soft=new Material(ghost);soft.SetFloat("_Soft",1);
        deckMaterials=deck[0].GetComponent<MeshRenderer>().sharedMaterials;
        trail=moving.gameObject.AddComponent<TrailRenderer>();
        trail.sharedMaterial=soft;trail.time=cfg.sparkLife*.55f;
        trail.startWidth=.13f;trail.endWidth=0;trail.emitting=false;
        sparks=Particles("Letter sparks",Center,cfg.sparkLife,0,.085f,0);
        starMaterial=new Material(soft);
        starMaterial.SetFloat("_Star",1);
        stars=Particles("Golden stars",Center,.63f,0,.11f,0);
        stars.GetComponent<ParticleSystemRenderer>().sharedMaterial=starMaterial;
        Particles("Library dust",Center,cfg.dustLife,12,.025f,2.2f);
        foreach(var t in FindObjectsByType<Transform>(FindObjectsSortMode.None)){
            if(t.name=="Ink bottle"){
                var bounds=BoundsOf(t);
                Particles("Potion steam",new Vector3(bounds.center.x,bounds.max.y,bounds.center.z),
                    cfg.steamLife,9,.12f,.025f);
            }
        }
        var book=duel.nearCards[0].parent.Find("Story book");
        if(book)CreatePage(book);
        foreach(var light in FindObjectsByType<Light>(FindObjectsSortMode.None))
            if(light.name.Contains("Candle") || light.name.Contains("Lantern"))candles.Add((light,light.intensity));
        for(int i=0;i<4;i++){
            var go=new GameObject("Zone flare");
            go.transform.SetParent(transform);go.transform.position=zones[i].position+Vector3.up*.35f;
            var lamp=beams[i]=go.AddComponent<Light>();
            lamp.range=1.35f;lamp.intensity=0;lamp.enabled=false;
        }
        AddLibraryPolish(book);
    }
    static Bounds BoundsOf(Transform root){
        var bounds=new Bounds(root.position,Vector3.zero);
        foreach(var r in root.GetComponentsInChildren<Renderer>())bounds.Encapsulate(r.bounds);
        return bounds;
    }
    void CreatePage(Transform book){
        var b=BoundsOf(book);
        page=new GameObject("Fluttering leaf").transform;page.SetParent(transform);
        page.position=new Vector3(b.center.x,b.max.y-.025f,b.center.z);
        pageRest=Quaternion.Euler(0,book.eulerAngles.y,0);
        var leaf=GameObject.CreatePrimitive(PrimitiveType.Cube);
        Destroy(leaf.GetComponent<Collider>());leaf.transform.SetParent(page,false);
        leaf.transform.localScale=new Vector3(b.size.x*.36f,.003f,b.size.z*.69f);
        leaf.transform.localPosition=Vector3.right*(leaf.transform.localScale.x*.5f);
        pageMaterial=new Material(ghost);pageMaterial.SetColor("_Color",cfg.parchment);
        leaf.GetComponent<Renderer>().sharedMaterial=pageMaterial;page.gameObject.SetActive(false);
    }
    ParticleSystem Particles(string label,Vector3 origin,float life,float rate,float size,float spread){
        var go=new GameObject(label);go.transform.SetParent(transform);go.transform.position=origin;
        var ps=go.AddComponent<ParticleSystem>();ps.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
        var main=ps.main;main.startLifetime=life;main.startSpeed=0;main.startSize=size;
        main.simulationSpace=ParticleSystemSimulationSpace.World;
        main.startColor=spread>1?cfg.gold:cfg.banishColor;
        var shape=ps.shape;shape.enabled=spread>0;shape.shapeType=ParticleSystemShapeType.Sphere;shape.radius=spread;
        var emission=ps.emission;emission.enabled=rate>0;emission.rateOverTime=rate;
        if(rate>0)ambientParticles.Add((ps,rate));
        if(rate>0){
            var velocity=ps.velocityOverLifetime;velocity.enabled=true;
            velocity.space=ParticleSystemSimulationSpace.World;
            velocity.y=spread>1?.045f:.15f;velocity.x=.026f;
            var color=ps.colorOverLifetime;color.enabled=true;
            var gradient=new Gradient();
            gradient.SetKeys(new[]{new GradientColorKey(Color.white,0),new GradientColorKey(Color.white,1)},
                new[]{new GradientAlphaKey(0,0),new GradientAlphaKey(spread>1?.75f:.28f,.35f),new GradientAlphaKey(0,1)});
            color.color=gradient;
        }
        go.GetComponent<ParticleSystemRenderer>().sharedMaterial=soft;
        ps.Play();return ps;
    }
    void Emit(Vector3 position,Color color,int count){
        if(Gentle)count=Mathf.Min(count,8);
        count=Mathf.RoundToInt(count*Visuals.Density);
        for(int i=0;i<count;i++){
            var v=Random.insideUnitSphere;
            sparks.Emit(new ParticleSystem.EmitParams{position=position,velocity=v*.66f+Vector3.up*.32f,
                startSize=Random.Range(.025f,.095f),startColor=color},1);
        }
    }
    public void BookSpark(Vector3 point)=>StarBurst(point+Vector3.up*.04f);
    void StarBurst(Vector3 point){
        int count=Mathf.RoundToInt((Gentle?5:20)*Visuals.Density);
        for(int i=0;i<count;i++){
            stars.Emit(new ParticleSystem.EmitParams{
                position=point,velocity=Random.insideUnitSphere*.6f+Vector3.up*.5f,
                startColor=cfg.gold,startSize=Random.Range(.065f,.14f),rotation=Random.Range(0,360)
            },1);
        }
    }
    void Burst(Vector3 position,Color color)=>Emit(position,color,30);
    void Flare(int index,Color color){
        beams[index].color=color;flashed[index]=Time.unscaledTime;
        if(!Gentle)Burst(bases[index],color);
    }
    void Tint(Transform t,Color color){
        block.Clear();block.SetColor("_Tint",color);block.SetColor("_Glow",color*2);
        t.GetComponent<MeshRenderer>().SetPropertyBlock(block);
    }
    void Ghost(Transform t,Color tint,float burn,float alpha){
        var r=t==moving?movingRenderer:t.GetComponent<MeshRenderer>();
        if(r.sharedMaterial!=ghost){
            var mats=r.sharedMaterials;var paper=mats[0];
            var tex=paper.HasProperty("_BaseMap")?paper.GetTexture("_BaseMap"):paper.mainTexture;
            ghost.SetTexture("_BaseMap",tex?tex:Texture2D.whiteTexture);
            for(int i=0;i<mats.Length;i++)mats[i]=ghost;
            r.sharedMaterials=mats;
        }
        block.Clear();tint.a=alpha;block.SetColor("_Color",tint);block.SetFloat("_Burn",burn);
        r.SetPropertyBlock(block);
    }
    void RestoreDeck(){
        var r=deck[0].GetComponent<MeshRenderer>();r.sharedMaterials=deckMaterials;r.SetPropertyBlock(null);
    }
    void ResetMagic(){
        RestoreDeck();trail.Clear();trail.emitting=false;sparks.Clear();stars.Clear();hovered=-1;highlightedLetter=null;
        for(int i=0;i<4;i++)flashed[i]=-100;
    }
    void DisposeMagic(){
        foreach(var c in candles)if(c.light)c.light.intensity=c.strength;
        Destroy(soft);Destroy(ghost);Destroy(starMaterial);if(pageMaterial)Destroy(pageMaterial);
        DisposeLibraryPolish();
    }
    void LateUpdate(){
        if(!cam || store==null)return;
        float now=Time.unscaledTime;
        UpdateLibraryPolish(now);
        if(Input.GetMouseButtonDown(0) || Input.touchCount>0)opening=-1;
        float k=opening<0?0:1-DuelTween.EaseInOutCubic(Mathf.Clamp01((now-opening)/Mathf.Max(.01f,cfg.dolly)));
        var offset=Vector3.up*(Mathf.Sin(now)*cfg.cameraBreath)+new Vector3(0,.55f,-.64f)*k;
        if(duel.AllowCameraShake && now-impact<cfg.shake)
            offset+=Random.insideUnitSphere*cfg.shakeStrength*(1-(now-impact)/cfg.shake);
        if(!duel.BookCameraActive)cam.transform.position=seat+(Gentle?Vector3.zero:offset);
        if(!celebration)foreach(var c in candles)if(c.light)c.light.intensity=c.strength*(Gentle?1:1+cfg.candleNoise*(Mathf.PerlinNoise(now*7,c.light.transform.position.x)*2-1));
        if(page){
            float t=now%Mathf.Max(1,cfg.flutterInterval)/Mathf.Max(.01f,cfg.flutterTime);
            page.gameObject.SetActive(t<1 && !Gentle);
            if(t<1)page.rotation=pageRest*Quaternion.Euler(0,0,Mathf.Sin(t*Mathf.PI)*32);
        }
        for(int i=0;i<4;i++){
            float power=1-Mathf.Clamp01((now-flashed[i])/Mathf.Max(.01f,cfg.flare));
            UpdatePillar(i,power);
            beams[i].enabled=power>0 && !Gentle;beams[i].intensity=power*4;
            if(power>0 && !Gentle){
                var point=zones[i].position+Vector3.up*(Random.value*power+.1f);
                Emit(point,beams[i].color,2);
            }
        }
        var s=store.Current;
        if(animating || s==null || s.phase=="Waiting")return;
        var ray=cam.ScreenPointToRay(Input.mousePosition);
        int hit=-1;float nearest=float.MaxValue;
        for(int i=0;i<s.hand.Length;i++){
            var r=hands[0][i].GetComponent<MeshRenderer>();
            if(r.bounds.IntersectRay(ray,out float dist) && dist<nearest){hit=i;nearest=dist;}
        }
        string selected=duel.SelectedTableLetter;
        if(hovered!=hit || highlightedLetter!=selected){
            hovered=hit;
            highlightedLetter=selected;
            for(int i=0;i<s.hand.Length;i++){
                if(i==hit || s.hand[i]==selected)Tint(hands[0][i],cfg.gold*(Gentle?1.15f:1.65f));
                else hands[0][i].GetComponent<MeshRenderer>().SetPropertyBlock(null);
            }
        }
        for(int side=0;side<2;side++){
            int count=Size(s,side);
            for(int i=0;i<count;i++){
                Pose(side,i,count,out var pos,out _);
                if(side==0 && i==hovered)pos.y+=cfg.hoverLift;
                if(side==1 && !Gentle)pos+=new Vector3(Mathf.PerlinNoise(i+.25f,now*.55f)-.5f,Mathf.Sin(now*1.5f+i),0)*cfg.handDrift;
                var t=hands[side][i];t.position=Vector3.Lerp(t.position,pos,1-Mathf.Exp(-Time.unscaledDeltaTime*16));
            }
        }
    }
}

