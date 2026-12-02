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
        private KineticGlove glove;
        private Transform escort;
        private Collider escortCollider;
        private bool escortMoving;
        private readonly List<EnemyAI> enemies = new List<EnemyAI>();
        private int wave;
        private int maxWaves;
        private float nextWave;
        private int correctFrequency;
        private int currentFrequency;
        private int powerSetting;
        private int correctPower;
        private bool powered;
        private bool escortAmbush;
        private int scanSamples;
        private int scanCount;
        private bool retired;
        private ChapterLandmark landmark;
        private DialogueScene dialogue;
        private Transform dialogueActor;
        private InvestigationObjective investigation;
        private MissionFieldwork fieldwork;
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
                if (escortMoving || cargo && glove && glove.HeldBody == cargo) return destination;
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

            var profiles=MissionFieldwork.Load(owner.Catalog);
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
                    int serial = int.Parse(mission.Id.Substring(1)) + index + mission.Chapter;
                    correctFrequency = 2 + serial % 4;
                    correctPower = 1 + serial % 3;
                    powered = !mission.IsMain;
                    Prop(PrimitiveType.Cube, "Wartungsregler", station, new Vector3(1f, 1.4f, 0.9f), Amber);
                    if (!powered)
                        Prop(PrimitiveType.Cube, "Speisekreis", station + Vector3.back * 8f,
                            new Vector3(0.9f, 1.1f, 0.8f), Cyan);
                    break;
                case ObjectiveKind.Kinetic:
                    equipmentStart = station - Vector3.right * 6f;
                    destination = station + Vector3.right * 5f;
                    var piece = Prop(PrimitiveType.Cube, "Bergungsgut", equipmentStart + Vector3.up,
                        new Vector3(1.05f, 0.65f, 0.65f), Amber);
                    cargo = piece.AddComponent<Rigidbody>();
                    cargo.mass = 36f;
                    cargo.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
                    Pad(destination, "Aufnahme");
                    break;
                case ObjectiveKind.Defense:
                    Prop(PrimitiveType.Cylinder, "Zu sichernder Posten", station, new Vector3(0.9f, 1f, 0.9f), Amber);
                    maxWaves = mission.IsMain ? 2 + (mission.Chapter >= 3 ? 1 : 0) : 1;
                    break;
                case ObjectiveKind.Escort:
                    escort = Person("Begleitperson", station);
                    escortCollider = escort.GetComponent<Collider>();
                    destination = station + Vector3.forward * 17f;
                    Pad(destination, "Sammelpunkt");
                    break;
                case ObjectiveKind.Landmark:
                    landmark = director.GetLandmark(step.Site);
                    break;
                case ObjectiveKind.Boss:
                    station = WorldGenerator.BossPosition;
                    Prop(PrimitiveType.Sphere, "Archon-Kern", station, Vector3.one * 8f,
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
                        if (dialogue == null) Finish();
                        else director.BeginConversation(this, dialogue, dialogueActor);
                    }
                    break;
                case ObjectiveKind.Scan:
                    Prompt = $"Aktion · Spur lesen ({scanCount + 1}/{scanSamples})";
                    if (input.Interact)
                    {
                        scanCount++;
                        ProceduralAudioManager.Instance?.PlayLogPickup();
                        if (scanCount >= scanSamples) Finish();
                        else GameManager.Instance.ShowStoryBanner("Erste Spur gesichert. Prüfe die Gegenprobe.", 5f);
                    }
                    break;
                case ObjectiveKind.Repair:
                    if (!powered)
                    {
                        Prompt = $"Aktion · Einspeisung ({powerSetting + 1}/4). Relaismarke: {correctPower + 1}";
                        if (input.Interact)
                        {
                            powerSetting = (powerSetting + 1) % 4;
                            powered = powerSetting == correctPower;
                            if (powered) GameManager.Instance.ShowStoryBanner("Speisekreis aktiv. Hauptregler einstellen.", 6f);
                        }
                    }
                    else
                    {
                        Prompt = $"Aktion · Kanal wechseln ({currentFrequency + 1}/6). Wartungsmarke: {correctFrequency + 1}";
                        if (input.Interact)
                        {
                            currentFrequency = (currentFrequency + 1) % 6;
                            if (currentFrequency == correctFrequency) Finish();
                        }
                    }
                    break;
            }
        }

        private void UpdateCargo(Vector3 position)
        {
            if (!cargo) return;
            bool held = glove && glove.HeldBody == cargo;
            if (!held && (cargo.position.y < 0f || FlatDistance(cargo.position, destination) > 32f))
            {
                cargo.position = equipmentStart + Vector3.up;
                cargo.velocity = Vector3.zero;
                cargo.angularVelocity = Vector3.zero;
            }
            if (Vector3.Distance(position, Marker) <= 16f)
                Prompt = held ? "An der Aufnahme · Handschuh erneut drücken, um abzulegen." :
                    "Auf das Bergungsgut zielen · Handschuh drücken, um es zu greifen.";
            if (!held && FlatDistance(cargo.position, destination) < 1.7f && cargo.position.y < 1.9f && cargo.velocity.sqrMagnitude < 3f)
                Finish();
        }

        private void UpdateDefense(Vector3 position, GameInput input, PlayerController player)
        {
            if (wave == 0)
            {
                if (Vector3.Distance(position, station) > 4f || player.IsInVehicle) return;
                Prompt = "Aktion · Posten sichern";
                if (input.Interact) SpawnWave();
                return;
            }
            enemies.RemoveAll(enemy => !enemy);
            if (enemies.Count != 0)
            {
                Prompt = $"Angriff {wave}/{maxWaves} · Gegner im Einsatz: {enemies.Count}";
                return;
            }
            if (wave >= maxWaves)
            {
                player.Heal(22f);
                Finish();
            }
            else if (Time.time >= nextWave)
            {
                if (FlatDistance(position, station) <= 35f) SpawnWave();
                else Prompt = "Zum Posten zurückkehren, um die nächste Welle abzufangen.";
            }
        }

        private void SpawnWave()
        {
            wave++;
            nextWave = Time.time + 4f;
            int count = mission.IsMain ? (wave > 1 ? 3 : 2) : 2;
            for (int i = 0; i < count; i++)
            {
                float angle = (i + 1) * 2f * Mathf.PI / (count + 1) + wave * 0.78f;
                Vector3 position = station + new Vector3(Mathf.Cos(angle) * 14f, 0f, Mathf.Sin(angle) * 14f);
                position.y = 1.65f;
                var enemy = WorldGenerator.CreateEnemy(position, i % 2 != 0);
                enemy.transform.SetParent(transform, true);
                enemies.Add(enemy);
            }
            GameManager.Instance.ShowStoryBanner($"Posten halten · Angriff {wave}/{maxWaves}", 4f);
        }

        private void UpdateEscort(Vector3 position, GameInput input, PlayerController player)
        {
            if (!escortMoving)
            {
                if (Vector3.Distance(position, station) > 4f || player.IsInVehicle) return;
                Prompt = "Aktion · Begleitung beginnen";
                if (!input.Interact) return;
                escortMoving = true;
                escortCollider.enabled = false;
                return;
            }

            if (mission.IsMain && director.TrackedStep % 2 == 1 && !escortAmbush &&
                FlatDistance(escort.position, station) > 6f)
            {
                escortAmbush = true;
                var guard = WorldGenerator.CreateEnemy(destination + Vector3.right * 7f + Vector3.up * 0.3f, false);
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

            Prompt = "Die Begleitperson folgt zu Fuß. Bleib bis zum Sammelpunkt bei ihr.";
            Vector3 target = new Vector3(position.x, escort.position.y, position.z);
            if (!player.IsInVehicle && FlatDistance(target, escort.position) > 1.75f &&
                FlatDistance(target, escort.position) < 16f)
                escort.position = Vector3.MoveTowards(escort.position, target, 4.7f * Time.deltaTime);
            if (FlatDistance(escort.position, destination) < 3.5f && FlatDistance(position, destination) < 4f)
                Finish();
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
