using System;
using System.Collections;
using System.IO;
using System.Text;
using UnityEngine;


public sealed partial class OnlineDuel : MonoBehaviour
{
    public GameObject[] alphabet;
    public Transform[] nearCards,
        farCards,
        stack;

    [Serializable]
    public class Request
    {
        public string course;
        public string action,
            room,
            token,
            text,
            audio;
        public string difficulty,voiceId,audioId,requestId;
        public long version,moveVersion;
        public int emote,deckSize;
        public bool wait,consent,bonusTurn,weighted,coach,ownBook,wordLessons;
        public bool perVowel;
        public bool solo;
        public bool guided;
        public bool keep,
            hard,
            ai,
            autoVoice;
    }

    [Serializable]
    public sealed class ResultStats {
        public int won,lost,words,sentences,score,storyScore;
        public string[] mastered,practiceAgain;
    }

    [Serializable]
    public class State
    {
        public string course;
        public string error,
            room,
            token,
            phase,
            notice,
            kind,
            target,
            prompt,
            audio,
            story, opponentWon, opponentLost;
        public string[] hand,
            won,
            lost,
            words,
            practice,
            sentences,
            mastered,
            retry, masteryReport, practiceReport;
        public bool perVowel;
        public string[] steps,exampleWords;
        public string voiceId;
        public int step,retryCount,phonicsStars;
        public bool coach,ownBook,wordLessons;
        public string soundId;
        public string phonicsTarget;
        public string botPlan,botMove,botSpoken;
        public float botDelay;
        public LanguageIssue[] issues;
        public LearningCount[] grammar;
        public string issuesText;
        public string[] availableWon,otherWords,otherSentences;
        public string otherStory;
        public int minimum,hintLevel;
        public bool teacherEnabled;
        public string teacherExplanation,teacherSuggestion;
        public string[] opponentWins,opponentLosses;
        public bool keep;
        public int combo,accepted,rejected,otherWins,otherLosses;
        public int seat,
            turn,
            remaining,
            opponentHand,
            opponentScore,
            score;
        public bool solo, reviewing,guided,weighted;
        public int roundUsed,roundLimit,lastSeat,lastPoints,deckSize;
        public string lastAction,lastLetter;
        public bool done,
            ai;
        public bool finished,lostCleared,storyAccepted;
        public int winner;
        public string reason,bestWord;
        public string[] practicePool;
        public string[] LossCards {
            get{
                if(!ownBook || practicePool==null || practicePool.Length==0)return lost;
                var all=new string[practicePool.Length+(lost?.Length??0)];
                practicePool.CopyTo(all,0);
                lost?.CopyTo(all,practicePool.Length);
                return all;
            }
        }
        public ResultStats yourStats,opponentStats;
        public int rematchVote,opponentRematchVote;
        public long version,moveVersion;
        public int apiVersion,timerDuration,timerSeat,emote,emoteId,otherEmote,otherEmoteId;
        public float timerRemaining,reconnectRemaining;
        public string audioId;
        public bool timerPaused,opponentDisconnected,unchanged,transportError,closed;
    }

    readonly Material[][] cardMaterials = new Material[26][];
    TableAnimator table;
    public DuelSettings settings;
    readonly GameStateStore store=new GameStateStore();
    State state=>store.Current;
    IDuelTransport transport;
    DuelTween tween;
    string difficulty="Normal";
    int selectedDeckSize=52;
    bool bonusTurn,weighted;
    State replayRules;
    string host = "http://127.0.0.1:8766",
        room = "",
        entry = "",

        device;
    bool hard,
        ai,
        autoVoice,
        busy,
        board,
        recording,
        heard;
    float next;
    AudioClip capture;
    AudioSource speaker;
    IWordSpeech exampleVoice;
    internal AudioManager Audio { get; private set; }
    internal DuelVisuals Visuals { get; private set; }
    string reviewedAudio;
    float started,ping;
    string lastError;

