#if UNITY_EDITOR
using System.Collections;
using UnityEditor;
using UnityEngine;
public sealed partial class OnlineDuel{
    [MenuItem("Tools/Inspect Book Art #&F9")]
    static void InspectBookArt(){
        if(Application.isPlaying)FindAnyObjectByType<OnlineDuel>().StartCoroutine(InspectBookRoutine());
    }
    static IEnumerator InspectBookRoutine(){
        var duel=FindAnyObjectByType<OnlineDuel>();
        duel.next=float.PositiveInfinity;
        duel.store.Apply(JsonUtility.FromJson<State>(System.IO.File.ReadAllText("Temp/BookSkinState.json")));
        yield return new WaitForSecondsRealtime(3);
        duel.OpenBook();
        duel.ChangeDraft("CAT");
        yield return new WaitForSecondsRealtime(1);
        Debug.Assert(duel.tiles.childCount>0 && duel.Draft=="CAT" && duel.readingBook);
        EditorUtility.RequestScriptReload();
        yield return new WaitForSecondsRealtime(3);
        Debug.Assert(duel.Draft=="CAT" && duel.screens!=null && duel.readingBook);
        Debug.Log("BOOK SKIN QA: interactive book and room survived requested reload");
    }
}
#endif