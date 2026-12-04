using System.Collections.Generic;
using UnityEngine;

namespace SortStreak
{
    public sealed partial class GameScreen
    {
        private VerifiedBoard verifiedPreview;
        private bool verifiedEffectsPreview;
        private readonly List<int> verifiedOrder = new List<int>();
        private int verifiedSource = -1, verifiedCut = -1, verifiedHint = -1;
        private int verifiedPressed = -1, verifiedPressedCut = -1;
        private Vector2 verifiedPress;
        private float verifiedFlightEnd;
        private Vector2 verifiedFlightFrom, verifiedFlightTo;
        private float verifiedFlightStep, verifiedFlightDiameter;
        private int[] verifiedFlightFlowers;
        private int verifiedFlightTarget, verifiedFlightTargetStart;
        private readonly Stack<int[]> verifiedOrderHistory = new Stack<int[]>();
        private string verifiedMessage;

        [System.Serializable]
        private sealed class PilotBank
        {
            public int schemaVersion;
            public PilotLevel[] levels;
            public VerifiedBoard.AddRopeSettings addRope;
        }

        [System.Serializable]
        private sealed class PilotLevel
        {
            public int id, addRopeCapacity;
            public string target;
            public VerifiedBoard.BoardSnapshot board;
            public PilotGuideStep[] guide;
        }

        [System.Serializable]
        private sealed class PilotGuideStep
        {
            public int source, cut, destination;
            public Board.SegmentMove Move { get { return new Board.SegmentMove(source, cut, destination); } }
        }

        private bool pilotRopeJustUnlocked;
        private int verifiedArrival = -1;
        private static readonly Color[] ExtraPilotColors = {
            new Color32(155, 91, 217, 255), new Color32(236, 103, 34, 255),
            new Color32(11, 164, 177, 255), new Color32(200, 74, 69, 255)
        };

        private Color VerifiedColor(int color)
        {
            return color < 0 ? Biscuit : color < Colors.Length ? Colors[color] :
                ExtraPilotColors[(color - Colors.Length) % ExtraPilotColors.Length];
        }

        private void VerifiedPot(Rect rect, int target)
        {
            int width = (int)Mathf.Min(rect.width, 46);
            rect = new Rect(rect.center.x - width / 2f, rect.y, width, rect.height);
            if (target < Colors.Length)
            {
                Pot(rect, target, true);
                return;
            }

            Color color = VerifiedColor(target);
            Surface(new Rect(rect.x + 3, rect.y + 5, rect.width - 6, rect.height - 5),
                Color.Lerp(color, Cocoa, 0.35f), color, 8);
            Fill(new Rect(rect.x, rect.y, rect.width, 8), Color.Lerp(color, Cream, 0.42f), 5);
            DrawVerifiedFlower(new Rect(rect.center.x - 10, rect.y + 10, 20, 20), target);
        }

        private bool TryVerifiedGuide(out Board.SegmentMove hint)
        {
            hint = default(Board.SegmentMove);
            var guide = pilotIndex >= 0 ? pilotBank.levels[pilotIndex].guide : null;
            var expected = pilotIndex >= 0
                ? VerifiedBoard.FromSnapshot(pilotBank.levels[pilotIndex].board)
                : VerifiedBoard.CreateEffectsPreview();
            if (guide == null && (pilotIndex >= 0 || !verifiedEffectsPreview)) return false;
            if (pilotIndex >= 0 && verifiedPreview.AddedRopes > 0 &&
                expected.AddRope(pilotBank.addRope, pilotBank.levels[pilotIndex].addRopeCapacity,
                    PlayerPrefs.GetInt(PilotAddRopeUnlockKey, 0)) != VerifiedMoveStatus.Applied)
                return false;
            int length = guide == null ? 2 : guide.Length;
            int matched = -1;
            for (int i = 0; i < length; i++)
            {
                if (expected.StateKey() == verifiedPreview.StateKey()) matched = i;
                var move = guide == null
                    ? (i == 0 ? new Board.SegmentMove(0, 1, 1) : new Board.SegmentMove(1, 0, 2))
                    : guide[i].Move;
                if (expected.Execute(move) != VerifiedMoveStatus.Applied) return false;
            }
            if (matched < 0 || !expected.Won) return false;
            hint = guide != null ? guide[matched].Move :
                matched == 0 ? new Board.SegmentMove(0, 1, 1) : new Board.SegmentMove(1, 0, 2);
            return true;
        }

