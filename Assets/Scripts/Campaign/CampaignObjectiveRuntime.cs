using System.Collections.Generic;
using Aetherfall.AI;
using Aetherfall.Audio;
using Aetherfall.Core;
using Aetherfall.Player;
using Aetherfall.UI;
using Aetherfall.World;
using UnityEngine;

namespace Aetherfall.Campaign
{
    internal sealed class CampaignObjectiveRuntime : MonoBehaviour
    {
        private CampaignDirector director;
        private CampaignMission mission;
        private CampaignObjective objective;
        private Vector3 station;
        private Vector3 equipmentStart;
        private Vector3 destination;
        private Rigidbody cargo;
        private FreightHandling freight;
        private string freightKey;
        private KineticGlove glove;
        private Transform escort;
        private EnemyCollisionProbe escortProbe;
        private bool escortWaiting;
        private float nextAmbushTry;
        private Vector3 EscortGoal => escortWaypoint < escortWaypoints.Count ? escortWaypoints[escortWaypoint] : destination;
        private bool escortMoving;
        private readonly List<EnemyAI> enemies = new List<EnemyAI>();
        private readonly Vector3[] deployment = new Vector3[3];
        private DefenseProgress defense;
        private int spawnAttempt;
        private int wave;
        private int maxWaves;
        private float nextWave;
        private int correctFrequency;
        private int currentFrequency;
        private int repairCode;
        private int powerSetting;
        private int correctPower;
        private bool powered;
        private bool escortAmbush;
        private int scanSamples;
        private int scanCount;
        private bool retired;
        private ChapterLandmark landmark;
        internal BossMonolithCore Archon { get; private set; }
        private DialogueScene dialogue;
        private Transform dialogueActor;
        private InvestigationObjective investigation;
        private MissionFieldwork fieldwork;
        private Vector3 inspectionPad;
        private bool inspectionRequired,inspectionPassed;
        private Renderer inspectionLamp;
        private readonly List<Vector3> escortWaypoints=new List<Vector3>();
        private int escortWaypoint;
        private float escortBlockedTime;
        private int escortDetourSide=1;
        private readonly List<Vector3> escortTrail=new List<Vector3>();
        private bool securePost;
        private float uploadProgress;
        private const float UploadSeconds=8f;
        private static readonly Color Amber = new Color(0.95f, 0.60f, 0.16f);
        private static readonly Color Cyan = new Color(0.18f, 0.88f, 0.92f);

        internal Vector3 Marker
        {
            get
            {
                if (fieldwork != null && !fieldwork.Complete && PlayerController.Instance)
                    return fieldwork.Marker(PlayerController.Instance.transform.position);
                if (landmark != null) return landmark.Marker;
                if (investigation != null && PlayerController.Instance)
                    return investigation.Marker(PlayerController.Instance.transform.position);
                if (escortMoving)
                {
                    if (escortWaiting) return escort.position;
                    if (enemies.Count > 0 && enemies[0]) return enemies[0].transform.position;
                    return EscortGoal;
                }
                if (objective?.Kind == ObjectiveKind.Defense && enemies.Count == 1 && enemies[0] &&
                    FlatDistance(enemies[0].transform.position, station) > 12f)
                    return enemies[0].transform.position;
                if(cargo&&glove&&glove.HeldBody==cargo)return inspectionRequired&&!inspectionPassed?inspectionPad:destination;
                if (cargo) return cargo.position;
                if (objective?.Kind == ObjectiveKind.Repair && mission.IsMain && !powered)
                    return station + Vector3.back * 8f;
                if (objective?.Kind == ObjectiveKind.Scan && scanSamples > 1)
                    return station + Vector3.right * (scanCount == 0 ? -5f : 5f);
                return station;
            }
        }

        internal string Prompt { get; private set; }

