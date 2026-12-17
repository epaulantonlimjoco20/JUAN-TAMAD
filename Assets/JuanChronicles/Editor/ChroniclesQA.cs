using System;
using System.IO;
using UnityEditor;
using UnityEditor.TestTools.TestRunner.Api;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace AntingAnting.Editor
{
    // Both entry points run the same fixed Unity tests. The optional request expires with the Editor session.
    [InitializeOnLoad]
    public static class ChroniclesQA
    {
        const string Running = "AntingAnting.CampaignQA";
        const string Refreshing = "AntingAnting.CampaignQA.Refresh";
        const string RequestId = "AntingAnting.CampaignQA.Id";
        const string CaseNames = "AntingAnting.CampaignQA.Cases";
        const string InPlayer = "AntingAnting.CampaignQA.Player";
        const string Request = "Temp/RunJuanCampaignQA";
        const string Report = "Verification/Editor-QA.json";
        static readonly TestRunnerApi Runner;
        static double nextCheck;

        [Serializable]
        sealed class Evidence
        {
            public string editor, utc, request, platform, graphics, executionTarget, sceneValidation, playMode, detail;
            public int passed, failed, skipped;
        }

        static ChroniclesQA()
        {
            Runner=ScriptableObject.CreateInstance<TestRunnerApi>();
            Runner.RegisterCallbacks(new Results());
            if (!Application.isBatchMode)
            {
                EditorApplication.update+=CheckRequest;
            }
        }

        static void CheckRequest()
        {
            if(EditorApplication.timeSinceStartup<nextCheck)return;
            nextCheck=EditorApplication.timeSinceStartup+1;
            if(EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating ||
               SessionState.GetBool(Running,false) || !File.Exists(Request))return;
            if(DateTime.UtcNow-File.GetLastWriteTimeUtc(Request)>TimeSpan.FromMinutes(10))
            {File.Delete(Request);SessionState.EraseString(Refreshing);return;}
            string[] lines=File.ReadAllLines(Request);
            if(lines.Length==0 || string.IsNullOrWhiteSpace(lines[0]))return;
            string token=lines[0].Trim();
            if(SessionState.GetString(Refreshing,"-")!=token)
            {
                SessionState.SetString(Refreshing,token);
                AssetDatabase.Refresh();
                return;
            }
            File.Delete(Request);
            SessionState.EraseString(Refreshing);
            SessionState.SetString(RequestId,token);
            bool player=lines.Length>1 && lines[1]=="@player";
            SessionState.SetBool(InPlayer,player);
            int firstCase=player?2:1;
            SessionState.SetString(CaseNames,string.Join("\n",lines,firstCase,lines.Length-firstCase));
            Run();
        }

        [MenuItem("Juan Tamad/Run campaign QA")]
        public static void Run()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode || SessionState.GetBool(Running,false))return;
            if(EditorUtility.scriptCompilationFailed)
            {
                Save("Failed","Not Run","Unity reports compilation errors. Refresh the project and inspect the Console.");
                return;
            }
            for(int i=0;i<SceneManager.sceneCount;i++)
                if(SceneManager.GetSceneAt(i).isDirty)
                {
                    Save("Not Run","Not Run","The open scene has unsaved edits. Save it and select Run campaign QA.");
                    return;
                }
            try { ChroniclesBuild.Validate(); }
            catch(Exception ex){Save("Failed","Not Run",ex.ToString());Debug.LogException(ex);return;}
            Save("Passed","Not Run","Starting Unity Play Mode Test Runner.");
            SessionState.SetBool(Running,true);
            try
            {
                var filter=new Filter {testMode=TestMode.PlayMode,assemblyNames=new[]{"AntingAnting.PlayTests"}};
                string cases=SessionState.GetString(CaseNames,"");
                if(cases.Length>0)filter.testNames=cases.Split('\n');
                if(SessionState.GetBool(InPlayer,false))
                    filter.targetPlatform=EditorUserBuildSettings.activeBuildTarget;
                Runner.Execute(new ExecutionSettings(filter));
            }
            catch(Exception ex){SessionState.EraseBool(Running);Save("Passed","Failed",ex.ToString());Debug.LogException(ex);}
        }

        static void Save(string validation,string play,string detail,int passed=0,int failed=0,int skipped=0)
        {
            Directory.CreateDirectory("Verification");
            bool player=SessionState.GetBool(InPlayer,false);
            var result=new Evidence {editor=Application.unityVersion,utc=DateTime.UtcNow.ToString("o"),request=SessionState.GetString(RequestId,""),
                executionTarget=player?EditorUserBuildSettings.activeBuildTarget.ToString():"Editor",
                platform=Application.platform.ToString(),graphics=SystemInfo.graphicsDeviceName+" / "+SystemInfo.graphicsDeviceType,
                sceneValidation=validation,playMode=play,detail=detail,passed=passed,failed=failed,skipped=skipped};
            bool focused=SessionState.GetString(CaseNames,"").Length>0;
            string path=player?(focused?"Verification/Player-focused.json":"Verification/Player-QA.json"):focused?"Verification/Editor-focused.json":Report;
            string json=JsonUtility.ToJson(result,true);
            bool finished=play!="Not Run" || validation!="Passed";
            if(finished && Guid.TryParseExact(result.request,"N",out var requestId))
            {
                string archive=Path.Combine("Verification","Runs",requestId.ToString("N"));
                Directory.CreateDirectory(archive);
                if(detail.StartsWith("Verification/",StringComparison.Ordinal) &&
                   detail.EndsWith(".xml",StringComparison.Ordinal) && File.Exists(detail))
                    File.Copy(detail,Path.Combine(archive,Path.GetFileName(detail)),true);
                File.WriteAllText(Path.Combine(archive,Path.GetFileName(path)),json);
            }
            File.WriteAllText(path,json);
            if(finished){SessionState.EraseString(RequestId);SessionState.EraseString(CaseNames);SessionState.EraseBool(InPlayer);}
        }

        sealed class Results : IErrorCallbacks
        {
            public void RunStarted(ITestAdaptor tests) {}
            public void TestStarted(ITestAdaptor test) {}
            public void TestFinished(ITestResultAdaptor result) {}
            public void RunFinished(ITestResultAdaptor result)
            {
                if(!SessionState.GetBool(Running,false))return;
                SessionState.EraseBool(Running);
                bool focused=SessionState.GetString(CaseNames,"").Length>0;
                string baseName=SessionState.GetBool(InPlayer,false)?"PlayerPlayMode":"PlayMode";
                string path="Verification/"+baseName+(focused?"-focused":"")+".xml";
                TestRunnerApi.SaveResultToFile(result,path);
                bool ok=result.PassCount>0 && result.ResultState=="Passed" && result.SkipCount==0;
                Save("Passed",ok?"Passed":"Failed",path,result.PassCount,result.FailCount,result.SkipCount);
            }
            public void OnError(string message)
            {
                if(!SessionState.GetBool(Running,false))return;
                SessionState.EraseBool(Running);Save("Passed","Failed",message);
            }
        }
    }
}
