using System;
using Aetherfall.Audio;
using Aetherfall.Core;
using Aetherfall.Player;
using Aetherfall.World;
using UnityEngine;

namespace Aetherfall.Campaign
{
    internal sealed class InvestigationObjective
    {
        private static readonly Color Slate = new Color(0.20f, 0.30f, 0.35f);
        private static readonly Color Active = new Color(0.12f, 0.71f, 0.94f);
        private static readonly Color Logged = new Color(0.25f, 0.84f, 0.42f);
        private readonly InvestigationCase file;
        private readonly CampaignDirector director;
        private readonly Transform root;
        private readonly Vector3[] positions;
        private readonly Renderer[] signals;
        private readonly Rigidbody[] blockers;
        private readonly Renderer boardDisplay;
        private readonly Vector3 board;
        private int mask;

        internal InvestigationObjective(CampaignDirector owner, InvestigationCase definition, Vector3 center, Transform parent)
        {
            director = owner;
            file = definition;
            root = parent;
            mask = director.EvidenceMask(file);
            Vector3 origin = center + new Vector3(24f, 0f, 0f);
            origin.y = 1.24f;
            board = origin + Vector3.back * 2f;
            positions = new Vector3[file.Clues.Count];
            signals = new Renderer[positions.Length];
            blockers = new Rigidbody[positions.Length];

            for (int i = 0; i < positions.Length; i++)
            {
                EvidenceClue clue = file.Clues[i];
                positions[i] = origin + clue.Offset;
                MakeClue(i, clue);
            }

            Prop(PrimitiveType.Cube, "Auswertungspult", board - Vector3.up * 0.31f, new Vector3(1.7f, 0.83f, 0.77f), Slate);
            var screen = Prop(PrimitiveType.Cube, file.Title, board + Vector3.up * 0.38f, new Vector3(1.1f, 0.42f, 0.16f), Active);
            screen.GetComponent<Collider>().enabled = false;
            boardDisplay = screen.GetComponent<Renderer>();
            RefreshDisplay();
        }

        internal Vector3 Marker(Vector3 player)
        {
            int index = NearestMissing(player);
            return index < 0 ? board : positions[index];
        }

        internal string Update(PlayerController player, GameInput input, Action complete)
        {
            string label = file.Title + $" · {CountFound()}/{positions.Length} Spuren";
            if (player.IsInVehicle) return label;
            Vector3 position = player.transform.position;
            int missing = NearestMissing(position);
            if (missing < 0)
            {
                if (Vector3.Distance(position, board) > 3.4f) return "Alle Spuren gesichert · zum Auswertungspult.";
                if (input.Interact)
                {
                    input.ConsumeInteraction();
                    director.OpenInvestigation(file, complete);
                }
                return "Aktion · Spuren auswerten";
            }

            Vector3 spot = positions[missing];
            if (Vector3.Distance(position, spot) > 3.3f) return label;
            EvidenceClue clue = file.Clues[missing];
            if (blockers[missing] && (blockers[missing].position - spot).sqrMagnitude <= 1.75f * 1.75f)
                return "Kinetik-Handschuh · Abdeckung vom markierten Fach ziehen";

            if (input.Interact)
            {
                input.ConsumeInteraction();
                mask = director.CollectEvidence(file, missing);
                RefreshDisplay();
                ProceduralAudioManager.Instance?.PlayLogPickup();
                GameManager.Instance.ShowStoryBanner(clue.Title + " · " + clue.Text, 15f);
            }
            return "Aktion · " + clue.Title;
        }

        private int NearestMissing(Vector3 point)
        {
            int best = -1;
            float closest = float.PositiveInfinity;
            for (int i = 0; i < positions.Length; i++)
            {
                if ((mask & (1 << i)) != 0) continue;
                float distance = (positions[i] - point).sqrMagnitude;
                if (distance >= closest) continue;
                best = i;
                closest = distance;
            }
            return best;
        }

        private int CountFound()
        {
            int count = 0;
            for (int i = 0; i < positions.Length; i++)
                if ((mask & (1 << i)) != 0) count++;
            return count;
        }

        private void RefreshDisplay()
        {
            for (int i = 0; i < signals.Length; i++)
                WorldVisuals.SetColor(signals[i], (mask & (1 << i)) == 0 ? Active : Logged);
            WorldVisuals.SetColor(boardDisplay, mask == file.FullMask ? Logged : Slate);
        }

        private void MakeClue(int index, EvidenceClue clue)
        {
            Vector3 point = positions[index];
            Prop(PrimitiveType.Cube, "Ablage", point - Vector3.up * 0.29f,
                new Vector3(1.6f, 0.81f, 0.94f), Slate);
            var signal = Prop(clue.Kind == "F" ? PrimitiveType.Cylinder : PrimitiveType.Cube, clue.Title,
                point + Vector3.up * 0.17f, new Vector3(0.66f, 0.16f, 0.53f), Active);
            signal.GetComponent<Collider>().enabled = false;
            signals[index] = signal.GetComponent<Renderer>();

            if (clue.Kind != "P" || (mask & (1 << index)) != 0) return;
            Vector3 cover = point + Vector3.up * 0.42f;
            var crate = Prop(PrimitiveType.Cube, "Verschiebbare Abdeckung", cover,
                new Vector3(1.02f, 0.62f, 0.80f), new Color(0.75f, 0.48f, 0.23f));
            var body = crate.AddComponent<Rigidbody>();
            body.mass = 42f;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            blockers[index] = body;
        }

        internal void Retire(KineticGlove glove)
        {
            if (!glove || !glove.HeldBody) return;
            foreach (Rigidbody blocker in blockers)
                if (blocker && glove.HeldBody == blocker)
                {
                    glove.ReleaseObject(false);
                    return;
                }
        }

        private GameObject Prop(PrimitiveType primitive, string name, Vector3 location, Vector3 scale, Color color)
        {
            var item = WorldGenerator.Primitive(primitive, name, location, scale, color);
            item.transform.SetParent(root, true);
            return item;
        }
    }
}
