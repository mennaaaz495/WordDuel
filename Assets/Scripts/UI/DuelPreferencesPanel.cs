using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static ScreenManager;

public sealed partial class OnlineDuel
{
    enum SettingsSection { Sound, Display, Game, Cards }
    SettingsSection settingsSection;
    AudioClip micTest;
    RectTransform micPicker;
    string micTestDevice;
    PhonicsGraphic settingsMicMeter;
    TextMeshProUGUI settingsMicStatus, settingsMicButton;
    bool testingPermission;
#if !UNITY_WEBGL || UNITY_EDITOR
    float micTestLevel;
#endif
    float[] micTestSamples=new float[320];

    void SettingsPage()
    {
        Title("Settings");
        string[] names={"Audio","Display","Game & Online","Language & cards"};
        for(int i=0;i<names.Length;i++){
            var section=(SettingsSection)i;
            Btn(panel,names[i],34+i*119,176,114,48,()=>{
                settingsSection=section;
                Show(Page.Settings);
            },section==settingsSection?lit:key);
        }
        switch(settingsSection){
            case SettingsSection.Sound: SoundSettings();break;
            case SettingsSection.Display: DisplaySettings();break;
            case SettingsSection.Game: GameSettings();break;
            case SettingsSection.Cards:
                Option(0,238,Learning?DeckName(26):"26 cards · one A–Z",()=>ChooseDeck(26));
                Option(1,238,Learning?DeckName(52):"52 cards · two A–Z sets",()=>{weighted=false;SaveSwitch("DuelWeighted",false);ChooseDeck(52);});
                Option(0,297,ToggleText("Keep turn: {0}",bonusTurn),()=>{bonusTurn=!bonusTurn;SaveSwitch("DuelKeepTurn",bonusTurn);});
                if(Learning)Option(1,297,"Quick match rules",ToggleRules);
                else Option(1,297,ToggleText("Vowel boost: {0}",weighted && selectedDeckSize==52),()=>{
                    weighted=!(weighted && selectedDeckSize==52);ChooseDeck(52);SaveSwitch("DuelWeighted",weighted);
                });
                CoursePicker();
                break;
        }
        Btn(panel,state==null?"Back":"Return to game",36,625,222,51,CloseSettings);
        if(state==null)
            Btn(panel,"Replay tutorial",278,625,222,51,StartTutorial);
        else Btn(panel,"Return to lobby",278,625,222,51,Leave);
    }

    Page settingsFrom;
    void CloseSettings()=>Show(settingsFrom==Page.Tutorial || settingsFrom==Page.Profile
        ?settingsFrom:Destination());

    void SoundSettings()
    {

        var buses=(AudioManager.Bus[])Enum.GetValues(typeof(AudioManager.Bus));
        for(int i=0;i<buses.Length;i++){
            var bus=buses[i];
            SettingSlider(bus.ToString(),237+38*i,0,1,Audio.GetVolume(bus),value=>Audio.SetVolume(bus,value));
        }
        if(!CanUseMicrophone){
            Label(panel,WebMicrophoneNote,46,460,448,65,22,settings.gold);
            return;
        }
        string selected=MicChoice==""?Tr("System default"):MicChoice;
        Btn(panel,Tr("Microphone: {0}",selected),39,438,462,48,PickDevice);
        var test=Btn(panel,"Test microphone",39,492,462,46,()=>{
            if(micTest){StopMicTest();SetMicTestMessage("Test stopped.");}
            else if(!testingPermission)StartCoroutine(TestMicrophone());
        });
        settingsMicButton=test.GetComponentInChildren<TextMeshProUGUI>();
        Label(panel,Arabic?"تقييم النطق تلقائي":"Automatic pronunciation scoring",39,544,270,60,20,settings.gold);
        settingsMicMeter=Shape(panel,"Microphone test level",319,547,46,46,PhonicsGraphic.Style.Ring,settings.green);
        settingsMicMeter.Fraction=0;
        settingsMicStatus=Label(panel,"Mic level",368,541,139,68,18);
    }

