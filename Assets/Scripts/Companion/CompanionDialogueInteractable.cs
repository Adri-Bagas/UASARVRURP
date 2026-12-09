using System;
using System.Collections.Generic;
using CozyValley.Core;
using CozyValley.Dialogue;
using CozyValley.Economy;
using CozyValley.Interaction;
using CozyValley.NPC;
using CozyValley.TimeSystem;
using UnityEngine;

namespace CozyValley.Companion
{
    /// <summary>
    /// Handles [E] interaction with Momoka, opening DialogueUIController with her
    /// contextual greeting and interactive choice hub (Chat, Follow/Wait/Home,
    /// Game Guide, Dates, Gifting, and Marriage Proposal).
    /// </summary>
    [RequireComponent(typeof(CompanionController))]
    public class CompanionDialogueInteractable : MonoBehaviour, IInteractable
    {
        [Header("Profiles & UI")]
        [SerializeField] private NPCProfile companionProfile;
        [SerializeField] private NpcDefinition giftDefinition;
        [SerializeField] private DialogueUIController dialogueUI;

        [Header("Starting Relationship")]
        [SerializeField] private RelationshipStatus startingStatus = RelationshipStatus.Dating;
        [SerializeField, Min(0)] private int startingHearts = 4;

        [Header("Daily Rewards")]
        [SerializeField] private int datingDailyStaminaBoost = 20;
        [SerializeField] private int marriedDailyStaminaBoost = 35;
        [SerializeField] private List<ItemDefinition> marriedCareGifts = new List<ItemDefinition>();

        public NPCRuntimeState State
        {
            get
            {
                if (_runtimeState == null)
                {
                    _runtimeState = new NPCRuntimeState
                    {
                        status = startingStatus,
                        currentHearts = startingHearts
                    };
                }
                return _runtimeState;
            }
        }

        public NPCProfile Profile => companionProfile;
        public string InteractionPrompt => companionProfile != null
            ? $"[E] Talk to {companionProfile.displayName}"
            : "[E] Talk to Momoka";

        private CompanionController _controller;
        private CompanionExpressionController _expression;
        private NPCRuntimeState _runtimeState;
        private bool _talkedToday;
        private bool _giftedToday;
        private bool _datedToday;
        private bool _subscribedToTime;
        private bool _subscribedToDialogue;

        // Hooked in Step 4 by CompanionDateManager
        public Func<bool> CanOpenDateMenuOverride;
        public Action OpenDateMenuAction;

        private void Awake()
        {
            _controller = GetComponent<CompanionController>();
            _expression = GetComponent<CompanionExpressionController>();
            if (_runtimeState == null)
            {
                _runtimeState = new NPCRuntimeState
                {
                    status = startingStatus,
                    currentHearts = startingHearts
                };
            }
        }

        private void Start()
        {
            if (dialogueUI == null)
                dialogueUI = DialogueUIController.Instance != null
                    ? DialogueUIController.Instance
                    : FindObjectOfType<DialogueUIController>();

            if (dialogueUI != null && !_subscribedToDialogue)
            {
                dialogueUI.OnDialogueClosed += HandleDialogueClosed;
                _subscribedToDialogue = true;
            }

            if (GameTimeManager.Instance != null && !_subscribedToTime)
            {
                GameTimeManager.Instance.OnDayChanged += HandleDayChanged;
                _subscribedToTime = true;
            }

            SyncStatusNameplate();
        }

        private void OnDestroy()
        {
            if (_subscribedToDialogue && dialogueUI != null)
                dialogueUI.OnDialogueClosed -= HandleDialogueClosed;
            if (_subscribedToTime && GameTimeManager.Instance != null)
                GameTimeManager.Instance.OnDayChanged -= HandleDayChanged;
        }

        private void HandleDayChanged(int newDay)
        {
            if (newDay <= 1) return;
            _talkedToday = false;
            _giftedToday = false;
            _datedToday = false;
        }

        private void HandleDialogueClosed()
        {
            if (_controller != null && _controller.IsInDialogue)
                _controller.SetInDialogue(false);
        }