    void Awake()
    {
        DuelCourse.Load();selectedCourse=DuelCourse.Code(PlayerPrefs.GetString("DuelCourse","en"));
        if(!settings) settings=Resources.Load<DuelSettings>("DuelSettings");
        settings=settings?Instantiate(settings):ScriptableObject.CreateInstance<DuelSettings>();
        LoadAccessibility();
        profile=DuelProfile.Load();
        host=PlayerPrefs.GetString("DuelHost",settings.host);
#if UNITY_EDITOR
        if(Uri.TryCreate(host,UriKind.Absolute,out var endpoint) && endpoint.IsLoopback &&
           endpoint.Port>=8766 && endpoint.Port<=8770 && endpoint.AbsolutePath=="/")
            host=UnityEditor.SessionState.GetString("WordDuel.EditorEndpoint",host);
#endif
        Audio=gameObject.AddComponent<AudioManager>();
        Audio.Bind(settings.volume);
        Visuals=gameObject.AddComponent<DuelVisuals>();
        Visuals.Bind(Camera.main);
        tween=new DuelTween(this);
        store.GameOver+=snapshot=>{
            resultLearning=false;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if(debugSession)return;
#endif
            profile.RecordResult(snapshot);
        };
        store.Changed+=RefreshHud;
        store.Notice+=Toast;
        LoadHud();
        RestoreCoach();
        BuildAccessibilityHud();
        BuildHelp();
        speaker=Audio.Source(AudioManager.Bus.Voice);
        for(int i=0;i<alphabet.Length;i++){
            var mats=alphabet[i].GetComponent<MeshRenderer>().sharedMaterials;
            int style="WORD".IndexOf((char)('A'+i));
            var template=nearCards[style<0?i%nearCards.Length:style].GetComponent<MeshRenderer>().sharedMaterials[0];
            var foil=new Material(template);
            foil.SetTexture("_BaseMap",mats[0].GetTexture("_BaseMap"));
            mats[0]=foil; cardMaterials[i]=mats;
        }
        table=gameObject.AddComponent<TableAnimator>();
        table.Bind(this,store,cardMaterials,Toast);
        BuildTableHud(table);
        BuildComputerHud();
        BuildMultiplayerHud();
        SetupBooks();
        SetupVictory();
        store.Changed+=(old,current)=>{
            Audio.MatchState(current);
            if(old!=null && current!=null && old.turn!=current.turn && current.phase!="Result"){
                Audio.Play(AudioManager.Cue.Turn);
                Visuals.TurnPulse();
            }
        };
        store.PendingChallengeStarted+=s=>{
            if(s.kind=="answerGuess" && s.solo)Audio.Play(AudioManager.Cue.Ask);
        };
        store.SubmissionAccepted+=s=>Audio.Play(AudioManager.Cue.Accepted);
        store.SubmissionRejected+=s=>Audio.Play(AudioManager.Cue.Rejected);
        store.GameOver+=s=>{
            if(s.winner>=0)Audio.Play(s.winner==s.seat?AudioManager.Cue.Victory:AudioManager.Cue.Defeat);
        };
        store.Changed+=(old,current)=>{
            if(current!=null && old!=null && (old.kind??"").EndsWith("Voice")){
                if(current.accepted>old.accepted || current.step>old.step)table.VoiceVerdict(true);
                else if(current.rejected>old.rejected)table.VoiceVerdict(false);
            }
        };
    }

#if UNITY_EDITOR
    // Runtime tweens, room transports and the event store cannot survive Unity hot reload.
    // Keep the current duel alive until its scene closes, then apply pending scripts.
    [NonSerialized] bool holdsReloadLock;
    void OnEnable(){
        if(!Application.isPlaying)return;
        if(screens==null){
            // A running scene from an older script version has already lost its store.
            UnityEditor.EditorApplication.delayCall+=RecoverReloadedScene;
            return;
        }
        UnityEditor.EditorApplication.LockReloadAssemblies();
        holdsReloadLock=true;
    }
    void RecoverReloadedScene(){
        if(this && isActiveAndEnabled && Application.isPlaying && screens==null)
            UnityEngine.SceneManagement.SceneManager.LoadScene(gameObject.scene.name);
    }
    void OnDisable(){
        UnityEditor.EditorApplication.delayCall-=RecoverReloadedScene;
        if(holdsReloadLock){holdsReloadLock=false;UnityEditor.EditorApplication.UnlockReloadAssemblies();}
    }
#endif
    void OnDestroy(){
        offlinePhones.Dispose();
#if ENABLE_INPUT_SYSTEM
        letterActions?.Dispose();
#endif
        if(Audio)Audio.CuePlayed-=CaptionSound;
        store.UnsubscribeAll();
        StopVictory();
        ClearVoice();
        StopAllCoroutines();
        voiceCoach=null;
        if(transport is NetClient client)client.Close();
        if(serif && serif!=TMPro.TMP_Settings.defaultFontAsset)Destroy(serif);
        if(inkRevealMaterial)Destroy(inkRevealMaterial);
        foreach(var mats in cardMaterials) if(mats!=null) Destroy(mats[0]);
        StopOnlineUpdates();
        DisposeMultiplayerHud();
        StopMicTest();
        if(locale?.Font)Destroy(locale.Font);
        foreach(var m in courseMaterials.Values)Destroy(m[0]);
        if(hanzi)Destroy(hanzi);
        if(settings)Destroy(settings);
    }

    void Update()
    {
        if(screens==null)return;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        ToggleDebug();
        if(debugOpen){TickRecordingDownload();return;}
#endif
        TickAccessibility();
        TickMicTest();
        UpdateHelp();
        TickHud();
        TickComputer();
        TickPhonics();
        DispatchVoice();
        TickBook();
        TickMultiplayerHud();
        TickRecordingDownload();
        if (state != null && state.solo && state.phase!="Result" && !busy && !recording && Time.unscaledTime >= next)
            Send("state");

    }

