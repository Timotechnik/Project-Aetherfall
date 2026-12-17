using System;
using System.Collections.Generic;
using Aetherfall.Core;
using Aetherfall.Player;
using Aetherfall.World;
using UnityEngine;

namespace Aetherfall.Campaign
{
    internal sealed class ChapterLandmark
    {
        private enum ActionKind { Use, Carry, Board, Arrive, Cross }

        private sealed class LandmarkStep
        {
            public ActionKind Kind;
            public Vector3 Position;
            public string Prompt;
            public Action Effect;
        }

        private static readonly Color Amber = new Color(0.90f, 0.53f, 0.17f);
        private static readonly Color Blue = new Color(0.18f, 0.60f, 0.85f);
        private static readonly Color Green = new Color(0.30f, 0.88f, 0.48f);
        private static readonly Color Steel = new Color(0.27f, 0.34f, 0.38f);
        private static readonly Color Dark = new Color(0.19f, 0.21f, 0.26f);

        private readonly List<LandmarkStep> route = new List<LandmarkStep>();
        private readonly Transform root;
        private readonly Vector3 center;
        private readonly List<Renderer> consoles = new List<Renderer>();
        private GameObject gate;
        private GameObject water;
        private GameObject deck;
        private GameObject alarm;
        private GameObject payloadShell;
        private Rigidbody payload;
        private readonly FreightHandling freight = new FreightHandling();
        private Vector3 payloadHome;
        private Vector3 gateClosed;
        private Vector3 waterRaised;
        private Vector3 deckStart;
        private Vector3 deckEnd;
        private bool wantsGateOpen;
        private bool wantsWaterLow;
        private bool passedGate;
        private bool transporting;
        private bool recalling;
        private bool deckBlocked;
        private Collider[] deckParts;
        private readonly RaycastHit[] riderHits = new RaycastHit[16];
        private bool hazard;
        private float hazardStart;
        private float lastDamage;
        private int index;
        private bool complete;

        internal bool Complete => complete;
        internal string Prompt { get; private set; }

        internal Vector3 Marker
        {
            get
            {
                if (complete) return center;
                LandmarkStep step = route[index];
                if (step.Kind == ActionKind.Board) return deckStart + Vector3.up;
                if (step.Kind == ActionKind.Arrive)
                {
                    if (recalling) return deckStart + Vector3.up;
                    var rider = PlayerController.Instance;
                    if (!transporting && rider && Vector3.Distance(rider.transform.position,deckStart) <
                        Vector3.Distance(rider.transform.position,deckEnd)) return deckStart + Vector3.up;
                    return deckEnd + Vector3.up;
                }
                if (step.Kind == ActionKind.Cross && !passedGate) return new Vector3(gateClosed.x, 1.4f, gateClosed.z);
                if (step.Kind == ActionKind.Carry && payload)
                {
                    var player = PlayerController.Instance;
                    if (player && player.GetComponent<KineticGlove>().HeldBody == payload) return step.Position;
                    return payload.position;
                }
                return step.Position;
            }
        }

        internal ChapterLandmark(Transform sceneRoot, CampaignSite site)
        {
            center = new Vector3(site.Position.x, 0, site.Position.z);
            root = new GameObject(site.Name + " – Bauwerk").transform;
            root.SetParent(sceneRoot, false);
            switch (site.Chapter)
            {
                case 1: ConfigureHarbor(); break;
                case 2: ConfigureLift(); break;
                case 3: ConfigureRail(); break;
                case 4: ConfigureCouncil(); break;
                case 5: ConfigureOutlet(); break;
                default: throw new ArgumentOutOfRangeException(nameof(site));
            }
            // The deck, gate and water return to their story-defined positions
            // on reload; none must serve as the persistent checkpoint support.
            if (gate) gate.AddComponent<TransientCheckpointSurface>();
            if (water) water.AddComponent<TransientCheckpointSurface>();
            if (deck) deck.AddComponent<TransientCheckpointSurface>();
        }

