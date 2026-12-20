#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using UnityEngine;
using Newtonsoft.Json.Linq;
using static ScreenManager;

public sealed partial class LocalDuelServer
{
    public OnlineDuel.State InspectMove(string command,string letters){
        if(phase!="Play" && phase!="Final")return View();
        if(command=="Give"){
            foreach(char c in letters.ToUpperInvariant())
                if(Alphabet.IndexOf(c)>=0 && players[0].won.Count<52)players[0].won.Add(c.ToString());
        }else if(command=="Skip"){
            Clear();due=-1;plan=default;turn=0;roundUsed=0;
            if(phase=="Play")phase="Final";
            else End(players[0].score==players[1].score?-1:players[0].score>players[1].score?0:1,"turn_limit");
        }else if(command=="Bot"){
            if(reviewing || kind=="answerGuess" || kind=="draw" && turn==1 || kind!="" && kind!="draw" && turn==0)
                return View();
            if(kind!="draw")turn=1;
            if(due<0)plan=PlanMove();
            due=0;
            return Handle(new OnlineDuel.Request{action="state"});
        }
        return View();
    }
}

public sealed partial class OnlineDuel
{
    bool debugOpen,debugSession;
    string debugLetters="CAT";
    RectTransform debugSheet;
    TMPro.TMP_Text debugStats;
    TMPro.TMP_InputField debugOutput;
    float fps;
    void CloseDebug(){
        debugOpen=false;
        if(debugSheet){debugSheet.gameObject.SetActive(false);Destroy(debugSheet.gameObject);}
        debugSheet=null;
    }
    void ToggleDebug(){
        fps=Mathf.Lerp(fps,1f/Mathf.Max(.001f,Time.unscaledDeltaTime),.1f);
        if(debugOpen){
            if(Input.GetKeyDown(KeyCode.F1) || Input.GetKeyDown(KeyCode.Escape)){CloseDebug();return;}
            if(debugStats)debugStats.text="WordDuel  |  "+Mathf.RoundToInt(fps)+" FPS";
            if(debugSheet)debugSheet.SetAsLastSibling();
            if(Input.GetKeyDown(KeyCode.Tab)){
                var choices=debugSheet.GetComponentsInChildren<UnityEngine.UI.Selectable>();
                var events=UnityEngine.EventSystems.EventSystem.current;
                if(events && choices.Length>0){
                    int i=Array.FindIndex(choices,c=>c.gameObject==events.currentSelectedGameObject);
                    events.SetSelectedGameObject(choices[(i+1)%choices.Length].gameObject);
                }
            }else if(Input.GetKeyDown(KeyCode.Return)){
                var focus=UnityEngine.EventSystems.EventSystem.current?.currentSelectedGameObject;
                if(focus && focus.TryGetComponent<UnityEngine.UI.Button>(out var b) && b.IsInteractable())b.onClick.Invoke();
            }
            return;
        }
        if(!Input.GetKeyDown(KeyCode.F1) || recording || askingPermission || voiceSubmitting || busy)return;
        debugOpen=true;
        if(Learning && debugLetters=="CAT")debugLetters=Symbols.Substring(0,3);
        UnityEngine.EventSystems.EventSystem.current?.SetSelectedGameObject(null);
        debugSheet=Box(overlay,"Developer tools",0,0,1672,941);
        Art(debugSheet,null,new Color(0,0,0,.90f),true);
        var sheet=Box(debugSheet,"Session",211,42,1250,854);
        Art(sheet,null,settings.ink,true);
        debugStats=Label(sheet,"WordDuel",25,12,400,56,30,settings.gold,true);
        Btn(sheet,"Refresh JSON",755,12,255,56,ReadDebug);
        Btn(sheet,"Close",1030,12,180,56,CloseDebug);
        Label(sheet,"Solo controls only. Modified games do not count toward profile stats.",25,78,1200,46,23,settings.cream,true);
        if(transport is LocalDuelServer && state!=null && state.phase!="Result"){
            Field(debugLetters,Symbols,35,140,232,62,s=>debugLetters=s,false,sheet).characterLimit=12;
            Btn(sheet,"Give letters",291,140,282,62,()=>DebugAction("Give"));
            Btn(sheet,"Skip phase",599,140,282,62,()=>DebugAction("Skip"));
            Btn(sheet,"Opponent step",907,140,300,62,()=>DebugAction("Bot"));
        }
        debugOutput=Field("","State",35,229,1172,591,_=>{},true,sheet);
        debugOutput.readOnly=true;debugOutput.characterLimit=0;
        ReadDebug();
    }
    void ReadDebug(){
        if(state==null){debugOutput.text="Start a match first.";return;}
        var data=JObject.FromObject(state);
        data.Remove("token");data.Remove("audio");data.Remove("room");
        debugOutput.text=data.ToString();
    }
    void DebugAction(string command){
        if(busy || recording || transport is not LocalDuelServer local)return;
        debugSession=true;
        board=false;
        ApplyDuelReply(local.InspectMove(command,debugLetters),"state");
        ReadDebug();
    }
}
#endif
