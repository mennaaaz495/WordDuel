using System.Collections.Generic;
using UnityEngine;

public sealed partial class TableAnimator
{
    Transform celebration;
    Transform orbitRunes,crown;
    Light victoryLamp;
    float victoryCandleFlareUntil;
    Material victoryGold,rayMaterial;
    Transform lightRays;
    Mesh rayMesh;
    ParticleSystem victoryBurst,victoryFireworks;
    readonly List<(Light light,float intensity)> victoryLights=new List<(Light,float)>();
    public void BeginCelebration(Vector3 focus){
        EndCelebration();
        celebration=new GameObject("Victory effects").transform;
        celebration.SetParent(transform);celebration.position=focus;
        victoryGold=new Material(ghost);
        victoryGold.SetColor("_Color",cfg.gold);
        victoryGold.SetColor("_Glow",cfg.gold*2);
        orbitRunes=new GameObject("Orbiting runes").transform;orbitRunes.SetParent(celebration,false);
        for(int i=0;i<8;i++){
            float phi=i*Mathf.PI*.25f;
            var rune=GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(rune.GetComponent<Collider>());
            rune.name="Golden rune";
            rune.transform.SetParent(orbitRunes,false);
            rune.transform.localPosition=new Vector3(Mathf.Cos(phi),.18f+Mathf.Sin(phi*2)*.13f,Mathf.Sin(phi))*cfg.victoryOrbitRadius;
            rune.transform.localRotation=Quaternion.Euler(0,i*45,45);
            rune.transform.localScale=new Vector3(.07f,.12f,.035f);
            rune.GetComponent<Renderer>().sharedMaterial=victoryGold;
        }
        crown=new GameObject("Victory crown").transform;crown.SetParent(celebration,false);
        for(int i=0;i<9;i++){
            var jewel=GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(jewel.GetComponent<Collider>());
            jewel.transform.SetParent(crown,false);
            float angle=i*Mathf.PI*2/9;
            jewel.transform.localPosition=new Vector3(Mathf.Sin(angle)*.23f,i%2==0?.06f:0,Mathf.Cos(angle)*.23f);
            jewel.transform.localRotation=Quaternion.Euler(0,i*40,0);
            jewel.transform.localScale=new Vector3(.16f,i%2==0?.23f:.11f,.055f);
            jewel.GetComponent<Renderer>().sharedMaterial=victoryGold;
        }
        crown.localScale=Vector3.zero;
        victoryLamp=new GameObject("Golden light rays").AddComponent<Light>();
        victoryLamp.transform.SetParent(celebration,false);victoryLamp.transform.localPosition=Vector3.up*1.9f;
        victoryLamp.transform.localRotation=Quaternion.Euler(73,0,0);
        victoryLamp.type=LightType.Spot;victoryLamp.spotAngle=48;victoryLamp.range=4;victoryLamp.color=cfg.gold;
        victoryLamp.intensity=0;
        lightRays=new GameObject("Visible golden rays").transform;lightRays.SetParent(celebration,false);
        rayMaterial=new Material(ghost);
        rayMaterial.SetColor("_Color",new Color(cfg.gold.r,cfg.gold.g,cfg.gold.b,0));
        rayMesh=new Mesh{name="Victory rays"};
        rayMesh.vertices=new[]{new Vector3(-.06f,.1f,0),new Vector3(.06f,.1f,0),new Vector3(.34f,2.2f,0),new Vector3(-.34f,2.2f,0)};
        rayMesh.uv=new[]{Vector2.zero,Vector2.right,Vector2.one,Vector2.up};
        rayMesh.triangles=new[]{0,1,2,0,2,3};
        for(int i=0;i<5;i++){
            var beam=new GameObject("Ray "+(i+1),typeof(MeshFilter),typeof(MeshRenderer));
            beam.transform.SetParent(lightRays,false);
            beam.transform.localRotation=Quaternion.Euler(0,i*36,0);
            beam.GetComponent<MeshFilter>().sharedMesh=rayMesh;
            beam.GetComponent<MeshRenderer>().sharedMaterial=rayMaterial;
        }
        victoryBurst=VictoryParticles("Gold confetti",cfg.victoryConfettiCount,2.5f,-.3f);
        victoryFireworks=VictoryParticles("Golden fireworks",cfg.victoryBurstCount,3.2f,.18f);
        foreach(var light in FindObjectsByType<Light>(FindObjectsSortMode.None)){
            if(light==victoryLamp || light.type==LightType.Directional)continue;
            victoryLights.Add((light,light.intensity));
        }
    }
    ParticleSystem VictoryParticles(string label,int count,float speed,float gravity){
        var system=new GameObject(label).AddComponent<ParticleSystem>();
        system.transform.SetParent(celebration,false);
        system.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
        var main=system.main;
        main.loop=false;main.playOnAwake=false;main.useUnscaledTime=true;
        main.startLifetime=new ParticleSystem.MinMaxCurve(.8f,2.4f);
        main.startSize=new ParticleSystem.MinMaxCurve(.028f,.092f);
        main.startSpeed=speed;
        main.startColor=new ParticleSystem.MinMaxGradient(cfg.gold,cfg.parchment);
        main.gravityModifier=gravity;main.simulationSpace=ParticleSystemSimulationSpace.World;
        var shape=system.shape;shape.shapeType=ParticleSystemShapeType.Sphere;shape.radius=.18f;
        var emission=system.emission;emission.rateOverTime=0;
        int scaled=Mathf.Clamp(Mathf.RoundToInt(count*Visuals.Density),1,short.MaxValue);
        emission.SetBursts(new[]{new ParticleSystem.Burst(0,(short)scaled)});
        system.GetComponent<ParticleSystemRenderer>().sharedMaterial=soft;
        return system;
    }
    public void CelebrationPose(Vector3 focus,float elapsed,float brightness,float crownScale,bool reading){
        if(!celebration)return;
        celebration.position=focus;
        orbitRunes.localRotation=Quaternion.Euler(0,Gentle?0:elapsed*cfg.victoryRuneSpeed,0);
        crown.localPosition=Vector3.up*(.62f+(Gentle?0:.05f*Mathf.Sin(elapsed*3)));
        crown.localRotation=Quaternion.Euler(0,Gentle?0:elapsed*30,0);
        crown.localScale=Vector3.one*Mathf.Max(0,crownScale);
        bool flare=!Gentle && Time.unscaledTime<victoryCandleFlareUntil;
        victoryLamp.intensity=cfg.victoryRayIntensity*brightness*(Gentle?.28f:flare?1.5f:1);
        lightRays.localRotation=Quaternion.Euler(0,Gentle?0:elapsed*cfg.victoryRuneSpeed*.5f,0);
        rayMaterial.SetColor("_Color",new Color(cfg.gold.r,cfg.gold.g,cfg.gold.b,brightness*(flare?.16f:.075f)));
        foreach(var pair in victoryLights)
            if(pair.light)pair.light.intensity=pair.intensity*(reading?cfg.storyLightDim:1)*
                (flare && (pair.light.name.Contains("Candle") || pair.light.name.Contains("Lantern"))?2.8f:1);
    }
    public void VictoryFireworks(){if(Gentle)return;if(victoryFireworks)victoryFireworks.Play();if(victoryBurst)victoryBurst.Play();}
    public void StoryPunctuation(Vector3 point,bool exclamation){
        Emit(point,cfg.gold,cfg.victorySentenceSparks);
        if(exclamation && !Gentle){
            victoryCandleFlareUntil=Time.unscaledTime+cfg.flare;
            for(int i=0;i<4;i++)Flare(i,cfg.gold);
            if(victoryFireworks)victoryFireworks.Play();
        }
    }
    public void EndCelebration(){
        foreach(var pair in victoryLights)if(pair.light)pair.light.intensity=pair.intensity;
        victoryLights.Clear();victoryCandleFlareUntil=0;
        if(celebration)Destroy(celebration.gameObject);
        if(victoryGold)Destroy(victoryGold);
        if(rayMesh)Destroy(rayMesh);
        if(rayMaterial)Destroy(rayMaterial);
        celebration=null;victoryGold=null;rayMesh=null;rayMaterial=null;
    }
    void DisposeVictory()=>EndCelebration();
}