        internal void Restore(bool finished)
        {
            complete = finished;
            index = 0;
            Prompt = null;
            wantsGateOpen = finished;
            wantsWaterLow = finished;
            passedGate = finished;
            transporting = false;
            recalling = deckBlocked = false;
            hazard = false;
            lastDamage = float.NegativeInfinity;
            if (gate) gate.transform.position = gateClosed + Vector3.up * (finished ? 7f : 0f);
            if (water) water.transform.position = waterRaised + Vector3.down * (finished ? 2f : 0f);
            if (deck) deck.transform.position = finished ? deckEnd : deckStart;
            if (alarm) WorldVisuals.SetColor(alarm.GetComponent<Renderer>(), finished ? Green : Dark);
            foreach (Renderer console in consoles) WorldVisuals.SetColor(console, finished ? Green : Amber);
            RemovePayload();
        }

        internal void Tick(PlayerController player, GameInput input)
        {
            if (complete) return;
            Vector3 position = player.transform.position;
            Animate(player);
            position = player.transform.position;
            UpdateHazard(player);
            // Once the player crosses the outlet gate, the pressure chamber
            // must no longer damage them even if they return to its boundary.
            if (hazard && passedGate && position.z > gateClosed.z + 3f)
            {
                hazard = false;
                if (alarm) WorldVisuals.SetColor(alarm.GetComponent<Renderer>(), Green);
            }
            if (player.currentHealth <= 0f) return;
            LandmarkStep step = route[index];
            Prompt = $"{index + 1}/{route.Count} · {step.Prompt}";

            bool done;
            switch (step.Kind)
            {
                case ActionKind.Use:
                    done = !player.IsInVehicle && input.Interact && Vector3.Distance(position, step.Position) < 3.3f;
                    break;
                case ActionKind.Cross:
                    if (gate && wantsGateOpen)
                    {
                        Vector3 relative = position - gateClosed;
                        if (!player.IsInVehicle && Mathf.Abs(relative.z) < 2.4f &&
                            Mathf.Abs(relative.x) < gate.transform.localScale.x * 0.39f &&
                            gate.transform.position.y - gateClosed.y > 2.7f)
                            passedGate = true;
                    }
                    done = passedGate && Vector3.Distance(position, step.Position) < 4.2f;
                    if (!passedGate) Prompt = $"{index + 1}/{route.Count} · Durch das geöffnete Tor gehen.";
                    break;
                case ActionKind.Carry:
                    done = CheckPayload(step.Position);
                    break;
                case ActionKind.Board:
                    done = !player.IsInVehicle && player.Controller.isGrounded && input.Interact && OnDeck(position);
                    if (done) { input.ConsumeInteraction(); transporting = true; }
                    break;
                case ActionKind.Arrive:
                    // Arrival requires the player to reach the destination, not just
                    // the unattended platform. The maintenance route remains valid.
                    done = !transporting && !player.IsInVehicle && player.Controller.isGrounded &&
                        Mathf.Abs(position.y - deckEnd.y - 1f) < 1.25f &&
                        Vector3.Distance(position, deckEnd + Vector3.up) < 6f;
                    if (deckBlocked) Prompt = "Fahrweg blockiert · Plattform und Schacht freihalten.";
                    else if (recalling) Prompt = "Plattform kehrt zurück · Neben der Abfahrt warten.";
                    if (!transporting && !done)
                    {
                        bool atDeparture = !player.IsInVehicle &&
                            Vector3.Distance(position, deckStart + Vector3.up) < 6f;
                        Prompt = atDeparture
                            ? $"{index + 1}/{route.Count} · Aktion: Plattform zurückrufen."
                            : $"{index + 1}/{route.Count} · Ziel erreichen oder zur Abfahrt zurückkehren.";
                        if (atDeparture && input.Interact)
                        {
                            input.ConsumeInteraction();
                            recalling = true;
                            transporting = true;
                        }
                    }
                    break;
                default:
                    throw new ArgumentOutOfRangeException();
            }
            if (!done) return;

            if (step.Kind == ActionKind.Use) input.ConsumeInteraction();
            step.Effect?.Invoke();
            index++;
            if (index >= route.Count) Restore(true);
        }

