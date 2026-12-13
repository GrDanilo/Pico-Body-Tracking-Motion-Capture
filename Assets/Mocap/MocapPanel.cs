using UnityEngine;
using UnityEngine.UI;
using TMPro;

namespace PicoMocap
{
    public sealed class MocapPanel : MonoBehaviour
    {
        MocapRecorder recorder;
        TextMeshProUGUI title, rate, state, timer, tracking;
        Button start, stop, edit, toggle;
        RectTransform panel, keyboard;
        int fps = 60;
        int lastSecond = -1;
        int lastTracking = -1;
        static readonly Color Slate = new Color32(47, 66, 94, 255);
        static readonly Color Blue = new Color32(0, 115, 218, 255);

        public void Build(MocapRecorder capture)
        {
            recorder = capture;
            foreach (Transform child in transform) child.gameObject.SetActive(false);
            var menu = (RectTransform)transform;
            GetComponent<LayoutGroup>().enabled = false;
            menu.sizeDelta = new Vector2(335, 258);
            menu.anchoredPosition = new Vector2(170, -132);
            menu.SetAsLastSibling();
            panel = Box(menu, "Motion Capture", 0, 0, 668, 514);
            panel.localScale = Vector3.one * .5f;
            panel.gameObject.AddComponent<Image>().color = new Color32(16, 29, 50, 245);
            Label(panel, "Motion Capture", -130, 208, 360, 36).fontStyle = FontStyles.Bold;
            timer = Label(panel, "00:00", 204, 208, 200, 36);
            Label(panel, "Animation Name", -170, 127, 280, 28);
            edit = Key(panel, "Take", 130, 127, 355, Slate, () => keyboard.gameObject.SetActive(true));
            title = edit.GetComponentInChildren<TextMeshProUGUI>(true);
            Label(panel, "Recording FPS", -170, 55, 280, 28);
            toggle = Key(panel, "60 FPS", 130, 55, 355, Slate, () =>
            {
                fps = fps == 60 ? 30 : 60;
                rate.text = fps + " FPS";
            });
            rate = toggle.GetComponentInChildren<TextMeshProUGUI>(true);
            tracking = Label(panel, "", 0, -17, 630, 24);
            start = Key(panel, "Start Recording", -157, -96, 296, Blue,
                () => recorder.Begin(title.text, fps));
            stop = Key(panel, "Stop Recording", 157, -96, 296, new Color32(193, 50, 73, 255), recorder.Stop);
            state = Label(panel, "", 0, -192, 610, 25, 100);

            keyboard = Box(panel, "Name keyboard", 0, -91, 660, 322);
            keyboard.gameObject.AddComponent<Image>().color = new Color32(16, 29, 50, 255);
            int i = 0;
            foreach (char c in "1234567890QWERTYUIOPASDFGHJKL_ZXCVBNM-")
            {
                Key(keyboard, c.ToString(), -279 + i % 10 * 62, 123 - i / 10 * 62, 57, Slate,
                    () => { if (title.text.Length < 24) title.text += c; });
                i++;
            }
            Key(keyboard, "Clear", -210, -125, 185, Slate, () => title.text = "");
            Key(keyboard, "Delete", 0, -125, 185, Slate, () =>
            {
                if (title.text.Length > 0) title.text = title.text.Substring(0, title.text.Length - 1);
            });
            Key(keyboard, "Done", 210, -125, 185, Blue, () => keyboard.gameObject.SetActive(false));
            keyboard.gameObject.SetActive(false);
        }

        static RectTransform Box(Transform parent, string name, float x, float y, float w, float h)
        {
            var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rect.SetParent(parent, false);
            rect.gameObject.layer = parent.gameObject.layer;
            rect.sizeDelta = new Vector2(w,h);
            rect.anchoredPosition = new Vector2(x,y);
            return rect;
        }

        static TextMeshProUGUI Label(Transform parent, string text, float x, float y, float w, int size, int h = 60)
        {
            var label = Box(parent, "Label", x,y,w,h).gameObject.AddComponent<TextMeshProUGUI>();
            label.text = text;
            label.alignment = TextAlignmentOptions.Center;
            label.enableAutoSizing = true;
            label.fontSizeMin = 14;
            label.fontSizeMax = size;
            label.raycastTarget = false;
            return label;
        }

        static Button Key(Transform parent, string text, float x, float y, float w, Color color,
            UnityEngine.Events.UnityAction action)
        {
            var box = Box(parent, text, x,y,w,56);
            var image = box.gameObject.AddComponent<Image>();
            image.color = color;
            var button = box.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.onClick.AddListener(action);
            Label(box, text, 0,0,w-10,28,52);
            return button;
        }

        void Update()
        {
            start.interactable = toggle.interactable = edit.interactable = !recorder.Busy && !keyboard.gameObject.activeSelf;
            stop.interactable = recorder.Busy;
            state.text = recorder.Message;
            state.color = recorder.Recording ? new Color32(255,110,120,255) : Color.white;
            int seconds = (int)recorder.Elapsed;
            if (seconds != lastSecond)
            {
                lastSecond = seconds;
                timer.text = $"{seconds/60:00}:{seconds%60:00}";
            }
            if (lastTracking == recorder.TrackingFlags) return;
            lastTracking = recorder.TrackingFlags;
            tracking.text = "Body Tracking: " + (recorder.Ready ? "Ready" : "Unavailable") +
                "\nHand Tracking: " + recorder.Hands;
        }
    }
}
