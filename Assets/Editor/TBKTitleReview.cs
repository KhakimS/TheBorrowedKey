using UnityEngine;
using UnityEditor;
using System;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine.UI;
using Obj = UnityEngine.Object;
namespace BorrowedKey.Editor
{
    [InitializeOnLoad]
    static class TBKTitleReview
    {
        static string Dir => Path.GetFullPath("Builds/TitleReview");
        static string Results => Path.Combine(Dir,"Results.txt");
        const string Flag = "TBK.TitleReview";
        static T SceneItem<T>() where T: Obj => Obj.FindObjectOfType<T>(true);
        static void Note(string text) => File.AppendAllText(Results,text+Environment.NewLine);
        static void Check(bool pass, string msg){ if(!pass)throw new Exception(msg); if(!msg.StartsWith("Normal speed") && msg!="Continuous health" && msg!="Boss within walls") Note("PASS "+msg); }
        static void Snap(string name) => ScreenCapture.CaptureScreenshot(Path.Combine(Dir,name+".png"),2);


        static int last;
        static IEnumerator<int> run;
        static double begin;
        static TBKTitleReview(){
            EditorApplication.playModeStateChanged+=state=>{
                if(state==PlayModeStateChange.EnteredPlayMode&&SessionState.GetBool(Flag,false)){
                    begin=EditorApplication.timeSinceStartup;last=-1;run=Review();EditorApplication.update+=Tick;
                }
                if(state==PlayModeStateChange.ExitingPlayMode){SessionState.SetBool(Flag,false); EditorApplication.update-=Tick;}
            };
        }
        [MenuItem("Dungeon/Preview throne artwork")]
        static void Begin(){
            if(EditorApplication.isPlayingOrWillChangePlaymode)return;
            Directory.CreateDirectory(Dir);
            File.WriteAllText(Results,"Unity Play Mode menu review\n");
            try{
                Check(SceneManager.GetActiveScene().path==DungeonEditorTools.ScenePath && !SceneManager.GetActiveScene().isDirty,"Active scene clean");
                Wire(); SessionState.SetBool(Flag,true);
                EditorApplication.isPlaying=true;
            }catch(Exception ex){Note("FAIL "+ex);Debug.LogException(ex);}
        }
        static void Tick(){
            try{
                if(EditorApplication.timeSinceStartup-begin>160)throw new Exception("Review timeout");
                EditorApplication.QueuePlayerLoopUpdate();
                if(last==Time.frameCount)return;
                last=Time.frameCount;
                if(run.MoveNext())return;
                Note("ALL CHECKS PASSED");
            }catch(Exception e){Note("FAIL "+e);}
            SessionState.SetBool(Flag,false);EditorApplication.update-=Tick;EditorApplication.isPlaying=false;
        }
        static IEnumerable<int> Wait(int n=5){for(int i=0;i<n;i++)yield return i;}
        static void Skip(DungeonGame g){int i=0;while(g.State==GameState.Dialogue&&i++<40)g.Advance();}



