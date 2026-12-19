using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace JinChengZhiNong.Dispatch
{
    // Only the merchant illustration is a drag handle. Allocation and vehicle buttons stay clickable.
    public sealed class DispatchRowDrag : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        internal Action<int> drop;
        internal int index;
        RectTransform row;
        Vector2 start, origin;
        int sibling;

        public void OnBeginDrag(PointerEventData e)
        {
            row=(RectTransform)transform.parent;
            origin=row.anchoredPosition;
            sibling=row.GetSiblingIndex();
            row.SetAsLastSibling();
            RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)row.parent,
                e.pressPosition,e.pressEventCamera,out start);
        }

        public void OnDrag(PointerEventData e)
        {
            if (!row) return;
            RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)row.parent,
                e.position,e.pressEventCamera,out var point);
            float delta=Mathf.Clamp(point.y-start.y,147*(index-3),147*index);
            row.anchoredPosition=origin+Vector2.up*delta;
        }

        public void OnEndDrag(PointerEventData e)
        {
            if (!row) return;
            int target=index+Mathf.RoundToInt((origin.y-row.anchoredPosition.y)/147);
            row.anchoredPosition=origin;
            row.SetSiblingIndex(sibling);
            row=null;
            if(target!=index)drop(target);
        }
    }
}
