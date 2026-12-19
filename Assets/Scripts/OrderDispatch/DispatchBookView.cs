using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace JinChengZhiNong.Dispatch
{
    // Screen coordinates use the supplied 1920 × 1080 design, with the origin at the top left.
    internal sealed class DispatchBookView
    {
        public const string Ink="103E34", Muted="596B5E", Gold="FFE19A", Orange="B9500D",
            Mint="78F2D7", White="FFFFFF", Green="155441", Cream="FFF7E5", Pale="F7E8C7", Teal="0B3B3D";
        public const TextAnchor Right=TextAnchor.MiddleRight, Center=TextAnchor.MiddleCenter;
        const string Folder="DispatchArt/";
        readonly Font body, display;
        readonly Action click;
        readonly Dictionary<string, Sprite> panels = new Dictionary<string, Sprite>();
        public readonly RectTransform root;
        public RectTransform page, sheet;

        public DispatchBookView(Canvas canvas, Action sound)
        {
            root = Box(canvas.transform,"Book",0,0,1920,1080);
            root.anchorMin = root.anchorMax = root.pivot = new Vector2(.5f,.5f);
            root.anchoredPosition = Vector2.zero;
            click = sound;
            body = Resources.Load<Font>(Folder+"DispatchSans");
            display = Resources.Load<Font>(Folder+"DispatchSerif");
        }

        public void Dispose()
        {
            foreach (var sprite in panels.Values) UnityEngine.Object.Destroy(sprite);
        }

        public static Color Tint(string hex)
        {
            ColorUtility.TryParseHtmlString("#"+hex,out Color c);
            return c;
        }

        public static RectTransform Box(Transform parent,string id,float x,float y,float w,float h)
        {
            var rect = new GameObject(id,typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent,false);
            rect.anchorMin=rect.anchorMax=rect.pivot=Vector2.up;
            rect.anchoredPosition=new Vector2(x,-y);
            rect.sizeDelta=new Vector2(w,h);
            return rect;
        }

        public Image Fill(Transform p,float x,float y,float w,float h,string color,int round=0)
        {
            var img=Box(p,"Fill",x,y,w,h).gameObject.AddComponent<Image>();
            if(round>0) { img.sprite=OrchardUiSprites.GetRoundedRect(round); img.type=Image.Type.Sliced; }
            img.color=Tint(color);
            img.raycastTarget=false;
            return img;
        }

        public RawImage Art(Transform p,string key,float x,float y,float w,float h,string tint=White)
        {
            var img=Box(p,key,x,y,w,h).gameObject.AddComponent<RawImage>();
            img.texture=Resources.Load<Texture2D>(Folder+key);
            img.raycastTarget=false;
            img.color=Tint(tint);
            return img;
        }

        // Preserve the illustrated corners and shadow when stretching the supplied panel assets.
        public RectTransform Panel(Transform p,float x,float y,float w,float h,bool dark=false)
        {
            string key=dark?"dark":"light";
            var r=Box(p,key+" panel",x,y,w,h);
            if(!panels.TryGetValue(key,out var sprite))
            {
                var tex=Resources.Load<Texture2D>(Folder+key);
                sprite=Sprite.Create(tex,new Rect(0,0,tex.width,tex.height),Vector2.one*.5f,
                    100,0,SpriteMeshType.FullRect,Vector4.one*90);
                panels.Add(key,sprite);
            }
            var skin=Fill(r,-32,-30,w+64,h+75,White);
            skin.sprite=sprite;
            skin.type=Image.Type.Sliced;
            return r;
        }

        public Text Label(Transform p,string value,float x,float y,float w,float h,int size,
            string color=Ink,TextAnchor align=TextAnchor.MiddleLeft,bool serif=false)
        {
            var t=Box(p,"Label",x,y,w,h).gameObject.AddComponent<Text>();
            t.font=serif?display:body;
            t.fontSize=size;
            t.color=Tint(color);
            t.alignment=align;
            t.supportRichText=true;
            t.horizontalOverflow=HorizontalWrapMode.Wrap;
            t.verticalOverflow=VerticalWrapMode.Truncate;
            t.resizeTextForBestFit=true;
            t.resizeTextMinSize=Math.Max(13,size*2/3);
            t.resizeTextMaxSize=size;
            t.raycastTarget=false;
            t.text=value;
            return t;
        }

        public Button Bind(Graphic g,string name,Action action)
        {
            g.name=name;
            g.raycastTarget=true;
            var b=g.gameObject.AddComponent<Button>();
            b.targetGraphic=g;
            var c=b.colors;
            c.highlightedColor=new Color(1,.955f,.85f);
            c.pressedColor=new Color(.88f,.82f,.69f);
            c.selectedColor=Color.white;
            c.fadeDuration=.08f;
            b.colors=c;
            b.onClick.AddListener(()=>{click();action();});
            return b;
        }

        public Button Btn(Transform p,string value,float x,float y,float w,float h,Action action,
            string bg=Green,string color=White,int size=26)
        {
            var img=Fill(p,x,y,w,h,bg,Math.Min(24,(int)h/2));
            var b=Bind(img,value,action);
            Label(img.transform,value,4,0,w-8,h,size,color,Center);
            return b;
        }

        public Button Main(Transform p,string value,float x,float y,float w,Action action)
        {
            var img=Art(p,"orange",x-w*.074f,y-26,w*1.148f,151);
            var b=Bind(img,value,action);
            Label(img.transform,value,w*.074f,25,w,83,31,"492700",Center);
            return b;
        }

        public void Heading(Transform p,string icon,string title,float x,float y,string color=Ink)
        {
            Art(p,icon,x-6,y-1,48,48,color);
            Label(p,title,x+50,y,440,48,34,color);
        }

        public void Dismiss()
        {
            if(!sheet)return;
            sheet.gameObject.SetActive(false);
            UnityEngine.Object.Destroy(sheet.gameObject);
            sheet=null;
        }

        public RectTransform Shade()
        {
            Dismiss();
            var dim=Fill(root,-1920,-1080,5760,3240,"021C1BBE");
            dim.raycastTarget=true;
            sheet=dim.rectTransform;
            return Box(sheet,"Dialog",1920,1080,1920,1080);
        }

        public RectTransform Begin()
        {
            Dismiss();
            if(page) { page.gameObject.SetActive(false); UnityEngine.Object.Destroy(page.gameObject); }
            page=Box(root,"Page",0,0,1920,1080);
            return page;
        }
    }
}