        public bool CanInteract(PlayerInteractor interactor)
        {
            if (dialogueUI == null)
                dialogueUI = DialogueUIController.Instance != null
                    ? DialogueUIController.Instance
                    : FindObjectOfType<DialogueUIController>();
            if (dialogueUI != null && dialogueUI.CurrentState != DialogueUIController.State.Closed)
                return false;
            return true;
        }

        public void Interact(PlayerInteractor interactor)
        {
            if (companionProfile == null || dialogueUI == null) return;
            if (dialogueUI.LastClosedFrame == Time.frameCount) return;

            _controller.SetInDialogue(true);

            DialogueContext ctx = new DialogueContext
            {
                locationId = _controller.Mode == CompanionMode.AtHome ? "home" : "valley",
                activityId = _controller.Mode.ToString().ToLowerInvariant(),
                weatherId = "sunny",
                timeSlotId = ResolveTimeSlot()
            };

            if (!dialogueUI.StartDialogue(companionProfile, State, ctx, null))
            {
                _controller.SetInDialogue(false);
                return;
            }

            dialogueUI.SetOnEntryFinished(ShowMainHubChoices);
        }

        public void ShowMainHubChoices()
        {
            if (dialogueUI == null || dialogueUI.CurrentState == DialogueUIController.State.Closed)
                return;

            var options = new List<(string label, Action onPick)>();

            // 1. Chat / Daily affection
            options.Add((_talkedToday ? "Chat Together" : "Chat Together (+1 Heart)", HandleChatChoice));

            // 2. Follow / Wait / Go Home
            if (_controller.Mode == CompanionMode.Following)
            {
                options.Add(("Wait here for a bit", () =>
                {
                    _controller.StopAndWaitHere();
                    ShowReplyAndClose("Okay, I'll wait right here! Press [G] or talk to me whenever you're ready.");
                }));
                options.Add(("Head back home", () =>
                {
                    _controller.ReturnHome();
                    ShowReplyAndClose("Got it! I'll tidy up around the farmhouse—see you at home!");
                }));
            }
            else if (_controller.Mode == CompanionMode.Waiting)
            {
                options.Add(("Follow me", () =>
                {
                    _controller.StartFollowing();
                    ShowReplyAndClose("Yay! Lead the way—I'm right behind you!");
                }));
                options.Add(("Head back home", () =>
                {
                    _controller.ReturnHome();
                    ShowReplyAndClose("Alright, I'll head back to the farmhouse. Come visit me soon!");
                }));
            }
            else if (_controller.Mode == CompanionMode.OnDate)
            {
                options.Add(("Pause / End our date", () =>
                {
                    _controller.StartFollowing();
                    ShowReplyAndClose("No rush at all! Let's just walk together for now.");
                }));
            }
            else
            {
                options.Add(("Follow me", () =>
                {
                    _controller.StartFollowing();
                    ShowReplyAndClose("Of course! I'd love to walk with you around the valley.");
                }));
            }

            // 3. Teach me how the game works
            options.Add(("Game Guide / Teach Me", ShowGuideMenu));

            // 4. Go on a Date
            if (OpenDateMenuAction != null && (CanOpenDateMenuOverride == null || CanOpenDateMenuOverride()))
                options.Add(("Go on a Date", OpenDateMenuAction));

            // 5. Give Held Gift (if holding a giftable item)
            ItemDefinition held = PlayerInventory.Instance != null ? PlayerInventory.Instance.SelectedItem : null;
            if (held != null && held.category != ItemCategory.Tool)
                options.Add(($"Give Gift: {held.displayName}", () => HandleGiftChoice(held)));

            // 6. Romance progression: Propose when ready
            if (State.status == RelationshipStatus.Dating)
            {
                int req = companionProfile.marriageMinHearts;
                if (State.currentHearts >= req)
                {
                    options.Add(("Propose Marriage", HandleProposeChoice));
                }
                else
                {
                    options.Add(($"Our Future ({State.currentHearts}/{req})", () =>
                    {
                        ShowReplyAndMenu($"We're at {State.currentHearts}/{req} hearts! Spend time chatting, gifting, and going on dates together before proposing.");
                    }));
                }
            }

            // 7. Close
            options.Add(("See you later", () => dialogueUI.CloseActiveDialogue()));

            dialogueUI.ShowChoices(options.ToArray());
        }