        internal void Initialize(CampaignDirector owner, CampaignMission definition, CampaignObjective step, int index)
        {
            director = owner;
            mission = definition;
            objective = step;
            station = step.Site.Position + new Vector3(index % 2 == 0 ? -7f : 7f, 0.15f, index % 3 * 3f - 3f);
            if (step.Site.Name == "Fundament von Sektor 09") station = step.Site.Position + new Vector3(-9f, 0.15f, -7f + index);
            var player = PlayerController.Instance;
            if (player) glove = player.GetComponent<KineticGlove>();

            var profiles=owner.FieldworkProfiles;
            if(profiles.TryGetValue((mission.Id,index),out var profile))
            {
                fieldwork=new MissionFieldwork(profile,station,transform,owner);
                if(fieldwork.ReplacesObjective)return;
            }

            switch (step.Kind)
            {
                case ObjectiveKind.Talk:
                    dialogue = director.Dialogues.Get(mission.Id, index);
                    if (dialogue == null) Person("Kontakt", station);
                    else dialogueActor=StoryActor.Create(transform, dialogue.PrimarySpeaker, station);
                    break;
                case ObjectiveKind.Scan:
                    var caseFile = director.Investigations.Get(mission.Id, index);
                    if (caseFile != null)
                    {
                        investigation = new InvestigationObjective(director, caseFile, step.Site.Position, transform);
                        break;
                    }
                    scanSamples = mission.IsMain ? 2 : 1;
                    if (scanSamples == 2)
                    {
                        Prop(PrimitiveType.Cube, "Feldspur", station - Vector3.right * 5f, Vector3.one * 0.9f, Cyan);
                        Prop(PrimitiveType.Cylinder, "Gegenprobe", station + Vector3.right * 5f, Vector3.one * 0.65f, Cyan);
                    }
                    else Prop(PrimitiveType.Cube, "Aufzeichnung", station, Vector3.one * 0.9f, Cyan);
                    break;
                case ObjectiveKind.Repair:
                    repairCode = int.Parse(mission.Id.Substring(1)) + index + mission.Chapter;
                    correctFrequency = RepairPuzzle.ChannelSetting(repairCode);
                    correctPower = RepairPuzzle.PowerSetting(repairCode);
                    powered = !mission.IsMain;
                    Prop(PrimitiveType.Cube, "Wartungsregler", station, new Vector3(1f, 1.4f, 0.9f), Amber);
                    if (!powered)
                        Prop(PrimitiveType.Cube, "Speisekreis", station + Vector3.back * 8f,
                            new Vector3(0.9f, 1.1f, 0.8f), Cyan);
                    break;
                case ObjectiveKind.Kinetic:
                    equipmentStart = station - Vector3.right * 6f;
                    destination = station + Vector3.right * 5f;
                    freight = new FreightHandling();
                    freightKey = mission.Id + "/" + index;
                    inspectionPassed = GameManager.Instance.CurrentSave.inspectedFreight.Contains(freightKey);
                    SpawnCargo();
                    Pad(destination, "Aufnahme");
                    Pad(equipmentStart, "Frachtrückholung");
                    if(fieldwork!=null&&fieldwork.Mode=="K")
                    {
                        Physics.SyncTransforms();
                        inspectionRequired=FindAccessiblePoint(station,new Vector3(0,0,9),out inspectionPad);
                        if(inspectionRequired)
                        {
                            Pad(inspectionPad,"Zwischenprüfung");
                            var lamp=Prop(PrimitiveType.Sphere,"Prüfstatus",inspectionPad+Vector3.up*.25f,Vector3.one*.36f,Amber);
                            lamp.GetComponent<Collider>().enabled=false;inspectionLamp=lamp.GetComponent<Renderer>();
                            if (inspectionPassed) WorldVisuals.SetColor(inspectionLamp, new Color(.2f,.85f,.52f));
                        }
                    }
                    break;
                case ObjectiveKind.Defense:
                    Prop(PrimitiveType.Cylinder, "Zu sichernder Posten", station, new Vector3(0.9f, 1f, 0.9f), Amber);
                    maxWaves = mission.IsMain ? 2 + (mission.Chapter >= 3 ? 1 : 0) : 1;
                    securePost=fieldwork!=null&&fieldwork.Mode=="D";
                    string key = mission.Id + "/" + index;
                    defense = GameManager.Instance.CurrentSave.defenses.Find(d => d.id == key && d.cleared <= maxWaves)
                        ?? new DefenseProgress { id = key };
                    wave = defense.cleared;
                    uploadProgress = defense.seconds;
                    nextWave = wave == 0 ? 0f : Time.time + 4f;
                    break;
                case ObjectiveKind.Escort:
                    escort = new GameObject("Begleitperson").transform;
                    escort.SetParent(transform, false);
                    escort.position = station + Vector3.up * .35f;
                    var actor = StoryActor.Create(escort, "Begleitperson", escort.position - Vector3.up * .32f, false);
                    actor.localRotation = Quaternion.Euler(0,180,0);
                    escortProbe = new EnemyCollisionProbe(escort);
                    Physics.SyncTransforms();
                    if (!FindAccessiblePoint(station, Vector3.forward * 17f, out destination) &&
                        !FindAccessiblePoint(station, Vector3.back * 17f, out destination))
                        destination = station + Vector3.forward * 17f;
                    if(fieldwork!=null&&fieldwork.Mode=="E")
                    {
                        Physics.SyncTransforms();
                        // Explicit intermediate protected waypoints, not a blind follower through walls.
                        if(FindAccessiblePoint(station,new Vector3(6,0,6),out var first))escortWaypoints.Add(first);
                        if(FindAccessiblePoint(station,new Vector3(-3,0,12),out var second)&&
                            (escortWaypoints.Count==0||FlatDistance(first,second)>4f))escortWaypoints.Add(second);

                        foreach(var point in escortWaypoints)Pad(point,"Geschützter Zwischenpunkt");
                    }
                    Pad(destination, "Sammelpunkt");
                    break;
                case ObjectiveKind.Landmark:
                    landmark = director.GetLandmark(step.Site);
                    break;
                case ObjectiveKind.Boss:
                    station = WorldGenerator.BossPosition;
                    Archon = Prop(PrimitiveType.Sphere, "Archon-Kern", station, Vector3.one * 8f,
                        new Color(0.35f, 0.05f, 0.45f)).AddComponent<BossMonolithCore>();
                    break;
            }
        }

