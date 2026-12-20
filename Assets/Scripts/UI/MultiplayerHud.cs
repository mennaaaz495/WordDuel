using System;
using TMPro;
using UnityEngine;
using static ScreenManager;

public sealed partial class OnlineDuel
{
    static readonly string[] EmoteIcons={"★","♥","OK","!","♪","?"};
    static readonly string[] EmoteNames={"Nice move","Love it","Yes","Surprised","Cheering","Thinking"};
    RectTransform choiceBar, emoteMenu, onlineBanner, timerDisplay;
    readonly RectTransform[] emoteBubbles=new RectTransform[2];
    readonly TextMeshProUGUI[] emoteLabels=new TextMeshProUGUI[2];
    readonly float[] emoteUntil=new float[2];
    TextMeshProUGUI networkStatus, timerText;
    PhonicsGraphic turnRing;
    Transform otherChair, otherAvatar;
    Material avatarMaterial, chairMaterial;
    float turnEnds, fixedTimer, reconnectEnds, lobbyJoined, nextEmote;
    int lastTimerTick=-1;

    void BuildMultiplayerHud()
    {
        portraitSlot=Box(header,"Player avatar",552,5,72,73);
        Art(portraitSlot,null,Color.clear);
        UpdateProfileAvatar();
        timerDisplay=Box(header,"Turn countdown",1284,13,60,60);
        turnRing=Shape(timerDisplay,"Time remaining",0,0,60,60,PhonicsGraphic.Style.Ring,settings.gold);
        timerText=Label(timerDisplay,"",2,2,56,56,18,settings.cream);
        timerDisplay.gameObject.SetActive(false);
        onlineBanner=Box(overlay,"Online status",549,202,575,75);
        Art(onlineBanner,null,settings.ink);
        networkStatus=Label(onlineBanner,"",8,0,559,75,25,settings.gold);
        onlineBanner.gameObject.SetActive(false);

        choiceBar=Box(screens.root,"Emote controls",1414,850,230,72);
        Btn(choiceBar,"Emotes",4,10,222,52,()=>emoteMenu.gameObject.SetActive(!emoteMenu.gameObject.activeSelf));
        emoteMenu=Box(choiceBar,"Preset emotes",-146,-184,374,174);
        Art(emoteMenu,null,settings.ink);
        for(int i=0;i<EmoteIcons.Length;i++){
            int index=i;
            Btn(emoteMenu,EmoteIcons[i],12+i%3*119,5+i/3*83,111,49,()=>{
                if(Time.unscaledTime<nextEmote){Toast("Wait before sending another emote.");return;}
                if(busy)return;
                nextEmote=Time.unscaledTime+4;
                emoteMenu.gameObject.SetActive(false);
                Send("emote",index.ToString());
            });
            Label(emoteMenu,EmoteNames[i],12+i%3*119,52+i/3*83,111,27,17,settings.cream);
        }
        emoteMenu.gameObject.SetActive(false);
        choiceBar.gameObject.SetActive(false);
        for(int i=0;i<2;i++){
            var bubble=emoteBubbles[i]=Box(overlay,i==0?"Your emote":"Opponent emote",i==0?524:894,91,119,62);
            Art(bubble,null,settings.ink);
            emoteLabels[i]=Label(bubble,"",4,0,111,62,48,settings.gold);
            bubble.gameObject.SetActive(false);
        }
        BuildWaitingChair();
        store.Changed+=MultiplayerChanged;
    }

