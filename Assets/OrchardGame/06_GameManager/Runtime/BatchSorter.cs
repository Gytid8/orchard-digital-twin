using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using JinChengZhiNong.Orchard.Shared;
using JinChengZhiNong.Orchard.UI;
using static JinChengZhiNong.Orchard.UI.OrchardUI;

namespace JinChengZhiNong.Orchard.Flow
{
    // Single-fruit inspection: drag the fruit, or select a basket directly.
    public sealed class BatchSorter : MonoBehaviour
    {
        static readonly string[] Features = { "圆整、果皮均匀", "少量浅擦痕", "数处小斑点", "明显擦伤或疤痕", "有腐坏迹象" };

        public void Begin(OrchardUI ui, Slots slots, Fruit[] fruit, Action<int,Choice> sorted)
        {
            int current = 0;
            var choice = new Choice();
            var bins = new RectTransform[5];
            var labels = new Text[5];
            var totals = new int[5];
            var tray = ui.Panel(slots.body,"Observe",500,151,920,386,Cream,36);
            var image = Paint(Box(tray.transform,"Drag fruit",294,25,332,332),Color.white);
            image.preserveAspect = true;
            image.raycastTarget = true;
            var drag = image.gameObject.AddComponent<EventTrigger>();
            var start = image.rectTransform.anchoredPosition;

            void Refresh()
            {
                bool done = current == fruit.Length;
                slots.setTitle($"已分类    {current} / {fruit.Length} 颗");
                image.gameObject.SetActive(!done);
                if (!done) image.sprite = fruit[current].cutout;
                else
                {
                    ui.Label(tray.transform,"Done","全部归篮",0,0,920,386,59,Ink,TextAnchor.MiddleCenter,true);
                    slots.setHint("全部归篮，请确认分类。");
                }
            }

            void Put(int i)
            {
                if (current >= fruit.Length || ui.Showing) return;
                var f = fruit[current];
                if (choice.attempts++ == 0) choice.firstGrade = (Grade)i;
                if (f.grade != (Grade)i)
                {
                    slots.setHint($"请再试一次。这颗橙子{Features[(int)f.grade]}。");
                    return;
                }
                choice.finalGrade = (Grade)i;
                choice.fruitId = f.fruitId;
                labels[i].text = $"{OrchardLevel.Grades[i]}    {++totals[i]}";
                slots.setHint($"分对了！上一颗是{OrchardLevel.Grades[i]}。");
                sorted(current++,choice);
                choice = new Choice();
                Refresh();
            }

            for (int i=0; i<bins.Length; i++)
            {
                int index = i;
                var b = ui.ButtonAt(slots.body,"Basket "+i,"",75+i*357,579,340,294,Cream,Ink,()=>Put(index));
                bins[i] = (RectTransform)b.transform;
                b.image.pixelsPerUnitMultiplier = 2;
                Paint(Box(b.transform,"Basket",89,0,162,162),Color.white,ui.basket);
                labels[i] = ui.Label(b.transform,"Total",OrchardLevel.Grades[i]+"    0",0,163,340,56,31,Ink,TextAnchor.MiddleCenter);
                ui.Label(b.transform,"Features",Features[i],0,225,340,46,23,Copper,TextAnchor.MiddleCenter);
            }
            void Listen(EventTriggerType type, Action<PointerEventData> callback)
            {
                var entry = new EventTrigger.Entry { eventID = type };
                entry.callback.AddListener(e=>callback((PointerEventData)e));
                drag.triggers.Add(entry);
            }
            Listen(EventTriggerType.BeginDrag, e => tray.transform.SetAsLastSibling());
            Listen(EventTriggerType.Drag,e => {
                if (!ui.Showing && RectTransformUtility.ScreenPointToLocalPointInRectangle(tray.rectTransform,
                        e.position,e.pressEventCamera,out var p)) image.rectTransform.localPosition = p;
            });
            Listen(EventTriggerType.EndDrag,e => {
                image.rectTransform.anchoredPosition = start;
                for(int i=0;i<bins.Length;i++)
                    if (RectTransformUtility.RectangleContainsScreenPoint(bins[i],e.position,e.pressEventCamera))
                    {
                        Put(i);
                        break;
                    }
            });
            slots.setHint("拖动橙子到果篮，或直接点击对应的果篮。");
            Refresh();
        }
    }
}
