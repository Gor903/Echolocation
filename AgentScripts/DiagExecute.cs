using UnityEngine;
using UnityEngine.EventSystems;
using EchoLocation.Game;

public static class DiagExecute
{
    public static string Fire()
    {
        var go = GameObject.Find("VoiceButton");
        var trig = go.GetComponent<EventTrigger>();
        var t = Object.FindAnyObjectByType<TouchUiSource>();

        string triggerInfo = "triggerSameRef=" + (trig == t.voiceButtonTrigger)
            + " entryCount=" + trig.triggers.Count;

        string before = "before=" + t.VoicePressedThisFrame;
        if (trig.triggers.Count > 0) trig.triggers[0].callback.Invoke(new BaseEventData(EventSystem.current));
        string after = "afterDirectInvoke=" + t.VoicePressedThisFrame;

        ExecuteEvents.Execute(go, new PointerEventData(EventSystem.current), ExecuteEvents.pointerDownHandler);
        string afterExecute = "afterExecuteEvents=" + t.VoicePressedThisFrame;

        return triggerInfo + " " + before + " " + after + " " + afterExecute;
    }
}
