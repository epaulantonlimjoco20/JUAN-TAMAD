using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace AntingAnting
{
    public sealed class ComicStripInput : MonoBehaviour, IPointerDownHandler, IPointerUpHandler,
        IInitializePotentialDragHandler, IDragHandler, ICancelHandler
    {
        const float HoldSeconds = 1f;
        Func<bool> canRead;
        Action<int> turn;
        Action skip;
        int? pointer;
        float downAt;
        Vector2 origin;
        int direction;

        internal void Bind(Func<bool> canRead, Action<int> turn, Action skip)
        {
            this.canRead = canRead;
            this.turn = turn;
            this.skip = skip;
        }

        public void OnPointerDown(PointerEventData e)
        {
            if (pointer.HasValue || e.button != PointerEventData.InputButton.Left || !canRead()) return;
            pointer = e.pointerId;
            downAt = Time.unscaledTime;
            origin = e.position;
            direction = origin.x < Screen.width * .5f ? -1 : 1;
        }

        public void OnInitializePotentialDrag(PointerEventData e) => e.useDragThreshold = false;

        public void OnDrag(PointerEventData e)
        {
            if (pointer == e.pointerId && Moved(e.position)) Cancel();
        }

        public void OnPointerUp(PointerEventData e)
        {
            if (pointer != e.pointerId) return;
            Cancel();
            if (!canRead() || Moved(e.position) || FingerControl.WasCanceled(e)) return;
            if (Time.unscaledTime - downAt >= HoldSeconds) skip();
            else turn(direction);
        }

        void Update()
        {
            if (!pointer.HasValue) return;
            if (!canRead()) { Cancel(); return; }
            if (Time.unscaledTime - downAt < HoldSeconds) return;
            Cancel();
            skip();
        }

        bool Moved(Vector2 position)
        {
            float slop = Mathf.Max(14, Mathf.Min(Screen.width, Screen.height) * .025f);
            return (position - origin).sqrMagnitude > slop * slop;
        }

        public void OnCancel(BaseEventData e) => Cancel();
        void OnDisable() => Cancel();
        internal void Cancel() => pointer = null;
    }
}