        private GameObject Prop(PrimitiveType shape, string name, Vector3 position, Vector3 scale, Color color)
        {
            var item = WorldGenerator.Primitive(shape, name, position, scale, color);
            item.transform.SetParent(transform, true);
            return item;
        }

        private Transform Person(string name, Vector3 position) =>
            Prop(PrimitiveType.Capsule, name, position + Vector3.up * 0.4f, new Vector3(0.75f, 1f, 0.75f), Cyan).transform;

        private void Pad(Vector3 position, string name)
        {
            var pad = Prop(PrimitiveType.Cylinder, name, new Vector3(position.x, 0.63f, position.z),
                new Vector3(1.7f, 0.12f, 1.7f), Cyan);
            pad.GetComponent<Collider>().enabled = false;
        }

        private static bool FindAccessiblePoint(Vector3 center,Vector3 offset,out Vector3 result)
        {
            // Search nearby level ground and keep a traversable straight approach from the station.
            for(int i=0;i<9;i++)
            {
                float angle=i==0?0:((i+1)/2)*25f*(i%2==1?1:-1);
                Vector3 p=center+Quaternion.Euler(0,angle,0)*offset;
                if(!CampaignTerrain.IsInside(p))continue;
                if(!Physics.Raycast(new Vector3(p.x,4,p.z),Vector3.down,out var hit,4.2f,~(1<<2),QueryTriggerInteraction.Ignore)||
                    hit.point.y>1.3f||Vector3.Angle(hit.normal,Vector3.up)>25f)continue;
                p.y=hit.point.y+1f;
                if(Physics.CheckSphere(p,.45f,~(1<<2),QueryTriggerInteraction.Ignore)||
                    Physics.Linecast(center+Vector3.up*.45f,p+Vector3.up*.25f,~(1<<2),QueryTriggerInteraction.Ignore))continue;
                result=p;return true;
            }
            result=center+offset;return false;
        }
        private static float FlatDistance(Vector3 a, Vector3 b) =>
            new Vector2(a.x - b.x, a.z - b.z).magnitude;