        private const string PilotAddRopeUnlockKey = "SortStreak.VerifiedPilot.AddRopeClearedLevel";
        private PilotBank pilotBank;
        private int pilotIndex = -1;
        private bool pilotPicker, pilotDebug;

        private void OpenPilotPicker()
        {
            if (pilotBank == null)
            {
                var asset = Resources.Load<TextAsset>("Levels/PilotMainLevelBank");
                if (asset != null) pilotBank = JsonUtility.FromJson<PilotBank>(asset.text);
            }
            if (pilotBank == null || pilotBank.schemaVersion != 1 || pilotBank.levels == null ||
                pilotBank.levels.Length != 25 || pilotBank.addRope == null)
            {
                verifiedMessage = "Pilot LevelBank unavailable.";
                return;
            }
            ClearVerifiedSelection();
            pilotPicker = true;
        }

        private void LoadPilot(int index)
        {
            verifiedPreview = VerifiedBoard.FromSnapshot(pilotBank.levels[index].board);
            pilotIndex = index;
            pilotPicker = false;
            ResetVerifiedView();
        }

        private void DrawPilotPicker()
        {
            Text(new Rect(24, 94, 372, 46), "Pilot Main Levels", 30, Ink, true);
            for (int i = 0; i < pilotBank.levels.Length; i++)
            {
                var level = pilotBank.levels[i];
                if (Button(new Rect(24 + i % 5 * 75, 168 + i / 5 * 71, 67, 56), level.id.ToString(), true))
                {
                    LoadPilot(i);
                    return;
                }
            }
            if (Button(new Rect(24, 570, 372, 50), "Back to board", true)) pilotPicker = false;
        }

        private void StartVerifiedPreview(bool effects = false)
        {
            pilotIndex = -1;
            pilotPicker = false;
            verifiedEffectsPreview = effects;
            verifiedPreview = effects ? VerifiedBoard.CreateEffectsPreview() : VerifiedBoard.CreatePreview();
            ResetVerifiedView();
        }

        private void ResetVerifiedView()
        {
            verifiedOrder.Clear();
            for (int i = 0; i < verifiedPreview.Count; i++)
                verifiedOrder.Add(i);
            verifiedOrderHistory.Clear();
            ClearVerifiedSelection();
            verifiedFlightEnd = 0;
            verifiedArrival = -1;
            pilotRopeJustUnlocked = false;
            verifiedMessage = "";
        }

        private void ClearVerifiedSelection()
        {
            verifiedSource = verifiedCut = verifiedHint = verifiedPressed = verifiedPressedCut = -1;
        }

        private Rect VerifiedColumn(int position)
        {
            float width = 384f / verifiedOrder.Count;
            return new Rect(18 + position * width, 220, width, 350);
        }

        private static Rect VerifiedFlower(Rect rope, int index)
        {
            float diameter = Mathf.Min(45, rope.width - 8);
            return new Rect(rope.center.x - diameter / 2, rope.y + 51 + index * 46, diameter, diameter);
        }

