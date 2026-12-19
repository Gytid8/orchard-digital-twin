using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.IO;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using JinChengZhiNong.Story;
using JinChengZhiNong.Orchard.Flow;
using JinChengZhiNong.Orchard.Shared;
using Object = UnityEngine.Object;

[InitializeOnLoad]
public static class TaskCardProbe
{
    const string Key="Citrus.Probe";
    static IEnumerator runner;
    static double deadline;
    static OrchardLevel level;
    static int frame;
    static TaskCardProbe() { if(SessionState.GetBool(Key,false)) EditorApplication.update+=Tick; }
    public static void Test() {
        if (!Application.isBatchMode) throw new InvalidOperationException("Batch mode only.");
        EditorSceneManager.OpenScene("Assets/Scenes/PrologueScene.unity");
        SessionState.SetBool(Key,true);
        EditorApplication.EnterPlaymode();
    }
    static void Tick() {
        if(!EditorApplication.isPlaying || EditorApplication.isCompiling) return;
        if(runner==null) { runner=Run(); deadline=EditorApplication.timeSinceStartup+130; }
        try {
            Require(EditorApplication.timeSinceStartup<deadline,"timeout");
            if(frame==Time.frameCount) return;
            frame=Time.frameCount;
            if(runner.MoveNext())return;
            Debug.Log("PROBE PASSED");
            End(0);
        } catch(Exception ex){ Debug.LogError("PROBE FAILED "+ex); End(1); }
    }
    static void End(int code) {
        SessionState.SetBool(Key,false);
        EditorApplication.update-=Tick;
        EditorApplication.Exit(code);
    }
    static void Require(bool ok,string msg){ if(!ok)throw new Exception(msg); }
    static Vector2 At(RectTransform t,float u=.5f,float v=.5f) {
        var r=t.rect;
        return RectTransformUtility.WorldToScreenPoint(null,t.TransformPoint(new Vector2(r.x+u*r.width,r.y+v*r.height)));
    }
    static void Tap(RectTransform t,float x=.5f,float y=.5f){
        Canvas.ForceUpdateCanvases();
        var p=new PointerEventData(EventSystem.current){position=At(t,x,y)};
        var list=new List<RaycastResult>();
        EventSystem.current.RaycastAll(p,list);
        Require(list.Count>0 && list[0].gameObject.transform.IsChildOf(t),"cannot click "+t.name+" top="+list.FirstOrDefault().gameObject);
        ExecuteEvents.ExecuteHierarchy(list[0].gameObject,p,ExecuteEvents.pointerClickHandler);
    }
    static void Click(Button b){ Require(b && b.interactable,"disabled button"); Tap((RectTransform)b.transform); }
    static void Shot(string name,int w=1920,int h=1080){
        var cam=level.orchardCamera; var canvas=level.ui.GetComponentInParent<Canvas>();
        var rt=RenderTexture.GetTemporary(w,h,24);
        var prev=RenderTexture.active;
        try{
            cam.targetTexture=rt;
            canvas.renderMode=RenderMode.ScreenSpaceCamera;
            canvas.worldCamera=cam; canvas.planeDistance=.3f;
            canvas.GetComponent<CanvasScaler>().SendMessage("Update",SendMessageOptions.DontRequireReceiver);
            canvas.scaleFactor=Math.Min(w/1920f,h/1080f);
            foreach(var text in canvas.GetComponentsInChildren<Text>()){text.cachedTextGenerator.Invalidate(); text.SetAllDirty();}
            Canvas.ForceUpdateCanvases();
            cam.Render();
            RenderTexture.active=rt;
            var im=new Texture2D(w,h,TextureFormat.RGB24,false);
            im.ReadPixels(new Rect(0,0,w,h),0,0); im.Apply();
            File.WriteAllBytes("capture-"+name+".png",im.EncodeToPNG());Object.Destroy(im);
        } finally {
            cam.targetTexture=null;
            canvas.renderMode=RenderMode.ScreenSpaceOverlay;
            canvas.worldCamera=null;
            canvas.scaleFactor=Math.Min(Screen.width/1920f,Screen.height/1080f);
            RenderTexture.active=prev;
            RenderTexture.ReleaseTemporary(rt);
            Canvas.ForceUpdateCanvases();
        }
    }
    static void Accept(Page p,string id){
        var ui=level.ui;
        Require(level.Current==p&&ui.Showing&&ui.Pending,"expected "+p+" got "+level.Current);
        Debug.Log("PROBE CARD "+id+" "+ui.CardTitle+" / "+ui.CardAction+" "+ui.CardBody);
        Shot(id);
        Click(ui.Accept);
        Require(!ui.Showing,"blocked "+p);
    }
    static IEnumerator Run(){
        for(int i=0;i<6;i++)yield return null;
        var story=Object.FindFirstObjectByType<OrchardStoryRecapController>();
        Debug.Log("PROBE start "+story.nextSceneName+" "+Screen.width+"x"+Screen.height);
        story.EnterPrologueFromStart();
        float start=Time.realtimeSinceStartup;
        while(Time.realtimeSinceStartup-start<1.5f) yield return null;
        if (System.Array.IndexOf(Environment.GetCommandLineArgs(), "-skipStory") >= 0)
            story.SkipPrologue();
        else
        {
            for(int i=1;i<=2;i++){
                story.NextAct();
                start=Time.realtimeSinceStartup;
                while(Time.realtimeSinceStartup-start<1.15f) yield return null;
                Require(story.CurrentActIndex==i,"act "+i);
            }
            story.NextAct();
        }
        while(!(level=Object.FindFirstObjectByType<OrchardLevel>()))yield return null;
        for(int i=0;i<4;i++) yield return null;
        var ui=level.ui;
        Require(Object.FindObjectsByType<EventSystem>(FindObjectsSortMode.None).Length==1,"event systems");
        Shot("wide",1280,720);Shot("tall",1600,1000);
        Accept(Page.Orchard,"01");
        yield return null;yield return null;
        Shot("orchard");
        yield return null;
        var handle=level.treeStage.GetType().GetMethod("HandlePointer",BindingFlags.NonPublic|BindingFlags.Instance);
        var marker=GameObject.Find("Tree T01").GetComponent<RectTransform>();
        Click(ui.Reminder);yield return null;
        handle.Invoke(level.treeStage,new object[]{At(marker),true});
        Require(ui.Showing&&ui.Reminder.interactable,"click leaked");
        Click(ui.Accept);yield return null;
        for(int i=1;i<9 && ui.Reminder.interactable;i++)
          for(int j=1;j<9 && ui.Reminder.interactable;j++)
            handle.Invoke(level.treeStage,new object[]{At(marker,j/10f,i/10f),true});
        Require(!ui.Reminder.interactable,"no tree pick");
        while(level.Current==Page.Orchard)yield return null;
        foreach(var r in level.rounds){
            yield return null;
            Accept(Page.Annotation,"02-"+r.imageId);
            yield return null;
            var photo=GameObject.Find("Annotation Photo").GetComponent<RectTransform>();
            int n=0;
            foreach(var f in r.fruits){
                Tap(photo,f.x+f.w/2,1-f.y-f.h/2);
                if(++n==1){
                    Click(level.Slots.secondary);
                    Tap(photo,f.x+f.w/2,1-f.y-f.h/2);
                    Click(ui.Reminder);
                    var seconds=level.ManualSeconds;yield return null;yield return null;
                    Require(seconds==level.ManualSeconds,"timer advanced");
                    Click(ui.Accept);
                }
            }
            yield return null; Shot("marked"); Click(level.Slots.primary);
        }
        yield return null;Accept(Page.Classification,"03");yield return null;
        Shot("sort");
        var src=GameObject.Find("Drag fruit");
        var wrong=new PointerEventData(EventSystem.current){position=At((RectTransform)GameObject.Find("Basket 0").transform)};
        ExecuteEvents.Execute(src,wrong,ExecuteEvents.beginDragHandler);
        ExecuteEvents.Execute(src,wrong,ExecuteEvents.dragHandler);
        ExecuteEvents.Execute(src,wrong,ExecuteEvents.endDragHandler);
        Require(level.Sorted==0,"wrong answer accepted");
        foreach(var f in level.rounds.SelectMany(r=>r.fruits))
            Click(GameObject.Find("Basket "+(int)f.grade).GetComponent<Button>());
        Click(level.Slots.primary);
        yield return null;Accept(Page.AI,"04");
        while(level.Scanned<3)yield return null;
        Shot("detect");
        Click(ui.Reminder);int num=level.Scanned;
        float pause=Time.realtimeSinceStartup;
        while(Time.realtimeSinceStartup-pause<.8f)yield return null;
        Require(level.Scanned==num,"replay advanced"); Click(ui.Accept);
        while(level.Current==Page.AI)yield return null;
        yield return null;Accept(Page.Factory,"05");
        yield return null;Shot("factory");Click(ui.Reminder);yield return null;Click(ui.Accept);
        while(level.Current==Page.Factory)yield return null;
        yield return null;Accept(Page.Settlement,"06");yield return null;
        Require(level.ui.Board.GetComponentsInChildren<Text>().Any(t=>t.text.Contains("95.0%")),"incorrect first attempt score");
        Shot("result");Click(level.Slots.primary);yield return null;
        Require(level.Current==Page.Orchard && ui.Pending&&level.Sorted==0&&level.Scanned==0,"replay reset");
    }
}
