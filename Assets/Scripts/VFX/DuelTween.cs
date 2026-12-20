using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// Each independent target owns a lane. A newer snapshot can replace its entire queue.
public sealed class DuelTween
{
    readonly MonoBehaviour owner;
    readonly Dictionary<object,Coroutine> lanes=new Dictionary<object,Coroutine>();
    public DuelTween(MonoBehaviour owner){this.owner=owner;}
    public static float EaseOutBack(float t){t--;return 1+t*t*(2.70158f*t+1.70158f);}
    public static float EaseInOutCubic(float t)=>t<.5f?4*t*t*t:1-Mathf.Pow(2-2*t,3)/2;
    public static Vector3 Arc(Vector3 a,Vector3 b,Vector3 c,float t)=>
        Vector3.Lerp(Vector3.Lerp(a,b,t),Vector3.Lerp(b,c,t),t);
    public void Replace(object target,params (float duration,Action<float> paint)[] steps){
        if(lanes.TryGetValue(target,out var running)) owner.StopCoroutine(running);
        lanes[target]=owner.StartCoroutine(Run(target,steps));
    }
    IEnumerator Run(object target,(float duration,Action<float> paint)[] steps){
        foreach(var step in steps){
            float start=Time.unscaledTime;
            do {
                step.paint(Mathf.Clamp01((Time.unscaledTime-start)/Mathf.Max(.001f,step.duration)));
                yield return null;
            } while(Time.unscaledTime-start<step.duration);
            step.paint(1);
        }
        lanes.Remove(target);
    }
}
