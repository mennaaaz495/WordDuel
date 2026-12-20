using System;
using System.Collections;
using System.Text;
using Newtonsoft.Json;
using UnityEngine;
using UnityEngine.Networking;

public interface IDuelTransport
{
    IEnumerator Post(OnlineDuel.Request data, Action<OnlineDuel.State> receive);
}

public sealed class NetClient : IDuelTransport
{
    readonly string url, apiToken;
    readonly int timeout;
    UnityWebRequest poll;
    readonly System.Collections.Generic.HashSet<UnityWebRequest> pending=new();
    public void Close(){
        foreach(var request in new System.Collections.Generic.List<UnityWebRequest>(pending)){
            if(!request.isDone)request.Abort();
            request.Dispose();
        }
        pending.Clear();poll=null;
    }
    public static OnlineDuel.State Decode(string json){
        var s=JsonConvert.DeserializeObject<OnlineDuel.State>(json,new JsonSerializerSettings{
            MaxDepth=32,TypeNameHandling=TypeNameHandling.None,DateParseHandling=DateParseHandling.None
        });
        if(s==null || s.hand==null)return s;
        s.won??=Array.Empty<string>();s.lost??=Array.Empty<string>();
        s.words??=Array.Empty<string>();s.practice??=Array.Empty<string>();
        s.sentences??=Array.Empty<string>();s.mastered??=Array.Empty<string>();
        s.retry??=Array.Empty<string>();s.steps??=Array.Empty<string>();
        s.otherWords??=Array.Empty<string>();s.otherSentences??=Array.Empty<string>();
        s.masteryReport??=Array.Empty<string>();s.practiceReport??=Array.Empty<string>();
        s.exampleWords??=Array.Empty<string>();s.issues??=Array.Empty<LanguageIssue>();
        if(Array.Exists(s.issues,i=>i==null || i.start<0 || i.end<i.start || i.end>(s.issuesText??"").Length))
            throw new JsonSerializationException("Invalid issue range.");
        if(s.kind=="letterVoice" && s.wordLessons){
            bool arabic=s.course=="ar";
            if(!s.coach || !s.ownBook || (!arabic && s.course!="en") || !string.IsNullOrEmpty(s.soundId)
                || s.step<0 || s.step>=s.steps.Length || (arabic?s.steps.Length!=1:s.steps.Length<2 || s.steps.Length>7)
                || s.exampleWords.Length!=s.steps.Length || s.target==null || s.target.Length!=1
                || (arabic?!"ابتثجحخدذرزسشصضطظعغفقكلمنهوي".Contains(s.target):s.target[0]<'A' || s.target[0]>'Z'))
                throw new JsonSerializationException("Invalid word lesson.");
            for(int i=0;i<s.steps.Length;i++)
                if(string.IsNullOrWhiteSpace(s.steps[i]) || s.steps[i]!=s.exampleWords[i] || s.steps[i].Length>24)
                    throw new JsonSerializationException("Invalid word target.");
        }
        else if(s.kind=="letterVoice" && (s.step<0 || s.step>=s.steps.Length || (s.coach?(s.steps.Length>2 || s.exampleWords.Length!=s.steps.Length || (s.steps.Length==2 && string.IsNullOrEmpty(s.soundId))):s.steps.Length!=5)))
            throw new JsonSerializationException("Invalid phonics step.");
        return s;
    }

    public NetClient(string url,int timeout,string apiToken="")
    {
        this.url=url.TrimEnd('/');
        this.timeout=timeout;
        this.apiToken=apiToken;
    }

    public void CancelPoll()=>poll?.Abort();

    public IEnumerator Post(OnlineDuel.Request data,Action<OnlineDuel.State> receive)
    {
        bool polling=data.action=="state";
        using(var request=new UnityWebRequest(url,"POST")){
            pending.Add(request);
            if(polling)poll=request;
            try {
                request.uploadHandler=new UploadHandlerRaw(Encoding.UTF8.GetBytes(JsonConvert.SerializeObject(data)));
                request.downloadHandler=new DownloadHandlerBuffer();
                request.SetRequestHeader("Content-Type","application/json");
                if(!string.IsNullOrEmpty(apiToken))request.SetRequestHeader("Authorization","Bearer "+apiToken);
                request.timeout=polling?(data.wait?32:10):timeout;
                yield return request.SendWebRequest();
                long code=request.responseCode;
                if(code==204){
                    receive(new OnlineDuel.State{unchanged=true});
                    yield break;
                }
                OnlineDuel.State result=null;
                string json=request.downloadHandler.text;
                if(!string.IsNullOrEmpty(json)){
                    try {result=Decode(json);}
                    catch(JsonException){}
                }
                if(code==0 || code==408 || code==429 || code>=500){
                    receive(new OnlineDuel.State{
                        transportError=true,error=result?.error??request.error??"Server unavailable."
                    });
                    yield break;
                }
                bool valid=result!=null && (!string.IsNullOrEmpty(result.error) ||
                    (data.action=="teach"?!string.IsNullOrEmpty(result.teacherExplanation):
                    data.action=="leave"?result.closed:
                    data.action=="audio"?!string.IsNullOrEmpty(result.audio) && result.audioId==data.audioId:
                    result.hand!=null && !string.IsNullOrEmpty(result.token)));
                receive(valid?result:new OnlineDuel.State{error=request.error??"Invalid duel server response."});
            }finally{
                pending.Remove(request);
                if(poll==request)poll=null;
            }
        }
    }
}