    void DisplaySettings()
    {
        Option(0,238,Tr("Quality: {0}",Tr(Visuals.CurrentQuality.ToString())),()=>{
            Visuals.SetQuality((DuelVisuals.Quality)(((int)Visuals.CurrentQuality+1)%3));
        });
        Option(1,238,ToggleText("Reduce motion: {0}",Visuals.ReduceMotion),()=>Visuals.SetReduceMotion(!Visuals.ReduceMotion));
        Option(0,295,ToggleText("Camera shake: {0}",shakeCamera),()=>{
            shakeCamera=!shakeCamera;SaveSwitch("DuelShakeCamera",shakeCamera);
        });
        Option(1,295,ToggleText("Subtitles: {0}",captions),()=>{
            captions=!captions;SaveSwitch("DuelCaptions",captions);
        });
        Option(0,352,ToggleText("Color-blind palette: {0}",colorBlind),()=>{
            colorBlind=!colorBlind;SaveSwitch("DuelColorBlind",colorBlind);ApplyPalette();RefreshPersistentLabels();
        });
        Label(panel,Arabic?"لغة القوائم والترجمة":"Language & meanings",Arabic?39:273,352,227,49,22,settings.gold);
        string[] codes={"en","ar","es","zh"},names={"English","العربية","Español","简体中文"};
        for(int i=0;i<codes.Length;i++){
            string code=codes[i];
            var choice=Btn(panel,names[i],39+i*117,410,111,54,()=>SetInterfaceLanguage(code),
                content:true,primary:locale.Language==code);
            choice.name="Menu language "+code;
        }
        Label(panel,"Change the learning language from the main menu.",39,466,461,42,19);
        SettingSlider("UI scale",523,.82f,1f,interfaceScale,value=>{
            interfaceScale=value;screens.InterfaceScale=value;
            PlayerPrefs.SetFloat("DuelInterfaceScale",value);
        });
        SettingSlider("Text size",575,.9f,1.3f,textSize,value=>{
            float ratio=value/textSize;textSize=value;
            PlayerPrefs.SetFloat("DuelTextScale",value);
            foreach(var text in GetComponentsInChildren<TextMeshProUGUI>(true)){
                if(!text)continue;
                text.fontSize*=ratio;text.fontSizeMin*=ratio;text.fontSizeMax*=ratio;
            }
        });
    }

    void SetInterfaceLanguage(string code)
    {
        locale.Choose(code);
        screens.RightToLeft=Arabic;
        RefreshPersistentLabels();
        Show(Page.Settings);
    }

    const string BonusRule="A hit keeps the turn. Share 10 asks, then alternate for up to 12 book turns.";
    void ChooseDeck(int size){selectedDeckSize=size;PlayerPrefs.SetInt("DuelDeckSize",size);PlayerPrefs.Save();}
    string DeckDescription(int size,bool boost)=>Learning?DeckName(size)+" · "+Symbols:size==26?"26 cards · one A–Z":boost?
        "52 cards: AEIOU ×3, JQVXZ ×1, all others ×2.":"52 cards · two A–Z sets";
    void GameSettings()
    {
        Option(0,238,Tr("Difficulty: {0}",Tr(difficulty)),()=>{
            difficulty=difficulty=="Easy"?"Normal":difficulty=="Normal"?"Hard":"Easy";SaveRules();
        });
        Option(1,238,"Quick match rules",ToggleRules);
        if(Learning)Option(0,295,DuelCourse.Name(Course),()=>{settingsSection=SettingsSection.Cards;Show(Page.Settings);});
        else Option(0,295,Tr("Minimum letters: {0}",hard?3:2),()=>{hard=!hard;SaveRules();});
        Option(1,295,ToggleText("Opponent emotes: {0}",showEmotes),()=>{
            showEmotes=!showEmotes;SaveSwitch("DuelEmotes",showEmotes);
        });
        if(state!=null)Label(panel,"Game options apply to the next room.",39,352,462,45,19);
        Label(panel,"Duel server address",39,385,462,28,19);
        var field=Field(host,"Duel server address",39,418,462,43,_=>{});
        var token=Field(serverApiToken,"Server API token (optional)",39,468,462,43,_=>{});
        token.contentType=TMP_InputField.ContentType.Password;
        Btn(panel,"Save server address",39,523,462,48,()=>{
            if(!Uri.TryCreate(field.text.Trim(),UriKind.Absolute,out var url) ||
               (url.Scheme!="http" && url.Scheme!="https") || string.IsNullOrEmpty(url.Host) ||
               !string.IsNullOrEmpty(url.UserInfo) || !string.IsNullOrEmpty(url.Fragment) || !string.IsNullOrEmpty(url.Query)){
                Toast("Enter an HTTP or HTTPS address.");return;
            }
            host=url.AbsoluteUri;
            serverApiToken=token.text.Trim();
            PlayerPrefs.SetString("DuelHost",host);PlayerPrefs.Save();
            Toast("Server address saved.");
        });
    }

