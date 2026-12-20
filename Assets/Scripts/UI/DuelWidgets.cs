using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using static ScreenManager;

public sealed partial class OnlineDuel
{
    ScreenManager screens;
    RectTransform panel,overlay;
    TMP_FontAsset serif;
    Texture key,lit;
    readonly List<RectTransform> toasts=new List<RectTransform>();

    RawImage Art(RectTransform rect,Texture texture,Color? tint=null,bool hit=false){
        var image=rect.gameObject.AddComponent<RawImage>();
        image.texture=texture;image.color=tint??Color.white;image.raycastTarget=hit;
        return image;
    }
    TextMeshProUGUI Label(Transform parent,string value,float x,float y,float w,float h,float size=23,Color? color=null,bool content=false){
        var t=Box(parent,"Text",x,y,w,h).gameObject.AddComponent<TextMeshProUGUI>();
        t.font=serif;t.richText=false;t.color=color??settings.cream;
        t.alignment=TextAlignmentOptions.Center;t.raycastTarget=false;
        t.enableAutoSizing=true;t.fontSizeMax=size*textSize;t.fontSizeMin=Mathf.Min(size,14)*textSize;t.fontSize=size*textSize;
        t.overflowMode=TextOverflowModes.Ellipsis;
        SetUiText(t,value,content);
        return t;
    }
    DuelButtonFace Surface(RectTransform rect,DuelButtonFace.Style style,bool hit=false){
        var face=rect.gameObject.AddComponent<DuelButtonFace>();
        face.Configure(style);face.raycastTarget=hit;
        return face;
    }
    Button Btn(Transform parent,string text,float x,float y,float w,float h,Action click,Texture texture=null,bool clear=false,bool content=false,bool primary=false){
        var r=Box(parent,text==""?"Action":text,x,y,w,h);
        var surface=clear?null:Surface(r,primary || (texture && texture==lit)?DuelButtonFace.Style.Primary:DuelButtonFace.Style.Button,true);
        RawImage image=surface?surface:Art(r,null,Color.clear,true);
        var button=r.gameObject.AddComponent<Button>();
        button.transition=Selectable.Transition.None;
        button.targetGraphic=image;AddFocusRing(button,image);
        button.onClick.AddListener(()=>{Audio.Play(AudioManager.Cue.Click);click();});
        var press=r.gameObject.AddComponent<DuelPress>();
        press.Audio=Audio;press.face=surface;press.button=button;
        if(text!=""){
            var label=Label(r,text,9,2,w-18,h-4,Mathf.Clamp(h*.46f,22,38),settings.cream,content);
            label.fontWeight=FontWeight.Medium;
        }
        return button;
    }
    void AddFocusRing(Selectable control,Graphic target){
        control.navigation=new Navigation{mode=Navigation.Mode.None};
        var ring=target.gameObject.AddComponent<Outline>();
        ring.effectColor=new Color(1,.9f,.45f,1);
        ring.effectDistance=new Vector2(4,4);
        ring.useGraphicAlpha=false;ring.enabled=false;
        control.gameObject.AddComponent<DuelFocusRing>().ring=ring;
    }
    void FocusableScroll(ScrollRect scroll){
        if(!scroll.TryGetComponent<RawImage>(out var backdrop))return;
        var control=scroll.gameObject.AddComponent<Selectable>();
        control.targetGraphic=backdrop;control.transition=Selectable.Transition.None;
        AddFocusRing(control,backdrop);
    }
    Button Row(string text,float y,Action click)=>Btn(panel,text,52,y,436,52,click);
    TMP_InputField Field(string value,string hint,float x,float y,float w,float h,Action<string> change,bool multi=false,Transform parent=null){
        var r=Box(parent?parent:panel,hint,x,y,w,h);
        var bg=Surface(r,DuelButtonFace.Style.Field,true);
        var viewport=Box(r,"Viewport",10,4,w-20,h-8);
        viewport.gameObject.AddComponent<RectMask2D>();
        var t=Label(viewport,"",0,0,w-20,h-8,22);
        t.enableAutoSizing=false;t.overflowMode=TextOverflowModes.Overflow;
        t.alignment=multi?TextAlignmentOptions.TopLeft:TextAlignmentOptions.MidlineLeft;
        if(parent && parent==bookContent && Course=="ar" && locale.Font){
            t.font=locale.Font;
            t.isRightToLeftText=true;
            t.alignment=multi?TextAlignmentOptions.TopRight:TextAlignmentOptions.MidlineRight;
        }
        var placeholder=Label(viewport,hint,0,0,w-20,h-8,21,settings.gold);
        var input=r.gameObject.AddComponent<TMP_InputField>();
        input.textViewport=viewport;input.textComponent=t;input.placeholder=placeholder;input.targetGraphic=bg;
        AddFocusRing(input,bg);
        input.richText=false;input.characterLimit=multi?3000:256;
        input.lineType=multi?TMP_InputField.LineType.MultiLineNewline:TMP_InputField.LineType.SingleLine;
        input.text=value;input.onValueChanged.AddListener(v=>{
            if(input.isFocused)Audio.Play(AudioManager.Cue.KeyPress,.65f);
            change(v);
        });
        return input;
    }
    void Readable(string value,float y,float height){
        var r=Box(panel,"Scroll",44,y,452,height);
        Art(r,null,settings.ink,true);
        r.gameObject.AddComponent<RectMask2D>();
        var scroll=r.gameObject.AddComponent<ScrollRect>();
        FocusableScroll(scroll);
        var t=Label(r,value,8,0,436,height,21);
        t.enableAutoSizing=false;t.alignment=Arabic && t.font==locale.Font?TextAlignmentOptions.TopRight:TextAlignmentOptions.TopLeft;
        t.overflowMode=TextOverflowModes.Overflow;
        var rt=t.rectTransform;rt.pivot=Vector2.up;rt.anchoredPosition=new Vector2(8,0);
        rt.sizeDelta=new Vector2(436,Mathf.Max(height,t.GetPreferredValues(t.text,436,Mathf.Infinity).y+12));
        scroll.horizontal=false;scroll.viewport=r;scroll.content=rt;scroll.scrollSensitivity=32;
        scroll.movementType=ScrollRect.MovementType.Clamped;
    }
    void Toast(string message){
        if(string.IsNullOrWhiteSpace(message))return;
        Audio.Play(AudioManager.Cue.Toast);
        var r=Box(overlay,"Notice",570,0,540,72);
        Art(r,null,settings.ink);
        Label(r,message,10,4,520,64,21,settings.gold);
        toasts.Add(r);StackToasts();StartCoroutine(Dismiss(r));
    }
    void StackToasts(){
        bool phonics=(state?.kind??"").EndsWith("Voice");
        for(int i=0;i<toasts.Count;i++){
            var r=toasts[i];
            r.sizeDelta=new Vector2(phonics?370:540,72);
            var text=(RectTransform)r.GetChild(0);
            text.sizeDelta=new Vector2(r.sizeDelta.x-20,64);
            text.anchoredPosition=new Vector2(r.sizeDelta.x/2,-36);
            r.anchoredPosition=new Vector2(phonics?1430:840,-142-76*i);
        }
    }
    IEnumerator Dismiss(RectTransform r){
        yield return new WaitForSecondsRealtime(settings.toastTime);
        if(r && toasts.Remove(r)){Destroy(r.gameObject);StackToasts();}
    }
}

public sealed class DuelFocusRing : MonoBehaviour,ISelectHandler,IDeselectHandler
{
    public Outline ring;
    public void OnSelect(BaseEventData data){if(ring)ring.enabled=true;}
    public void OnDeselect(BaseEventData data){if(ring)ring.enabled=false;}
    void OnDisable(){if(ring)ring.enabled=false;}
}