    void BuildWaitingChair()
    {
        Vector3 ourSide=nearCards[0].position, farSide=farCards[0].position;
        foreach(var card in nearCards)ourSide+=card.position;
        foreach(var card in farCards)farSide+=card.position;
        ourSide/=nearCards.Length+1;
        farSide/=farCards.Length+1;
        Vector3 across=farSide-ourSide;
        across.y=0;
        across.Normalize();
        otherChair=new GameObject("Opponent chair").transform;
        otherChair.SetParent(transform);
        otherChair.SetPositionAndRotation(farSide+across*.66f+Vector3.down*.32f,Quaternion.LookRotation(-across));
        var shader=Resources.Load<Shader>("DuelMagic");
        chairMaterial=new Material(shader);
        chairMaterial.SetColor("_Color",new Color(.40f,.24f,.125f,1));
        avatarMaterial=new Material(shader);
        otherAvatar=new GameObject("Opponent avatar").transform;
        otherAvatar.SetParent(otherChair,false);
        void Part(Transform parent,string title,PrimitiveType type,Vector3 position,Vector3 size,Material material){
            var part=GameObject.CreatePrimitive(type);
            part.name=title;
            Destroy(part.GetComponent<Collider>());
            part.transform.SetParent(parent,false);
            part.transform.localPosition=position;
            part.transform.localScale=size;
            var renderer=part.GetComponent<MeshRenderer>();
            renderer.sharedMaterial=material;
            renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
        }
        Part(otherChair,"Wooden seat",PrimitiveType.Cube,new Vector3(0,.05f,0),new Vector3(.55f,.10f,.48f),chairMaterial);
        Part(otherChair,"Wooden chair back",PrimitiveType.Cube,new Vector3(0,.42f,-.22f),new Vector3(.55f,.66f,.075f),chairMaterial);
        Part(otherChair,"Chair left leg",PrimitiveType.Cube,new Vector3(-.20f,-.16f,0),new Vector3(.075f,.37f,.27f),chairMaterial);
        Part(otherChair,"Chair right leg",PrimitiveType.Cube,new Vector3(.20f,-.16f,0),new Vector3(.075f,.37f,.27f),chairMaterial);
        Part(otherAvatar,"Seated shoulders",PrimitiveType.Capsule,new Vector3(0,.30f,-.02f),new Vector3(.43f,.25f,.28f),avatarMaterial);
        Part(otherAvatar,"Seated head",PrimitiveType.Sphere,new Vector3(0,.65f,-.02f),new Vector3(.25f,.29f,.24f),avatarMaterial);
        otherChair.gameObject.SetActive(false);
    }

    void LobbyPanel()
    {
        Title("Waiting for opponent");
        Label(panel,"Room code",45,225,450,46);
        Label(panel,state.room,45,267,450,100,66,settings.gold);
        Btn(panel,"Copy code",49,393,216,54,CopyCode);
        Btn(panel,"Share room",273,393,216,54,()=>{
            bool remote=Uri.TryCreate(host,UriKind.Absolute,out var url) && !url.IsLoopback;
            GUIUtility.systemCopyBuffer="Join my Word Duel room "+state.room+(remote?" on "+host:"");
            Toast("Room invitation copied.");
        });
        Label(panel,DeckDescription(state.deckSize,state.weighted),45,470,450,57,24,settings.gold);
        Label(panel,(Learning?"":Tr("Minimum letters: {0}",state.minimum)+" · ")+ToggleText("Keep turn: {0}",state.keep),40,528,460,48,20);
        Label(panel,host,40,176,460,42,19,settings.dim,true);
        Row("Cancel",584,Leave);
    }

    void MultiplayerChanged(State before,State after)
    {
        if(after==null){
            Array.Clear(emoteUntil,0,emoteUntil.Length);
            timerDisplay.gameObject.SetActive(false);
            otherChair.gameObject.SetActive(false);
            choiceBar.gameObject.SetActive(false);
            emoteMenu.gameObject.SetActive(false);
            nextEmote=0;
            return;
        }
        float now=Time.unscaledTime;
        if(after.moveVersion!=before?.moveVersion || after.timerPaused!=before?.timerPaused)
            lastTimerTick=-1;
        turnEnds=now+after.timerRemaining;
        fixedTimer=after.timerRemaining;
        reconnectEnds=now+after.reconnectRemaining;
        if(!after.solo && after.phase=="Play" && (before==null || before.phase=="Waiting")){
            lobbyJoined=now;
            Audio.Play(AudioManager.Cue.Join);
        }
        if(after.notice!=before?.notice && (after.notice??"").Contains("ran out of time"))
            Audio.Play(AudioManager.Cue.Penalty);
        if(after.emoteId>0 && after.emoteId!=before?.emoteId)ShowEmote(0,after.emote);
        if(after.otherEmoteId>0 && after.otherEmoteId!=before?.otherEmoteId)ShowEmote(1,after.otherEmote);
    }