    void Send(string action, string text = "", string audio = "")
    {
        if(busy){Toast("Please wait for the server.");return;}
        switch(action){
            case "guess": Audio.Play(AudioManager.Cue.Ask); break;
            case "skipVoice": Audio.Play(AudioManager.Cue.Penalty); break;
            case "approve": Audio.Play(AudioManager.Cue.Approve); break;
            case "reject": Audio.Play(AudioManager.Cue.Reject); break;
            case "voice": Audio.Play(AudioManager.Cue.Recording); break;
        }
        StartCoroutine(Call(action,text,audio));
    }

    IEnumerator Call(string action, string text, string audio)
    {
        busy = true;
        started=Time.unscaledTime;
        if(state==null){
            if(action=="solo"){
                var english=BookEnglish.Load();
                IPronunciationJudge speech;
                if(Application.platform==RuntimePlatform.WindowsEditor || Application.platform==RuntimePlatform.WindowsPlayer){
                    var windows=new WindowsSpeech(Path.Combine(Application.streamingAssetsPath,"WordDuel","Speech.ps1"),english);
                    exampleVoice=windows;speech=windows;
                }else if(Application.platform==RuntimePlatform.OSXEditor || Application.platform==RuntimePlatform.OSXPlayer){
                    var mac=new MacWordSpeech(english);
                    exampleVoice=mac;speech=mac;
                }else{
                    exampleVoice=null;speech=new UnavailableWordSpeech();
                }
                PhonicsWords.Load();
                transport=new LocalDuelServer(english,english,exampleVoice,speech,settings.thinking.x,settings.thinking.y,
                    new LocalPhonicsJudge(),new ExampleWordJudge(speech,replayRules?.course??selectedCourse));
                voiceCoach=((LocalDuelServer)transport).Coach;
            }else {voiceCoach=null;transport=new NetClient(host,settings.timeout,serverApiToken);}
        }
        int epoch=sessionEpoch;
        var target=transport;
        var replay=action=="solo"?replayRules:null;
        replayRules=null;
        var data = new Request
        {
            action = action == "solo" ? "create" : action,
            solo = action == "solo",
            room = state == null ? room : state.room,
            token = state?.token,
            text = text,
            audio = audio,
            perVowel=settings.perVowel,
            voiceId=action=="voice" || action=="skipVoice" || action=="approve" || action=="reject"?state?.voiceId:null,
            moveVersion=state?.moveVersion??0,
            requestId=action!="state" && state!=null?Guid.NewGuid().ToString("N"):null,
            emote=action=="emote" && int.TryParse(text,out int emote)?emote:0,
            difficulty=difficulty.ToLowerInvariant(),
            keep = false,
            bonusTurn=replay?.keep??bonusTurn,
            weighted=replay?.weighted??(selectedCourse=="en" && selectedDeckSize==52 && weighted),
            guided = true,coach=true,ownBook=true,wordLessons=true,
            course=replay?.course??state?.course??selectedCourse,
            deckSize = action=="solo" && text=="26"?26:action=="solo" && text=="52"?52:selectedDeckSize,
            hard = replay!=null?replay.minimum==3:hard,
            ai = ai,
            autoVoice = autoVoice,
        };
        State reply=null;
        for(int attempt=0;;attempt++){
            yield return target.Post(data,s=>reply=s);
            if(epoch!=sessionEpoch)yield break;
            if(reply?.transportError!=true || string.IsNullOrEmpty(data.requestId) || attempt>=1 || state?.room!=data.room)break;
            SetReconnecting(true);
            yield return new WaitForSecondsRealtime(1);
            if(epoch!=sessionEpoch || state?.room!=data.room)break;
        }
        busy=false;
        ping=(Time.unscaledTime-started)*1000;
        next=Time.unscaledTime+settings.poll;
        if(reply==null || !string.IsNullOrEmpty(reply.error)){
            if(action=="voice")VoiceSubmissionFailed();
            if(reply?.transportError==true && state!=null && !state.solo)SetReconnecting(true);
            ping=float.PositiveInfinity;
            string reason=reply?.error??"No server response.";
            if(board){
                BookFailure(reason);
                if(action=="words" || action=="sentences" || action=="story" || action=="practice")
                    Audio.Play(AudioManager.Cue.Rejected);
            }
            if(reason!=lastError || action!="state") Toast(reason);
            lastError=reason;
            yield break;
        }
        if((action=="create" || action=="join") && data.ownBook && !reply.ownBook){
            Toast("Update the room server for separate word collections.");yield break;
        }
        if((action=="create" || action=="join") && (reply.course=="en" || reply.course=="ar") && !reply.wordLessons && !reply.solo){
            Toast("Update the room server for full-word pronunciation.");yield break;
        }
        if(action=="create" && data.course!="en" && reply.course!=data.course){
            Toast("Update the room server to play this language.");yield break;
        }
        lastError=null;
        if(action=="voice")voiceSubmitting=false;
        if(!reply.solo)SetReconnecting(false);
        if(string.IsNullOrEmpty(data.room) || state==null || data.room==state.room || action=="join")
            ApplyDuelReply(reply,action);
        StartOnlineUpdates();
    }
}