        private void DrawVerifiedPreview()
        {
            if (Button(new Rect(24, 24, 122, 48), "‹  Play", true))
            {
                verifiedPreview = null;
                return;
            }
            bool idle = Time.unscaledTime >= verifiedFlightEnd;
            if (Button(new Rect(153, 24, 102, 48), "Pilot levels", idle)) OpenPilotPicker();
            if (Button(new Rect(263, 24, 132, 48), pilotIndex >= 0 ? "Preview tests" :
                (verifiedEffectsPreview ? "Movement test" : "Hidden / Lock test"), idle))
                StartVerifiedPreview(pilotIndex < 0 && !verifiedEffectsPreview);
            if (pilotPicker)
            {
                DrawPilotPicker();
                return;
            }
            if (pilotIndex >= 0)
            {
                if (Button(new Rect(24, 91, 55, 43), "Prev", idle && pilotIndex > 0)) LoadPilot(pilotIndex - 1);
                if (Button(new Rect(337, 91, 55, 43), "Next", idle && pilotIndex < pilotBank.levels.Length - 1))
                    LoadPilot(pilotIndex + 1);
                var level = pilotBank.levels[pilotIndex];
                Text(new Rect(83, 91, 249, 43), "Pilot " + level.id + " / " + level.target, 26, Ink, true);
                if (Button(new Rect(280, 146, 112, 32), pilotDebug ? "Hide metrics" : "Show metrics", idle))
                    pilotDebug = !pilotDebug;
            }
            else Text(new Rect(24, 88, 372, 48), "Verified Preview", 32, Ink, true);
            Text(new Rect(24, 140, 372, 44), "Cups " + verifiedPreview.Cups + "/" + verifiedPreview.Goal +
                "     Incoming " + verifiedPreview.Incoming, 19, Ink);
            bool animating = Time.unscaledTime < verifiedFlightEnd;
            Fill(new Rect(12, 186, 396, 389), Panel, 18);
            Event input = Event.current;
            bool dragging = verifiedPressed >= 0 && verifiedPressedCut >= 0 &&
                Vector2.Distance(input.mousePosition, verifiedPress) > 8;
            for (int position = 0; position < verifiedOrder.Count; position++)
            {
                int id = verifiedOrder[position];
                var rope = verifiedPreview.Get(id);
                Rect area = VerifiedColumn(position);
                if (animating && id == verifiedArrival)
                    area.x += area.width * Mathf.Clamp01((verifiedFlightEnd - Time.unscaledTime) / 0.24f);
                if (id == verifiedHint)
                    Fill(area, new Color32(219, 239, 215, 255), 10);
                VerifiedPot(new Rect(area.x + 3, area.y, area.width - 6, 39), rope.Target);
                if (rope.Condition == VerifiedBoard.LockCondition.CollectType)
                {
                    Text(new Rect(area.x, area.y - 22, area.width - 15, 20), "Collect 1", 10, Ink, true);
                    DrawVerifiedFlower(new Rect(area.xMax - 16, area.y - 20, 13, 13), rope.LockValue);
                }
                else if (rope.Condition != VerifiedBoard.LockCondition.None)
                    Text(new Rect(area.x, area.y - 23, area.width, 21), "Locked", 11, Ink, true);
                Fill(new Rect(area.center.x - 2, area.y + 39, 4, area.height - 44), Honey, 2);
                for (int i = 0; i < rope.Count; i++)
                {
                    Rect flower = VerifiedFlower(area, i);
                    if (dragging && id == verifiedPressed && i >= verifiedPressedCut)
                        continue;
                    if (animating && id == verifiedFlightTarget && i >= verifiedFlightTargetStart)
                        continue;
                    if (id == verifiedSource && i >= verifiedCut)
                        Fill(new Rect(flower.x - 3, flower.y - 3, flower.width + 6, flower.height + 6), Cream, 8);
                    DrawVerifiedFlower(flower, rope.At(i));
                }
            }
            if (dragging)
            {
                var rope = verifiedPreview.Get(verifiedPressed);
                Rect first = VerifiedFlower(VerifiedColumn(verifiedOrder.IndexOf(verifiedPressed)), verifiedPressedCut);
                Vector2 offset = input.mousePosition - verifiedPress;
                for (int i = verifiedPressedCut; i < rope.Count; i++)
                    DrawVerifiedFlower(new Rect(first.x + offset.x, first.y + offset.y + 46 * (i - verifiedPressedCut),
                        first.width, first.height), rope.At(i));
            }
            if (animating)
            {
                float t = Mathf.Clamp01(1 - (verifiedFlightEnd - Time.unscaledTime) / 0.24f);
                Vector2 position = Vector2.Lerp(verifiedFlightFrom, verifiedFlightTo, t);
                for (int i = 0; i < verifiedFlightFlowers.Length; i++)
                    DrawVerifiedFlower(new Rect(position.x, position.y + i * verifiedFlightStep,
                        verifiedFlightDiameter, verifiedFlightDiameter), verifiedFlightFlowers[i]);
            }
            string statusLabel = pilotRopeJustUnlocked ? "Level cleared! Add Rope unlocked." :
                verifiedPreview.Won ? "Level cleared!" : verifiedMessage;
            if (string.IsNullOrEmpty(statusLabel) && verifiedEffectsPreview && verifiedPreview.Cups == 0)
                statusLabel = "Move the visible group to reveal the root.";
            if (string.IsNullOrEmpty(statusLabel) && pilotIndex >= 0 && pilotBank.levels[pilotIndex].guide != null &&
                verifiedPreview.Moves == verifiedPreview.AddedRopes)
                statusLabel = "Reveal the root, then collect the marked color.";
            Text(new Rect(24, 579, 372, 36), statusLabel, 16, Ink, true);
            string help = "Drag a flower, or tap a flower then a rope.";
            if (pilotIndex >= 0 && pilotDebug)
            {
                int unknown;
                int choices = verifiedPreview.CountOpenings(out unknown);
                help = "Moves " + verifiedPreview.Moves + "   Legal " + choices + "   Unknown " + unknown;
            }
            if (pilotIndex >= 0)
            {
                int cleared = PlayerPrefs.GetInt(PilotAddRopeUnlockKey, 0);
                int capacity = pilotBank.levels[pilotIndex].addRopeCapacity;
                var settings = pilotBank.addRope;
                bool eligible = verifiedPreview.InspectAddRope(settings, capacity, cleared) == VerifiedMoveStatus.Applied;
                string addLabel = !settings.IsUnlocked(cleared) ? "Clear Lv." + settings.UnlockLevel :
                    verifiedPreview.AddedRopes >= settings.UsageLimit ? "Rope used" : "+ Rope (Free)";
                if (verifiedPreview.Won && pilotIndex < pilotBank.levels.Length - 1)
                {
                    if (Button(new Rect(252, 621, 143, 36), "Next level", !animating))
                    {
                        LoadPilot(pilotIndex + 1);
                        return;
                    }
                }
                else if (Button(new Rect(252, 621, 143, 36), addLabel, eligible && !animating))
                {
                    int[] previousOrder = verifiedOrder.ToArray();
                    if (verifiedPreview.AddRope(settings, capacity, cleared) == VerifiedMoveStatus.Applied)
                    {
                        verifiedOrderHistory.Push(previousOrder);
                        verifiedOrder.Add(verifiedPreview.Count - 1);
                        ClearVerifiedSelection();
                        verifiedArrival = verifiedPreview.Count - 1;
                        verifiedFlightFlowers = new int[0];
                        verifiedFlightTarget = -1;
                        verifiedFlightEnd = Time.unscaledTime + 0.24f;
                        verifiedMessage = "Empty rope added on the right";
                    }
                }
                Text(new Rect(24, 618, 220, 39), pilotDebug ? help : "Drag or tap to move.", 14, Muted);
            }
            else
                Text(new Rect(24, 618, 372, 30), help, 14, Muted);
            if (Button(new Rect(24, 664, 108, 50), "Undo", verifiedPreview.Moves > 0 && !animating))
            {
                pilotRopeJustUnlocked = false;
                verifiedPreview.Undo();
                verifiedOrder.Clear();
                verifiedOrder.AddRange(verifiedOrderHistory.Pop());
                ClearVerifiedSelection();
                verifiedMessage = "";
            }
            if (Button(new Rect(155, 664, 108, 50), "Hint", !verifiedPreview.Won && !animating))
            {
                List<Board.SegmentMove> solution;
                var status = verifiedPreview.Solve(4000, out solution);
                Board.SegmentMove hint = default(Board.SegmentMove);
                bool hasHint = status == VerifiedSearchStatus.Solved && solution.Count > 0;
                if (hasHint) hint = solution[0];
                else hasHint = TryVerifiedGuide(out hint);
                if (hasHint)
                {
                    verifiedSource = hint.Source;
                    verifiedCut = hint.StartIndex;
                    verifiedHint = hint.Destination;
                    verifiedMessage = "Cut at flower " + (verifiedCut + 1) + ", then move to the green column.";
                }
                else
                    verifiedMessage = "Hint: " + status;
            }
            if (Button(new Rect(286, 664, 108, 50), "Restart", !animating))
            {
                if (pilotIndex >= 0) LoadPilot(pilotIndex);
                else StartVerifiedPreview(verifiedEffectsPreview);
            }
            if (!animating && !verifiedPreview.Won)
                HandleVerifiedInput(input);
            if (animating || dragging)
                GUI.changed = true;
        }

