using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.InputSystem.Controls;

namespace AntingAnting
{
    public sealed class FingerControl : MonoBehaviour,IPointerDownHandler,IDragHandler,IPointerUpHandler,ICancelHandler,ICanvasRaycastFilter,IInitializePotentialDragHandler
    {
        public ChronicleInput input; public string action; public UnityEngine.UI.Image face;
        public RectTransform knob,hit;
        int owner=int.MinValue;
        Vector2 origin;
        Color idle;
        TouchControl contact;
        int touchId;
        // If Android cancels a gesture or a touchscreen disappears without an
        // EventSystem pointer-up, release just that contact after UI dispatch.
        void LateUpdate()
        {
            if(contact!=null && (!contact.device.added || contact.touchId.ReadValue()!=touchId ||
                                 !contact.press.isPressed))Release(true);
        }
        public void OnInitializePotentialDrag(PointerEventData e) => e.useDragThreshold=false;
        public bool IsRaycastLocationValid(Vector2 point,Camera camera) => Contains(hit ? hit : (RectTransform)transform,point,camera);
        public static bool Contains(RectTransform rect,Vector2 point,Camera camera)
        {
            return RectTransformUtility.ScreenPointToLocalPointInRectangle(rect,point,camera,out var local)
                && (local-rect.rect.center).sqrMagnitude<=rect.rect.width*rect.rect.width*.25f;
        }
        public void OnCancel(BaseEventData e) => Release(true);
        void OnApplicationFocus(bool focused){if(!focused)Release(true);}
        void OnApplicationPause(bool paused){if(paused)Release(true);}
        public void OnPointerDown(PointerEventData e)
        {
            if(e.button!=PointerEventData.InputButton.Left || owner!=int.MinValue ||
               !RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)transform,e.position,e.pressEventCamera,out origin) ||
               !input.Down(action,e.pointerId))return;
            owner=e.pointerId;idle=face.color;
            if(e is ExtendedPointerEventData finger && finger.device is Touchscreen screen)
            {
                touchId=finger.touchId;
                foreach(var touch in screen.touches)
                    if(touch.touchId.ReadValue()==touchId && touch.press.isPressed){contact=touch;break;}
            }
            if(action=="Move")origin=Vector2.zero;
            face.color=idle*new Color(.88f,.72f,.52f,1);OnDrag(e);
        }
        public void OnDrag(PointerEventData e)
        {
            if(owner!=e.pointerId || !knob)return;
            var rect=(RectTransform)transform;
            if(!RectTransformUtility.ScreenPointToLocalPointInRectangle(rect,e.position,e.pressEventCamera,out var p))return;
            // Keep the original travel distance after enlarging the stick artwork.
            var v=(p-origin)/(rect.rect.width*.5f/ControlPlacement.Enlargement(action));
            input.Drag(action,owner,v);
            if(knob)knob.anchoredPosition=Vector2.ClampMagnitude(v,1)*rect.rect.width*.24f;
        }
        public void OnPointerUp(PointerEventData e)
        {
            if(e.pointerId!=owner)return;
            bool canceled=WasCanceled(e);
            if(action=="Attack" && !canceled)OnDrag(e);
            Release(canceled);
        }
        internal static bool WasCanceled(PointerEventData e)
        {
            if(e is ExtendedPointerEventData finger && finger.device is Touchscreen screen)
            {
                foreach(var touch in screen.touches)
                    if(touch.touchId.ReadValue()==finger.touchId)
                        return touch.phase.ReadValue()==UnityEngine.InputSystem.TouchPhase.Canceled;
            }
            return false;
        }
        void OnDisable(){Release(true);}
        void Release(bool canceled)
        {
            if(owner==int.MinValue)return;
            input?.Up(action,owner,canceled);
            owner=int.MinValue;
            contact=null;
            if(face)face.color=idle;
            if(knob)knob.anchoredPosition=Vector2.zero;
        }
    }
}
