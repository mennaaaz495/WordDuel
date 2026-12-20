using System;
using System.Collections.Generic;
using UnityEngine;
using TMPro;
using static ScreenManager;

public sealed partial class OnlineDuel {
    string selectedCourse="en";
    internal string Course=>state==null?selectedCourse:DuelCourse.Code(state.course);
    bool Learning=>Course!="en";
    string Symbols=>DuelCourse.Alphabet(Course);
    TMP_FontAsset hanzi;
    readonly Dictionary<string,Material[]> courseMaterials=new Dictionary<string,Material[]>();
    internal Material[] LanguageFace(string tile){
        string id=Course+"/"+tile;
        if(courseMaterials.TryGetValue(id,out var result))return result;
        result=(Material[])cardMaterials[0].Clone();
        result[0]=new Material(result[0]);
        result[0].SetTexture("_BaseMap",Resources.Load<Texture2D>("CourseCards/"+id));
        courseMaterials[id]=result;
        return result;
    }
    readonly Dictionary<string,string[]> meanings=new Dictionary<string,string[]>();
    void LoadGlossary(){
        if(meanings.Count!=0)return;
        foreach(string file in new[]{"WordTranslations","BookMeanings"})
        foreach(var line in Resources.Load<TextAsset>("DuelLocale/"+file).text.Trim().Split('\n')){
            var fields=line.Trim().Split('|');
            if(fields.Length==6)meanings[fields[0]]=fields;
        }
    }
    string Meaning(string word){
        LoadGlossary();
        if(string.IsNullOrWhiteSpace(word) || !meanings.TryGetValue(Course+word.Trim().ToLowerInvariant(),out var entry))return "";
        string translation=entry[locale.MeaningColumn];
        if(Course==locale.Language && Course!="en")return entry[5].Length>0?entry[5]:entry[1];
        return (entry[5].Length>0?entry[5]+" · ":"")+translation;
    }
    string CourseTitle(string code)=>Tr(code=="ar"?"Arabic":code=="zh"?"Mandarin Chinese":code=="es"?"Spanish":"English");
    void LanguageMenuButton(float x,float y,float w,float h){
        var b=Btn(panel,Tr("Choose learning language · {0}",CourseTitle(Course)),x,y,w,h,()=>Show(Page.Languages),primary:true);
        b.name="Choose learning language";
    }
    void LanguageMenu(){
        Label(panel,"What do you want to learn?",46,38,828,62,40,settings.gold);
        Label(panel,"This changes the cards, pronunciation and book.",48,104,824,53,27);
        for(int i=0;i<4;i++){
            string c=DuelCourse.Codes[i];
            bool active=c==Course;
            float x=45+(Arabic?1-i%2:i%2)*425,y=176+(i/2)*176;
            var b=Btn(panel,"",x,y,405,158,()=>ChooseCourse(c),primary:active);
            b.name="Learn "+c;
            Label(b.transform,CourseTitle(c),12,8,381,54,32);
            string sample=c=="en"?"A  B  C  ·  cat":c=="ar"?"العربية  ·  كتاب":c=="es"?"Español  ·  árbol":"中文  ·  水";
            Label(b.transform,sample,12,64,381,45,26,settings.cream,true);
            Label(b.transform,active?"Selected":"Choose",12,110,381,38,21,settings.gold);
        }
        Label(panel,"Menu language is under Settings · Display.",37,536,846,51,23);
        Btn(panel,"Back",240,604,440,70,MenuAgain);
    }
    void ChooseCourse(string code){
        if(state!=null){Toast("Change the learning language before a match.");return;}
        selectedCourse=code;
        if(settingsFrom==Page.Tutorial){lesson=practiceVowel=0;practiceSelection=practiceWord=practiceFeedback="";practiceWin=modelPlayed=practicedPhonics=false;}
        selectedLetter="";
        PlayerPrefs.SetString("DuelCourse",code);PlayerPrefs.Save();
        if(screens.Current==Page.Languages){MenuAgain();return;}
        Show(Page.Settings);
    }
    void CoursePicker(){
        Label(panel,"Learning language",36,352,468,40,24,settings.gold);
        for(int i=0;i<4;i++){
            string c=DuelCourse.Codes[i];
            Btn(panel,DuelCourse.Name(c),36+i*118,398,112,58,()=>ChooseCourse(c),Course==c?lit:key,content:true);
        }
        Label(panel,DeckDescription(selectedDeckSize,weighted),36,458,468,60,21,settings.gold);
        Label(panel,Learning?"Use won tiles for writing. Build and record lost words separately.":"Host settings apply to new rooms. Book turns always alternate.",35,520,470,92,21);
    }
    string DeckName(int size)=>DuelCourse.Name(Course)+" · "+(size==26?Symbols.Length:2*Symbols.Length);
    AudioClip LessonSound(string word){
        if(string.IsNullOrEmpty(word))return null;
        if(Learning)return Resources.Load<AudioClip>("CourseSpeech/"+Course+"/"+(word=="con"?"con_":word));
        return Resources.Load<AudioClip>("PhonicsWords/"+word)??Resources.Load<AudioClip>("StudyEnglish/"+word);
    }
}
