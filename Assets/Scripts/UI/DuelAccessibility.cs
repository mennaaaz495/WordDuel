using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using static ScreenManager;

public sealed partial class OnlineDuel
{
    DuelLocale locale;
    bool captions, colorBlind, shakeCamera, keyboardSubmit;
    float textSize, interfaceScale, captionUntil;
    Color defaultGood, defaultBad;
    RectTransform captionBox;
    TextMeshProUGUI captionText;
    readonly List<Selectable> keyboardChoices=new();
    bool keyboardInUse;
    GameObject focusAfterBuild;

    void LoadAccessibility()
    {
        locale=new DuelLocale();
        captions=PlayerPrefs.GetInt("DuelCaptions",1)!=0;
        colorBlind=PlayerPrefs.GetInt("DuelColorBlind",0)!=0;
        shakeCamera=PlayerPrefs.GetInt("DuelShakeCamera",settings.cameraShake?1:0)!=0;
        textSize=Mathf.Clamp(PlayerPrefs.GetFloat("DuelTextScale",1),.9f,1.3f);
        interfaceScale=Mathf.Clamp(PlayerPrefs.GetFloat("DuelInterfaceScale",1),.82f,1f);
        defaultGood=settings.green;defaultBad=settings.red;
        ApplyPalette();
        difficulty=PlayerPrefs.GetString("DuelDifficulty","Normal");
        if(difficulty!="Easy" && difficulty!="Normal" && difficulty!="Hard")difficulty="Normal";
        hard=PlayerPrefs.GetInt("DuelMinimumThree",0)!=0;
        bonusTurn=PlayerPrefs.GetInt("DuelKeepTurn",0)==1;
        weighted=PlayerPrefs.GetInt("DuelWeighted",0)==1;
        selectedDeckSize=PlayerPrefs.GetInt("DuelDeckSize",52)==26?26:52;
    }

    internal bool AllowCameraShake => shakeCamera && !Visuals.ReduceMotion;
    internal Color WinningZoneColor=>colorBlind?settings.green:settings.gold;
    internal string Tr(string key) => locale?.Get(key)??key;
    internal string Tr(string format,params object[] args) => string.Format(Tr(format),args);
    bool Arabic => locale?.Arabic==true;

    void SaveRules()
    {
        PlayerPrefs.SetString("DuelDifficulty",difficulty);
        PlayerPrefs.SetInt("DuelMinimumThree",hard?1:0);
        PlayerPrefs.Save();
    }

    void ApplyPalette()
    {
        settings.green=colorBlind?new Color(.36f,.82f,1):defaultGood;
        settings.red=colorBlind?new Color(1,.66f,.17f):defaultBad;
    }

    void SetUiText(TMP_Text label,string text,bool content=false)
    {
        if(!label)return;
        string translated=content?text:Tr(text??"");
        bool rtl=DuelLocale.HasArabic(translated) && locale.Font;
        label.font=rtl?locale.Font:serif;
        if(!rtl){label.text=translated;return;}
        if(label.alignment==TextAlignmentOptions.TopLeft)label.alignment=TextAlignmentOptions.TopRight;
        if(label.alignment==TextAlignmentOptions.MidlineLeft)label.alignment=TextAlignmentOptions.MidlineRight;
        var wrapped=new List<string>();
        float maxWidth=label.rectTransform.rect.width;
        foreach(string paragraph in translated.Split('\n')){
            var line="";
            foreach(string word in paragraph.Split(' ')){
                string candidate=line.Length==0?word:line+" "+word;
                if(line.Length>0 && maxWidth>60 && label.GetPreferredValues(DuelLocale.ShapeLine(candidate)).x>maxWidth*.96f){
                    wrapped.Add(DuelLocale.ShapeLine(line));
                    line=word;
                }else line=candidate;
            }
            wrapped.Add(DuelLocale.ShapeLine(line));
        }
        label.text=string.Join("\n",wrapped);
    }

