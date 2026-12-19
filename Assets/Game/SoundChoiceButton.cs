using UnityEngine;
using UnityEngine.UI;
using EchoLocation.Core;

namespace EchoLocation.Game
{
    // "Sound: Water drop" button on the settings screen. Built at runtime by cloning an existing
    // menu button (so no scene edits are needed and it keeps the same
    // look); each tap moves to the next sound, saves it, and plays a short
    // preview of the new call.
    public class SoundChoiceButton : MonoBehaviour
    {
        private Text _label;
        private AudioSource _preview;

        public static SoundChoiceButton CreateFrom(Button template, Vector2 anchoredPosition, Transform parent = null)
        {
            if (template == null) return null;
            var go = Instantiate(template.gameObject, parent != null ? parent : template.transform.parent, false);
            go.name = "SoundButton";
            var rect = go.GetComponent<RectTransform>();
            rect.anchoredPosition = anchoredPosition;
            rect.sizeDelta = new Vector2(Mathf.Max(rect.sizeDelta.x, 440f), rect.sizeDelta.y);
            var label = go.GetComponentInChildren<Text>();
            if (label != null) label.GetComponent<RectTransform>().sizeDelta = rect.sizeDelta;

            var button = go.GetComponent<Button>();
            button.onClick.RemoveAllListeners();
            var choice = go.AddComponent<SoundChoiceButton>();
            choice._label = label;
            button.onClick.AddListener(choice.Cycle);
            choice.Refresh();
            return choice;
        }

        private void Cycle()
        {
            var next = EchoSounds.Next(SoundSettings.Current);
            SoundSettings.Set(next);
            Refresh();
            PlayPreview(next);
        }

        private void Refresh()
        {
            if (_label != null) _label.text = SonarStyle.Caps(SoundSettings.Label(SoundSettings.Current));
        }

        private void PlayPreview(EchoSound sound)
        {
            if (_preview == null)
            {
                _preview = gameObject.AddComponent<AudioSource>();
                _preview.playOnAwake = false;
                _preview.spatialBlend = 0f;
                _preview.ignoreListenerPause = true;
            }
            _preview.Stop();
            if (_preview.clip != null) Destroy(_preview.clip);
            _preview.clip = EchoAudio.BuildCallClip(sound);
            _preview.volume = 0.8f;
            _preview.Play();
        }
    }
}
