using UnityEngine;
[ExecuteAlways] public class DuelZoneCaption : MonoBehaviour {
 public Transform target;
 public Camera sceneCamera;
 public bool billboard;
 public Vector3 worldOffset;
 RectTransform rect;
 void OnEnable(){rect=(RectTransform)transform; Canvas.willRenderCanvases += LateUpdate; LateUpdate();}
 void OnDisable(){ Canvas.willRenderCanvases -= LateUpdate; }
 void LateUpdate(){
 if(!target||!sceneCamera)return;
 if(billboard){
     rect.SetPositionAndRotation(target.position+worldOffset,sceneCamera.transform.rotation);
     return;
 }
 Vector3 p=sceneCamera.WorldToViewportPoint(target.TransformPoint(new Vector3(0,.035f,-.49f)));
 Vector2 anchor=new Vector2(p.x,p.y); if(rect.anchorMin!=anchor || rect.anchorMax!=anchor){rect.anchorMin=rect.anchorMax=anchor;rect.anchoredPosition=Vector2.zero;}
 }
}