        const string Artwork = "Assets/CanvasUI/Sprites/ThroneRoom.png";
        static RectTransform RectOf(Transform t) => (RectTransform)t;
        static T Part<T>(GameObject go) where T:Component => go.GetComponent<T>() ?? Undo.AddComponent<T>(go);
        static RectTransform Frame(Transform parent,string name) {
            var existing=parent.Find(name);
            if(existing)return RectOf(existing);
            var go=new GameObject(name,typeof(RectTransform));
            go.layer=parent.gameObject.layer;
            Undo.RegisterCreatedObjectUndo(go,"Menu framing");
            go.transform.SetParent(parent,false);
            return RectOf(go.transform);
        }
        static void Side(RectTransform bg,Texture2D art,bool right){
            var side=Frame(bg,right?"Right arch":"Left arch");
            side.anchorMin=new Vector2(right?1:-.32f,0);
            side.anchorMax=new Vector2(right?1.32f:0,1);
            side.offsetMin=side.offsetMax=Vector2.zero;
            var im=Part<RawImage>(side.gameObject);
            im.raycastTarget=false;im.texture=art;
            im.uvRect=right?new Rect(0,0,.32f,1):new Rect(.32f,0,-.32f,1);
            im.color=new Color32(90,94,119,255);
        }
        static void Wire(){
            var art=AssetDatabase.LoadAssetAtPath<Texture2D>(Artwork);
            Check(art && art.width==1672 && art.height==941 && art.mipmapCount==1 && art.filterMode==FilterMode.Point,"Original pixel artwork imported");
            var panel=RectOf(SceneItem<MenuVolumeBar>().transform.parent);
            var parent=RectOf(panel.parent);
            var menu=parent.name=="TitleScene"?RectOf(parent.parent):parent;
            var back=RectOf(parent.Find("Background"));
            var banner=RectOf(parent.Find("TitleBanner"));
            Check(menu.name=="MainMenu" && panel.name=="StoryPanel" && back && banner,"Existing menu and Canvas found");
            var shade=back.Find("BackgroundOverlay").GetComponent<Image>();
            var title=RectOf(banner.Find("TitleText"));
            Undo.RecordObjects(new Obj[]{menu,back,back.GetComponent<RawImage>(),banner,title,shade,panel},"Throne title scene");
            var matte=Part<Image>(menu.gameObject);
            matte.color=new Color32(6,8,16,255);matte.raycastTarget=false;
            var layout=Part<HorizontalLayoutGroup>(menu.gameObject);
            layout.childAlignment=TextAnchor.MiddleCenter;
            layout.childForceExpandWidth=layout.childForceExpandHeight=false;
            layout.childControlWidth=layout.childControlHeight=true;
            var stage=Frame(menu,"TitleScene");
            var limits=Part<LayoutElement>(stage.gameObject);
            limits.preferredWidth=810;limits.preferredHeight=390;
            if(parent!=stage){
                Undo.SetTransformParent(back,stage,"Menu framing");
                Undo.SetTransformParent(panel,stage,"Menu framing");
                Undo.SetTransformParent(banner,stage,"Menu framing");
            }
            back.GetComponent<RawImage>().texture=art;
            back.pivot=new Vector2(.56f,.31f);
            shade.color=new Color32(6,9,20,14);shade.raycastTarget=false;
            Side(back,art,false);Side(back,art,true);
            panel.anchorMin=panel.anchorMax=new Vector2(.235f,.5f);
            panel.anchoredPosition=new Vector2(0,-22);
            panel.localScale=new Vector3(.94f,.94f,1);
            PrefabUtility.RecordPrefabInstancePropertyModifications(panel);
            banner.anchorMin=banner.anchorMax=panel.anchorMin;
            banner.anchoredPosition=new Vector2(0,106);
            banner.sizeDelta=new Vector2(288,47);
            title.localScale=new Vector3(2.5f,2.5f,1);
            title.anchoredPosition=new Vector2(0,4);
            title.sizeDelta=new Vector2(118,18);
            LayoutRebuilder.ForceRebuildLayoutImmediate(menu);
            Canvas.ForceUpdateCanvases();
            var scene=SceneManager.GetActiveScene();
            EditorSceneManager.MarkSceneDirty(scene);
            Check(EditorSceneManager.SaveScene(scene),"Saved menu to existing Unity scene");
        }
        static Rect ScreenRect(RectTransform target,Camera cam){
            var c=new Vector3[4];target.GetWorldCorners(c);
            Vector2 lo=RectTransformUtility.WorldToScreenPoint(cam,c[0]);
            Vector2 hi=RectTransformUtility.WorldToScreenPoint(cam,c[2]);
            return Rect.MinMaxRect(lo.x,lo.y,hi.x,hi.y);
        }
        static void CheckLayout(RectTransform menu,Camera cam,int w,int h){
            var stage=RectOf(menu.Find("TitleScene"));
            var panel=RectOf(stage.Find("StoryPanel"));var banner=RectOf(stage.Find("TitleBanner"));
            var bg=stage.Find("Background").GetComponent<RawImage>();
            var area=ScreenRect(bg.rectTransform,cam);
            var panelArea=ScreenRect(panel,cam);
            var ribbon=ScreenRect(banner,cam);
            Note($"Viewport {w}x{h} art={area} menu={panelArea} ribbon={ribbon}");
            Check(Mathf.Abs(area.width/area.height-16f/9)<.01f && bg.texture.name=="ThroneRoom","Aspect and image "+w);
            var window=new Rect(0,0,w,h);
            Check(ribbon.xMin>=0 && ribbon.yMax<=h && panelArea.yMin>=0 && ribbon.yMin>panelArea.yMax && panelArea.xMin>=0,"Menu contained "+w);
            foreach(var p in new[]{new Vector2(.465f,.44f),new Vector2(.499f,.083f),new Vector2(.725f,.782f),new Vector2(.728f,.723f),new Vector2(.89f,.45f),new Vector2(.95f,.08f)}){
                var point=area.position+p*area.size;
                if(!window.Contains(point)||panelArea.Contains(point)||ribbon.Contains(point))throw new Exception("Obscured actor at "+p+" in "+w+" x "+h);
            }
            Check(menu.GetComponentInChildren<Slider>() && panel.Find("StartButton").GetComponent<Button>().interactable,"Start button and volume slider "+w);
        }
        static void Render(Canvas canvas,RectTransform menu,Camera cam, int w,int h,string name){
            var rt=RenderTexture.GetTemporary(w,h,24,RenderTextureFormat.ARGB32);
            var prev=RenderTexture.active;
            cam.targetTexture=rt;
            canvas.renderMode=RenderMode.ScreenSpaceCamera;canvas.worldCamera=cam;
            canvas.planeDistance=10;
            var scaler=canvas.GetComponent<CanvasScaler>();scaler.enabled=false;
            canvas.scaleFactor=Mathf.Min(w/640f,h/360f);
            Canvas.ForceUpdateCanvases();
            LayoutRebuilder.ForceRebuildLayoutImmediate(menu);
            Canvas.ForceUpdateCanvases();
            cam.Render();
            RenderTexture.active=rt;
            var capture=new Texture2D(w,h,TextureFormat.RGB24,false);
            capture.ReadPixels(new Rect(0,0,w,h),0,0);capture.Apply();
            File.WriteAllBytes(Path.Combine(Dir,name+".png"),capture.EncodeToPNG());
            Obj.Destroy(capture);
            CheckLayout(menu,cam,w,h);
            cam.targetTexture=null;RenderTexture.active=prev;RenderTexture.ReleaseTemporary(rt);
        }
        static IEnumerator<int> Review(){
            foreach(var f in Wait(12))yield return f;
            var g=SceneItem<DungeonGame>();
            var bar=SceneItem<MenuVolumeBar>();var panel=RectOf(bar.transform.parent);var menu=RectOf(panel.parent.parent);
            var canvas=menu.GetComponentInParent<Canvas>();var cam=g.View;
            Check(g.State==GameState.Title && menu.gameObject.activeInHierarchy && bar.gameObject.activeInHierarchy,"Menu active");
            Snap("Live");foreach(var f in Wait(4))yield return f;
            CheckLayout(menu,null,Screen.width,Screen.height);
            panel.Find("StartButton").GetComponent<Button>().onClick.Invoke();
            foreach(var f in Wait(4))yield return f;
            Check(g.State==GameState.ChooseClass&&!menu.gameObject.activeInHierarchy,"Character select");
            g.To(GameState.Title);foreach(var f in Wait(6))yield return f;
            Check(menu.gameObject.activeInHierarchy,"Menu returns");
            Render(canvas,menu,cam,1920,1080,"MainMenu");
            Render(canvas,menu,cam,1280,800,"Laptop");
            Render(canvas,menu,cam,1024,768,"Standard");
            Render(canvas,menu,cam,1680,720,"Ultrawide");
            Render(canvas,menu,cam,1920,540,"Superwide");
            canvas.renderMode=RenderMode.ScreenSpaceOverlay;canvas.GetComponent<CanvasScaler>().enabled=true;
        }
    }
}
