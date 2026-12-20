using System;
using System.Collections;
using UnityEngine;

public sealed partial class OnlineDuel
{
    Coroutine onlinePoll, audioFetch;
    int sessionEpoch;
    bool reconnecting,keepNetworkAwake,previousRunInBackground;
    float nextAudioFetch;
    string serverApiToken="";
    const float SlowPollInterval=1.2f;
    const int LongPollFallbackThreshold=2;

    void StartOnlineUpdates()
    {
        if(onlinePoll!=null || !(transport is NetClient net))return;
        if(!keepNetworkAwake){
            previousRunInBackground=Application.runInBackground;
            Application.runInBackground=true;
            keepNetworkAwake=true;
        }
        onlinePoll=StartCoroutine(PollOnline(net,sessionEpoch));
    }

    void StopOnlineUpdates()
    {
        sessionEpoch++;
        if(transport is NetClient net)net.CancelPoll();
        if(onlinePoll!=null)StopCoroutine(onlinePoll);
        if(audioFetch!=null)StopCoroutine(audioFetch);
        onlinePoll=audioFetch=null;
        busy=false;
        if(keepNetworkAwake){
            Application.runInBackground=previousRunInBackground;
            keepNetworkAwake=false;
        }
        SetReconnecting(false);
    }

    void SetReconnecting(bool value)
    {
        if(reconnecting && !value)ping=0;
        reconnecting=value;
        if(value)ping=float.PositiveInfinity;
    }

    IEnumerator PollOnline(NetClient net,int epoch)
    {
        // Let a successful join or create finish applying its first snapshot.
        yield return null;
        float backoff=.75f;
        int longFailures=0;
        float retryLongAfter=0;
        while(epoch==sessionEpoch && state!=null){
            State before=state;
            bool compatible=before.apiVersion>=2;
            bool wait=compatible && (longFailures<LongPollFallbackThreshold || Time.unscaledTime>=retryLongAfter);
            if(!compatible && (busy || recording)){yield return null;continue;}
            string roomCode=before.room;
            var request=new Request{action="state",room=roomCode,token=before.token,version=before.version,wait=wait};
            float sent=Time.unscaledTime;
            State reply=null;
            yield return net.Post(request,s=>reply=s);
            if(epoch!=sessionEpoch || state==null)break;
            if(state.room!=roomCode)continue;
            if(reply!=null && !reply.transportError && string.IsNullOrEmpty(reply.error)){
                SetReconnecting(false);
                backoff=.75f;
                if(wait){
                    if(reply.unchanged && Time.unscaledTime-sent<.3f)yield return new WaitForSecondsRealtime(.65f);
                    else longFailures=0;
                }
                if(!reply.unchanged && state!=null && state.room==roomCode && (compatible || !busy))
                    ApplyDuelReply(reply,"state");
                if(!wait)yield return new WaitForSecondsRealtime(SlowPollInterval);
                continue;
            }
            if(reply!=null && IsClosedSession(reply.error)){
                onlinePoll=null;
                StopOnlineUpdates();
                ResetMatch();
                transport=null;
                Toast(reply.error);
                yield break;
            }
            if(wait && ++longFailures>=LongPollFallbackThreshold)retryLongAfter=Time.unscaledTime+45;
            SetReconnecting(true);
            yield return new WaitForSecondsRealtime(backoff+UnityEngine.Random.Range(0,.25f));
            backoff=Mathf.Min(backoff*2,8);
        }
        onlinePoll=null;
    }

    static bool IsClosedSession(string error)=>
        error=="Room not found." || error=="Invalid session." || error=="Session closed." ||
        error=="The rematch was closed." || error=="The server requires a valid API token.";

    void ApplyDuelReply(State reply,string action)
    {
        var before=state;
        bool sameRoom=before!=null && before.room==reply.room;
        if(sameRoom && reply.version>0 && reply.version<=before.version)return;
        if(before!=null && !sameRoom){
            ResetMatch();
            before=null;
        }
        string id=string.IsNullOrEmpty(reply.audioId)?reply.audio:reply.audioId;
        if(sameRoom && !string.IsNullOrEmpty(id) && string.IsNullOrEmpty(reply.audio) &&
            before.audioId==id)reply.audio=before.audio;
        string incoming=(reply.kind??"").EndsWith("Voice")?
            string.Join("|",reply.room,reply.kind,reply.target,reply.voiceId,reply.step,reply.reviewing,reply.rejected):"";
        if(voiceKey!=incoming){ClearVoice();voiceKey=incoming;}
        if(reviewedAudio!=id){
            reviewedAudio=id;
            heard=false;
            nextAudioFetch=0;
            if(audioFetch!=null){StopCoroutine(audioFetch);audioFetch=null;}
        }
        if(action=="guess")selectedLetter="";
        TrackBookReply(before,reply);
        bool resume=board && Preparing && sameRoom && reply.phase=="Final" && reply.turn==reply.seat && string.IsNullOrEmpty(reply.kind);
        if(reply.guided && before!=null && (reply.turn!=before.turn || reply.phase!=before.phase) && !resume)board=false;
        if(resume)bookMessage=Tr("Your turn! Review and submit your draft.");
        store.Apply(reply,action!="state" && action!="emote");
        BookNudge(before,reply);
    }

    void TickRecordingDownload()
    {
        if(audioFetch!=null || Time.unscaledTime<nextAudioFetch || reconnecting ||
            !(transport is NetClient net) || state==null || string.IsNullOrEmpty(state.audioId) ||
            !string.IsNullOrEmpty(state.audio))return;
        audioFetch=StartCoroutine(FetchRecording(net,state,sessionEpoch));
    }

    IEnumerator FetchRecording(NetClient net,State snapshot,int epoch)
    {
        var request=new Request{action="audio",room=snapshot.room,token=snapshot.token,audioId=snapshot.audioId};
        State response=null;
        yield return net.Post(request,s=>response=s);
        audioFetch=null;
        if(epoch!=sessionEpoch || state==null || state.room!=request.room || state.audioId!=request.audioId)yield break;
        if(response==null || !string.IsNullOrEmpty(response.error)){
            nextAudioFetch=Time.unscaledTime+(response?.transportError==true?2:8);
            yield break;
        }
        state.audio=response.audio;
        if(screens.Current==ScreenManager.Page.Table && state.reviewing && !Mine)Show(ScreenManager.Page.Table);
    }
}