        private void Animate(PlayerController player)
        {
            if (gate && wantsGateOpen)
                gate.transform.position = Vector3.MoveTowards(gate.transform.position, gateClosed + Vector3.up * 7f, Time.deltaTime * 2.2f);
            if (water && wantsWaterLow)
                water.transform.position = Vector3.MoveTowards(water.transform.position, waterRaised + Vector3.down * 2f, Time.deltaTime * 0.8f);
            if (!transporting || !deck) return;

            Vector3 previous = deck.transform.position;
            bool rider = !player.IsInVehicle && OnDeck(player.transform.position);
            Vector3 destination = recalling ? deckStart : deckEnd;
            Vector3 next = Vector3.MoveTowards(previous, destination,
                Time.deltaTime * (deckEnd.y > deckStart.y ? 1.65f : 7f));
            Vector3 movement = next - previous;
            deckBlocked = !player.IsInVehicle && !CanMoveDeck(player, rider, movement);
            if (deckBlocked) return;
            deck.transform.position = next;
            if (rider) player.transform.position += movement;
            transporting = deck.transform.position != destination;
            if (recalling && !transporting)
            {
                recalling = false;
                index--; // Return to the preceding Board step.
            }
        }

        private bool CanMoveDeck(PlayerController player, bool rider, Vector3 movement)
        {
            if (movement.sqrMagnitude < 1e-10f) return true;
            var controller = player.Controller;
            if (!rider)
            {
                // Check the whole swept deck and cab against a bystander, including
                // someone standing in the shaft when the lift is called back.
                deckParts ??= deck.GetComponentsInChildren<Collider>();
                foreach (var part in deckParts)
                {
                    if (!part || !part.enabled) continue;
                    Bounds swept = part.bounds;
                    swept.Encapsulate(new Bounds(swept.center + movement, swept.size));
                    if (swept.Intersects(controller.bounds)) return false;
                }
                return true;
            }
            Vector3 centerPoint = player.transform.TransformPoint(controller.center);
            Vector3 axis = Vector3.up * Mathf.Max(0f, controller.height * .5f - controller.radius);
            int count = Physics.CapsuleCastNonAlloc(centerPoint - axis, centerPoint + axis,
                controller.radius - .025f, movement.normalized, riderHits, movement.magnitude,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            if (count == riderHits.Length) return false;
            for (int i = 0; i < count; i++)
            {
                Transform part = riderHits[i].collider.transform;
                if (part != deck.transform && !part.IsChildOf(deck.transform)) return false;
            }
            return true;
        }

        private bool OnDeck(Vector3 position)
        {
            Vector3 offset = position - deck.transform.position;
            float foot = offset.y - CheckpointPlacement.StandingHeight * .5f;
            return Mathf.Abs(offset.x) <= deck.transform.localScale.x * .5f + .1f &&
                Mathf.Abs(offset.z) <= deck.transform.localScale.z * .5f + .1f &&
                Mathf.Abs(foot - deck.transform.localScale.y * .5f) < .22f;
        }

        private bool CheckPayload(Vector3 target)
        {
            if (!payload)
            {
                freight.Reset();
                payloadShell = Prop(PrimitiveType.Cube, "Gegengewicht", payloadHome - center, new Vector3(1.05f, 0.68f, 0.9f), Amber);
                payload = payloadShell.AddComponent<Rigidbody>();
                payload.mass = 45f;
                payload.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            }

            var player = PlayerController.Instance;
            var glove = player ? player.GetComponent<KineticGlove>() : null;
            bool held = glove && glove.HeldBody == payload;
            string recall = null;
            bool recovered = !held && freight.Recover(payload, payloadHome, player, GameInput.Current, 48f, out recall);
            if (recall != null) Prompt = recall;
            return !recovered && freight.Delivered(payload, new Vector3(target.x,.59f,target.z), 1.5f, held);
        }

        private void RemovePayload()
        {
            if (!payloadShell) return;
            var player = PlayerController.Instance;
            if (player)
            {
                var glove = player.GetComponent<KineticGlove>();
                if (glove && glove.HeldBody == payload) glove.ReleaseObject(false);
            }
            payloadShell.SetActive(false);
            UnityEngine.Object.Destroy(payloadShell);
            payloadShell = null;
            payload = null;
        }

        private void ConfigureHarbor()
        {
            Box("Linke Schleusenmauer", -8, 2.2f, -4, 1.8f, 3.4f, 45, Steel);
            Box("Rechte Schleusenmauer", 8, 2.2f, -4, 1.8f, 3.4f, 45, Steel);
            Box("Torsturz", 0, 9.5f, 0, 18, 1.2f, 2, Dark);
            CreateGate(0, 3.2f, 0, 14.5f, 5.4f);
            water = Box("Aufgestautes Wasser", 0, 0.79f, 10, 14, 0.11f, 30, Blue);
            water.GetComponent<Collider>().enabled = false;
            waterRaised = water.transform.position;
            payloadHome = At(-4.5f, 1.6f, -15);
            Pad(At(-4.5f, .59f, -15), "Rückholung Gegengewicht");
            Pad(At(4.5f, 0.59f, -8), "Aufnahme für Gegengewicht");
            AddConsole("Einlauf sperren", -5, 1.35f, -22, "Aktion · Pumpenzulauf schließen");
            AddConsole("Notablauf", 5, 1.35f, -21, "Aktion · Becken entwässern", () => wantsWaterLow = true);
            Add(ActionKind.Carry, At(4.5f, 1f, -8), "Gegengewicht mit dem Handschuh auf die blaue Aufnahme setzen.", RemovePayload);
            AddConsole("Handhubwerk", -4, 1.35f, -3, "Aktion · Landtor anheben", () => wantsGateOpen = true);
            Add(ActionKind.Cross, At(0, 1.4f, 20), "Bis zur Markierung auf der anderen Seite der Rinne vorgehen.");
        }

        private void ConfigureLift()
        {
            Box("Linkes Führungsgestell", -4.7f, 5.5f, -4, 0.85f, 10f, 0.85f, Steel);
            Box("Rechtes Führungsgestell", 4.7f, 5.5f, -4, 0.85f, 10f, 0.85f, Steel);
            Box("Kopfträger", 0, 10.95f, -4, 11, 0.9f, 2, Dark);
            Box("Oberes Lastlager", 0, 7.45f, 9, 15, 0.7f, 19, Steel);
            CreateDeck(At(0, 0.72f, -4), At(0, 7.58f, -4), new Vector3(7, 0.45f, 7));
            var ramp = Box("Wartungsrampe zum Lastlager", 12, 4.12f, 8, 5.8f, 0.5f, 29, Steel);
            ramp.transform.rotation = Quaternion.Euler(-14f, 0f, 0f);
            Box("Wartungssteg", 9.6f, 7.45f, 21, 8, 0.7f, 4, Dark);
            Box("Wartungssteg zum Lager", 5.5f, 7.45f, 19, 8, 0.7f, 6, Steel);
            AddConsole("Lastkreis", -8, 1.25f, -13, "Aktion · Unabhängigen Lastkreis einschalten");
            AddConsole("Endlagensicherung", 8, 1.25f, -13, "Aktion · Obere Endlage freigeben");
            Add(ActionKind.Board, deckStart, "Auf die Plattform stellen und Aktion drücken.");
            Add(ActionKind.Arrive, deckEnd, "Zur oberen Laderampe fahren. Die Wartungsrampe bleibt als Rückweg offen.");
            AddConsole("Beweiskassette", 1.5f, 8.7f, 11, "Aktion · Beweiskassette aus dem Schließfach holen");
        }

        private void ConfigureRail()
        {
            for (int i = -1; i <= 1; i += 2)
                Box("Versorgungsgleis", 2, 0.56f, i * 1.8f, 93, 0.1f, 0.29f, Steel);
            for (int i = 0; i < 13; i++)
                Box("Schwelle", -42 + i * 7, 0.535f, 0, 0.55f, 0.08f, 5, Dark);
            Box("Abfahrtsbahnsteig", -30, 0.61f, -6.5f, 22, 0.24f, 5, Steel);
            Box("Ankunftsbahnsteig", 35, 0.61f, 6.5f, 27, 0.24f, 5, Steel);
            CreateDeck(At(-29, 0.85f, 0), At(35, 0.85f, 0), new Vector3(11, 0.65f, 5f));
            var cab = Box("Führerstand", -25, 2.15f, 0, 2.1f, 2.1f, 4.1f, Blue);
            cab.transform.SetParent(deck.transform, true);
            AddConsole("Weiche Richtung Übergabe", -38, 1.35f, -10, "Aktion · Hauptgleis auf zivile Strecke stellen");
            AddConsole("Abfahrtssignal", -26, 1.35f, -9, "Aktion · Abfahrt genehmigen");
            Add(ActionKind.Board, deckStart, "Auf den Zug steigen und Aktion drücken.");
            Add(ActionKind.Arrive, deckEnd, "Bis zum Übergabeposten mitfahren.");
            AddConsole("Frachtübergabe", 36, 1.35f, 8, "Aktion · Vollmachten am Übergabeposten bestätigen");
        }

        private void ConfigureCouncil()
        {
            Box("Nordwand West", -13, 2f, 0, 10, 3f, 1.4f, Steel);
            Box("Nordwand Ost", 13, 2f, 0, 10, 3f, 1.4f, Steel);
            Box("Torsturz", 0, 9.1f, 0, 21, 1.6f, 1.8f, Steel);
            CreateGate(0, 3.15f, 0, 16, 5.3f);
            Box("Empore des Archivs", -14, 3.2f, -13, 12, 0.6f, 9, Blue);
            var westRamp = Box("Rampe zur Archivebene", -14, 1.9f, -23, 4, 0.5f, 13, Steel);
            westRamp.transform.rotation = Quaternion.Euler(-13f, 0, 0);
            Box("Netzempore", 14, 3.95f, -14, 12, 0.5f, 9, Steel);
            var eastRamp = Box("Rampe zur Netzebene", 14, 2.3f, -25, 4.5f, 0.5f, 16, Steel);
            eastRamp.transform.rotation = Quaternion.Euler(-13f, 0, 0);
            AddConsole("Kaimauer", 0, 1.3f, -29, "Aktion · Stimme der Kaimauer einsetzen");
            AddConsole("Windarchiv", -14, 4.35f, -13, "Aktion · Freigabe des Windarchivs einsetzen");
            AddConsole("Wohnnetz Oberstadt", 14, 5.05f, -14, "Aktion · Schlüssel des Wohnnetzes einsetzen");
            AddConsole("Geteilte Kontrolle", 0, 1.3f, -6, "Aktion · Übereinstimmung prüfen und Tor öffnen", () => wantsGateOpen = true);
            Add(ActionKind.Cross, At(0, 1.4f, 13), "Den gemeinsamen Durchlass bis zur Markierung passieren.");
        }

        private void ConfigureOutlet()
        {
            Box("Kammerwand West", -13.5f, 2.7f, -4, 1.7f, 4.4f, 39, Steel);
            Box("Kammerwand Ost", 13.5f, 2.7f, -4, 1.7f, 4.4f, 39, Steel);
            Box("Auslasspfeiler", 0, 4.3f, -4, 4.2f, 7.6f, 4.2f, Dark);
            CreateGate(0, 3.4f, 17, 15, 5.8f);
            alarm = Prop(PrimitiveType.Sphere, "Druckwarnung", new Vector3(0, 8.5f, -4), Vector3.one * 1.1f, Dark);
            alarm.GetComponent<Collider>().enabled = false;
            AddConsole("Zuleitung Hafen", -9, 1.3f, -23, "Aktion · Hafen auf zivilen Kreislauf umschalten");
            AddConsole("Zuleitung Brüche", 8, 1.3f, -23, "Aktion · Brüche vom Abzug trennen");
            AddConsole("Zuleitung Werk", 8, 1.3f, -11, "Aktion · Werk in den Inselbetrieb schalten");
            AddConsole("Zuleitung Oberstadt", -8, 1.3f, -8, "Aktion · Oberstadt an ihre eigene Versorgung koppeln");
            AddConsole("Zuleitung Ankerhof", -7, 1.3f, 3, "Aktion · Rettungsnetz am Ankerhof isolieren");
            AddConsole("Überladung", 7, 1.3f, 4, "Aktion · Kontrollierte Überladung starten", () =>
            {
                wantsGateOpen = true;
                hazardStart = Time.time;
                hazard = true;
                GameManager.Instance.ShowStoryBanner("Überladung läuft. Die Warnlampe kündigt Druckstöße an. Zum Ausgang!", 8f);
            });
            Add(ActionKind.Cross, At(0, 1.4f, 27), "Durch das Auslasstor in die sichere Zone gehen.");
        }

        private void UpdateHazard(PlayerController player)
        {
            if (!hazard) return;
            float elapsed = Time.time - hazardStart;
            float phase = elapsed % 3.5f;
            WorldVisuals.SetColor(alarm.GetComponent<Renderer>(), phase > 2.3f ? Color.red : Amber);
            Vector3 offset = player.transform.position - center;
            if (elapsed < 3f || phase < 3.15f || Time.time - lastDamage <= 2.8f ||
                offset.z < -24 || offset.z > 16 || Mathf.Abs(offset.x) > 13f) return;
            lastDamage = Time.time;
            player.TakeDamage(14f);
        }

        private void CreateDeck(Vector3 start, Vector3 end, Vector3 scale)
        {
            deckStart = start;
            deckEnd = end;
            deck = Prop(PrimitiveType.Cube, "Transportplattform", start - center, scale, Steel);
            for (int side = -1; side <= 1; side += 2)
                Detail(deck.transform, "Plattformkante", new Vector3(side*scale.x*.46f,scale.y*.5f+.025f,0),
                    new Vector3(.12f,.05f,scale.z*.9f), Amber);
        }

        private void CreateGate(float x, float y, float z, float width, float height)
        {
            gate = Box("Schott", x, y, z, width, height, 1.1f, Dark);
            for (int i = -2; i <= 2; i++)
                Detail(gate.transform, "Schottverstärkung", new Vector3(i*width*.17f,0,.57f),
                    new Vector3(.18f,height*.9f,.12f), Steel);
            gateClosed = gate.transform.position;
        }

        private static void Detail(Transform parent, string name, Vector3 offset, Vector3 size, Color color)
        {
            var part = WorldGenerator.Primitive(PrimitiveType.Cube, name, parent.position + offset, size, color);
            part.transform.SetParent(parent,true);
            part.GetComponent<Collider>().enabled = false;
        }

        private void Pad(Vector3 position, string name)
        {
            var pad = Prop(PrimitiveType.Cylinder, name, position - center, new Vector3(1.6f, 0.08f, 1.6f), Blue);
            pad.GetComponent<Collider>().enabled = false;
        }

        private void AddConsole(string name, float x, float y, float z, string hint, Action effect = null)
        {
            var console = Box(name, x, y, z, 0.95f, 1.2f, 0.85f, Amber).GetComponent<Renderer>();
            // The original console remains the interaction target and status indicator.
            Detail(console.transform, "Bedienfeld", new Vector3(0,.35f,.44f), new Vector3(.76f,.32f,.08f), Dark);
            for (int i = -1; i <= 1; i++)
                Detail(console.transform, "Taste", new Vector3(i*.19f,.32f,.5f), new Vector3(.11f,.12f,.05f), Blue);
            Detail(console.transform, "Sockel", new Vector3(0,-.55f,0), new Vector3(1.05f,.12f,.95f), Steel);
            consoles.Add(console);
            Add(ActionKind.Use, At(x, y, z), hint, () =>
            {
                WorldVisuals.SetColor(console, Green);
                effect?.Invoke();
            });
        }

        private void Add(ActionKind kind, Vector3 position, string prompt, Action effect = null) =>
            route.Add(new LandmarkStep { Kind = kind, Position = position, Prompt = prompt, Effect = effect });

        private Vector3 At(float x, float y, float z) => center + new Vector3(x, y, z);

        private GameObject Box(string name, float x, float y, float z, float w, float h, float l, Color color) =>
            Prop(PrimitiveType.Cube, name, new Vector3(x, y, z), new Vector3(w, h, l), color);

        private GameObject Prop(PrimitiveType type, string name, Vector3 offset, Vector3 scale, Color color)
        {
            var result = WorldGenerator.Primitive(type, name, center + offset, scale, color);
            result.transform.SetParent(root, true);
            return result;
        }
    }
}
