using System;
using System.IO;
using System.Reflection;
using Aetherfall.Core;
using Aetherfall.Player;
using Aetherfall.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Aetherfall.Editor
{
    [InitializeOnLoad]
    public static class CampaignRuntimeRegressionChecks
    {
        private const string RequestKey = "Aetherfall.CampaignRuntime.Requested";
        private const string DeadlineKey = "Aetherfall.CampaignRuntime.Deadline";
        private const string SavePathKey = "Aetherfall.CampaignRuntime.SavePath";
        private const string ArtifactRootKey = "Aetherfall.CampaignRuntime.ArtifactRoot";
        private static int stage;
        private static double lastTickTime;
        private static double nextStatusLog;
        private static double firstTalkStartedAt;
        private static Component retiredObjective;

        static CampaignRuntimeRegressionChecks()
        {
            string savePath = SessionState.GetString(SavePathKey, "");
            if (!string.IsNullOrEmpty(savePath)) SaveSystem.SetTestSavePathForRegressionChecks(savePath);
            EditorApplication.update -= Tick;
            EditorApplication.update += Tick;
        }

        [MenuItem("Aetherfall/17. Story runtime, save and retry regression")]
        public static void Run()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Campaign runtime regression requires Edit Mode.");

            string root = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "build",
                "story-runtime-check-" + Guid.NewGuid().ToString("N")));
            string savePath = Path.Combine(root, "aetherfall_save.json");
            if (SaveSystem.HasAnySaveAt(savePath))
                throw new IOException("Unique story runtime test save is already occupied.");

            SaveSystem.SetTestSavePathForRegressionChecks(savePath);
            var initialSave=new SaveData { trackedMissionId = "H01" };
            initialSave.missionProgress.Add(new MissionProgress{id="H01",completedSteps=0});
            if (!SaveSystem.Save(initialSave))
            {
                SaveSystem.SetTestSavePathForRegressionChecks(null);
                throw new IOException("Could not create the isolated story runtime test save.");
            }

            SessionState.SetString(SavePathKey, savePath);
            SessionState.SetString(ArtifactRootKey, root);
            SessionState.SetFloat(DeadlineKey, (float)(EditorApplication.timeSinceStartup + 600d));
            SessionState.SetBool(RequestKey, true);
            stage = 0;
            lastTickTime=EditorApplication.timeSinceStartup;
            nextStatusLog=lastTickTime;
            firstTalkStartedAt=0d;
            retiredObjective = null;
            EditorSceneManager.OpenScene("Assets/Scenes/MainWorld.unity", OpenSceneMode.Single);
            EditorApplication.isPlaying = true;
        }

        private static void Tick()
        {
            if (!SessionState.GetBool(RequestKey, false)) return;
            if (EditorApplication.timeSinceStartup > SessionState.GetFloat(DeadlineKey, 0f))
            {
                Fail(new TimeoutException("Campaign runtime, save and retry regression exceeded 600 seconds."));
                return;
            }
            double now=EditorApplication.timeSinceStartup;
            if (!EditorApplication.isPlaying)
            {
                LogStatus(now,"waiting for Play Mode; frame="+Time.frameCount);
                return;
            }
            float delta=Mathf.Clamp((float)(now-lastTickTime),0f,.05f);
            if(delta<.005f)return;
            lastTickTime=now;

            try
            {
                if (SceneManager.GetActiveScene().path != "Assets/Scenes/MainWorld.unity")
                {
                    LogStatus(now,"waiting for MainWorld scene");
                    return;
                }
                var game = GameManager.Instance;
                var player = PlayerController.Instance;
                Type directorType=typeof(SaveSystem).Assembly.GetType("Aetherfall.Campaign.CampaignDirector");
                if(directorType==null)throw new TypeLoadException("CampaignDirector is not available in the runtime assembly.");
                var director = UnityEngine.Object.FindObjectOfType(directorType) as Component;
                if (!game || !player || !director)
                {
                    LogStatus(now,"waiting for runtime singletons; game="+(bool)game+", player="+(bool)player+
                        ", director="+(bool)director+", frame="+Time.frameCount);
                    return;
                }
                if (!game.HasStarted)
                {
                    game.ContinueCampaign();
                    var menu=UnityEngine.Object.FindObjectOfType<MainMenuAndPauseUI>();
                    if(menu&&menu.IsMenuOpen)menu.OpenMenu(false);
                    if(Time.timeScale==0f)
                        throw new InvalidOperationException("Isolated story campaign remained paused after continuing.");
                }
                if(!game.HasStarted)
                    throw new InvalidOperationException("Isolated story save could not start a campaign.");

                if (stage == 0) DriveFirstTalk(game, player, director,delta);
                else if (stage == 1) SaveAndRetry(game, player, director);
                else if (stage == 2) VerifyRetry(game, director);
            }
            catch (Exception exception)
            {
                Fail(exception);
            }
        }

        private static void LogStatus(double now,string message)
        {
            if(now<nextStatusLog)return;
            Debug.Log("Aetherfall STORY E2E STATUS: "+message);
            nextStatusLog=now+20d;
        }

        private static void DriveFirstTalk(GameManager game, PlayerController player, Component director,float deltaTime)
        {
            object mission = GetProperty(director, "TrackedMission");
            int step = GetProperty<int>(director, "TrackedStep");
            string missionId = GetProperty<string>(mission, "Id");
            if (missionId != "H01") throw new InvalidOperationException("Isolated campaign did not start at H01.");
            if (step > 0) { stage = 1; return; }
            if(firstTalkStartedAt<=0d)firstTalkStartedAt=EditorApplication.timeSinceStartup;
            object objective = GetProperty(director, "Objective");
            string kind = GetProperty<object>(objective, "Kind").ToString();
            if (kind != "Talk") throw new InvalidOperationException("H01 first objective is not the authored Talk objective.");
            Component runtime = GetProperty<Component>(director, "SceneObjective");
            var input = GameInput.Current;
            if (!runtime || !input) throw new InvalidOperationException("H01 Talk runtime or input is missing.");

            Component conversation = null;
            foreach (Component component in director.GetComponents<Component>())
                if (component && component.GetType().Name == "CampaignConversation")
                { conversation = component; break; }
            if (conversation)
            {
                Type conversationType = conversation.GetType();
                bool open = (bool)conversationType.GetProperty("IsOpen",BindingFlags.Static|BindingFlags.NonPublic)
                    .GetValue(null);
                if (open)
                {
                    bool awaitingChoice = (bool)GetProperty(conversation,"AwaitingChoice");
                    LogStatus(EditorApplication.timeSinceStartup,"advancing H01 conversation; awaitingChoice="+awaitingChoice+
                        ", frame="+Time.frameCount);
                    if (awaitingChoice) Invoke(conversation,"Choose",0);
                    else Invoke(conversation,"Next");
                    return;
                }
            }

            Vector3 marker = GetProperty<Vector3>(runtime,"Marker");
            Vector3 flat = marker-player.transform.position;
            flat.y=0f;
            float distance=flat.magnitude;
            double now=EditorApplication.timeSinceStartup;
            LogStatus(now,"driving H01 Talk; flatDistance="+distance+", worldDistance="+
                Vector3.Distance(player.transform.position,marker)+", player="+player.transform.position+
                ", marker="+marker+", inVehicle="+player.IsInVehicle+", controllerEnabled="+
                player.Controller.enabled+", grounded="+player.Controller.isGrounded+", velocity="+
                player.Controller.velocity+", timeScale="+Time.timeScale+", frame="+Time.frameCount);
            if(now-firstTalkStartedAt>45d)
                throw new TimeoutException("H01 Talk did not advance within 45 seconds; flatDistance="+distance+
                    ", worldDistance="+Vector3.Distance(player.transform.position,marker)+", player="+
                    player.transform.position+", marker="+marker+", inVehicle="+player.IsInVehicle+
                    ", controllerEnabled="+player.Controller.enabled+", velocity="+player.Controller.velocity+
                    ", timeScale="+Time.timeScale+", conversationConsumesInput="+
                    GetProperty<bool>(conversation,"ConsumesInput"));
            if(distance>3f)
            {
                Vector3 move=flat.normalized*Mathf.Min(6f*deltaTime,distance-3f);
                player.Controller.Move(move);
                return;
            }

            SetProperty(input,"Interact",true);
            Invoke(runtime,"Update");
            if(GetProperty<int>(director,"TrackedStep")>0)
            {
                if(!game.SaveProgress())throw new InvalidOperationException("H01 Talk progress was not persisted.");
                Debug.Log("Aetherfall STORY INTERACTION PASS: H01 Talk completed through CampaignObjectiveRuntime and CampaignConversation.");
                stage=1;
            }
        }

        private static void SaveAndRetry(GameManager game, PlayerController player, Component director)
        {
            if (GetProperty<string>(GetProperty(director,"TrackedMission"),"Id")!="H01"||
                GetProperty<int>(director,"TrackedStep")!=1)
                throw new InvalidOperationException("H01 Talk did not persist at the following Kinetic objective.");
            var progress=game.CurrentSave.missionProgress.Find(item=>item.id=="H01");
            if(progress==null||progress.completedSteps!=1||!game.SaveProgress())
                throw new InvalidOperationException("H01 objective progress could not be saved before retry.");
            if(!SaveSystem.TryLoad(out var disk)||disk.missionProgress.Find(item=>item.id=="H01")?.completedSteps!=1)
                throw new InvalidOperationException("The isolated save file did not retain H01 progress.");

            retiredObjective=GetProperty<Component>(director,"SceneObjective");
            stage=2;
            player.currentHealth=1f;
            player.TakeDamage(2f);
        }

        private static void VerifyRetry(GameManager game, Component director)
        {
            if (!PlayerController.Instance || !GameInput.Current || !director)
                return; // the scene reload is still reconstructing its runtime objects.
            if (retiredObjective) return;
            if (GetProperty<string>(GetProperty(director,"TrackedMission"),"Id")!="H01"||
                GetProperty<int>(director,"TrackedStep")!=1)
                throw new InvalidOperationException("Death/retry did not reconstruct the saved H01 Kinetic objective.");
            if(game.CurrentSave.deathsCount!=1||
                game.CurrentSave.missionProgress.Find(item=>item.id=="H01")?.completedSteps!=1)
                throw new InvalidOperationException("Death/retry lost progress or failed to record exactly one death.");
            if(!SaveSystem.TryLoad(out var disk)||disk.deathsCount!=1||
                disk.missionProgress.Find(item=>item.id=="H01")?.completedSteps!=1)
                throw new InvalidOperationException("Disk reload did not preserve the retry state.");

            Debug.Log("Aetherfall STORY RUNTIME PASS: H01 Talk interaction, save/load, death and retry reconstructed Kinetic step 2. Isolated artifact: "+
                SessionState.GetString(ArtifactRootKey,""));
            Finish(0);
        }

        private static T GetProperty<T>(object target,string name) => (T)GetProperty(target,name);
        private static object GetProperty(object target,string name)
        {
            if(target==null)throw new ArgumentNullException(nameof(target));
            var property=target.GetType().GetProperty(name,BindingFlags.Instance|BindingFlags.Static|BindingFlags.Public|BindingFlags.NonPublic);
            if(property==null)throw new MissingMemberException(target.GetType().FullName,name);
            MethodInfo getter=property.GetGetMethod(true);
            if(getter==null)throw new MissingMethodException(target.GetType().FullName,"get_"+name);
            return getter.Invoke(getter.IsStatic?null:target,null);
        }

        private static void SetProperty(object target,string name,object value)
        {
            var property=target.GetType().GetProperty(name,BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic);
            var setter=property?.GetSetMethod(true);
            if(setter==null)throw new MissingMethodException(target.GetType().FullName,"set_"+name);
            setter.Invoke(target,new[]{value});
        }

        private static void Invoke(object target,string name,params object[] arguments)
        {
            var method=target.GetType().GetMethod(name,BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic);
            if(method==null)throw new MissingMethodException(target.GetType().FullName,name);
            method.Invoke(target,arguments);
        }

        private static void Fail(Exception exception)
        {
            Debug.LogException(exception);
            Finish(1);
        }

        private static void Finish(int exitCode)
        {
            SessionState.SetBool(RequestKey,false);
            SessionState.SetString(SavePathKey,"");
            SaveSystem.SetTestSavePathForRegressionChecks(null);
            EditorApplication.isPlaying=false;
            EditorApplication.delayCall+=()=>EditorApplication.Exit(exitCode);
        }
    }
}