        private void HandleChatChoice()
        {
            string lineText;
            Expression expr = Expression.Happy;

            if (!_talkedToday)
            {
                _talkedToday = true;
                int before = State.currentHearts;
                State.AddHearts(1, companionProfile);
                dialogueUI.UpdateRomanceHUD(companionProfile, State);
                dialogueUI.PlayReaction(true);
                _expression?.TriggerHappyBurst(1.8f);

                int boost = State.status == RelationshipStatus.Married ? marriedDailyStaminaBoost : datingDailyStaminaBoost;
                PlayerEconomyAndStamina.Instance?.RestoreStamina(boost);

                string bonusNote = string.Empty;
                if (State.status == RelationshipStatus.Married && marriedCareGifts != null && marriedCareGifts.Count > 0 && PlayerInventory.Instance != null)
                {
                    int day = GameTimeManager.Instance != null ? GameTimeManager.Instance.CurrentDay : 1;
                    ItemDefinition gift = marriedCareGifts[day % marriedCareGifts.Count];
                    if (gift != null && PlayerInventory.Instance.AddItem(gift, 1))
                        bonusNote = $" & 1x {gift.displayName}";
                }

                string label = State.status == RelationshipStatus.Married ? "Wife's Care" : "Cheerful Support";
                PlayerEconomyAndStamina.Instance?.Notify($"{label}: +{boost} Energy{bonusNote}!");

                lineText = State.status == RelationshipStatus.Married
                    ? $"Good {(ResolveTimeSlot() == "morning" ? "morning" : "to see you")}, honey! Here's a little energy boost (+{boost}{bonusNote}) to help your day."
                    : $"Spending time with you always brightens my day! (+1 ♥, +{boost} Energy)";
                if (State.currentHearts > before)
                    expr = Expression.Blush;
            }
            else
            {
                lineText = PickAffectionateChat();
                expr = State.status == RelationshipStatus.Married ? Expression.Blush : Expression.Happy;
            }

            dialogueUI.ShowLines(new[] { new DialogueLine { expression = expr, text = lineText } }, ShowMainHubChoices);
        }

        private string PickAffectionateChat()
        {
            string slot = ResolveTimeSlot();
            if (State.status == RelationshipStatus.Married)
            {
                return slot switch
                {
                    "morning" => "Watching the valley wake up together from our farmhouse never gets old.",
                    "evening" => "The sunset over the valley looks so peaceful with you here.",
                    "night"   => "Let's not stay out too late—our cozy bed is waiting whenever you're ready.",
                    _         => "Whether we're watering crops or wandering the hills, I'm happiest right beside you."
                };
            }

            return slot switch
            {
                "morning" => "Fresh morning air feels amazing out here! Need a hand or some company today?",
                "evening" => "The golden sky is gorgeous right now. Want to go on a scenic walk or head home soon?",
                "night"   => "The valley is so quiet under the stars... just stay safe if we keep exploring!",
                _         => "Look how vibrant the farm is looking! I'm always cheering for you."
            };
        }

        private void ShowGuideMenu()
        {
            if (dialogueUI == null) return;
            var options = new List<(string label, Action onPick)>();
            for (int i = 0; i < CompanionGuideData.Topics.Length; i++)
            {
                var topic = CompanionGuideData.Topics[i];
                options.Add((topic.label, () =>
                {
                    dialogueUI.ShowLines(topic.lines, ShowGuideMenu);
                }));
            }
            options.Add(("Back", ShowMainHubChoices));

            dialogueUI.ShowLines(new[]
            {
                new DialogueLine
                {
                    expression = Expression.Happy,
                    text = "Of course! What would you like me to explain?"
                }
            }, () => dialogueUI.ShowChoices(options.ToArray()));
        }

