using System;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

// Assembly-CSharp is a predefined assembly. Keep the scene's type bindings intact.
public class StateTests
{
    static Type Runtime(string type)=>Type.GetType(type+", Assembly-CSharp",true);
    static object Decode(string json)=>Runtime("NetClient").GetMethod("Decode").Invoke(null,new object[]{json});
    static object Get(object o,string name)=>o.GetType().GetField(name).GetValue(o);
    object store;
    int wins,cleared,turns,results,accepted,rejected,challenges;
    [SetUp] public void Start(){
        wins=cleared=turns=results=accepted=rejected=challenges=0;
        store=Activator.CreateInstance(Runtime("GameStateStore"));
        void Listen(string name,Delegate handler)=>store.GetType().GetEvent(name).AddEventHandler(store,handler);
        Listen("LetterWon",new Action<int,string>((i,c)=>wins++));
        Listen("LetterCleared",new Action<int,string>((i,c)=>cleared++));
        Listen("TurnChanged",new Action<int>(i=>turns++));
        void StateEvent(string name,Action<object> callback){
            var e=store.GetType().GetEvent(name);
            e.AddEventHandler(store,Delegate.CreateDelegate(e.EventHandlerType,callback.Target,callback.Method));
        }
        StateEvent("GameOver",s=>results++);
        StateEvent("SubmissionAccepted",s=>accepted++);
        StateEvent("SubmissionRejected",s=>rejected++);
        StateEvent("PendingChallengeStarted",s=>challenges++);
    }
    void Apply(string json)=>store.GetType().GetMethod("Apply").Invoke(store,new object[]{Decode(json),false});
    [Test] public void NestedFields(){
        var s=Decode(@"{""hand"":[],""steps"":[""Ra"",""Re""],""issues"":[{""choices"":[""is""],""type"":""order""}],""yourStats"":{""score"":14}}");
        Assert.AreEqual("Re",((string[])Get(s,"steps"))[1]);
        Assert.AreEqual("is",((string[])Get(((Array)Get(s,"issues")).GetValue(0),"choices"))[0]);
        Assert.AreEqual(14,Get(Get(s,"yourStats"),"score"));
        Assert.IsEmpty((Array)Get(s,"lost"));
    }
    [Test] public void ReplayedAndOutOfOrderSnapshots(){
        const string initial=@"{""room"":""r"",""hand"":[],""version"":1,""won"":[""O""],""lost"":[""R"",""R""]}";
        const string update=@"{""room"":""r"",""hand"":[],""version"":2,""won"":[""O"",""O""],""lost"":[""R""],""turn"":1,""accepted"":1,""rejected"":1}";
        Apply(initial);Assert.AreEqual(0,wins);
        Apply(update);Apply(initial);Apply(update);
        Assert.AreEqual(1,wins);Assert.AreEqual(1,cleared);Assert.AreEqual(2,turns);
        Assert.AreEqual(1,accepted);Assert.AreEqual(1,rejected);
        Apply(@"{""room"":""new"",""hand"":[],""version"":1,""won"":[""X"",""Y"",""Z""]}");
        Assert.AreEqual(1,wins);
    }
    [Test] public void ChallengeAndVictory(){
        Apply(@"{""hand"":[],""kind"":""wordVoice"",""voiceId"":""1""}");
        Apply(@"{""hand"":[],""kind"":""wordVoice"",""voiceId"":""2""}");
        Apply(@"{""hand"":[],""phase"":""Result""}");
        Apply(@"{""hand"":[],""phase"":""Result""}");
        Assert.AreEqual(2,challenges);Assert.AreEqual(1,results);
    }
    [Test] public void BadStepIsRejected(){
        Assert.Throws<TargetInvocationException>(()=>Decode(@"{""hand"":[],""kind"":""letterVoice"",""step"":5,""steps"":[]}"));
    }
    [TestCase(true)] [TestCase(false)] public void KeysInsidePanel(bool touch){
        var method=Runtime("OnlineDuel").GetMethod("LetterRect");
        for(int i=0;i<26;i++){
            var rect=(Rect)method.Invoke(null,new object[]{i,touch});
            Assert.Greater(rect.xMin,4);Assert.Less(rect.xMax,touch?686:536);
            Assert.Less(rect.yMax,touch?525:500);
        }
    }
    [Test] public void Streak(){
        var p=Activator.CreateInstance(Runtime("DuelProfile"));
        void Day(int day)=>p.GetType().GetMethod("CountDay").Invoke(p,new object[]{day});
        Day(50);Day(50);Day(51);Assert.AreEqual(2,Get(p,"streak"));
        Day(53);Assert.AreEqual(1,Get(p,"streak"));
    }
}
