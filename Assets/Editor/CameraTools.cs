using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using SpartaPlanet.Combat;
using SpartaPlanet.Economy;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SpartaPlanet.Editor
{
    [InitializeOnLoad]
    public static class CameraTools
    {
        public const string Output="C:/Users/FORYOUCOM/Documents/Codex/2026-11-28/referenced-chatgpt-conversation-this-is-an/outputs/Camera";
        private const string Key="SpartaPlanet.CameraTest";
        static CameraTools()
        {
            EditorApplication.update+=Poll;
            EditorApplication.playModeStateChanged+=state=>{
                if(state==PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(Key,false))
                {SessionState.SetBool(Key,false);CameraVerification.Begin();}
            };
        }
        private static void Poll()
        {
            if(!File.Exists("Camera.request") || EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode)return;
            string command=File.ReadAllText("Camera.request").Trim();File.Delete("Camera.request");
            try{if(command=="setup")Setup();if(command=="verify")Verify();}
            catch(Exception e){Directory.CreateDirectory(Output);File.WriteAllText(Output+"/error.txt",e.ToString());Debug.LogException(e);}
        }
        [MenuItem("Tools/SpartaPlanet/Set Up Camera Controls")]
        public static void Setup()
        {
            var scene=SceneManager.GetActiveScene();var camera=Camera.main;var build=UnityEngine.Object.FindAnyObjectByType<TurretConstructionManager>();
            var terrain=GameObject.Find("Terrain")?.GetComponent<SpriteRenderer>();
            if(!scene.IsValid() || !camera || !camera.orthographic || !build || !terrain)throw new InvalidOperationException("Open the game scene with its orthographic camera, construction manager and Terrain.");
            if(camera.GetComponent<CameraController>())throw new InvalidOperationException("Camera controls already configured; no overwrite performed.");
            Directory.CreateDirectory(Output);EditorSceneManager.SaveScene(scene,Output+"/Before-LiveScene.unity",true);
            var pointer=build.GetComponent<CPointerInput>() ?? Undo.AddComponent<CPointerInput>(build.gameObject);
            var control=Undo.AddComponent<CameraController>(camera.gameObject);var s=new SerializedObject(control);
            s.FindProperty("construction").objectReferenceValue=build;s.FindProperty("pointer").objectReferenceValue=pointer;s.FindProperty("terrain").objectReferenceValue=terrain;
            s.FindProperty("minimumSize").floatValue=Mathf.Min(2,camera.orthographicSize);
            s.FindProperty("maximumSize").floatValue=Mathf.Max(15,camera.orthographicSize);s.ApplyModifiedPropertiesWithoutUndo();
            EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);
            File.WriteAllText(Output+"/setup.txt","CameraController and shared CPointerInput connected. Existing camera position, rotation and orthographic size preserved.");
        }
        [MenuItem("Tools/SpartaPlanet/Verify Camera Controls")]
        public static void Verify(){if(EditorApplication.isPlayingOrWillChangePlaymode)return;SessionState.SetBool(Key,true);EditorApplication.isPlaying=true;}
    }
    public sealed class CameraVerification
    {
        private IEnumerator routine;
        private readonly List<string> checks=new List<string>();
        private double started;
        private bool previousBackground;
        public static void Begin(){var test=new CameraVerification();test.previousBackground=Application.runInBackground;Application.runInBackground=true;test.started=EditorApplication.timeSinceStartup;test.routine=test.Run();EditorApplication.update+=test.Tick;}
        private static void Check(bool value,string message){if(!value)throw new Exception(message);}
        private void Tick()
        {
            try{
                if(!EditorApplication.isPlaying)throw new Exception("Play Mode interrupted.");
                if(EditorApplication.timeSinceStartup-started>40)throw new Exception("Camera verification timeout.");
                if(!routine.MoveNext())Finish(true,"All camera checks passed.");
            }catch(Exception e){Finish(false,e.ToString());}
        }
        private IEnumerator Run()
        {
            yield return null;
            var camera=Camera.main;var control=camera.GetComponent<CameraController>();var build=UnityEngine.Object.FindAnyObjectByType<TurretConstructionManager>();
            var pointer=build.GetComponent<CPointerInput>();var terrain=GameObject.Find("Terrain").GetComponent<SpriteRenderer>();
            Check(control && pointer && !build.Selected,"Missing controls or initial selection is not empty.");
            control.enabled=false;build.enabled=false;
            Vector3 originalScale=terrain.transform.localScale;float originalSize=camera.orthographicSize;Vector3 originalPosition=camera.transform.position;
            // Simulate a larger map only inside Play Mode; never save this test state.
            terrain.transform.localScale*=5;
            Vector2 center=camera.pixelRect.center;Vector2 end=center+new Vector2(70,40);
            Vector3 anchor=pointer.GroundPoint(camera,center);
            control.ProcessPointer(center,1,false,false,false);
            Check(camera.orthographicSize<originalSize && Vector3.Distance(anchor,pointer.GroundPoint(camera,center))<.001f,"Zoom-in must keep cursor anchor.");
            control.ProcessPointer(center,-1,false,false,false);
            Check(Mathf.Abs(camera.orthographicSize-originalSize)<.001f,"Wheel zoom-out failed.");
            control.ZoomAt(center,1000);Check(Mathf.Abs(camera.orthographicSize-control.MinimumSize)<.001f,"Minimum zoom limit failed.");
            control.ZoomAt(center,-1000);Check(Mathf.Abs(camera.orthographicSize-control.MaximumSize)<.001f,"Maximum zoom limit failed.");
            camera.orthographicSize=originalSize;camera.transform.position=originalPosition;
            checks.Add("Wheel zoom directions, cursor anchor, minimum and maximum orthographic size limits.");
            control.ProcessPointer(center,0,true,true,false);control.ProcessPointer(center+Vector2.one,0,false,true,false);
            Check(camera.transform.position==originalPosition && !control.IsDragging,"Small click movement incorrectly starts pan.");
            control.ProcessPointer(end,0,false,true,false);
            Check(control.IsDragging && camera.transform.position.x<originalPosition.x && camera.transform.position.y<originalPosition.y,"Empty-ground left drag did not move the view.");
            Check(camera.transform.position.z==originalPosition.z,"Pan changed camera depth.");
            control.ProcessPointer(end,0,false,false,true);Vector3 stopped=camera.transform.position;
            control.ProcessPointer(center,0,false,false,false);Check(camera.transform.position==stopped && !control.IsDragging,"Release did not stop pan.");
            var turret=UnityEngine.Object.FindAnyObjectByType<BaseTurret>();build.Select(turret);
            control.ProcessPointer(center,0,true,true,false);control.ProcessPointer(end,0,false,true,false);
            Check(camera.transform.position==stopped,"Selected turret permits pan.");
            build.Cancel();CurrencyManager.Instance.TryAdd(CurrencyType.Iron,100);build.BeginBuild(0);Check(build.IsBuilding,"Test could not enter construction.");
            control.ProcessPointer(center,0,true,true,false);control.ProcessPointer(end,0,false,true,false);
            Check(camera.transform.position==stopped,"Construction permits camera drag.");build.Cancel();
            Check(!build.IsBuilding && !build.Selected,"Cancel did not clear build and selection.");
            checks.Add("Empty-ground drag, click threshold, release, depth preservation, selected-turret and build-mode gating, cancel clears selection.");
            build.Select(turret);yield return null;Canvas.ForceUpdateCanvases();
            foreach(var ui in new[]{UnityEngine.Object.FindAnyObjectByType<CurrencyHUD>().transform.Find("ResourcePanel"),UnityEngine.Object.FindAnyObjectByType<ArsenalHUD>().transform.Find("ArsenalPanel")})
            {
                var rect=(RectTransform)ui;Vector2 screen=RectTransformUtility.WorldToScreenPoint(null,rect.TransformPoint(rect.rect.center));
                float size=camera.orthographicSize;Vector3 position=camera.transform.position;
                control.ProcessPointer(screen,1,true,true,false);control.ProcessPointer(screen+Vector2.one*10,0,false,true,false);
                Check(camera.orthographicSize==size && camera.transform.position==position && !control.IsDragging,"UI pointer changed camera.");
            }
            build.Cancel();control.ProcessPointer(new Vector2(-100,-100),1,true,true,false);
            Check(!control.IsDragging,"Outside view begins drag.");
            checks.Add("Both UI panels and outside-view input block camera gestures.");
            for(int i=0;i<100;i++){
                control.ProcessPointer(center,0,true,true,false);control.ProcessPointer(end,0,false,true,false);control.ProcessPointer(end,0,false,false,true);
            }
            var bounds=terrain.bounds;Vector3 p=camera.transform.position;
            Check(p.x>=bounds.min.x+camera.orthographicSize*camera.aspect-.001f && p.y>=bounds.min.y+camera.orthographicSize-.001f,"Pan escaped large-map limits.");
            terrain.transform.localScale=originalScale;control.ZoomAt(center,-1000);
            Check(Mathf.Abs(camera.transform.position.x-terrain.bounds.center.x)<.001f && Mathf.Abs(camera.transform.position.y-terrain.bounds.center.y)<.001f,"Small map must center when viewport is larger.");
            checks.Add("Enlarged terrain expands pan bounds dynamically; edges clamp; maps smaller than the viewport are centered.");
            camera.orthographicSize=originalSize;camera.transform.position=originalPosition;
        }
        private void Finish(bool passed,string message)
        {
            EditorApplication.update-=Tick;Application.runInBackground=previousBackground;
            File.WriteAllText(CameraTools.Output+"/verification.json",JsonUtility.ToJson(new Result{passed=passed,message=message,checks=checks.ToArray()},true));
            Debug.Log("Camera verification: "+message);EditorApplication.isPlaying=false;
        }
        [Serializable]private class Result{public bool passed;public string message;public string[] checks;}
    }
}
