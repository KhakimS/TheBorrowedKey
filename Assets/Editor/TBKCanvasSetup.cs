using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using UnityEditor;
using BorrowedKey;
using Object=UnityEngine.Object;

[InitializeOnLoad]
public static class TBKCanvasSetup
{
    const string Root=@"C:\workspace\TBKMenu19\Canvas\";
    const string Key="TBK.CheckVolume";
    const string V="Audio.MasterVolume", M="Audio.Muted";
    static DungeonGame game;
    static MenuVolumeBar view;
    static Slider slider;
    static Button mute;
    static Text value;
    static GameObject mark;
    static AudioSource theme, effects;
    static float sample;
    static int stage;
    static double next;
    static int originalId;
    static string log=>Root+"check.txt";
    static void Note(string m)=>File.AppendAllText(log,m+Environment.NewLine);
    static void Assert(bool b,string m)
    {
        if(!b) throw new Exception("FAIL "+m);
        Note("Pass "+m);
    }
    static TBKCanvasSetup()
    {
        EditorApplication.playModeStateChanged+=OnChange;
        EditorApplication.delayCall+=Launch;
    }
    static void Launch()
    {
        if(!File.Exists(Root+"do-test") || EditorApplication.isPlayingOrWillChangePlaymode || SceneManager.GetActiveScene().path!="Assets/Scenes/EscapeFromTheDungeon.unity")return;
        
        File.Delete(Root+"do-test");
        File.WriteAllText(log,DateTime.Now+" play test, dirty before "+SceneManager.GetActiveScene().isDirty+"\n");
        var current=SceneManager.GetActiveScene();
        var sceneBar=Object.FindObjectOfType<MenuVolumeBar>();
        Assert(sceneBar&&PrefabUtility.IsPartOfPrefabInstance(sceneBar),"editable prefab is in the active Canvas");
        var bg=sceneBar.transform.parent.parent.Find("Background").GetComponent<AspectRatioFitter>();
        bg.aspectRatio=16f/9f;
        EditorUtility.SetDirty(bg);
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(current);
        Assert(UnityEditor.SceneManagement.EditorSceneManager.SaveScene(current),"save corrected background ratio");
        using(var scope=new PrefabUtility.EditPrefabContentsScope("Assets/CanvasUI/Prefabs/VolumeBar.prefab")){
            var rect=(RectTransform)scope.prefabContentsRoot.transform;
            var track=(RectTransform)rect.Find("Volume/Track");
            var original=rect.sizeDelta;
            rect.sizeDelta+=Vector2.right*60;
            Assert(Mathf.Abs(track.rect.width-232f)<.05f,"track expands with panel width to "+track.rect.width);
            rect.sizeDelta=original;
            var s=scope.prefabContentsRoot.GetComponentInChildren<Slider>();
            var originalValue=s.value;
            var preview=scope.prefabContentsRoot.GetComponent<MenuVolumeBar>();
            s.value=34;
            preview.SendMessage("Update");
            Assert(rect.Find("Percentage").GetComponent<Text>().text=="34%"&&preview.DefaultVolume==34,"live editor preview for 34%");
            s.value=0;
            preview.SendMessage("Update");
            Assert(rect.Find("Mute/Muted").gameObject.activeSelf,"muted preview at zero");
            s.value=originalValue;
            preview.SendMessage("Update");
        }
        foreach(var k in new[]{V,M})SessionState.SetInt(Key+k,PlayerPrefs.GetInt(k,-1));
        PlayerPrefs.DeleteKey(V);PlayerPrefs.DeleteKey(M);
        SessionState.SetBool(Key,true);
        EditorApplication.isPlaying=true;
    }
    static void OnChange(PlayModeStateChange state)
    {
        if(!SessionState.GetBool(Key,false))return;
        if(state==PlayModeStateChange.EnteredPlayMode){
            Note("Started");
            next=EditorApplication.timeSinceStartup+1;
            stage=0;
            EditorApplication.update+=Step;
        }
        if(state==PlayModeStateChange.ExitingPlayMode){
            EditorApplication.update-=Step;
            foreach(var k in new[]{V,M}){
                var saved=SessionState.GetInt(Key+k,-1);
                if(saved<0)PlayerPrefs.DeleteKey(k);else PlayerPrefs.SetInt(k,saved);
            }
            PlayerPrefs.Save();
        }
        if(state==PlayModeStateChange.EnteredEditMode){
            SessionState.EraseBool(Key);
            Note("Back to editor, dirty after "+SceneManager.GetActiveScene().isDirty);
        }
    }
    static void Find()
    {
        game=Object.FindObjectOfType<DungeonGame>();
        view=Object.FindObjectOfType<MenuVolumeBar>();
        Assert(game&&view&&Object.FindObjectsOfType<MenuVolumeBar>(true).Length==1&&!view.name.Contains("Clone"),"one serialized volume bar, no clones");
        slider=view.GetComponentInChildren<Slider>();
        mute=view.GetComponentInChildren<Button>();
        value=view.transform.Find("Percentage").GetComponent<Text>();
        mark=mute.transform.Find("Muted").gameObject;
        var pair=game.GetComponents<AudioSource>();
        theme=pair.Single(x=>x.clip && x.loop);
        effects=pair.Single(x=>!x.clip);
        Note("Resolution "+Screen.width+" x "+Screen.height+" canvas "+slider.GetComponentInParent<Canvas>().scaleFactor+" listeners "+Object.FindObjectsOfType<AudioListener>().Length+" global gain "+AudioListener.volume);
        Canvas.ForceUpdateCanvases();
    }
    static void Check(int n)
    {
        Assert(game.MasterVolume==n&&slider.value==n&&value.text==n+"%"&&mark.activeSelf==(n==0)&&game.Muted==(n==0)
            &&Mathf.Abs(theme.volume-n/100f)<.001f&&Mathf.Abs(effects.volume-n/100f)<.001f,
            "both channels and UI at "+n+"% (read "+value.text+" theme "+theme.volume+" effects "+effects.volume+")");
    }
    static void Snap(string key) { ScreenCapture.CaptureScreenshot(Root+key+".png",Screen.width<1150?2:1); }
    static PointerEventData Pointer(RectTransform rect,float fraction,GameObject target)
    {
        var mouse=new PointerEventData(EventSystem.current);
        var local=new Vector3(Mathf.Lerp(rect.rect.xMin,rect.rect.xMax,fraction),rect.rect.center.y);
        mouse.position=RectTransformUtility.WorldToScreenPoint(null,rect.TransformPoint(local));
        var hits=new List<RaycastResult>();
        EventSystem.current.RaycastAll(mouse,hits);
        var first=hits.FirstOrDefault();
        Assert(first.gameObject==target,"pointer hits "+target.name+" at "+mouse.position+"; found "+first.gameObject);
        mouse.pointerPressRaycast=first;
        return mouse;
    }
    static void Move(float fraction, bool drag=false)
    {
        var data=Pointer((RectTransform)slider.handleRect.parent,fraction,slider.gameObject);
        if(drag)slider.OnDrag(data);else slider.OnPointerDown(data);
        slider.OnPointerUp(data);
    }
    static void Click(Button b) => b.OnPointerClick(Pointer((RectTransform)b.transform,.5f,b.gameObject));
    static void Layout(int w,int h,string snap)
    {
        var menu=(RectTransform)view.transform.parent.parent;
        menu.anchorMin=menu.anchorMax=menu.pivot=Vector2.one*.5f;
        menu.anchoredPosition=Vector2.zero;
        menu.sizeDelta=new Vector2(w,h);
        menu.localScale=Vector3.one*(360f/h);
        Canvas.ForceUpdateCanvases();
        var hint=(RectTransform)view.transform.parent.Find("EnterHint");
        var bg=menu.GetComponentInChildren<RawImage>().rectTransform;
        Assert(Mathf.Abs(bg.rect.width/bg.rect.height - 16f/9f)<.002f,"background aspect "+bg.rect.width+" x "+bg.rect.height);
        Assert(hint!=null && Mathf.Abs(hint.position.x-view.transform.position.x)<.1f,"Enter hint tracks start button for "+w+" x "+h);
        Snap(snap);
    }
    static float Signal()
    {
        var data=new float[4096];
        AudioListener.GetOutputData(data,0);
        return data.Max(f=>Mathf.Abs(f));
    }
    static void Step()
    {
        if(EditorApplication.timeSinceStartup<next)return;
        next=EditorApplication.timeSinceStartup+.38;
        try
        {
            if(stage>0&&theme){
               var raw=new float[4096];theme.GetOutputData(raw,0);var musicPeak=raw.Max(x=>Mathf.Abs(x));effects.GetOutputData(raw,0);
               Note("Signal stage "+stage+" mix "+Signal()+" track "+musicPeak+" sfx "+raw.Max(x=>Mathf.Abs(x))+" volume "+theme.volume+" pause "+AudioListener.pause);
            }
            switch(stage++)
            {
                case 0:
                    Find();
                    originalId=game.GetInstanceID();
                    Check(75);
                    Assert(theme.isPlaying&&theme.clip.name=="10 - Well Youre Dead Now"&&theme.clip.loadType==AudioClipLoadType.Streaming&&Mathf.Abs(theme.clip.length-182.01f)<.15f,"track 10 is looping / streaming "+theme.clip.length+"s");
                    var clips=Resources.LoadAll<AudioClip>("Sound");
                    Assert(clips.Length>0&&clips.All(c=>c.length>0&&c.length<2),"Current "+clips.Length+" sound effects loaded");
                    var sk=Resources.Load<DungeonUiTheme>("Themes/DungeonFantasy");
                    Note("Panel size "+((RectTransform)view.transform).rect.size);
                    foreach(var c in new[]{sk.pointer,sk.crosshair})Note("Cursor "+c.name+" size "+c.width+" x "+c.height+" "+c.format+" alpha "+c.alphaIsTransparency+" read "+c.isReadable+" mips "+c.mipmapCount);
                    var bg=view.transform.parent.parent.GetComponentInChildren<RawImage>().rectTransform;
                    Assert(Mathf.Abs(bg.rect.width/bg.rect.height - 16f/9f)<.002f,"live background aspect "+bg.rect.width+" x "+bg.rect.height);
                    Note("warming Unity audio "+Signal());
                    foreach(var s in new[]{theme,effects})s.GetOutputData(new float[4096],0);
                    sample=theme.time;
                    Snap("normal");
                    break;
                case 1:
                    Note("Playing music signal "+Signal());
                    Assert(theme.time>sample,"music plays with the title paused");
                    Move(.24f);Check(24);Move(.43f,true);Check(43);
                    Click(mute);Check(0);
                    Snap("muted");
                    break;
                case 2:
                    Note("Muted music signal "+Signal());
                    Click(mute);Check(43);
                    Assert(effects.isPlaying,"unmute feedback");
                    Move(1);Check(100);
                    Snap("full");
                    break;
                case 3:
                    Move(0);Check(0);
                    Move(.37f);Check(37);
                    var arrow=new AxisEventData(EventSystem.current){moveDir=MoveDirection.Right,moveVector=Vector2.right};
                    slider.OnMove(arrow);Check(38);
                    Snap("low");
                    theme.time=theme.clip.length-.2f;
                    next+=.25;
                    break;
                case 4:
                    Assert(theme.isPlaying&&theme.time<2,"music wraps at end of track, position "+theme.time);
                    Click(view.transform.parent.Find("StartButton").GetComponent<Button>());
                    break;
                case 5:
                    Assert(game.State==GameState.ChooseClass && !view.gameObject.activeInHierarchy && theme.isPlaying,"character selection hides volume panel and keeps playing music");
                    game.To(GameState.Title);
                    game.Sound("key");
                    break;
                case 6:
                    Assert(view.gameObject.activeInHierarchy,"volume bar visible again");
                    Check(38);
                    game.SetMasterVolume(75);
                    Layout(640,360,"ref16");
                    break;
                case 7:
                    Layout(640,480,"ref43");
                    break;
                case 8:
                    game.SetMasterVolume(38);
                    game.StartRun(HeroClass.Knight);
                    break;
                case 9:
                    Assert(game.Hero && theme.isPlaying && game.State!=GameState.Title,"music continues in the dungeon");
                    game.To(GameState.Exploring);
                    game.Sound("magic");Assert(effects.isPlaying,"effect during gameplay");
                    game.ToggleSound();Check(0);
                    break;
                case 10:
                    Note("Muted music + effects signal "+Signal());
                    Assert(Signal()<.001f,"mute silences active music and effects");
                    
                    game.Restart(false);next+=.55;
                    break;
                case 11:
                    Find();
                    Assert(game.GetInstanceID()!=originalId,"scene restarted");
                    Check(0);
                    Click(mute);Check(38);
                    Assert(theme.isPlaying,"music playing after restoring last level");
                    Note("SUCCESS");
                    EditorApplication.isPlaying=false;
                    break;
            }
        }
        catch(Exception e){Note(e.ToString());EditorApplication.update-=Step;EditorApplication.isPlaying=false;}
    }
}