        private void Update()
        {
            Prompt = null;
            var player = PlayerController.Instance;
            var input = GameInput.Current;
            if (retired || CampaignConversation.ConsumesInput || !player || !input || !GameManager.Instance.HasStarted || Time.timeScale == 0f || player.currentHealth <= 0f) return;
            if(fieldwork!=null&&(!fieldwork.Complete||fieldwork.ReplacesObjective))
            {
                if(!fieldwork.Complete)fieldwork.Tick(player,input);Prompt=fieldwork.Prompt;
                if(fieldwork.Complete&&fieldwork.ReplacesObjective)Finish();
                return; // the confirmation press must not activate the original objective too
            }
            if (investigation != null)
            {
                Prompt = investigation.Update(player, input, Finish);
                return;
            }
            Vector3 position = player.transform.position;

            switch (objective.Kind)
            {
                case ObjectiveKind.Kinetic:
                    UpdateCargo(position);
                    return;
                case ObjectiveKind.Defense:
                    UpdateDefense(position, input, player);
                    return;
                case ObjectiveKind.Escort:
                    UpdateEscort(position, input, player);
                    return;
                case ObjectiveKind.Landmark:
                    landmark.Tick(player, input);
                    if (landmark.Complete) Finish();
                    else Prompt = landmark.Prompt;
                    return;
                case ObjectiveKind.Boss:
                    return;
            }

            if (player.IsInVehicle || Vector3.Distance(position, Marker) > 3.4f) return;
            switch (objective.Kind)
            {
                case ObjectiveKind.Talk:
                    Prompt = dialogue == null ? "Aktion · Gespräch" : $"Aktion · Mit {dialogue.PrimarySpeaker} sprechen";
                    if (input.Interact)
                    {
                        input.ConsumeInteraction();
                        if (dialogue == null) Finish();
                        else director.BeginConversation(this, dialogue, dialogueActor);
                    }
                    break;
                case ObjectiveKind.Scan:
                    Prompt = $"Aktion · Spur lesen ({scanCount + 1}/{scanSamples})";
                    if (input.Interact)
                    {
                        input.ConsumeInteraction();
                        scanCount++;
                        ProceduralAudioManager.Instance?.PlayLogPickup();
                        if (scanCount >= scanSamples) Finish();
                        else GameManager.Instance.ShowStoryBanner("Erste Spur gesichert. Prüfe die Gegenprobe.", 5f);
                    }
                    break;
                case ObjectiveKind.Repair:
                    if (!powered)
                    {
                        Prompt = $"Aktion · Einspeisung ({powerSetting + 1}/4). {RepairPuzzle.PowerHint(repairCode)}";
                        if (input.Interact)
                        {
                            input.ConsumeInteraction();
                            powerSetting = (powerSetting + 1) % 4;
                            powered = powerSetting == correctPower;
                            if (powered) GameManager.Instance.ShowStoryBanner("Speisekreis aktiv. Hauptregler einstellen.", 6f);
                        }
                    }
                    else
                    {
                        Prompt = $"Aktion · Kanal wechseln ({currentFrequency + 1}/6). {RepairPuzzle.ChannelHint(repairCode)}";
                        if (input.Interact)
                        {
                            input.ConsumeInteraction();
                            currentFrequency = (currentFrequency + 1) % 6;
                            if (currentFrequency == correctFrequency) Finish();
                        }
                    }
                    break;
            }
        }