    void BuildAccessibilityHud()
    {
        captionBox=Box(overlay,"Sound captions",531,827,610,51);
        Art(captionBox,null,settings.ink);
        captionText=Label(captionBox,"",8,0,594,51,22);
        captionBox.gameObject.SetActive(false);
        Audio.CuePlayed+=CaptionSound;
    }

    void CaptionSound(AudioManager.Cue cue)
    {
        if(!captions)return;
        string key=cue switch {
            AudioManager.Cue.Ask=>"[Letter requested]",
            AudioManager.Cue.Deal=>"[Cards dealt]",
            AudioManager.Cue.Win=>"[Letter won]",
            AudioManager.Cue.Lose or AudioManager.Cue.Penalty=>"[Penalty]",
            AudioManager.Cue.Accepted or AudioManager.Cue.Approve=>"[Submission accepted]",
            AudioManager.Cue.Rejected or AudioManager.Cue.Reject=>"[Submission needs a retry]",
            AudioManager.Cue.MicStart=>"[Microphone on]",
            AudioManager.Cue.MicStop=>"[Microphone off]",
            AudioManager.Cue.Tick=>"[Time running out]",
            AudioManager.Cue.Turn=>"[Turn changed]",
            AudioManager.Cue.Join=>"[Opponent joined]",
            AudioManager.Cue.Victory=>"[Victory fanfare]",
            AudioManager.Cue.Defeat=>"[Defeat music cue]",
            _=>null
        };
        if(key==null || !captionBox)return;
        captionUntil=Time.unscaledTime+(cue==AudioManager.Cue.Tick?1.1f:2.5f);
        SetUiText(captionText,key);
        captionBox.gameObject.SetActive(true);
    }