        private void DrawVerifiedFlower(Rect rect, int color)
        {
            if (color >= Colors.Length)
            {
                Color petal = VerifiedColor(color);
                float size = rect.width * 0.40f;
                for (int i = 0; i < 5; i++)
                {
                    float angle = i * Mathf.PI * 0.4f;
                    Vector2 point = rect.center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * rect.width * 0.25f;
                    Surface(new Rect(point.x - size / 2, point.y - size / 2, size, size),
                        Color.Lerp(petal, Cocoa, 0.3f), petal, size / 2);
                }
                Fill(new Rect(rect.center.x - size / 4, rect.center.y - size / 4, size / 2, size / 2), Honey, size / 4);
                return;
            }
            if (color >= 0)
            {
                Flower(rect, color);
                return;
            }

            Fill(rect, Muted, 10);
            Text(rect, "?", 18, Cream, true, TextAnchor.MiddleCenter);
        }

        private void HandleVerifiedInput(Event input)
        {
            if (input.button != 0 || (input.type != EventType.MouseDown && input.type != EventType.MouseUp))
                return;
            int hit = -1, cut = -1;
            for (int position = 0; position < verifiedOrder.Count; position++)
            {
                Rect area = VerifiedColumn(position);
                if (!area.Contains(input.mousePosition))
                    continue;
                hit = verifiedOrder[position];
                for (int i = 0; i < verifiedPreview.Get(hit).Count; i++)
                    if (VerifiedFlower(area, i).Contains(input.mousePosition))
                        cut = i;
                break;
            }
            if (input.type == EventType.MouseDown)
            {
                verifiedPressed = hit;
                verifiedPressedCut = cut;
                verifiedPress = input.mousePosition;
                if (hit >= 0)
                    input.Use();
                return;
            }
            if (verifiedPressed < 0)
                return;
            int from = verifiedPressed, start = verifiedPressedCut;
            verifiedPressed = verifiedPressedCut = -1;
            Vector2 pointer = input.mousePosition;
            input.Use();
            if (hit < 0)
                return;
            if (Vector2.Distance(pointer, verifiedPress) > 8)
            {
                if (start >= 0)
                    AttemptVerified(from, start, hit);
            }
            else if (verifiedSource >= 0 && verifiedSource != hit)
                AttemptVerified(verifiedSource, verifiedCut, hit);
            else
            {
                verifiedSource = cut < 0 ? -1 : hit;
                verifiedCut = cut;
                verifiedHint = -1;
            }
        }