    void Option(int side,int y,string text,Action change)
    {
        int x=(Arabic?1-side:side)==0?39:273;
        Btn(panel,text,x,y,227,49,()=>{
            change();
            Show(Page.Settings);
        });
    }

    string ToggleText(string label,bool on)=>Tr(label,Tr(on?"On":"Off"));
    static void SaveSwitch(string key,bool value){PlayerPrefs.SetInt(key,value?1:0);PlayerPrefs.Save();}

    void SettingSlider(string name,float y,float min,float max,float value,Action<float> update)
    {
        Label(panel,name,35,y,122,36,22);
        var percent=Label(panel,Mathf.RoundToInt(value*100)+"%",427,y,75,36,20);
        var track=Box(panel,name+" slider",165,y,251,36);
        var hit=Art(track,null,settings.ink,true);
        Art(Box(track,"Track",10,15,231,7),null,settings.dim);
        var area=Box(track,"Handle area",10,0,231,36);
        var handle=Box(area,"Handle",0,0,21,26);
        handle.anchorMin=handle.anchorMax=new Vector2(0,.5f);
        handle.anchoredPosition=Vector2.zero;
        var slider=track.gameObject.AddComponent<Slider>();
        slider.handleRect=handle;
        slider.targetGraphic=Art(handle,null,settings.gold,true);
        slider.minValue=min;slider.maxValue=max;
        slider.SetValueWithoutNotify(value);
        AddFocusRing(slider,hit);
        slider.onValueChanged.AddListener(next=>{
            update(next);
            percent.text=Mathf.RoundToInt(next*100)+"%";
        });
        var trigger=track.gameObject.AddComponent<UnityEngine.EventSystems.EventTrigger>();
        var pointerUp=new UnityEngine.EventSystems.EventTrigger.Entry{eventID=UnityEngine.EventSystems.EventTriggerType.PointerUp};
        pointerUp.callback.AddListener(_=>PlayerPrefs.Save());
        trigger.triggers.Add(pointerUp);
    }