        private void HandleGiftChoice(ItemDefinition item)
        {
            if (dialogueUI == null) return;
            if (_giftedToday)
            {
                dialogueUI.PlayReaction(false);
                ShowReplyAndMenu("Aww, you already gave me a thoughtful gift today! Save the rest for tomorrow or sell them.");
                return;
            }

            if (PlayerInventory.Instance == null || !PlayerInventory.Instance.RemoveItem(item, 1))
            {
                ShowReplyAndMenu("Hmm, I couldn't find that item in your bag.");
                return;
            }

            _giftedToday = true;
            bool isFavorite = giftDefinition != null && giftDefinition.favoriteItems != null && giftDefinition.favoriteItems.Contains(item);
            bool isLiked = !isFavorite && giftDefinition != null && giftDefinition.likedItems != null && giftDefinition.likedItems.Contains(item);

            int heartGain = isFavorite ? 2 : 1;
            State.AddHearts(heartGain, companionProfile);
            dialogueUI.UpdateRomanceHUD(companionProfile, State);
            dialogueUI.PlayReaction(true);
            _expression?.TriggerHappyBurst(2.0f);

            string response = isFavorite
                ? $"Wait—{item.displayName}?! This is my absolute favorite, thank you so much! (+{heartGain} ♥)"
                : isLiked
                    ? $"Oh, {item.displayName}! That's so sweet of you to bring me. (+{heartGain} ♥)"
                    : $"Thank you for thinking of me with this {item.displayName}! (+{heartGain} ♥)";

            dialogueUI.ShowLines(new[]
            {
                new DialogueLine
                {
                    expression = isFavorite ? Expression.Blush : Expression.Happy,
                    text = response
                }
            }, ShowMainHubChoices);
        }

        private void HandleProposeChoice()
        {
            if (dialogueUI == null || companionProfile == null) return;
            DialogueEntry entry = NPCRomanceActions.TryPropose(companionProfile, State);
            SyncStatusNameplate();
            dialogueUI.UpdateRomanceHUD(companionProfile, State);
            dialogueUI.PlayReaction(true);
            _expression?.TriggerHappyBurst(2.8f);

            if (entry != null && entry.pages != null && entry.pages.Length > 0)
            {
                dialogueUI.ShowLines(entry.pages, ShowMainHubChoices);
            }
            else
            {
                dialogueUI.ShowLines(new[]
                {
                    new DialogueLine
                    {
                        expression = Expression.Blush,
                        text = "Yes—a thousand times yes! Let's make our home in Cozy Valley together forever!"
                    }
                }, ShowMainHubChoices);
            }
        }

        public void GrantDateReward(string spotName, int bonusHearts, int staminaBoost)
        {
            if (!_datedToday)
            {
                _datedToday = true;
                State.AddHearts(bonusHearts, companionProfile);
                if (dialogueUI != null && dialogueUI.CurrentState != DialogueUIController.State.Closed)
                    dialogueUI.UpdateRomanceHUD(companionProfile, State);
            }
            if (staminaBoost > 0)
                PlayerEconomyAndStamina.Instance?.RestoreStamina(staminaBoost);
            _expression?.TriggerHappyBurst(2.2f);
            SyncStatusNameplate();
        }

        public void SyncStatusNameplate()
        {
            if (_controller == null) return;
            string role = State.status == RelationshipStatus.Married ? "Wife" : "Girlfriend";
            _controller.UpdateStatusLabel(role);
        }

        public void ShowReplyAndMenu(string text, Expression expr = Expression.Happy)
        {
            if (dialogueUI == null) return;
            dialogueUI.ShowLines(new[] { new DialogueLine { expression = expr, text = text } }, ShowMainHubChoices);
        }

        public void ShowReplyAndClose(string text, Expression expr = Expression.Happy)
        {
            if (dialogueUI == null) return;
            dialogueUI.ShowLines(new[] { new DialogueLine { expression = expr, text = text } }, () => dialogueUI.CloseActiveDialogue());
        }

        private static string ResolveTimeSlot()
        {
            if (GameTimeManager.Instance == null) return "morning";
            int h = GameTimeManager.Instance.CurrentHour;
            if (h >= 5 && h < 12) return "morning";
            if (h >= 12 && h < 17) return "afternoon";
            if (h >= 17 && h < 21) return "evening";
            return "night";
        }
    }
}
