using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEditor.SceneManagement;

public class LibraryTests
{
    const string ScenePath="Assets/Scenes/WordDuelLibrary3D.unity";
    [Test]
    public void EnglishLessonsDecodeEachWordAndLoadBothClips(){
        var decode=Runtime("NetClient").GetMethod("Decode");
        var rows=Resources.Load<TextAsset>("EnglishLessons").text.Split('\n').Where(x=>x.Trim()!="").Select(x=>x.Trim().Split('|')).GroupBy(x=>x[0]).ToArray();
        Assert.AreEqual(26,rows.Length);
        foreach(var group in rows){
            if(!"AEIOU".Contains(group.Key))Assert.IsTrue(Resources.Load<AudioClip>("CardSounds/initial_"+group.Key));
            var words=group.Select(row=>row[1]).ToArray();
            var list="[\""+string.Join("\",\"",words)+"\"]";
            int i=0;
            foreach(var row in group){
                Assert.IsTrue(Resources.Load<AudioClip>("CardSounds/"+row[3]),row[3]);
                Assert.IsTrue(Resources.Load<AudioClip>("PhonicsWords/"+row[1]),row[1]);
                var json="{\"hand\":[],\"coach\":true,\"ownBook\":true,\"wordLessons\":true,\"course\":\"en\",\"kind\":\"letterVoice\",\"target\":\""+group.Key+"\",\"step\":"+i+",\"steps\":"+list+",\"exampleWords\":"+list+"}";
                Assert.AreEqual(i++,Field(decode.Invoke(null,new object[]{json}),"step"));
            }
        }
    }
    static Type Runtime(string name)=>Type.GetType(name+", Assembly-CSharp",true);
    static object Field(object o,string name)=>o.GetType().GetField(name,BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance).GetValue(o);
    static object Call(object o,string name,params object[] args)=>o.GetType().GetMethod(name,BindingFlags.NonPublic|BindingFlags.Public|BindingFlags.Instance).Invoke(o,args);
    [Test] public void SceneWiring(){
        var scene=EditorSceneManager.OpenPreviewScene(ScenePath);
        try{
            var controller=scene.GetRootGameObjects().SelectMany(root=>root.GetComponentsInChildren(Runtime("OnlineDuel"),true)).Single();
            void Bound(string name,int count){
                var fields=(Array)Field(controller,name);
                Assert.AreEqual(count,fields.Length,name);
                foreach(UnityEngine.Object item in fields)Assert.IsTrue(item!=null,name);
            }
            Bound("alphabet",26);Bound("nearCards",4);Bound("farCards",4);Bound("stack",16);
            Assert.IsNotNull(Resources.Load("DuelSettings"));
            Assert.IsNotNull(Resources.Load("DuelMixer"));
            Assert.IsNotNull(Resources.Load("DuelLocale/NotoSansArabic-Regular"));
        }finally{EditorSceneManager.ClosePreviewScene(scene);}
    }
    [TestCase("es",27)] [TestCase("ar",28)] [TestCase("zh",28)]
    public void CourseAssets(string course,int count){
        var model=Runtime("DuelCourse");
        model.GetMethod("Load").Invoke(null,null);
        string alphabet=(string)model.GetMethod("Alphabet").Invoke(null,new object[]{course});
        Assert.AreEqual(count,alphabet.Distinct().Count());
        var font=Resources.Load<Font>("DuelLocale/DuelHanzi");
        if(course=="zh")foreach(char c in alphabet+"中文")Assert.IsTrue(font.HasCharacter(c),c.ToString());
        foreach(char card in alphabet){
            Assert.IsTrue(Resources.Load<Texture2D>("CourseCards/"+course+"/"+card),card.ToString());
            var words=(string[])model.GetMethod("Words").Invoke(null,new object[]{course,card.ToString()});
            Assert.AreEqual(5,words.Length);
            foreach(string word in words){
                Assert.IsTrue(Resources.Load<AudioClip>("CourseSpeech/"+course+"/"+(word=="con"?"con_":word)),word);
                string sentence=(string)model.GetMethod("Sentence").Invoke(null,new object[]{course,word});
                string[] pieces=(string[])model.GetMethod("SentenceTiles").Invoke(null,new object[]{course,sentence});
                Assert.AreEqual(sentence,string.Join(course=="zh"?"":" ",pieces));
            }
        }
    }
    [Test] public void GuidedGlossary(){
        var lines=Resources.Load<TextAsset>("DuelLocale/WordTranslations").text.Trim().Split('\n');
        var keys=lines.Select(row=>row.Split('|')[0]).ToArray();
        foreach(var row in Resources.Load<TextAsset>("BuildWords").text.Trim().Split('\n')){
            var fields=row.Split('|');Assert.Contains(fields[0]+fields[1],keys);
        }
        foreach(var line in lines){
            var fields=line.Trim().Split('|');
            Assert.AreEqual(6,fields.Length);
            for(int i=1;i<=4;i++)Assert.IsNotEmpty(fields[i]);
            string code=fields[0].Substring(0,2),w=fields[0].Substring(2);
            var audio=code=="en"?Resources.Load<AudioClip>("PhonicsWords/"+w)??Resources.Load<AudioClip>("StudyEnglish/"+w):
                Resources.Load<AudioClip>("CourseSpeech/"+code+"/"+(w=="con"?"con_":w));
            Assert.IsTrue(audio,w);
        }
    }
    [Test] public void MenuTablesAndGlyphs(){
        var table=Resources.Load<TextAsset>("DuelLocale/UITranslations").text;
        var glossary=Resources.Load<TextAsset>("DuelLocale/WordTranslations").text;
        var font=Resources.Load<Font>("DuelLocale/DuelHanzi");
        foreach(var c in (table+glossary+"简体中文").Where(c=>c>='一' && c<='鿿').Distinct())
            Assert.IsTrue(font.HasCharacter(c),c.ToString());
        foreach(var row in table.Trim().Split('\n')){
            var cells=row.Split('\t');
            Assert.AreEqual(3,cells.Length);
            foreach(var cell in cells)Assert.IsNotEmpty(cell);
        }
    }
    [Test] public void AzureStarScale(){
        var method=Runtime("OnlineDuel").GetMethod("TrialStars",BindingFlags.Static|BindingFlags.NonPublic);
        int Stars(int score)=>(int)method.Invoke(null,new object[]{score});
        CollectionAssert.AreEqual(new[]{1,1,2,2,3,3,4,4,5,5},new[]{0,39,40,59,60,74,75,89,90,100}.Select(Stars).ToArray());
    }
    [Test] public void EnglishInsideArabic(){
        var shape=Runtime("DuelLocale").GetMethod("ShapeLine");
        var result=(string)shape.Invoke(null,new object[]{"كود A1B2C3D4"});
        StringAssert.Contains("A1B2C3D4",result);
    }
    [UnityTest] public IEnumerator BatchLibrarySmoke(){
        if(!Application.isBatchMode)Assert.Ignore("Run in batch mode to avoid replacing an open scene.");
        EditorSceneManager.OpenScene(ScenePath);
        yield return new EnterPlayMode();
        yield return null;
        var duel=GameObject.FindObjectsByType(Runtime("OnlineDuel"),FindObjectsSortMode.None).Single();
        var page=Runtime("ScreenManager+Page");
        void Show(string p)=>Call(duel,"Show",Enum.Parse(page,p));
        void Active(string name)=>Assert.IsNotNull(GameObject.Find(name),name);
        Call(duel,"StartTutorial");Active("Scripted practice table");
        for(int i=1;i<7;i++){Call(duel,"ChangeLesson",1);Active("Highlighted exercise");}
        Show("MainMenu");Active("Choose learning language");
        void Press(string name){
            var button=GameObject.Find(name).GetComponents<Component>().Single(c=>c.GetType().FullName=="UnityEngine.UI.Button");
            var click=button.GetType().GetProperty("onClick").GetValue(button);
            click.GetType().GetMethod("Invoke",Type.EmptyTypes).Invoke(click,null);
        }
        Press("Choose learning language");
        foreach(var code in new[]{"en","es","ar","zh"})Active("Learn "+code);
        Press("Back");Active("Choose learning language");
        Show("Settings");Active("Master slider");
#if UNITY_EDITOR_WIN
        Assert.IsNull(Field(duel,"trialSession"));
        Assert.IsNull(GameObject.Find("Azure trial"));
        Assert.IsNull(GameObject.Find("Lingolix trial"));
#endif
        var tab=Runtime("OnlineDuel+SettingsSection");
        foreach(string name in new[]{"Cards","Display","Game"}){
            duel.GetType().GetField("settingsSection",BindingFlags.Instance|BindingFlags.NonPublic).SetValue(duel,Enum.Parse(tab,name));
            Show("Settings");
            if(name=="Display"){
                var selection=duel.GetType().GetField("selectedCourse",BindingFlags.Instance|BindingFlags.NonPublic);
                selection.SetValue(duel,"en");
                foreach(var item in new[]{"es|conejo|Ajustes","ar|أرنب|الإعدادات","zh|兔子|设置","en|animal with long ears|Settings"}){
                    var parts=item.Split('|');
                    Press("Menu language "+parts[0]);
                    Assert.AreEqual("en",selection.GetValue(duel));
                    Assert.AreEqual(parts[1],Call(duel,"Meaning","rabbit"));
                    if(parts[0]=="ar")Assert.AreEqual("تفاحة",Call(duel,"Meaning","apple"));
                    var locale=Field(duel,"locale");
                    Assert.AreEqual(parts[2],Call(locale,"Get","Settings"));
                }
                selection.SetValue(duel,"ar");Assert.AreEqual("moon",Call(duel,"Meaning","قمر"));
                selection.SetValue(duel,"es");Assert.AreEqual("water",Call(duel,"Meaning","agua"));
                selection.SetValue(duel,"zh");Assert.AreEqual("shuǐ · water",Call(duel,"Meaning","水"));
                selection.SetValue(duel,"en");
            }
        }
        Active("Duel server address");
        Show("Profile");Active("Daily streak");
        Show("MainMenu");duel.GetType().GetField("selectedCourse",BindingFlags.Instance|BindingFlags.NonPublic).SetValue(duel,"en");Call(duel,"Send","solo","","");
        var end=Time.realtimeSinceStartup+30;
        while((bool)Field(duel,"busy") && Time.realtimeSinceStartup<end)yield return null;
        yield return null;
        Assert.IsTrue((bool)Field(duel,"choosing"));
        var probe=Activator.CreateInstance(Runtime("OnlineDuel+State"));
        void Put(string key,object value)=>probe.GetType().GetField(key).SetValue(probe,value);
        Put("course","en");Put("won",new[]{"C","A","T"});Put("availableWon",new[]{"C","A","T"});Put("minimum",3);
        Assert.AreEqual("cat",Call(duel,"Discovery",probe));
        Put("words",new[]{"cat"});Assert.AreEqual("sentences",Call(duel,"BookStep",probe));
        Put("sentences",new[]{"I see a cat."});Assert.AreEqual("story",Call(duel,"BookStep",probe));
        var keys=(Array)Field(duel,"keys");
        Assert.AreEqual(26,keys.Length);
        foreach(Component key in keys)Assert.IsTrue(key && key.gameObject.activeInHierarchy);
        Call(duel,"ToggleRules");Active("Rules overlay");Call(duel,"CloseRules");
        Active("Book shortcut");
        Press("Book shortcut");
        Assert.IsFalse((bool)Field(duel,"board"));
        var local=Field(duel,"transport");
        Call(local,"StartLetterPractice","R");
        Call(duel,"ApplyDuelReply",Call(local,"View"),"guess");
        var afterMiss=Call(local,"View");
        var targets=new[]{"rabbit","red","rip","rock","rush"};
        CollectionAssert.AreEqual(targets,(string[])Field(afterMiss,"steps"));
        CollectionAssert.AreEqual(targets,(string[])Field(afterMiss,"exampleWords"));
        Active("Listening stage");Assert.IsNull(GameObject.Find("Pronunciation source"));
        var stages=new System.Collections.Generic.List<string>();
        end=Time.realtimeSinceStartup+14;
        while((int)Field(duel,"demoStep")>=0 && Time.realtimeSinceStartup<end){
            var label=Field(duel,"listenText");
            string value=(string)label.GetType().GetProperty("text").GetValue(label);
            if(!stages.Contains(value))stages.Add(value);
            yield return null;
        }
        CollectionAssert.AreEqual(new[]{"R","ra","rabbit"},stages);
        foreach(string word in targets){
            string id="PhonicsWords/"+word;
            Assert.AreEqual(0,(int)Field(local,"turn"));
            Assert.AreEqual("",(string)Field(local,"soundId"));
            yield return null;
            Call(duel,"StopExample");
            var clip=Resources.Load<AudioClip>(id);
            Assert.IsTrue(clip,id);
            var samples=new float[clip.samples*clip.channels];
            Assert.IsTrue(clip.GetData(samples,0));
            var pcm=Runtime("DuelVoicePcm");
            var bytes=(byte[])pcm.GetMethod("Encode").Invoke(null,new object[]{samples,clip.channels,clip.frequency,clip.samples});
            Assert.IsNull(pcm.GetMethod("Prepare").Invoke(null,new object[]{bytes}));
            duel.GetType().GetField("draftWav",BindingFlags.Instance|BindingFlags.NonPublic).SetValue(duel,Convert.ToBase64String(bytes));
            yield return (IEnumerator)Call(duel,"RateTake");
            Call(duel,"TickPhonics");
            Assert.GreaterOrEqual((int)Field(duel,"practiceGrade"),3,id);
            Active("Practice rating");Active("Re-record");Active("Play my recording");
            Active(word=="rush"?"Finish practice":"Next · word");
            Call(duel,"SubmitVoice");
            end=Time.realtimeSinceStartup+30;
            while((bool)Field(duel,"busy") && Time.realtimeSinceStartup<end)yield return null;
            yield return null;
        }
        Assert.AreEqual(1,(int)Field(local,"turn"));
        Assert.AreEqual(1,(int)Field(local,"roundUsed"));
        Call(duel,"Leave");
        yield return null;
        Active("Play vs Computer");
        foreach(string code in new[]{"es","ar","zh"}){
            duel.GetType().GetField("selectedCourse",BindingFlags.NonPublic|BindingFlags.Instance).SetValue(duel,code);
            Call(duel,"StartTutorial");
            for(int i=1;i<7;i++){Call(duel,"ChangeLesson",1);Active("Highlighted exercise");}
            Show("MainMenu");
            Call(duel,"Send","solo","","");
            end=Time.realtimeSinceStartup+60;
            while((bool)Field(duel,"busy") && Time.realtimeSinceStartup<end)yield return null;
            yield return null;
            Assert.IsTrue((bool)Field(duel,"choosing"),code);
            Assert.AreEqual(code=="es"?27:28,((Array)Field(duel,"keys")).Length);
            Call(duel,"SelectLetter",code=="es"?14:27,false);
            Call(duel,"Ask");
            while((bool)Field(duel,"busy") && Time.realtimeSinceStartup<end)yield return null;
            yield return null;
            Assert.IsFalse((bool)Field(duel,"busy"));
            var server=Field(duel,"transport");
            var tile=code=="es"?"SOL":code=="ar"?"قمر":"山水";
            Call(server,"InspectMove","Give",tile);
            Call(duel,"ApplyDuelReply",Call(server,"InspectMove","Skip",""),"state");
            var snapshot=Call(server,"View");
            Assert.IsNotNull(Call(duel,"Discovery",snapshot),code);
            Assert.AreEqual("Open book · Build a word",Call(duel,"BookAction",snapshot));
            Active("Book shortcut");Press("Book shortcut");
            Active("Manuscript");Active("Hint");Active("Next clue");
            Press("Hint");Press("Hint");
            Assert.AreEqual(2,Field(duel,"hintDepth"));
            var hint=(string)Field(duel,"hintTarget");
            Assert.IsNotEmpty((string)Call(duel,"Meaning",hint));
            Assert.IsTrue(Resources.Load<AudioClip>("CourseSpeech/"+code+"/"+(hint=="con"?"con_":hint)));
            yield return null;
            var form=Runtime("DuelCourse");
            var word=code=="es"?"sol":code=="ar"?"قمر":"山水";
            var sentence=(string)form.GetMethod("Sentence").Invoke(null,new object[]{code,word});
            var players=(Array)Field(server,"players");
            var own=players.GetValue(0);
            ((IList)Field(own,"words")).Add(word);
            Call(duel,"ApplyDuelReply",Call(server,"View"),"state");
            Call(duel,"OpenBook");Assert.AreEqual("words",Field(duel,"chapter"));
            Call(duel,"Tab","words",true);Active("Record this word");
            Call(duel,"Tab","sentences",false);Active("Submit sentence");yield return null;
            ((IList)Field(own,"sentences")).Add(sentence);
            Call(duel,"ApplyDuelReply",Call(server,"View"),"state");
            Call(duel,"Tab","story",false);Active("Submit story");Active("Writing guide");yield return null;
            Call(duel,"BackFromBook");
            object Current()=>Field(duel,"store").GetType().GetProperty("Current").GetValue(Field(duel,"store"));
            void Set(object o,string name,object value)=>o.GetType().GetField(name).SetValue(o,value);
            var waiting=Current();
            Set(waiting,"solo",false);Set(waiting,"turn",1-(int)Field(waiting,"seat"));
            Show("Table");Active("Quick practice");
            string missed=(string)Field(duel,"quizWord");
            Press("Practice choice");
            for(int q=0;q<3;q++){
                Press("Practice match");Active("Next practice");Press("Next practice");
                if(q<2)Assert.AreNotEqual(missed,Field(duel,"quizWord"));
            }
            Assert.AreEqual(missed,Field(duel,"quizWord"));
            Press("Prepare draft");Call(duel,"Tab","sentences",false);
            Call(duel,"ChangeDraft",sentence);
            Assert.IsFalse((bool)duel.GetType().GetProperty("CanSubmitBook",BindingFlags.NonPublic|BindingFlags.Instance).GetValue(duel));
            Call(duel,"SubmitDraft");Assert.IsFalse((bool)Field(duel,"busy"));
            var ready=Call(server,"View");
            Set(ready,"solo",false);Set(ready,"turn",Field(ready,"seat"));Set(ready,"version",(long)Field(waiting,"version")+1);
            Call(duel,"ApplyDuelReply",ready,"state");
            Assert.AreEqual(sentence,duel.GetType().GetProperty("Draft",BindingFlags.NonPublic|BindingFlags.Instance).GetValue(duel));
            Assert.IsTrue((bool)Field(duel,"board"));
            Assert.IsTrue((bool)duel.GetType().GetProperty("CanSubmitBook",BindingFlags.NonPublic|BindingFlags.Instance).GetValue(duel));
            Set(ready,"solo",true);
            Call(duel,"BackFromBook");
            Call(duel,"Leave");yield return null;
        }
        yield return new ExitPlayMode();
    }
}