    IEnumerator TestMicrophone()
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        yield break;
#else
        var meter=settingsMicMeter;
        testingPermission=true;
#if UNITY_ANDROID && !UNITY_EDITOR
        if(!UnityEngine.Android.Permission.HasUserAuthorizedPermission(UnityEngine.Android.Permission.Microphone)){
            var request=new UnityEngine.Android.PermissionCallbacks();
            bool resolved=false;
            request.PermissionGranted+=_=>resolved=true;
            request.PermissionDenied+=_=>resolved=true;
            UnityEngine.Android.Permission.RequestUserPermission(UnityEngine.Android.Permission.Microphone,request);
            float expires=Time.realtimeSinceStartup+20;
            while(!resolved && meter && meter==settingsMicMeter && Time.realtimeSinceStartup<expires)yield return null;
        }
        bool allowed=UnityEngine.Android.Permission.HasUserAuthorizedPermission(UnityEngine.Android.Permission.Microphone);
#else
        if(!Application.HasUserAuthorization(UserAuthorization.Microphone))
            yield return Application.RequestUserAuthorization(UserAuthorization.Microphone);
        bool allowed=Application.HasUserAuthorization(UserAuthorization.Microphone);
#endif
        testingPermission=false;
        if(!meter || meter!=settingsMicMeter || screens.Current!=Page.Settings || recording)yield break;
        if(!allowed){SetMicTestMessage("Microphone permission is off.");yield break;}
        string[] devices=Microphone.devices;
        if(devices.Length==0){SetMicTestMessage("No microphone found.");yield break;}
        micTestDevice=ChosenDevice(devices);
        micTest=StartDeviceCapture(micTestDevice,true);
        if(micTest)micTestSamples=new float[Mathf.Max(80,micTest.frequency/50)*micTest.channels];
        SetUiText(settingsMicButton,micTest?"Stop test":"Test microphone");
        SetMicTestMessage(micTest?"Speak to test the level.":"Microphone unavailable.");
#endif
    }

    void PickDevice()=>OpenMicPicker(0);
    void CloseMicPicker(){
        if(!micPicker)return;
        micPicker.gameObject.SetActive(false);
        Destroy(micPicker.gameObject);
        micPicker=null;
    }
    void OpenMicPicker(int first){
#if !UNITY_WEBGL || UNITY_EDITOR
        StopMicTest();
        CloseMicPicker();
        string[] devices=Microphone.devices;
        micPicker=Box(overlay,"Microphone devices",0,0,1672,941);
        micPicker.SetAsLastSibling();
        Art(Box(micPicker,"Backdrop",-3000,-3000,7672,6941),null,new Color(0,0,0,.71f),true);
        var sheet=Box(micPicker,"Device list",538,210,596,514);
        Art(sheet,null,settings.ink,true);
        Label(sheet,"Choose microphone",28,18,540,55,32,settings.gold);
        void SelectDevice(string deviceName){
            MicChoice=deviceName;
            Show(Page.Settings);
        }
        Btn(sheet,"System default",41,83,514,49,()=>SelectDevice(""));
        if(devices.Length==0)Label(sheet,"No microphone found.",45,147,506,66,24);
        for(int i=first;i<Math.Min(first+5,devices.Length);i++){
            string selected=devices[i];
            Btn(sheet,selected,41,139+(i-first)*52,514,46,()=>SelectDevice(selected),
                selected==MicChoice?lit:key,content:true);
        }
        if(first>0)Btn(sheet,"‹",44,419,82,54,()=>OpenMicPicker(Math.Max(0,first-5)));
        if(first+5<devices.Length)Btn(sheet,"›",470,419,82,54,()=>OpenMicPicker(first+5));
        Btn(sheet,"Close",163,419,270,54,CloseMicPicker);
#endif
    }

    void SetMicTestMessage(string message){if(settingsMicStatus)SetUiText(settingsMicStatus,message);}

    void TickMicTest()
    {
#if !UNITY_WEBGL || UNITY_EDITOR
        if(!micTest || !settingsMicMeter)return;
        try{
            int pos=Microphone.GetPosition(micTestDevice);
            int frames=micTestSamples.Length/micTest.channels;
            if(pos<frames || !micTest.GetData(micTestSamples,pos-frames))return;
        }catch(Exception){StopMicTest();SetMicTestMessage("Microphone unavailable.");return;}
        float sum=0;
        foreach(float sample in micTestSamples)sum+=sample*sample;
        float rms=MicLevel(Mathf.Sqrt(sum/micTestSamples.Length));
        micTestLevel=Mathf.Lerp(micTestLevel,rms,1-Mathf.Exp(-Time.unscaledDeltaTime*14));
        settingsMicMeter.Fraction=micTestLevel;
#endif
    }

    void StopMicTest()
    {
#if !UNITY_WEBGL || UNITY_EDITOR
        if(micTest){
            try{Microphone.End(micTestDevice);}catch(Exception){ /* Device disconnected. */ }
            Destroy(micTest);micTest=null;
        }
        micTestLevel=0;
#endif
        if(settingsMicMeter)settingsMicMeter.Fraction=0;
        if(settingsMicButton)SetUiText(settingsMicButton,"Test microphone");
    }

    void RefreshPersistentLabels()
    {
        if(state!=null)RefreshHudStrings(state);
        for(int i=0;i<zoneLabels.Length;i++)PaintZone(i);
        if(captionBox)captionBox.gameObject.SetActive(false);
    }
}

