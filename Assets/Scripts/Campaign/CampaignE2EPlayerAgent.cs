#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Aetherfall.AI;
using Aetherfall.Core;
using Aetherfall.Player;
using Aetherfall.UI;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Aetherfall.Campaign
{
    [DefaultExecutionOrder(-100)]
    public sealed class CampaignE2EPlayerAgent : MonoBehaviour
    {
        private const float MaximumRunSeconds = 3600f;
        private const int MaximumObjectiveRetries = 2;
        private const float NormalTimeScale = 3.5f;
        private static readonly FieldInfo FieldworkField = typeof(CampaignObjectiveRuntime).GetField(
            "fieldwork", BindingFlags.Instance | BindingFlags.NonPublic);
        private static readonly FieldInfo LandmarkField = typeof(CampaignObjectiveRuntime).GetField(
            "landmark", BindingFlags.Instance | BindingFlags.NonPublic);

        [Serializable]
        private sealed class RunReport
        {
            public bool passed;
            public string status;
            public string failure;
            public string startedUtc;
            public string finishedUtc;
            public string savePath;
            public int mainMissionsCompleted;
            public int objectivesCompleted;
            public int deaths;
            public float gameTimeSeconds;
            public bool saveReloadVerified;
            public bool epilogueVerified;
            public List<string> events = new List<string>();
        }

        private readonly RunReport report = new RunReport();
        private readonly Dictionary<string, int> retriesByObjective = new Dictionary<string, int>();
        private string reportPath;
        private float startedAt;
        private float objectiveStartedAt;
        private string objectiveKey = "";
        private string expectedReloadMission;
        private bool startRequested;
        private bool waitingForLoad;
        private bool loadObserved;
        private bool finished;
        private bool reloadingAtH05;
        private bool epilogueWaitStarted;
        private float epilogueWaitUntil;
        private int objectiveRetries;
        private int completedObjectives;
        private int lastDeathCount;
        private int nextInteractionFrame;
        private float nextShotTime;
        private float nextActionTime;
        private Vector3 previousPosition;
        private float stuckFor;
        private int avoidanceDirection = 1;

        public static void Begin(string outputPath)
        {
            if (!GameManager.Instance) throw new InvalidOperationException("GameManager wurde in der Startszene nicht erzeugt.");
            var agent = GameManager.Instance.GetComponent<CampaignE2EPlayerAgent>();
            if (!agent) agent = GameManager.Instance.gameObject.AddComponent<CampaignE2EPlayerAgent>();
            agent.Initialize(outputPath);
        }

        private void Initialize(string outputPath)
        {
            reportPath = outputPath;
            startedAt = Time.realtimeSinceStartup;
            report.startedUtc = DateTime.UtcNow.ToString("o");
            report.savePath = Environment.GetEnvironmentVariable("AETHERFALL_E2E_SAVE_PATH") ?? "";
            previousPosition = PlayerController.Instance ? PlayerController.Instance.transform.position : Vector3.zero;
            lastDeathCount = GameManager.Instance.CurrentSave.deathsCount;
            SceneManager.sceneLoaded += OnSceneLoaded;
            Log("RUN START · echte Gameplay-Runtime · Save-Pfad isoliert");
        }

        private void OnDestroy() => SceneManager.sceneLoaded -= OnSceneLoaded;

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            loadObserved = true;
            objectiveStartedAt = Time.realtimeSinceStartup;
            stuckFor = 0f;
            Log("SZENE GELADEN · " + scene.name);
        }

        private void Update()
        {
            if (finished || string.IsNullOrEmpty(reportPath)) return;
            if (Time.realtimeSinceStartup - startedAt > MaximumRunSeconds)
            {
                Fail("Der vollständige Hauptkampagnenlauf überschritt das Zeitlimit von einer Stunde.");
                return;
            }

            GameManager game = GameManager.Instance;
            if (!game) return;
            GameInput input = GameInput.Current;
            if (!startRequested)
            {
                startRequested = true;
                game.NewCampaign(true);
                Log("NEUE KAMPAGNE · regulärer GameManager-Start und Szenenaufbau");
                return;
            }
            if (!game.HasStarted || !input || !PlayerController.Instance || !CampaignDirector.Instance) return;
            if (game.SaveFailed)
            {
                Fail("Das echte Save-System meldete einen fehlgeschlagenen Schreibvorgang.");
                return;
            }

            CampaignDirector director = CampaignDirector.Instance;
            PlayerController player = PlayerController.Instance;
            if (waitingForLoad)
            {
                if (!loadObserved || director.TrackedMission == null || !player) return;
                if (director.TrackedMission.Id != expectedReloadMission)
                {
                    Fail($"Spielstand-Neuladen stellte {director.TrackedMission.Id} statt {expectedReloadMission} wieder her.");
                    return;
                }
                waitingForLoad = false;
                loadObserved = false;
                if (reloadingAtH05)
                {
                    report.saveReloadVerified = true;
                    Log("SAVE/LOAD PASS · H05→H06 aus dem gespeicherten Missionstracker wiederhergestellt");
                }
                else
                    Log("OBJECTIVE RETRY PASS · gespeicherter Missionstracker nach Szenenreload wiederhergestellt");
            }

            if (game.CurrentSave.deathsCount > lastDeathCount)
            {
                Log($"KONTROLLPUNKT-RETRY · Tod {game.CurrentSave.deathsCount}, Runtime wird nach echtem Respawn fortgesetzt");
                lastDeathCount = game.CurrentSave.deathsCount;
            }

            if (game.CurrentSave.campaignCompleted)
            {
                CompleteRun(game, director);
                return;
            }

            if (director.TrackedMission == null || !director.TrackedMission.IsMain)
            {
                Fail("Die Kampagne hat vor dem Epilog keine verfügbare Hauptmission mehr.");
                return;
            }

            if (!reloadingAtH05 && director.CountCompleted(true) >= 5)
            {
                VerifyAndReloadSave(game, director);
                return;
            }

            CampaignObjectiveRuntime runtime = director.SceneObjective;
            if (!runtime || director.Objective == null)
            {
                Fail($"Mission {director.TrackedMission.Id} besitzt kein aktives Laufzeitobjective.");
                return;
            }

            string key = director.TrackedMission.Id + "/" + director.TrackedStep;
            if (key != objectiveKey)
            {
                if (!string.IsNullOrEmpty(objectiveKey))
                {
                    completedObjectives++;
                    retriesByObjective.Remove(objectiveKey);
                }
                objectiveKey = key;
                objectiveStartedAt = Time.realtimeSinceStartup;
                objectiveRetries = retriesByObjective.TryGetValue(key, out int retries) ? retries : 0;
                stuckFor = 0f;
                Log($"OBJECTIVE START · {key} · {director.Objective.Kind} · {director.Objective.Site.Name}");
            }

            float stageLimit = director.Objective.Kind == ObjectiveKind.Boss ? 420f : 240f;
            if (Time.realtimeSinceStartup - objectiveStartedAt > stageLimit)
            {
                if (objectiveRetries >= MaximumObjectiveRetries)
                {
                    Fail($"Objective {key} blieb nach {MaximumObjectiveRetries} echten Reload-Wiederholungen ungelöst; Prompt: {runtime.Prompt}");
                    return;
                }
                objectiveRetries++;
                retriesByObjective[key] = objectiveRetries;
                objectiveStartedAt = Time.realtimeSinceStartup;
                Log($"OBJECTIVE RETRY {objectiveRetries}/{MaximumObjectiveRetries} · {key} · {runtime.Prompt}");
                expectedReloadMission = game.CurrentSave.trackedMissionId;
                waitingForLoad = true;
                loadObserved = false;
                if (!game.SaveProgress() || !game.ReloadSavedCampaignForE2E())
                {
                    waitingForLoad = false;
                    Fail("Objective-Retry konnte den echten Spielstand nicht speichern und neu laden.");
                    return;
                }
                return;
            }

            bool combat = director.Objective.Kind == ObjectiveKind.Boss ||
                FindObjectiveEnemies(runtime, director.Objective.Kind).Length > 0;
            bool overlay = CampaignConversation.IsOpen || InvestigationBoard.IsOpen;
            var menu = game.GetComponent<MainMenuAndPauseUI>();
            overlay |= menu && menu.IsMenuOpen;
            if (!overlay) Time.timeScale = combat ? 1f : NormalTimeScale;

            var frame = new E2EGameplayInput();
            if (CampaignConversation.IsOpen)
                frame.Interact = true;
            else if (InvestigationBoard.IsOpen)
                DriveInvestigationBoard(director, ref frame);
            else
                DriveObjective(game, director, player, runtime, ref frame);

            input.ApplyE2EInput(frame);
            UpdateStuckState(player, frame);
        }

        private void DriveInvestigationBoard(CampaignDirector director, ref E2EGameplayInput frame)
        {
            InvestigationCase file = director.CurrentInvestigation;
            if (file == null)
            {
                Fail("Das Ermittlungsboard ist offen, aber die aktive Akte fehlt.");
                return;
            }
            var board = FindObjectsByType<InvestigationBoard>(FindObjectsSortMode.None).FirstOrDefault();
            if (!board)
            {
                Fail("Die aktive Ermittlungsoberfläche konnte nicht gefunden werden.");
                return;
            }
            if (board.HasSelection)
            {
                frame.Interact = true;
                return;
            }

            int correct = file.Conclusions.FindIndex(conclusion => conclusion.Correct);
            if (correct < 0)
            {
                Fail("Die Ermittlungsakte hat keine belegte Schlussfolgerung.");
                return;
            }
            if (board.SelectedChoice != correct)
                frame.Move = new Vector2(0f, board.SelectedChoice > correct ? 1f : -1f);
            frame.Interact = true;
        }

        private void DriveObjective(GameManager game, CampaignDirector director, PlayerController player,
            CampaignObjectiveRuntime runtime, ref E2EGameplayInput frame)
        {
            ObjectiveKind kind = director.Objective.Kind;
            if (kind == ObjectiveKind.Boss)
            {
                DriveBoss(player, runtime, ref frame);
                return;
            }
            if (kind == ObjectiveKind.Kinetic)
            {
                DriveCargo(player, runtime, director, ref frame);
                return;
            }

            EnemyAI[] enemies = FindObjectiveEnemies(runtime, kind);
            if (enemies.Length > 0 && (kind == ObjectiveKind.Defense || kind == ObjectiveKind.Escort))
            {
                DriveMissionCombat(player, runtime, director, kind, enemies, ref frame);
                return;
            }

            Vector3 marker = ObjectiveMarker(runtime, player.transform.position);
            bool landmark = kind == ObjectiveKind.Landmark;
            float stop = kind == ObjectiveKind.Escort ? 2.3f : landmark ? 1.1f : 1.4f;
            MoveToward(player, marker, stop, ref frame);

            if (kind == ObjectiveKind.Landmark && IsLandmarkTransportMoving(runtime)) return;

            float distance = FlatDistance(player.transform.position, marker);
            bool closeEnough = distance <= (kind == ObjectiveKind.Escort ? 3.5f : landmark ? 2.6f : 2.5f);
            string prompt = runtime.Prompt ?? "";
            bool mustInteract = prompt.IndexOf("Aktion", StringComparison.OrdinalIgnoreCase) >= 0 ||
                prompt.IndexOf("bestätigen", StringComparison.OrdinalIgnoreCase) >= 0;
            if (kind == ObjectiveKind.Landmark && closeEnough &&
                (prompt.IndexOf("Plattform stellen", StringComparison.OrdinalIgnoreCase) >= 0 ||
                 prompt.IndexOf("Zug steigen", StringComparison.OrdinalIgnoreCase) >= 0))
                mustInteract = true;
            if (closeEnough && mustInteract && Time.frameCount >= nextInteractionFrame)
            {
                frame.Interact = true;
                nextInteractionFrame = Time.frameCount + 7;
            }
        }

        private void DriveCargo(PlayerController player, CampaignObjectiveRuntime runtime,
            CampaignDirector director, ref E2EGameplayInput frame)
        {
            if (HasIncompleteFieldwork(runtime))
            {
                Vector3 marker = ObjectiveMarker(runtime, player.transform.position);
                MoveToward(player, marker, 1.4f, ref frame);
                string prompt = runtime.Prompt ?? "";
                bool needsInteraction = prompt.IndexOf("Aktion", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    prompt.IndexOf("bestätigen", StringComparison.OrdinalIgnoreCase) >= 0;
                if (FlatDistance(player.transform.position, marker) <= 2.5f && needsInteraction &&
                    Time.frameCount >= nextInteractionFrame)
                {
                    frame.Interact = true;
                    nextInteractionFrame = Time.frameCount + 7;
                }
                return;
            }

            var glove = player.GetComponent<KineticGlove>();
            if (!glove)
            {
                Fail("Kinetik-Handschuh fehlt im aktiven Spielerobjekt.");
                return;
            }
            Rigidbody cargo = runtime.GetComponentsInChildren<Rigidbody>().FirstOrDefault(body =>
                body && body.name == "Bergungsgut");
            if (!cargo)
            {
                MoveToward(player, runtime.Marker, 1.8f, ref frame);
                return;
            }

            if (glove.HeldBody != cargo)
            {
                Vector3 cargoTarget = cargo.position;
                MoveToward(player, cargoTarget, 3.3f, ref frame);
                if (FlatDistance(player.transform.position, cargoTarget) <= 4.2f)
                {
                    AimAt(player, cargoTarget + Vector3.up * .12f, ref frame);
                    if (Time.frameCount >= nextInteractionFrame)
                    {
                        frame.Glove = true;
                        nextInteractionFrame = Time.frameCount + 9;
                    }
                }
                return;
            }

            Vector3 pad = runtime.Marker;
            Vector3 toPad = pad - player.transform.position;
            toPad.y = 0f;
            if (toPad.sqrMagnitude < .01f) toPad = player.transform.forward;
            Vector3 playerTarget = pad - toPad.normalized * 2.7f;
            MoveToward(player, playerTarget, .65f, ref frame);
            AimAt(player, pad, ref frame);
            if (FlatDistance(player.transform.position, playerTarget) <= .85f &&
                Time.frameCount >= nextInteractionFrame)
            {
                frame.Glove = true;
                nextInteractionFrame = Time.frameCount + 10;
            }
        }

        private void DriveMissionCombat(PlayerController player, CampaignObjectiveRuntime runtime,
            CampaignDirector director, ObjectiveKind kind, EnemyAI[] enemies, ref E2EGameplayInput frame)
        {
            EnemyAI target = enemies.OrderBy(enemy =>
                (enemy.transform.position - player.transform.position).sqrMagnitude).First();
            Vector3 playerGoal;
            if (kind == ObjectiveKind.Defense)
            {
                Vector3 station = director.Objective.Site.Position;
                Vector3 away = player.transform.position - target.transform.position;
                away.y = 0f;
                if (away.sqrMagnitude < .1f) away = Vector3.back;
                playerGoal = station + away.normalized * 7.5f;
            }
            else
            {
                playerGoal = target.transform.position;
                Vector3 toward = playerGoal - player.transform.position;
                toward.y = 0f;
                if (toward.magnitude > 9f) playerGoal -= toward.normalized * 8f;
            }

            MoveToward(player, playerGoal, kind == ObjectiveKind.Defense ? 1.8f : 7f, ref frame);
            FireAt(player, target.transform.position + Vector3.up * 1.05f, ref frame);
        }

        private void DriveBoss(PlayerController player, CampaignObjectiveRuntime runtime, ref E2EGameplayInput frame)
        {
            BossMonolithCore boss = runtime.GetComponentInChildren<BossMonolithCore>();
            if (!boss)
            {
                MoveToward(player, runtime.Marker, 18f, ref frame);
                return;
            }

            EnemyAI[] drones = FindObjectiveEnemies(runtime, ObjectiveKind.Boss);
            if (drones.Length > 0)
            {
                EnemyAI drone = drones.OrderBy(enemy =>
                    (enemy.transform.position - player.transform.position).sqrMagnitude).First();
                MoveToward(player, boss.transform.position + RadialFrom(boss.transform.position,
                    player.transform.position) * 15f, 4f, ref frame);
                FireAt(player, drone.transform.position + Vector3.up * 1.05f, ref frame);
                return;
            }

            BossShieldGenerator shield = FindObjectsByType<BossShieldGenerator>(FindObjectsSortMode.None)
                .Where(generator => generator && generator.boss == boss)
                .OrderBy(generator => (generator.transform.position - player.transform.position).sqrMagnitude)
                .FirstOrDefault();
            Transform target = shield ? shield.transform : boss.transform;
            Vector3 radial = RadialFrom(boss.transform.position, player.transform.position);
            Vector3 safePosition = boss.transform.position + radial * 15f;
            if (boss.Status != null && boss.Status.Contains("Ausweichen"))
            {
                Vector3 tangent = Vector3.Cross(Vector3.up, radial).normalized * avoidanceDirection;
                safePosition = player.transform.position + tangent * 5f;
                frame.Boost = true;
                if (Time.time >= nextActionTime)
                {
                    avoidanceDirection *= -1;
                    nextActionTime = Time.time + 1.1f;
                }
            }
            MoveToward(player, safePosition, 2f, ref frame);
            float targetHeight = shield ? .9f : 1.1f;
            FireAt(player, target.position + Vector3.up * targetHeight, ref frame);
        }

        private void FireAt(PlayerController player, Vector3 target, ref E2EGameplayInput frame)
        {
            var weapons = player.GetComponent<WeaponSystem>();
            if (!weapons) return;
            AimAt(player, target, ref frame);
            frame.Aim = true;
            int weapon = weapons.CurrentWeaponIndex;
            if (weapon < 0 || weapon >= weapons.currentAmmo.Length) return;
            if (weapons.currentAmmo[weapon] <= 0)
            {
                frame.Reload = true;
                return;
            }
            if (weapons.Reloading) return;
            frame.Fire = true;
            if (Time.time >= nextShotTime)
            {
                frame.FirePressed = true;
                nextShotTime = Time.time + Mathf.Max(.12f, weapons.fireRates[weapon]);
            }
        }

        private void MoveToward(PlayerController player, Vector3 target, float stopDistance,
            ref E2EGameplayInput frame)
        {
            Vector3 delta = target - player.transform.position;
            delta.y = 0f;
            float distance = delta.magnitude;
            if (distance <= stopDistance)
            {
                frame.Move = Vector2.zero;
                frame.Boost = false;
                return;
            }

            Vector3 direction = delta / distance;
            if (distance > 2.5f && Physics.SphereCast(player.transform.position + Vector3.up * .9f,
                .32f, direction, out _, Mathf.Min(2f, distance - 1f), ~(1 << 2), QueryTriggerInteraction.Ignore))
            {
                Vector3 left = Quaternion.Euler(0f, -55f * avoidanceDirection, 0f) * direction;
                Vector3 right = Quaternion.Euler(0f, 55f * avoidanceDirection, 0f) * direction;
                bool leftBlocked = Physics.SphereCast(player.transform.position + Vector3.up * .9f, .32f,
                    left, out _, 2.2f, ~(1 << 2), QueryTriggerInteraction.Ignore);
                bool rightBlocked = Physics.SphereCast(player.transform.position + Vector3.up * .9f, .32f,
                    right, out _, 2.2f, ~(1 << 2), QueryTriggerInteraction.Ignore);
                if (leftBlocked != rightBlocked) direction = leftBlocked ? right : left;
                else if (stuckFor > .8f) direction = stuckFor % 2f < 1f ? left : right;
            }

            Vector3 local = player.transform.InverseTransformDirection(direction);
            frame.Move = Vector2.ClampMagnitude(new Vector2(local.x, local.z), 1f);
            frame.Boost = distance > 8f;
        }

        private static void AimAt(PlayerController player, Vector3 target, ref E2EGameplayInput frame)
        {
            Vector3 direction = target - player.playerCamera.transform.position;
            if (direction.sqrMagnitude < .01f) return;
            Vector3 flat = direction;
            flat.y = 0f;
            if (flat.sqrMagnitude > .01f)
            {
                float yaw = Quaternion.LookRotation(flat).eulerAngles.y;
                float yawDelta = Mathf.DeltaAngle(player.transform.eulerAngles.y, yaw);
                frame.Look.x = Mathf.Clamp(yawDelta / Mathf.Max(.1f, player.mouseSensitivity), -3.2f, 3.2f);
            }
            float desiredPitch = -Mathf.Atan2(direction.y, Mathf.Max(.01f, flat.magnitude)) * Mathf.Rad2Deg;
            float currentPitch = player.playerCamera.transform.localEulerAngles.x;
            if (currentPitch > 180f) currentPitch -= 360f;
            frame.Look.y = Mathf.Clamp((currentPitch - desiredPitch) /
                Mathf.Max(.1f, player.mouseSensitivity), -2.8f, 2.8f);
        }

        private Vector3 ObjectiveMarker(CampaignObjectiveRuntime runtime, Vector3 playerPosition)
        {
            object fieldwork = FieldworkField?.GetValue(runtime);
            if (fieldwork != null)
            {
                MethodInfo e2eMarker = fieldwork.GetType().GetMethod("E2EMarker",
                    BindingFlags.Instance | BindingFlags.NonPublic);
                if (e2eMarker != null) return (Vector3)e2eMarker.Invoke(fieldwork, new object[] { playerPosition });
            }
            return runtime.Marker;
        }

        private static bool HasIncompleteFieldwork(CampaignObjectiveRuntime runtime)
        {
            object fieldwork = FieldworkField?.GetValue(runtime);
            PropertyInfo complete = fieldwork?.GetType().GetProperty("Complete",
                BindingFlags.Instance | BindingFlags.NonPublic);
            return complete != null && !(bool)complete.GetValue(fieldwork);
        }

        private static bool IsLandmarkTransportMoving(CampaignObjectiveRuntime runtime)
        {
            object landmark = LandmarkField?.GetValue(runtime);
            if (landmark == null) return false;
            FieldInfo transporting = landmark.GetType().GetField("transporting", BindingFlags.Instance | BindingFlags.NonPublic);
            return transporting != null && (bool)transporting.GetValue(landmark);
        }

        private static EnemyAI[] FindObjectiveEnemies(CampaignObjectiveRuntime runtime, ObjectiveKind kind)
        {
            return FindObjectsByType<EnemyAI>(FindObjectsSortMode.None)
                .Where(enemy => enemy && enemy.health > 0f &&
                    (enemy.transform.IsChildOf(runtime.transform) || kind == ObjectiveKind.Boss &&
                     runtime.GetComponentInChildren<BossMonolithCore>() &&
                     FlatDistance(enemy.transform.position, runtime.GetComponentInChildren<BossMonolithCore>().transform.position) < 70f))
                .ToArray();
        }

        private static Vector3 RadialFrom(Vector3 center, Vector3 position)
        {
            Vector3 radial = position - center;
            radial.y = 0f;
            return radial.sqrMagnitude < .01f ? Vector3.back : radial.normalized;
        }

        private static float FlatDistance(Vector3 first, Vector3 second) =>
            Vector2.Distance(new Vector2(first.x, first.z), new Vector2(second.x, second.z));

        private void UpdateStuckState(PlayerController player, E2EGameplayInput frame)
        {
            if (frame.Move.sqrMagnitude < .01f)
            {
                stuckFor = 0f;
                previousPosition = player.transform.position;
                return;
            }
            float movement = FlatDistance(previousPosition, player.transform.position);
            if (movement < .025f) stuckFor += Time.deltaTime;
            else
            {
                stuckFor = 0f;
                previousPosition = player.transform.position;
            }
            if (stuckFor > 2.5f)
            {
                avoidanceDirection *= -1;
                stuckFor = 0f;
            }
        }

        private void VerifyAndReloadSave(GameManager game, CampaignDirector director)
        {
            if (!game.SaveProgress() || !SaveSystem.TryLoad(out SaveData loaded) ||
                !CampaignSaveValidator.IsValid(loaded) || !loaded.missionProgress.Any(entry => entry.id == "H05" && entry.completedSteps > 0))
            {
                Fail("Der Save-/Load-Zwischentest bei H05 konnte den tatsächlichen Kampagnenstand nicht verifizieren.");
                return;
            }
            expectedReloadMission = loaded.trackedMissionId;
            reloadingAtH05 = true;
            waitingForLoad = true;
            loadObserved = false;
            if (!game.ReloadSavedCampaignForE2E())
            {
                waitingForLoad = false;
                Fail("Der Spielstand wurde serialisiert, ließ sich aber nicht über den echten Load-Pfad fortsetzen.");
                return;
            }
            Log("SAVE/LOAD REQUEST · echte Datei gelesen, validiert und H05→H06 aus dem gespeicherten Missionstracker neu geladen");
        }

        private void CompleteRun(GameManager game, CampaignDirector director)
        {
            CampaignMission finalMission = director.Catalog.ById["H30"];
            bool allMain = director.Catalog.Missions.Where(mission => mission.IsMain).All(director.IsComplete);
            bool finalSaved = game.SaveProgress() && SaveSystem.TryLoad(out SaveData loaded) &&
                CampaignSaveValidator.IsValid(loaded) && loaded.campaignCompleted &&
                loaded.missionProgress.Any(entry => entry.id == "H30" && entry.completedSteps >= finalMission.Objectives.Count);
            report.mainMissionsCompleted = director.CountCompleted(true);
            report.objectivesCompleted = completedObjectives;
            report.deaths = game.CurrentSave.deathsCount;
            report.gameTimeSeconds = game.CurrentSave.playTimeSeconds;
            report.epilogueVerified = allMain && game.CurrentSave.campaignCompleted && finalSaved &&
                !string.IsNullOrWhiteSpace(game.ActiveBannerText) &&
                game.ActiveBannerText.IndexOf(finalMission.Outcome, StringComparison.Ordinal) >= 0;
            if (!report.saveReloadVerified || !report.epilogueVerified)
            {
                Fail("Der Lauf erreichte nicht alle nachweisbaren Abschlussbedingungen: Save/Load=" +
                    report.saveReloadVerified + ", Epilog=" + report.epilogueVerified + ", Hauptmissionen=" + report.mainMissionsCompleted + "/30.");
                return;
            }
            report.passed = true;
            report.status = "PASS";
            report.finishedUtc = DateTime.UtcNow.ToString("o");
            Log("E2E PASS · 30 Hauptmissionen, echte Objectives, finaler H30-Epilog und Datei-Save/Load bestätigt");
            FinishProcess(0);
        }

        private void Fail(string reason)
        {
            if (finished) return;
            report.passed = false;
            report.status = "FAIL";
            report.failure = reason;
            report.mainMissionsCompleted = CampaignDirector.Instance ? CampaignDirector.Instance.CountCompleted(true) : 0;
            report.objectivesCompleted = completedObjectives;
            report.deaths = GameManager.Instance ? GameManager.Instance.CurrentSave.deathsCount : 0;
            report.gameTimeSeconds = GameManager.Instance ? GameManager.Instance.CurrentSave.playTimeSeconds : 0f;
            report.finishedUtc = DateTime.UtcNow.ToString("o");
            Log("E2E FAIL · " + reason);
            FinishProcess(1);
        }

        private void Log(string message)
        {
            string line = $"[{Time.realtimeSinceStartup - startedAt,8:F1}s] {message}";
            report.events.Add(line);
            Debug.Log("AETHERFALL E2E " + line);
        }

        private void FinishProcess(int exitCode)
        {
            finished = true;
            Directory.CreateDirectory(Path.GetDirectoryName(reportPath));
            File.WriteAllText(reportPath, JsonUtility.ToJson(report, true));
            Environment.SetEnvironmentVariable("AETHERFALL_E2E_SAVE_PATH", null);
            if (Application.isBatchMode)
                UnityEditor.EditorApplication.Exit(exitCode);
            else
                UnityEditor.EditorApplication.isPlaying = false;
        }
    }
}
#endif