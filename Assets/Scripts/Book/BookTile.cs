using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public sealed class BookTile : MonoBehaviour,IBeginDragHandler,IDragHandler,IEndDragHandler
{
    public RectTransform page,slots;
    public Camera view;
    public Action<int> drop;
    public Func<Vector2,int> slotIndex;
    RectTransform ghost;
    public void OnBeginDrag(PointerEventData e){
        e.eligibleForClick=false;
        ghost=Instantiate((RectTransform)transform,page);
        foreach(var graphic in ghost.GetComponentsInChildren<Graphic>())graphic.raycastTarget=false;
        ghost.SetAsLastSibling();OnDrag(e);
    }
    public void OnDrag(PointerEventData e){
        if(ghost && RectTransformUtility.ScreenPointToWorldPointInRectangle(page,e.position,view,out var p))ghost.position=p;
    }
    public void OnEndDrag(PointerEventData e){
        if(!ghost)return;
        Destroy(ghost.gameObject);
        if(!RectTransformUtility.RectangleContainsScreenPoint(slots,e.position,view))return;
        RectTransformUtility.ScreenPointToLocalPointInRectangle(slots,e.position,view,out var point);
        drop(slotIndex(new Vector2(point.x-slots.rect.xMin,slots.rect.yMax-point.y)));
    }
}
