using System.Collections.Generic;
using UnityEngine;

namespace SortStreak
{
    public sealed partial class GameScreen
    {
        private const float DragThreshold = 7f;
        private const float PickupSeconds = 0.085f;
        private float pickupAt, messageUntil, lastQuotaHit = -1;
        private struct Delivery
        {
            public int Color, Index;
            public Vector2 From;
            public float Start, End;
        }

        private readonly List<Delivery> deliveries = new List<Delivery>(12);
        private readonly List<int> quotaColors = new List<int>(32);
        private int shownCups;
        private bool victoryPending;
        private bool pendingAction;
        private Board.SegmentMove bufferedMove;
        private Vector2? bufferedOrigin;
        private AudioClip landingTone;
        private int landingStrength;
        private float flightScale = 1f;
        private bool returning;
        private Vector2? releaseOrigin;
        private int[] lockedSlots = new int[16];
        private int dropSource = -1, dropCut;
        private readonly Dictionary<int,bool> dropAllowed = new Dictionary<int,bool>(16);

        private bool CanDrop(int source, int cut, int destination)
        {
            if (source != dropSource || cut != dropCut)
            {
                dropAllowed.Clear();
                dropSource = source;
                dropCut = cut;
            }
            if (!dropAllowed.TryGetValue(destination, out bool allowed))
            {
                allowed = verifiedPreview.Inspect(new Board.SegmentMove(source, cut, destination)) == VerifiedMoveStatus.Applied;
                dropAllowed[destination] = allowed;
            }
            return allowed;
        }

        private void CancelPointer()
        {
            pendingAction = false;
            bufferedOrigin = null;
            ClearVerifiedSelection();
            InputStateIsPressed = false;
        }

        private void OnApplicationFocus(bool focused)
        {
            if (focused)
            {
                EnforcePortraitOrientation();
            }
            else if (verifiedPreview != null)
            {
                CancelPointer();
                landingStrength = 0;
                victoryPending = false;
            }
        }

        private void ResetMotion(bool clearHistory)
        {
            CancelPointer();
            deliveries.Clear();
            returning = false;
            releaseOrigin = null;
            if (lockedSlots.Length < verifiedPreview.Count + 1) lockedSlots = new int[verifiedPreview.Count + 1];
            if (clearHistory) quotaColors.Clear();
            int count = verifiedPreview.Cups;
            if (quotaColors.Count > count) quotaColors.RemoveRange(count, quotaColors.Count - count);
            shownCups = count;
            verifiedHarvestAnimEnd = 0;
            lastQuotaHit = -1;
            victoryPending = false;
            coinWinStart=-10;
            landingStrength = 0;
            vfx.Clear();
        }

        private static Vector2 QuotaTarget(ScreenLayout.PlayfieldMetrics pf, int goal, int index)
        {
            int slots = Mathf.Clamp(goal, 1, 12);
            float step = (pf.QuotaShelf.width - 42f) / slots;
            return new Vector2(pf.QuotaShelf.x + 21f + (Mathf.Min(index, slots - 1) + 0.5f) * step,
                pf.QuotaShelf.yMax - 12f - Mathf.Min(26f, step - 2f) * 0.5f);
        }

        private void ScheduleCollections(VerifiedBoard.MoveEffects effects, ScreenLayout.PlayfieldMetrics pf, float arrival)
        {
            int total = effects.Collections.Length;
            int first = verifiedPreview.Cups - total;
            for (int i = 0; i < total; ++i)
            {
                var step = effects.Collections[i];
                int pos = verifiedOrder.IndexOf(step.Slot);
                float start = arrival + i * Mathf.Min(0.055f, 0.14f / Mathf.Max(1, total - 1));
                var delivery = new Delivery {
                    Color = step.Color, Index = first + i, Start = start, End = start + 0.35f,
                    From = new Vector2(VerifiedColumn(Mathf.Max(0, pos), pf).center.x, pf.CanopyBar.y - 16f)
                };
                deliveries.Add(delivery);
                quotaColors.Add(step.Color);
                verifiedHarvestAnimEnd = delivery.End;
            }
        }

        private void RequestMove(int from, int cut, int to, Vector2? origin)
        {
            if (pendingAction) return;
            if (Time.unscaledTime < verifiedFlightEnd)
            {
                pendingAction = true;
                bufferedMove = new Board.SegmentMove(from, cut, to);
                bufferedOrigin = origin;
                ClearVerifiedSelection();
                return;
            }
            Launch(from, cut, to, origin);
        }

        private void Launch(int from, int cut, int to, Vector2? origin)
        {
            if (verifiedPreview.Won || !verifiedOrder.Contains(from) || !verifiedOrder.Contains(to) ||
                cut < 0 || cut >= verifiedPreview.Get(from).Count) return;
            releaseOrigin = origin;
            AttemptVerified(from, cut, to);
            releaseOrigin = null;
            if (origin.HasValue && verifiedFlightEnd > Time.unscaledTime)
            {
                verifiedFlightFrom = origin.Value;
                flightScale = 1.12f;
            }
        }

        private void StepMotion(float now)
        {
            if (Input.touchCount > 1 && verifiedPressed >= 0) CancelPointer();
            bool active = overlay == Overlay.None && (Application.isFocused || Application.isBatchMode);
            if (!active)
            {
                if (pendingAction || verifiedPressed >= 0) CancelPointer();
                landingStrength = 0;
            }
            if (now >= verifiedFlightEnd)
            {
                CompletePendingFlightImpulse();
                if (landingStrength > 0)
                {
                    // ModernBoardView plays the count-specific sound on visual touchdown.
                    if (!IsModernBackendActive) PlaySfx(landingTone, 0.82f);
                    if (landingStrength == 2) HapticFeedback.HeavyTick();
                    else HapticFeedback.MediumTick();
                    landingStrength = 0;
                }
                if (pendingAction)
                {
                    pendingAction = false;
                    Launch(bufferedMove.Source, bufferedMove.StartIndex, bufferedMove.Destination, bufferedOrigin);
                    bufferedOrigin = null;
                }
            }
            while (deliveries.Count > 0 && now >= deliveries[0].End)
            {
                var delivery = deliveries[0];
                deliveries.RemoveAt(0);
                shownCups = delivery.Index + 1;
                cachedQuotaText = shownCups + "/" + verifiedPreview.Goal;
                lastQuotaHit = now;
                if (active) vfx.SpawnLocalBurst(QuotaTarget(CurrentPlayfield(), verifiedPreview.Goal, delivery.Index),
                    6, new Color(1f,0.85f,0.36f), true);
            }
            if (victoryPending && deliveries.Count == 0 && now >= verifiedFlightEnd)
            {
                victoryPending = false;
                if (!active) return;
                BeginCoinWin(now);
                vfx.SpawnConfettiShower(canvasWidth, canvasHeight * 0.36f, 64);
                if (!IsModernBackendActive) PlaySfx(winTone != null ? winTone : collectTone, 0.9f);
                HapticFeedback.HeavyTick();
            }
        }
    }
}