    void ShowEmote(int side,int icon)
    {
        if(icon<0 || icon>=EmoteIcons.Length || (side==1 && !showEmotes))return;
        emoteLabels[side].text=EmoteIcons[icon];
        emoteUntil[side]=Time.unscaledTime+3;
    }

    void TickMultiplayerHud()
    {
        bool active=state!=null && (state.phase=="Play" || state.phase=="Final");
        bool atTable=active && screens.Current==Page.Table;
        bool waiting=state?.phase=="Waiting";
        float now=Time.unscaledTime;

        bool showTimer=active && !state.solo && state.timerDuration>0;
        timerDisplay.gameObject.SetActive(showTimer);
        if(showTimer){
            float left=state.timerPaused?fixedTimer:Mathf.Max(0,turnEnds-now);
            int seconds=Mathf.CeilToInt(left);
            turnRing.Fraction=left/state.timerDuration;
            turnRing.color=seconds<=10?settings.red:settings.gold;
            timerText.text=state.timerPaused?"II":seconds.ToString();
            if(!state.timerPaused && !reconnecting && state.timerSeat==state.seat &&
               seconds>0 && seconds<=10 && seconds!=lastTimerTick){
                lastTimerTick=seconds;
                Audio.Play(AudioManager.Cue.Tick,recording?.16f:.58f);
            }
        }

        bool disconnected=!reconnecting && state?.opponentDisconnected==true;
        onlineBanner.gameObject.SetActive(reconnecting || disconnected);
        if(reconnecting)SetUiText(networkStatus,"Reconnecting...");
        else if(disconnected){
            int seconds=Mathf.CeilToInt(Mathf.Max(0,reconnectEnds-now));
            SetUiText(networkStatus,Tr("Opponent disconnected · {0}s",seconds));
        }

        choiceBar.gameObject.SetActive(atTable && !wheel && !BookCameraActive);
        otherChair.gameObject.SetActive(waiting || active);
        if(waiting || active){
            float join=Visuals.ReduceMotion || state.solo?1:Mathf.Clamp01((now-lobbyJoined)/.55f);
            float opacity=waiting?(Visuals.ReduceMotion?.24f:.24f+.11f*Mathf.Sin(now*2)):Mathf.Lerp(.25f,1,join);
            avatarMaterial.SetColor("_Color",new Color(.74f,.56f,.38f,opacity));
            otherAvatar.localScale=Vector3.one*(waiting?1:Mathf.Lerp(.84f,1,join));
        }
        for(int i=0;i<2;i++){
            var bubble=emoteBubbles[i];
            bool visible=atTable && !wheel && now<emoteUntil[i];
            bubble.gameObject.SetActive(visible);
            if(!visible)continue;
            if(i==1){
                Vector3 pixel=table.View.WorldToScreenPoint(otherAvatar.position+Vector3.up*.97f);
                if(pixel.z>0 && pixel.x>0 && pixel.x<Screen.width && pixel.y>0 && pixel.y<Screen.height &&
                   RectTransformUtility.ScreenPointToLocalPointInRectangle(overlay,pixel,null,out var position))
                    bubble.localPosition=position;
                else bubble.anchoredPosition=new Vector2(955,-116);
            }
            if(!Visuals.ReduceMotion){
                float scale=Mathf.Clamp01((3-(emoteUntil[i]-now))*7);
                bubble.localScale=Vector3.one*Mathf.Lerp(.8f,1,scale);
            }else bubble.localScale=Vector3.one;
        }
    }

    void DisposeMultiplayerHud()
    {
        if(avatarMaterial)Destroy(avatarMaterial);
        if(chairMaterial)Destroy(chairMaterial);
    }
}

