using System;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using JinChengZhiNong.Orchard.Shared;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace JinChengZhiNong.Orchard.UI
{
    // Layout uses a 1920 x 1080 safe area. The dimmer and tree overlay span the full viewport.
    public sealed class OrchardUI : MonoBehaviour, IOrchardUI
    {
        public Font bodyFont, titleFont;
        public Sprite round, card, orange, basket, factory;
        public static readonly Color Ink = Hex("143F30"), Cream = Hex("FFF9E9"), Gold = Hex("FFBE45");
        public static readonly Color Teal = Hex("12635E"), Copper = Hex("A65210");
        static readonly string[] Steps = { "果园任务", "人工标注", "五篮分类", "AI 检测模拟", "工厂分选", "收入结算" };
        public RectTransform Board { get; private set; }
        public bool Showing => modal;
        public bool Pending => begin != null;
        public Button Reminder { get; private set; }
        public Button Accept { get; private set; }
        public Text Hint { get; private set; }
        public Text Progress { get; private set; }
        public string CardTitle { get; private set; }
        public string CardBody { get; private set; }
        public string CardAction { get; private set; }
        RectTransform root, modal;
        CanvasGroup controls;
        RectTransform hud;
        GameObject priorSelection;
        Page page;
        Func<string> review;
        Action begin;
        string heading;

        public static Color Hex(string value)
        {
            ColorUtility.TryParseHtmlString("#" + value, out Color color);
            return color;
        }

        public static RectTransform Box(Transform parent, string name, float x, float y, float w, float h)
        {
            var t = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            t.SetParent(parent, false);
            t.anchorMin = t.anchorMax = new Vector2(0, 1);
            t.sizeDelta = new Vector2(w, h);
            t.anchoredPosition = new Vector2(x + w/2, -y - h/2);
            return t;
        }

        public static RectTransform Fill(Transform parent, string name)
        {
            var t = Box(parent, name, 0, 0, 0, 0);
            t.anchorMin = Vector2.zero;
            t.anchorMax = Vector2.one;
            t.offsetMin = t.offsetMax = Vector2.zero;
            return t;
        }

        static RectTransform Centre(Transform parent, string name, int w, int h)
        {
            var t = Box(parent, name, 0, 0, w, h);
            t.anchorMax = t.anchorMin = Vector2.one * .5f;
            t.anchoredPosition = Vector2.zero;
            return t;
        }

        public static Image Paint(RectTransform t, Color color, Sprite sprite = null)
        {
            var img = t.gameObject.AddComponent<Image>();
            img.sprite = sprite;
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        public Image Panel(Transform p, string id, float x, float y, float w, float h, Color color, float radius = 24)
        {
            var img = Paint(Box(p,id,x,y,w,h),color,radius > 0 ? round : null);
            if (radius > 0)
            {
                img.type = Image.Type.Sliced;
                img.pixelsPerUnitMultiplier = 63f / radius;
            }
            return img;
        }

        public Text Label(Transform p,string id,string value,float x,float y,float w,float h,
            int size,Color color,TextAnchor align = TextAnchor.MiddleLeft, bool serif = false)
        {
            var t = Box(p,id,x,y,w,h).gameObject.AddComponent<Text>();
            t.font = serif ? titleFont : bodyFont;
            t.text = value;
            t.fontSize = size;
            t.resizeTextForBestFit = true;
            t.resizeTextMinSize = Mathf.Min(size, 19);
            t.resizeTextMaxSize = size;
            t.color = color;
            t.alignment = align;
            t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            return t;
        }

        public Button ButtonAt(Transform p, string id, string value, float x,float y,float w,float h,
            Color bg,Color fg,Action click = null,int size=30)
        {
            var img = Panel(p,id,x,y,w,h,bg,h/2);
            img.raycastTarget = true;
            var b = img.gameObject.AddComponent<Button>();
            b.targetGraphic = img;
            var colors = b.colors;
            colors.highlightedColor = new Color(1.12f,1.12f,1.12f);
            colors.pressedColor = new Color(.76f,.76f,.76f);
            colors.disabledColor = new Color(.75f,.75f,.75f,.5f);
            b.colors = colors;
            if (!string.IsNullOrEmpty(value))
                Label(b.transform,"Label",value,8,0,w-16,h,size,fg,TextAnchor.MiddleCenter);
            if (click != null) b.onClick.AddListener(click.Invoke);
            return b;
        }

        public static void Remove(Component c)
        {
            if (!c) return;
            c.gameObject.SetActive(false);
            Destroy(c.gameObject);
        }

        public Slots Open(Page next,string primaryText,string secondaryText)
        {
            Close();
            page = next;
            root = Fill(transform,"Page " + page);
            if (page != Page.Orchard && page != Page.Factory)
                Paint(Fill(root,"Backdrop"),Hex("092D24C9"));
            if (page == Page.Factory)
                Paint(Fill(root,"Sorting centre"),Color.white,factory);
            controls = Fill(root,"Controls").gameObject.AddComponent<CanvasGroup>();
            Board = Centre(controls.transform,"Content",1920,1080);
            bool photo = page == Page.Annotation || page == Page.AI;
            var slots = new Slots {
                body = photo ? Box(Board,"Body",64,168,1336,835) : Fill(Board,"Body"),
                side = Box(Board,"Side",1430,168,425,835),
                overlay = Fill(controls.transform,"Overlay")
            };
            if (photo)
            {
                Panel(Board,"Frame",57,161,1350,849,Cream,12).transform.SetAsFirstSibling();
                Paint(slots.side,Cream,round).type = Image.Type.Sliced;
            }
            hud = Centre(controls.transform,"HUD",1920,1080);
            heading = Steps[(int)page];
            Reminder = ButtonAt(hud,"Review task","",65,47,430,80,Ink,Cream,ShowReview);
            Paint(Box(Reminder.transform,"Orange",-9,-13,96,96),Color.white,orange);
            Label(Reminder.transform,"Step",heading,98,0,202,80,32,Cream);
            Panel(Reminder.transform,"Divider",288,23,2,34,Hex("FFEBB558"),0);
            Label(Reminder.transform,"Index",$"{(int)page+1:00} / 06",303,0,116,80,25,Gold,TextAnchor.MiddleCenter);
            var title = Label(hud,"Context","",520,40,1330,92,32,Cream,TextAnchor.MiddleRight);
            if (photo)
            {
                Progress = Label(slots.side,"Progress","",38,52,350,110,52,Ink);
                Hint = Label(slots.side,"Hint","",38,186,350,170,29,Ink,TextAnchor.UpperLeft);
            }
            else
            {
                Progress = Label(hud,"Progress","",1440,900,390,70,31,Cream,TextAnchor.MiddleRight);
                var strip = Panel(hud,"Tip",520,935,880,84,Hex("123D32F2"),42);
                Hint = Label(strip.transform,"Hint","",16,0,848,84,28,Cream,TextAnchor.MiddleCenter);
                strip.gameObject.SetActive(false);
            }
            slots.setHint = text => {
                if (!title || !title.gameObject.activeInHierarchy) return;
                Hint.text = text;
                if (!photo) Hint.transform.parent.gameObject.SetActive(!string.IsNullOrEmpty(text));
            };
            slots.setTitle = text => { if (title) title.text = text; };
            var progress = Progress;
            slots.setProgress = (n,total) => { if (progress) progress.text = total > 0 ? $"{n} / {total} 颗" : ""; };
            slots.primary = ButtonAt(hud,"Primary",primaryText,1465,891,354,86,Gold,Ink);
            slots.secondary = ButtonAt(hud,"Secondary",secondaryText,1465,783,354,82,Ink,Cream);
            slots.primary.gameObject.SetActive(!string.IsNullOrEmpty(primaryText));
            slots.secondary.gameObject.SetActive(!string.IsNullOrEmpty(secondaryText));
            return slots;
        }

        public void Issue(string title,string body,string command,Action onBegin,Func<string> liveText)
        {
            CardTitle = title;
            CardBody = body;
            CardAction = command;
            begin = onBegin ?? throw new ArgumentNullException(nameof(onBegin));
            review = liveText;
            if (page == Page.Orchard)
            {
                var small = ButtonAt(hud,"Current objective","",65,155,468,152,Cream,Ink,ShowReview);
                var t = (RectTransform)small.transform;
                small.image.pixelsPerUnitMultiplier = 2.6f;
                Label(t,"Caption","当前目标",35,19,390,42,25,Copper);
                Label(t,"Task",CardTitle,35,61,400,71,39,Ink);
            }
            Board.gameObject.SetActive(false);
            hud.gameObject.SetActive(page == Page.Orchard);
            Present(true);
        }

        public void ShowReview()
        {
            if (!Showing && !Pending && review != null) Present(false);
        }

        void Present(bool first)
        {
            if (Showing) return;
            priorSelection = EventSystem.current ? EventSystem.current.currentSelectedGameObject : null;
            controls.interactable = false;
            controls.blocksRaycasts = false;
            modal = Fill(root,"Task modal");
            var shade = Paint(Fill(modal,"Input shield"),Hex("071E19AD"));
            shade.raycastTarget = true;
            if (!first) shade.gameObject.AddComponent<Button>().onClick.AddListener(Dismiss);
            var panel = Centre(modal,"Citrus task",1100,576);
            Paint(panel,Color.white,card).raycastTarget = true;
            int lineX = page == Page.AI ? 277 : 223;
            Label(panel,"Stage",heading,80,76,lineX-94,54,27,Ink);
            Panel(panel,"Rule",lineX,89,2,27,Hex("C39F74"),0);
            Label(panel,"Counter",$"{(int)page+1:00}  /  06",lineX+24,76,158,54,25,Copper);
            Label(panel,"Objective",CardTitle,78,148,566,106,64,Ink,TextAnchor.MiddleLeft,true);
            Label(panel,"Instruction",first ? CardBody : review(),80,267,546,122,29,Hex("43584D"));
            Accept = ButtonAt(panel,"Accept","",80,413,292,81,Ink,Cream,Dismiss);
            Label(Accept.transform,"Action",first ? CardAction : "继续任务",18,0,207,81,28,Cream,TextAnchor.MiddleCenter);
            Label(Accept.transform,"Arrow","→",216,0,54,81,36,Hex("FFDB90"),TextAnchor.MiddleCenter);
            if (!first) ButtonAt(panel,"Close","×",1022,18,56,56,Cream,Ink,Dismiss,37);
            if (EventSystem.current) EventSystem.current.SetSelectedGameObject(Accept.gameObject);
        }

        public void Dismiss()
        {
            if (!Showing) return;
            var run = begin;
            begin = null;
            Remove(modal);
            modal = null;
            Board.gameObject.SetActive(true);
            hud.gameObject.SetActive(true);
            controls.interactable = true;
            controls.blocksRaycasts = true;
            if (EventSystem.current) EventSystem.current.SetSelectedGameObject(priorSelection);
            run?.Invoke();
        }

        void Update()
        {
            if (!Showing || Pending) return;
#if ENABLE_INPUT_SYSTEM
            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame) Dismiss();
#elif ENABLE_LEGACY_INPUT_MANAGER
            if (Input.GetKeyDown(KeyCode.Escape)) Dismiss();
#endif
        }

        public void Close()
        {
            begin = null;
            review = null;
            modal = null;
            priorSelection = null;
            Remove(root);
            root = null;
        }
    }
}