        private void AttemptVerified(int from, int cut, int to)
        {
            var source = verifiedPreview.Get(from);
            var target = verifiedPreview.Get(to);
            Rect sourceFlower = VerifiedFlower(VerifiedColumn(verifiedOrder.IndexOf(from)), cut);
            Rect targetFlower = VerifiedFlower(VerifiedColumn(verifiedOrder.IndexOf(to)), target.Count);
            int[] flowers = new int[source.Count - cut];
            for (int i = 0; i < flowers.Length; i++)
                flowers[i] = source.At(cut + i);
            var arrivals = new List<int>();
            int beforeCups = verifiedPreview.Cups;
            var result = verifiedPreview.Execute(new Board.SegmentMove(from, cut, to), arrivals);
            if (result != VerifiedMoveStatus.Applied)
            {
                verifiedMessage = result == VerifiedMoveStatus.InvalidConfig ? "Invalid level configuration." :
                    result == VerifiedMoveStatus.Unsupported ? "Unsupported in this profile." : "That segment cannot move there.";
                return;
            }
            if (pilotIndex >= 0 && verifiedPreview.Won && pilotBank.levels[pilotIndex].id == pilotBank.addRope.UnlockLevel)
            {
                pilotRopeJustUnlocked = PlayerPrefs.GetInt(PilotAddRopeUnlockKey, 0) != pilotBank.addRope.UnlockLevel;
                PlayerPrefs.SetInt(PilotAddRopeUnlockKey, pilotBank.addRope.UnlockLevel);
                PlayerPrefs.Save();
            }
            verifiedOrderHistory.Push(verifiedOrder.ToArray());
            verifiedOrder.RemoveAll(id => verifiedPreview.Get(id) == null || arrivals.Contains(id));
            verifiedOrder.AddRange(arrivals);
            verifiedArrival = arrivals.Count == 1 ? arrivals[0] : -1;
            verifiedFlightFlowers = flowers;
            verifiedFlightTarget = beforeCups == verifiedPreview.Cups ? to : -1;
            verifiedFlightTargetStart = target.Count;
            verifiedFlightFrom = sourceFlower.position;
            verifiedFlightTo = targetFlower.position;
            verifiedFlightDiameter = sourceFlower.width;
            verifiedFlightStep = 46;
            verifiedFlightEnd = Time.unscaledTime + 0.24f;
            ClearVerifiedSelection();
            verifiedMessage = arrivals.Count > 0 ? "New pot from the right" : "";
        }
    }
}