    void TickAccessibility()
    {
        if(captionBox && (!captions || Time.unscaledTime>=captionUntil))captionBox.gameObject.SetActive(false);
        keyboardSubmit=false;
        if(Input.GetMouseButtonDown(0) || Input.touchCount>0){keyboardInUse=false;focusAfterBuild=null;}
        if(focusAfterBuild){
            EventSystem.current?.SetSelectedGameObject(focusAfterBuild);
            focusAfterBuild=null;
        }
        if(Input.GetKeyDown(KeyCode.F2) && (state!=null || rulesOverlay)){CloseMicPicker();ToggleRules();return;}
        if(Input.GetKeyDown(KeyCode.Escape) && screens.Current==Page.Languages){keyboardSubmit=true;MenuAgain();return;}
        if(Input.GetKeyDown(KeyCode.Escape) && micPicker){keyboardSubmit=true;CloseMicPicker();return;}
        if(Input.GetKeyDown(KeyCode.Escape) && rulesOverlay){keyboardSubmit=true;ToggleRules();return;}
        if(Input.GetKeyDown(KeyCode.Escape) && screens.Current==Page.Settings && !IsEditingField){keyboardSubmit=true;CloseSettings();return;}
        bool tab=Input.GetKeyDown(KeyCode.Tab);
        bool up=Input.GetKeyDown(KeyCode.UpArrow),down=Input.GetKeyDown(KeyCode.DownArrow);
        bool left=Input.GetKeyDown(KeyCode.LeftArrow),right=Input.GetKeyDown(KeyCode.RightArrow);
        bool pageUp=Input.GetKeyDown(KeyCode.PageUp),pageDown=Input.GetKeyDown(KeyCode.PageDown);
        bool enter=Input.GetKeyDown(KeyCode.Return)||Input.GetKeyDown(KeyCode.KeypadEnter)||Input.GetKeyDown(KeyCode.Space);
        var events=EventSystem.current;
        if(!events)return;
        events.sendNavigationEvents=false;
        if(!tab && !up && !down && !left && !right && !enter && !pageUp && !pageDown)return;
        if(tab || up || down || left || right)keyboardInUse=true;
        var current=events.currentSelectedGameObject;
        var selected=current?current.GetComponent<Selectable>():null;
        var input=current?current.GetComponent<TMP_InputField>():null;
        if(input && input.isFocused && !tab){keyboardSubmit=enter;return;}
        if(!tab && selected && selected.TryGetComponent<ScrollRect>(out var focusedScroll) && (up || down || pageUp || pageDown)){
            float step=(pageUp || pageDown)?.25f:.095f;
            focusedScroll.verticalNormalizedPosition=Mathf.Clamp01(focusedScroll.verticalNormalizedPosition+
                ((up || pageUp)?step:-step));
            return;
        }
        if(!tab && selected is Slider slider && (left || right)){
            slider.value+=(right?1:-1)*(slider.maxValue-slider.minValue)*.05f;
            PlayerPrefs.Save();
            return;
        }

        Transform modal=micPicker?micPicker:rulesOverlay?rulesOverlay:victoryOverlay?victoryOverlay:null;
        keyboardChoices.Clear();
        void Collect(Transform root){
            if(!root || !root.gameObject.activeInHierarchy)return;
            keyboardChoices.AddRange(root.GetComponentsInChildren<Selectable>()
                .Where(control=>control.IsActive() && control.IsInteractable() && !keyboardChoices.Contains(control)));
        }
        if(modal)Collect(modal);
        else{
            if(screens.Current==Page.Tutorial)Collect(panel?.Find("Scripted practice table"));
            Collect(panel);
            if(readingBook)Collect(spread);
            Collect(header);
            Collect(choiceBar);
            if(helpButton && helpButton.gameObject.activeInHierarchy)keyboardChoices.Add(helpButton);
        }
        if(pageUp || pageDown){
            var scroller=selected?selected.GetComponentInParent<ScrollRect>():null;
            if(!scroller)scroller=(modal?modal:readingBook?spread:panel)?.GetComponentInChildren<ScrollRect>();
            if(scroller)scroller.verticalNormalizedPosition=Mathf.Clamp01(scroller.verticalNormalizedPosition+(pageUp?.22f:-.22f));
            return;
        }
        int index=selected?keyboardChoices.IndexOf(selected):-1;
        if(enter && index>=0 && !keyboardInUse && choosing && !modal && selectedLetter!="")return;
        if(enter && index>=0){
            keyboardSubmit=true;
            if(input)input.ActivateInputField();
            else ExecuteEvents.Execute(selected.gameObject,new BaseEventData(events),ExecuteEvents.submitHandler);
            return;
        }
        if(!tab && !up && !down && !left && !right)return;
        if(keyboardChoices.Count==0)return;
        bool backwards=tab?(Input.GetKey(KeyCode.LeftShift)||Input.GetKey(KeyCode.RightShift)):
            up || (Arabic?right:left);
        int nextIndex=index<0?(backwards?keyboardChoices.Count-1:0):
            (index+(backwards?-1:1)+keyboardChoices.Count)%keyboardChoices.Count;
        if(screens.Current==Page.Languages && !tab && index>=0 && keyboardChoices.Count==5){
            if(up)nextIndex=index==4?2:index>=2?index-2:4;
            else if(down)nextIndex=index==4?0:index>=2?4:index+2;
            else if(index<4)nextIndex=index^1;
        }
        events.SetSelectedGameObject(keyboardChoices[nextIndex].gameObject);
    }

    void PreserveKeyboardFocus(Page previous,Page page,string name)
    {
        if(!keyboardInUse || !panel)return;
        var scope=page==Page.Tutorial?panel.Find("Scripted practice table"):null;
        var controls=(scope?scope:readingBook?spread:panel).GetComponentsInChildren<Selectable>()
            .Where(item=>item.IsInteractable() && item.IsActive()).ToArray();
        if(controls.Length==0)return;
        var control=previous==page?Array.Find(controls,item=>item.name==name):null;
        if(page==Page.Languages)control=Array.Find(controls,item=>item.name=="Learn "+Course);
        focusAfterBuild=(control?control:controls[0]).gameObject;
    }

    bool IsEditingField => EventSystem.current && EventSystem.current.currentSelectedGameObject &&
        EventSystem.current.currentSelectedGameObject.TryGetComponent<TMP_InputField>(out var input) && input.isFocused;
}