        private void SpawnCargo()
        {
            freight.Reset();
            var piece = Prop(PrimitiveType.Cube, "Bergungsgut", equipmentStart + Vector3.up,
                new Vector3(1.05f, .65f, .65f), Amber);
            cargo = piece.AddComponent<Rigidbody>();
            cargo.mass = 36f;
            cargo.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        }

        private void UpdateCargo(Vector3 position)
        {
            if (!cargo) SpawnCargo();
            bool held = glove && glove.HeldBody == cargo;
            string recall = null;
            if (!held && freight.Recover(cargo, equipmentStart + Vector3.up, PlayerController.Instance,
                GameInput.Current, 32f, out recall))
            {
                Prompt = recall;
                return;
            }
            if(inspectionRequired&&!inspectionPassed)
            {
                Prompt=held?"Bergungsgut zur Zwischenprüfung bringen und dort vorsichtig ablegen.":
                    "Bergungsgut greifen · Zwischenprüfung vor der endgültigen Übergabe.";
                if (recall != null) Prompt = recall;
                if (freight.Delivered(cargo, new Vector3(inspectionPad.x,.63f,inspectionPad.z), 1.9f, held))
                {
                    inspectionPassed=true;
                    freight.Reset();
                    var game = GameManager.Instance;
                    if (!game.CurrentSave.inspectedFreight.Contains(freightKey))
                        game.CurrentSave.inspectedFreight.Add(freightKey);
                    game.SaveProgress();
                    if(inspectionLamp)WorldVisuals.SetColor(inspectionLamp, new Color(.2f,.85f,.52f));
                    ProceduralAudioManager.Instance?.PlayLogPickup();
                    GameManager.Instance.ShowStoryBanner("Zwischenprüfung bestanden · Bergungsgut zur Zielaufnahme bringen.",5f);
                }
                return;
            }
            if (Vector3.Distance(position, Marker) <= 16f)
                Prompt = held ? "An der Aufnahme · Handschuh erneut drücken, um abzulegen." :
                    "Auf das Bergungsgut zielen · Handschuh drücken, um es zu greifen.";
            if (recall != null) Prompt = recall;
            if (freight.Delivered(cargo, new Vector3(destination.x,.63f,destination.z), 1.7f, held))
            {
                GameManager.Instance.CurrentSave.inspectedFreight.Remove(freightKey);
                Finish();
            }
        }

        private void UpdateDefense(Vector3 position, GameInput input, PlayerController player)
        {
            float distance = Vector3.Distance(position, station);
            if (wave == 0)
            {
                if (distance > 4f || player.IsInVehicle) return;
                Prompt = "Aktion · Posten sichern";
                if (input.Interact && Time.time >= nextWave)
                {
                    input.ConsumeInteraction();
                    SpawnWave(position);
                }
                return;
            }
            enemies.RemoveAll(enemy => !enemy || enemy.health <= 0f);
            bool atPost = distance <= 10f && !player.IsInVehicle && player.Controller.isGrounded;
            bool contested = false;
            foreach (var enemy in enemies)
                if (FlatDistance(enemy.transform.position,station) <= 4f) { contested = true; break; }
            if (securePost && atPost && !contested)
                uploadProgress = Mathf.Min(UploadSeconds, uploadProgress + Time.deltaTime);
            defense.seconds = uploadProgress;
            string status = !securePost ? "" : !atPost ? " · Zu Fuß zum Posten zurückkehren" :
                contested ? " · Gegner am Sender" : $" · Übertragung {Mathf.RoundToInt(uploadProgress/UploadSeconds*100)} %";
            if (enemies.Count > 0)
            {
                Prompt = $"Angriff {wave}/{maxWaves} · Noch {enemies.Count} Gegner" + status;
                return;
            }
            if (defense.cleared < wave)
            {
                defense.cleared = wave;
                nextWave = Time.time + 4f;
                GameManager.Instance.SaveProgress();
            }
            if (wave >= maxWaves)
            {
                if (!atPost || (securePost && uploadProgress < UploadSeconds))
                {
                    Prompt = !atPost ? "Zu Fuß zum Posten zurückkehren." : "Posten sichern" + status;
                    return;
                }
                GameManager.Instance.CurrentSave.defenses.RemoveAll(d => d.id == defense.id);
                player.Heal(22f);
                Finish();
                return;
            }
            if (distance > 35f || player.IsInVehicle)
            {
                Prompt = "Zu Fuß zum Posten zurückkehren, um die nächste Welle abzufangen.";
                return;
            }
            if (Time.time >= nextWave) SpawnWave(position);
            else Prompt = $"Angriff {wave+1}/{maxWaves} in {Mathf.CeilToInt(nextWave-Time.time)} s" + status;
        }

        private void SpawnWave(Vector3 player)
        {
            int count = mission.IsMain && wave > 0 ? 3 : 2;
            if (!MissionDeployment.Plan(station, player, wave + 1 + spawnAttempt++, count, deployment))
            {
                nextWave = Time.time + 1f;
                GameManager.Instance.ShowStoryBanner("Zugänge blockiert. Zufahrt freimachen und Posten sichern.", 2f);
                return;
            }
            var records = GameManager.Instance.CurrentSave.defenses;
            if (!records.Contains(defense)) records.Add(defense);
            wave++;
            for (int i = 0; i < count; i++)
            {
                var enemy = WorldGenerator.CreateEnemy(deployment[i], i % 2 != 0);
                enemy.transform.SetParent(transform, true);
                enemies.Add(enemy);
            }
            GameManager.Instance.ShowStoryBanner($"Posten halten · Angriff {wave}/{maxWaves}", 4f);
        }

        private void UpdateEscort(Vector3 position, GameInput input, PlayerController player)
        {
            if (!escortMoving)
            {
                if (Vector3.Distance(position, escort.position) > 4f || player.IsInVehicle || !player.Controller.isGrounded ||
                    !escortProbe.ClearSight(escort.position, position, player.transform)) return;
                Prompt = "Aktion · Begleitung beginnen";
                if (!input.Interact) return;
                input.ConsumeInteraction();
                escortMoving = true;
                escortTrail.Clear();
                escortTrail.Add(escort.position);
                escortWaiting = false;
                return;
            }

            if (mission.IsMain && director.TrackedStep % 2 == 1 && !escortAmbush &&
                FlatDistance(escort.position, station) > 6f)
            {
                Prompt = "Begleitung wartet · Zugang zum Sammelpunkt freihalten.";
                if (Time.time < nextAmbushTry) return;
                nextAmbushTry = Time.time + 1f;
                if (!MissionDeployment.Plan(destination, position, spawnAttempt++, 1, deployment)) return;
                escortAmbush = true;
                var guard = WorldGenerator.CreateEnemy(deployment[0], false);
                guard.transform.SetParent(transform, true);
                enemies.Add(guard);
                GameManager.Instance.ShowStoryBanner("Die Begleitperson wartet. Sichern wir den Sammelpunkt.", 6f);
            }
            enemies.RemoveAll(enemy => !enemy);
            if (enemies.Count > 0)
            {
                Prompt = "Den Weg sichern. Die Begleitperson bleibt in Deckung.";
                return;
            }

            float separation = Vector3.Distance(position, escort.position);
            if (player.IsInVehicle || separation >= 24f) escortWaiting = true;
            if (escortWaiting)
            {
                Prompt = player.IsInVehicle ? "Begleitung wartet · Aussteigen und zu Fuß zurückkehren." :
                    separation > 4f ? $"Zur Begleitperson zurückkehren · {separation:0} m" :
                    "Aktion · Begleitung auf neuem Weg fortsetzen";
                if (player.IsInVehicle || separation > 4f || !player.Controller.isGrounded || !input.Interact ||
                    !escortProbe.ClearSight(escort.position, position, player.transform)) return;
                input.ConsumeInteraction();
                escortWaiting = false;
                escortBlockedTime = 0f;
                escortTrail.Clear();
                escortTrail.Add(escort.position);
                return;
            }
            Vector3 goal = EscortGoal;
            Prompt=escortWaypoint<escortWaypoints.Count?
                $"Begleitung · geschützter Zwischenpunkt {escortWaypoint+1}/{escortWaypoints.Count}":
                "Die Begleitperson folgt zu Fuß. Bleib bis zum Sammelpunkt bei ihr.";
            Vector3 target=new Vector3(position.x,escort.position.y,position.z);
            if(Vector3.Distance(position,goal)<4f)
                target=new Vector3(goal.x,escort.position.y,goal.z);
            if(!player.IsInVehicle&&player.Controller.isGrounded&&FlatDistance(position,escortTrail[escortTrail.Count-1])>2f&&FlatDistance(position,escort.position)<16f)
            {
                escortTrail.Add(position);
                if(escortTrail.Count>64)escortTrail.RemoveAt(0);
            }
            while(escortTrail.Count>1&&FlatDistance(escort.position,escortTrail[0])<2f)escortTrail.RemoveAt(0);
            if(escortTrail.Count>1)
                target=new Vector3(escortTrail[0].x,escort.position.y,escortTrail[0].z);

            if(!player.IsInVehicle&&separation<24f&&FlatDistance(target,escort.position)>1.75f)
            {
                Vector3 next=Vector3.MoveTowards(escort.position,target,4.7f*Time.deltaTime);
                Vector3 delta=next-escort.position;
                if(delta.sqrMagnitude>0.00001f)
                {
                    Vector3 direction=delta.normalized;
                    if(TryEscortMove(direction,delta.magnitude))
                        escortBlockedTime=0;
                    else
                    {
                        escortBlockedTime+=Time.deltaTime;
                        for(int attempt=0;attempt<6;attempt++)
                        {
                            float angle=(attempt/2+1)*35f*(attempt%2==0?escortDetourSide:-escortDetourSide);
                            Vector3 detour=Quaternion.Euler(0,angle,0)*direction;
                            if(TryEscortMove(detour,delta.magnitude)){escortBlockedTime=0;break;}
                        }
                        if(escortBlockedTime>2f)
                        {
                            escortDetourSide=-escortDetourSide;
                            escortBlockedTime=0;
                            escortWaiting = true;
                            GameManager.Instance.ShowStoryBanner("Begleitperson blockiert. Kehre zurück und führe sie über einen freien Weg.",3f);
                            return;
                        }
                    }
                }
            }
            if (player.Controller.isGrounded && Vector3.Distance(escort.position,goal)<3.5f &&
                Vector3.Distance(position,goal)<4f && Mathf.Abs(position.y-goal.y)<1.5f &&
                escortProbe.ClearSight(escort.position,goal,null) &&
                escortProbe.ClearSight(position,goal,player.transform))
            {
                if(escortWaypoint<escortWaypoints.Count)
                {
                    escortWaypoint++;
                    escortTrail.Clear();escortTrail.Add(escort.position);
                    ProceduralAudioManager.Instance?.PlayLogPickup();
                }
                else Finish();
            }
        }

        private bool TryEscortMove(Vector3 direction,float distance)
        {
            if (!escortProbe.TryStep(escort.position + direction * distance, .4f, 2.1f, out var next))
                return false;
            escort.position=next;
            escort.rotation=Quaternion.RotateTowards(escort.rotation,Quaternion.LookRotation(direction),180f*Time.deltaTime);
            return true;
        }

        private void Finish()
        {
            if (!retired) director.FinishObjective(this);
        }

        internal void Retire()
        {
            retired = true;
            investigation?.Retire(glove);
            if (landmark != null && !landmark.Complete) landmark.Restore(false);
            if (cargo && glove && glove.HeldBody == cargo) glove.ReleaseObject(false);
            gameObject.SetActive(false);
            Destroy(gameObject);
        }
    }
}
