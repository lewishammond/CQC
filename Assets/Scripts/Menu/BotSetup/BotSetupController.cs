using System.Collections.Generic;
using CQC.Game.GameModes;
using CQC.Game.Loading;
using CQC.Game.Menu.GameModeSelect;
using CQC.Game.Menu.Transitions;
using CQC.Game.Player.Names;
using CQC.Game.Playlists;
using CQC.Game.Teams;
using CQC.Game.UI.InputGlyphs;
using CQC.Game.UI.Palette;
using Game.Player;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using CQC.Game.Localization;
using UnityEngine.Localization;

namespace CQC.Game.Menu.BotSetup
{
    /// <summary>
    /// Match Settings, shown after every joined player is ready: picks the match rules (flight assist, ship health,
    /// collision damage, friendly fire), how many AI bots fill the match, whether bots are ranked on the leaderboard,
    /// and (on the Match Roster) each bot's difficulty, before loading. Up/Down moves through the menu rows; UI/NextTab (RB) moves into the roster to edit bots and back out. The bot count
    /// is held to <see cref="PlaylistRules.BotRange"/>, so it starts at the bots the playlist needs (0 unless short of
    /// players) and never takes the total past its max; if the roster still can't start, the slot count, Start and a
    /// message turn red. Bots get callsigns from the players' name pool that no player or other bot uses. Cancel
    /// returns to the join screen with everyone still joined.
    /// </summary>
    [AddComponentMenu("CQC/Menu/Bot Setup Controller")]
    public sealed class BotSetupController : MonoBehaviour
    {
        [Header("Rows")]
        [SerializeField, Tooltip("Row per option and the Start button; the themed game mode button.")]
        private GameModeSelectButton rowPrefab;
        [SerializeField] private RectTransform rowParent;
        [SerializeField, Tooltip("Edit the text in the UI string table.")] private LocalizedString flightAssistLabelText = new();
        [SerializeField, Tooltip("Edit the text in the UI string table.")] private LocalizedString assistOnTextText = new();
        [SerializeField, Tooltip("Edit the text in the UI string table.")] private LocalizedString assistOffTextText = new();
        [SerializeField, Tooltip("Edit the text in the UI string table.")] private LocalizedString shipHealthLabelText = new();
        [SerializeField, Tooltip("{0} is the health percentage. Edit the text in the UI string table.")] private LocalizedString shipHealthFormatText = new();
        [SerializeField, Tooltip("Edit the text in the UI string table.")] private LocalizedString collisionDamageLabelText = new();
        [SerializeField, Tooltip("Edit the text in the UI string table.")] private LocalizedString friendlyFireLabelText = new();
        [SerializeField, Tooltip("Edit the text in the UI string table.")] private LocalizedString botsLabelText = new();
        [SerializeField, Tooltip("Edit the text in the UI string table.")] private LocalizedString requiredSuffixText = new();
        [SerializeField, Tooltip("Edit the text in the UI string table.")] private LocalizedString leaderboardLabelText = new();
        [SerializeField, Tooltip("Edit the text in the UI string table.")] private LocalizedString onTextText = new();
        [SerializeField, Tooltip("Edit the text in the UI string table.")] private LocalizedString offTextText = new();
        [SerializeField, Tooltip("Edit the text in the UI string table.")] private LocalizedString startTextText = new();
        [SerializeField, Tooltip("Alpha of an arrow that can't step any further.")] private string dimArrowAlpha = "#40";
        [SerializeField, Tooltip("Start's colours while the roster can't start.")]
        private GameModeSelectButton.StateColors blockedIdle = new(Superficial35Palette.Wine, Superficial35Palette.Ice);
        [SerializeField] private GameModeSelectButton.StateColors blockedHighlighted = new(Superficial35Palette.Red, Superficial35Palette.Black);

        [Header("Names")]
        [SerializeField, Tooltip("Callsign pool bots are named from; the same one players pick from.")]
        private DefaultNamesRegistry botNames;

        [Header("Roster")]
        [SerializeField, Tooltip("Copied per match slot; hidden itself.")] private BotSetupSlot slotTemplate;
        [SerializeField] private RectTransform slotParent;
        [SerializeField, Tooltip("Filled slots out of the playlist's max; red while the roster can't start.")]
        private TMP_Text slotCount;
        [SerializeField, Tooltip("{0} filled, {1} slots. Edit the text in the UI string table.")] private LocalizedString slotCountFormatText = new();
        [SerializeField, Tooltip("{0} is the player ID. Edit the text in the UI string table.")] private LocalizedString pilotTagFormatText = new();
        [SerializeField, Tooltip("Edit the text in the UI string table.")] private LocalizedString unnamedPilotFormatText = new();
        [SerializeField, Tooltip("Edit the text in the UI string table.")] private LocalizedString noShipTextText = new();
        [SerializeField, Tooltip("{0} is the 1-based bot number. Edit the text in the UI string table.")] private LocalizedString botTagFormatText = new();
        [SerializeField, Tooltip("Bot difficulty names, in BotDifficulty order (Easy, Normal, Hard). Edit the text in the UI string table.")]
        private LocalizedString[] difficultyNamesText = System.Array.Empty<LocalizedString>();
        [SerializeField, Tooltip("{0} is the difficulty with its arrows. Edit the text in the UI string table.")] private LocalizedString botDetailFormatText = new();
        [SerializeField, Tooltip("Edit the text in the UI string table.")] private LocalizedString requiredDetailText = new();
        [SerializeField, Tooltip("Edit the text in the UI string table.")] private LocalizedString openTagText = new();
        [SerializeField, Tooltip("Edit the text in the UI string table.")] private LocalizedString openTitleText = new();
        [SerializeField, Tooltip("Edit the text in the UI string table.")] private LocalizedString openDetailText = new();
        [SerializeField] private Color pilotPlate = Superficial35Palette.Forest;
        [SerializeField] private Color botPlate = Superficial35Palette.Ocean;
        [SerializeField] private Color botAccent = Superficial35Palette.Cyan;
        [SerializeField] private Color openPlate = Superficial35Palette.Ink;
        [SerializeField] private Color openAccent = Superficial35Palette.Gray;
        [SerializeField] private Color titleColor = Superficial35Palette.Ice;
        [SerializeField] private Color detailColor = Superficial35Palette.Mist;
        [SerializeField] private Color requiredColor = Superficial35Palette.Gold;
        [SerializeField] private Color blockedColor = Superficial35Palette.Red;

        [Header("Summary")]
        [SerializeField] private TMP_Text summary;
        [SerializeField, Tooltip("Edit the text in the UI string table.")] private LocalizedString summaryTextText = new();
        [SerializeField, Tooltip("{0} is how many bots the match needs. Edit the text in the UI string table.")] private LocalizedString requiredFormatText = new();
        [SerializeField, Tooltip("Players the playlist allows.")] private TMP_Text players;
        [SerializeField, Tooltip("{0} is the player range. Edit the text in the UI string table.")] private LocalizedString playersFormatText = new();

        [Header("Start Criteria")]
        [SerializeField, Tooltip("Why the match can't start; hidden while it can.")] private TMP_Text blockedMessage;
        [SerializeField, Tooltip("{0} pilots needed, {1} short. Edit the text in the UI string table.")] private LocalizedString tooFewFormatText = new();
        [SerializeField, Tooltip("{0} is the playlist's max. Edit the text in the UI string table.")] private LocalizedString tooManyFormatText = new();
        [SerializeField, Tooltip("Edit the text in the UI string table.")] private LocalizedString noPilotsTextText = new();

        [Header("Preview")]
        [SerializeField, Min(0), Tooltip("Editor only: pilots shown when the scene is played with nobody joined.")]
        private int previewPilots = 1;

        [Header("Teams")]
        [SerializeField, Tooltip("Finds each mode's implementation; a mode with the Teams Required rule asks the host to assign teams.")]
        private GameModeImplementationRegistry implementationRegistry;

        [Header("Flow")]
        [SerializeField, Tooltip("Loading; where Start goes.")] private SceneTransitionTrigger start;
        [SerializeField, Tooltip("Player join; where Cancel goes.")] private SceneTransitionTrigger back;

        [Header("Input")]
        [SerializeField, Tooltip("UI/NextTab (RB): moves into the roster to edit bots, and back out.")]
        private InputActionReference editRosterAction;

        [Header("Hints")]
        [SerializeField, Tooltip("Submit hint; reworded for the focused row.")] private EventSystemGlyphText selectHint;
        [SerializeField, Tooltip("Left/Right hint; reworded for the focused row, hidden on Start.")] private EventSystemGlyphText changeHint;
        [SerializeField, Tooltip("Cancel hint; reworded while editing the roster.")] private EventSystemGlyphText backHint;
        [SerializeField, Tooltip("Next to the Match Roster title; hidden while there are no bots.")] private EventSystemGlyphText rosterHint;
        [SerializeField, Tooltip("Edit the text in the UI string table.")] private LocalizedString startHintTextText = new();
        [SerializeField, Tooltip("Edit the text in the UI string table.")] private LocalizedString continueHintTextText = new();
        [SerializeField, Tooltip("Edit the text in the UI string table.")] private LocalizedString toggleHintTextText = new();
        [SerializeField, Tooltip("Edit the text in the UI string table.")] private LocalizedString doneHintTextText = new();
        [SerializeField, Tooltip("Edit the text in the UI string table.")] private LocalizedString countHintTextText = new();
        [SerializeField, Tooltip("Edit the text in the UI string table.")] private LocalizedString difficultyHintTextText = new();
        [SerializeField, Tooltip("Edit the text in the UI string table.")] private LocalizedString changeHintTextText = new();
        [SerializeField, Tooltip("Edit the text in the UI string table.")] private LocalizedString leaderboardHintTextText = new();
        [SerializeField, Tooltip("Edit the text in the UI string table.")] private LocalizedString backHintTextText = new();
        [SerializeField, Tooltip("Edit the text in the UI string table.")] private LocalizedString backToMenuHintTextText = new();
        [SerializeField, Tooltip("Edit the text in the UI string table.")] private LocalizedString rosterEditHintTextText = new();
        [SerializeField, Tooltip("Edit the text in the UI string table.")] private LocalizedString rosterDoneHintTextText = new();

        private readonly List<BotSetupSlot> m_Slots = new();
        private readonly List<BotSetupSlot> m_BotSlots = new();
        // Team modes: every pilot's and bot's slot, in roster order, with the player it belongs to (null for a bot).
        private readonly List<BotSetupSlot> m_TeamSlots = new();
        private readonly List<IPlayer> m_TeamSlotPlayers = new();
        private bool m_UsesTeams;
        private readonly List<Selectable> m_MenuRows = new();
        private readonly List<string> m_PilotNames = new();
        private readonly List<TMP_Text> m_RowLabels = new();
        private readonly Dictionary<GameModeSelectButton, TMP_Text> m_Values = new();
        private IPlayerDatabase m_PlayerDatabase;
        private BotSettings m_Bots;
        private MatchSettings m_Match;
        private PlayerRange m_BotRange;
        private static readonly ShipHealthScale[] s_HealthSteps =
            { ShipHealthScale.Half, ShipHealthScale.Normal, ShipHealthScale.Double };

        private GameModeSelectButton m_FlightAssistRow;
        private GameModeSelectButton m_ShipHealthRow;
        private GameModeSelectButton m_CollisionDamageRow;
        private GameModeSelectButton m_FriendlyFireRow;
        private GameModeSelectButton m_CountRow;
        private GameModeSelectButton m_LeaderboardRow;
        private GameModeSelectButton m_StartRow;
        private GameModeSelectButton.StateColors m_StartIdle;
        private GameModeSelectButton.StateColors m_StartHighlighted;
        private Selectable m_Focused;
        private Selectable m_MenuFocus;
        private Color m_SlotCountColor;
        private int m_PreviewPilots;
        private bool m_CanStart;

        private const string SwitchTeamHintKey = "BotSetup.SwitchTeamHint";
        private static bool Busy => SceneTransitioner.IsTransitioning;
        private int HumanCount => (m_PlayerDatabase != null ? m_PlayerDatabase.PlayerCount : 0) + m_PreviewPilots;
        private bool EditingRoster => m_Focused is BotSetupSlot;
        // The slots the roster can focus: everyone in team modes (to assign teams), otherwise just the bots.
        private List<BotSetupSlot> EditableSlots => m_UsesTeams ? m_TeamSlots : m_BotSlots;

        private void Start()
        {
            m_PlayerDatabase = IPlayerDatabase.Get();
#if UNITY_EDITOR
            if (m_PlayerDatabase == null || m_PlayerDatabase.PlayerCount == 0)
                m_PreviewPilots = previewPilots;
#endif
            CollectPilotNames();
            m_Bots = GameStartupInfo.Bots;
            m_Match = GameStartupInfo.Match;
            m_BotRange = PlaylistRules.BotRange(GameStartupInfo.AllowedPlayerCounts, HumanCount);
            // Default to the bots the match needs: none unless short of players. Names left from an earlier visit are
            // kept unless a player has since taken one.
            m_Bots.SetCount(m_BotRange.IsEmpty ? 0 : m_BotRange.Min, m_PilotNames, NextBotName);
            m_Bots.RenameConflicts(m_PilotNames, NextBotName);
            m_UsesTeams = GameStartupInfo.UsesTeams(implementationRegistry);
            ApplyPlayerTeams();

            if (slotTemplate != null)
                slotTemplate.gameObject.SetActive(false);
            if (slotCount != null)
                m_SlotCountColor = slotCount.color;
            if (players != null)
                players.text = playersFormatText.Resolve(GameStartupInfo.AllowedPlayerCounts.ToDisplayString());

            // Bots first, then the rules; rows lay out in creation order.
            m_CountRow = CreateRow("Bots", StepCount, null);
            m_LeaderboardRow = CreateRow("Leaderboard", _ => ToggleLeaderboard(), ToggleLeaderboard);
            m_FlightAssistRow = CreateRow("FlightAssist", _ => ToggleFlightAssist(), ToggleFlightAssist);
            m_ShipHealthRow = CreateRow("ShipHealth", StepShipHealth, null);
            m_CollisionDamageRow = CreateRow("CollisionDamage", _ => ToggleCollisionDamage(), ToggleCollisionDamage);
            m_FriendlyFireRow = CreateRow("FriendlyFire", _ => ToggleFriendlyFire(), ToggleFriendlyFire);
            m_StartRow = CreateRow("Start", null, StartMatch);
            m_StartIdle = m_StartRow.Idle;
            m_StartHighlighted = m_StartRow.Highlighted;
            SetRow(m_StartRow, startTextText.Resolve(), null);

            Refresh();
            Select(m_CountRow);
        }

        private void OnEnable()
        {
            if (editRosterAction != null && editRosterAction.action != null) {
                editRosterAction.action.performed += OnEditRoster;
                editRosterAction.action.Enable();
            }
        }

        private void OnDisable()
        {
            if (editRosterAction != null && editRosterAction.action != null)
                editRosterAction.action.performed -= OnEditRoster;
        }

        private void Update()
        {
            // Keeps gamepad/keyboard working after a click on empty space clears the selection.
            var es = EventSystem.current;
            if (!Busy && es != null && es.isActiveAndEnabled && es.currentSelectedGameObject == null)
                Select(m_Focused != null && m_Focused.gameObject.activeInHierarchy ? m_Focused : m_CountRow);
        }

        private void CollectPilotNames()
        {
            m_PilotNames.Clear();
            if (m_PlayerDatabase == null)
                return;
            foreach (var player in m_PlayerDatabase.Players)
                m_PilotNames.Add(player.PilotName);
        }

        private string NextBotName() => botNames != null ? botNames.GetRandomName() : null;

        private GameModeSelectButton CreateRow(string rowName, System.Action<int> step, System.Action submit)
        {
            var row = Instantiate(rowPrefab, rowParent);
            row.name = rowName;
            row.Locked = false;
            // These rows never show a game mode icon; drop its slot so long labels get the room.
            var icon = row.transform.Find("Icon");
            if (icon != null)
                icon.gameObject.SetActive(false);
            // Label left, value (with its arrows) right: a copy of the label beside it in the row's layout.
            var label = row.GetComponentInChildren<TMP_Text>(true);
            if (label != null) {
                var value = Instantiate(label, label.transform.parent);
                value.name = "Value";
                value.transform.SetSiblingIndex(label.transform.GetSiblingIndex() + 1);
                value.alignment = TextAlignmentOptions.Right;
                if (value.TryGetComponent(out LayoutElement valueLayout))
                    valueLayout.flexibleWidth = 0;
                value.gameObject.AddComponent<BotSetupValueTint>().Init(label);
                label.alignment = TextAlignmentOptions.Left;
                m_Values[row] = value;
            }
            row.Focused += OnFocused;
            row.Cancelled += _ => GoBack();
            row.Submitted += _ => {
                if (Busy)
                    return;
                // Value rows hand Submit on to Start, so A always moves towards the match.
                if (submit != null)
                    submit();
                else
                    Select(m_StartRow);
            };
            // Left/Right come through UI navigation (stick, D-pad, arrows, A/D). The D-pad and arrows also drive
            // UI/Previous and UI/Next, so only navigation steps values: listening to both would step twice.
            if (step != null) {
                System.Action<int> stepUnlessBusy = direction => {
                    if (!Busy)
                        step(direction);
                };
                row.gameObject.AddComponent<BotSetupStepper>().Stepped += stepUnlessBusy;
                // The mouse steps by clicking either side of the value's arrows.
                if (m_Values.TryGetValue(row, out var valueText))
                    valueText.gameObject.AddComponent<ValueClickStepper>().Stepped += stepUnlessBusy;
            }
            return row;
        }

        private void StepCount(int direction)
        {
            if (m_BotRange.IsEmpty)
                return;
            int count = Mathf.Clamp(m_Bots.Count + direction, m_BotRange.Min, m_BotRange.Max);
            if (count == m_Bots.Count)
                return;
            m_Bots.SetCount(count, m_PilotNames, NextBotName);
            Refresh();
        }

        private void StepDifficulty(int index, int direction)
        {
            if (index >= m_Bots.Count)
                return;
            int next = Mathf.Clamp((int)m_Bots.Bots[index].Difficulty + direction, (int)BotDifficulty.Easy, (int)BotDifficulty.Hard);
            if (next == (int)m_Bots.Bots[index].Difficulty)
                return;
            m_Bots.SetDifficulty(index, (BotDifficulty)next);
            Refresh();
        }

        // Each player's team lives on the player in the roster. They wear it (join screen, HUD) while a team mode is
        // chosen, and their own colour otherwise.
        private void ApplyPlayerTeams()
        {
            if (m_PlayerDatabase == null)
                return;
            foreach (var player in m_PlayerDatabase.Players) {
                if (m_UsesTeams && player.Team == TeamId.None)
                    player.Team = player.TeamOrDefault;
                player.ShowsTeamColour = m_UsesTeams;
            }
        }

        private void SwitchTeam(BotSetupSlot slot)
        {
            int index = m_TeamSlots.IndexOf(slot);
            if (!m_UsesTeams || index < 0)
                return;
            var player = m_TeamSlotPlayers[index];
            if (player != null) {
                player.Team = TeamIds.Other(player.TeamOrDefault);
            } else {
                int bot = m_BotSlots.IndexOf(slot);
                if (bot < 0)
                    return;
                m_Bots.SetTeam(bot, TeamIds.Other(m_Bots.BotTeamOf(bot, HumanCount)));
            }
            Refresh();
        }

        private static string TeamName(TeamId team) => TextTables.Ui(global::Game.Player.Team.NameKey(team));

        private void ToggleFlightAssist()
        {
            m_Match.FlightAssist = !m_Match.FlightAssist;
            Refresh();
        }

        private void StepShipHealth(int direction)
        {
            int index = System.Array.IndexOf(s_HealthSteps, m_Match.ShipHealth);
            int next = Mathf.Clamp((index < 0 ? 1 : index) + direction, 0, s_HealthSteps.Length - 1);
            if (s_HealthSteps[next] == m_Match.ShipHealth)
                return;
            m_Match.ShipHealth = s_HealthSteps[next];
            Refresh();
        }

        private void ToggleCollisionDamage()
        {
            m_Match.CollisionDamage = !m_Match.CollisionDamage;
            Refresh();
        }

        private void ToggleFriendlyFire()
        {
            m_Match.FriendlyFire = !m_Match.FriendlyFire;
            Refresh();
        }

        private void ToggleLeaderboard()
        {
            m_Bots.CountsForLeaderboard = !m_Bots.CountsForLeaderboard;
            Refresh();
        }

        private void OnEditRoster(InputAction.CallbackContext _) => ToggleRoster();

        /// <summary>Moves between the menu rows and the roster's bot slots; RB or the roster hint.</summary>
        public void ToggleRoster()
        {
            if (Busy)
                return;
            if (EditingRoster)
                ExitRoster();
            else
                EnterRoster();
        }

        private void EnterRoster()
        {
            if (EditableSlots.Count == 0)
                return;
            m_MenuFocus = m_Focused;
            Select(EditableSlots[0]);
        }

        private void ExitRoster()
        {
            var target = m_MenuFocus != null && m_MenuFocus.gameObject.activeInHierarchy ? m_MenuFocus : m_CountRow;
            Select(target);
        }

        private void Refresh()
        {
            int min = m_BotRange.IsEmpty ? 0 : m_BotRange.Min;
            int max = m_BotRange.IsEmpty ? 0 : m_BotRange.Max;
            SetRow(m_FlightAssistRow, flightAssistLabelText.Resolve(), OnOff(m_Match.FlightAssist));
            int health = System.Array.IndexOf(s_HealthSteps, m_Match.ShipHealth);
            SetRow(m_ShipHealthRow, shipHealthLabelText.Resolve(), Stepper(shipHealthFormatText.Resolve((int)m_Match.ShipHealth),
                health > 0, health < s_HealthSteps.Length - 1));
            SetRow(m_CollisionDamageRow, collisionDamageLabelText.Resolve(), OnOff(m_Match.CollisionDamage));
            SetRow(m_FriendlyFireRow, friendlyFireLabelText.Resolve(), OnOff(m_Match.FriendlyFire));
            SetRow(m_CountRow, min > 0 ? botsLabelText.Resolve() + requiredSuffixText.Resolve() : botsLabelText.Resolve(),
                Stepper(m_Bots.Count.ToString(), m_Bots.Count > min, m_Bots.Count < max));

            // Bot options mean nothing without bots; each bot's difficulty is set on its roster slot.
            SetRow(m_LeaderboardRow, leaderboardLabelText.Resolve(), Stepper(m_Bots.CountsForLeaderboard ? onTextText.Resolve() : offTextText.Resolve(), true, true));
            m_LeaderboardRow.gameObject.SetActive(m_Bots.Count > 0);

            if (summary != null)
                summary.text = min > 0 ? requiredFormatText.Resolve(min) : summaryTextText.Resolve();
            RebuildRoster();
            RefreshStartCriteria();
            RebuildNavigation();

            if (rowParent != null)
                LayoutRebuilder.ForceRebuildLayoutImmediate(rowParent);
            MatchRowTextSizes();
            if (m_Focused != null)
                OnFocused(m_Focused);
        }

        // The match can start with at least one pilot and a total the playlist allows. The count is held in range, so
        // this only fails when the joined pilots alone don't fit.
        private void RefreshStartCriteria()
        {
            var allowed = GameStartupInfo.AllowedPlayerCounts;
            int humans = HumanCount;
            int total = humans + m_Bots.Count;
            string reason = humans < 1 ? noPilotsTextText.Resolve()
                : allowed.IsEmpty || total > allowed.Max ? tooManyFormatText.Resolve(allowed.Max)
                : total < allowed.Min ? tooFewFormatText.Resolve(allowed.Min, allowed.Min - total)
                : null;
            m_CanStart = reason == null;

            if (slotCount != null)
                slotCount.color = m_CanStart ? m_SlotCountColor : blockedColor;
            m_StartRow.Idle = m_CanStart ? m_StartIdle : blockedIdle;
            m_StartRow.Highlighted = m_CanStart ? m_StartHighlighted : blockedHighlighted;
            if (blockedMessage != null) {
                blockedMessage.gameObject.SetActive(!m_CanStart);
                blockedMessage.text = reason ?? string.Empty;
                blockedMessage.color = blockedColor;
            }
        }

        private void SetRow(GameModeSelectButton row, string label, string value)
        {
            row.SetContent(label, null);
            if (!m_Values.TryGetValue(row, out var text))
                return;
            text.gameObject.SetActive(value != null);
            text.text = value ?? string.Empty;
        }

        private string DifficultyName(BotDifficulty difficulty)
        {
            int index = (int)difficulty;
            return index >= 0 && index < difficultyNamesText.Length ? difficultyNamesText[index].Resolve() : string.Empty;
        }

        private string OnOff(bool on) => Stepper(on ? assistOnTextText.Resolve() : assistOffTextText.Resolve(), true, true);

        // "< 2 >" with an arrow dimmed once it can't step any further.
        private string Stepper(string value, bool canDecrease, bool canIncrease)
            => $"{Arrow("<", canDecrease)} {value} {Arrow(">", canIncrease)}";

        private string Arrow(string arrow, bool enabled)
            => enabled ? $"<noparse>{arrow}</noparse>" : $"<alpha={dimArrowAlpha}><noparse>{arrow}</noparse><alpha=#FF>";

        // Up/Down on the menu: Bots, Leaderboard (with bots), the rules, Start. The roster's bot slots link only to each other,
        // reached with RB.
        private void RebuildNavigation()
        {
            m_MenuRows.Clear();
            m_MenuRows.Add(m_CountRow);
            if (m_LeaderboardRow.gameObject.activeSelf)
                m_MenuRows.Add(m_LeaderboardRow);
            m_MenuRows.Add(m_FlightAssistRow);
            m_MenuRows.Add(m_ShipHealthRow);
            m_MenuRows.Add(m_CollisionDamageRow);
            m_MenuRows.Add(m_FriendlyFireRow);
            m_MenuRows.Add(m_StartRow);
            LinkVertically(m_MenuRows);

            m_MenuRows.Clear();
            m_MenuRows.AddRange(EditableSlots);
            LinkVertically(m_MenuRows);

            if (m_Focused != null && (!m_Focused.gameObject.activeInHierarchy || !m_Focused.IsInteractable()))
                Select(m_CountRow);
        }

        private static void LinkVertically(List<Selectable> rows)
        {
            for (int i = 0; i < rows.Count; i++) {
                rows[i].navigation = new Navigation {
                    mode = Navigation.Mode.Explicit,
                    selectOnUp = i > 0 ? rows[i - 1] : null,
                    selectOnDown = i < rows.Count - 1 ? rows[i + 1] : null
                };
            }
        }

        // Each label auto-sizes to fit its plate, so a long row (Bots on Leaderboard) would shrink on its own; every
        // row shares the smallest size instead, as on the Playlist menu.
        private void MatchRowTextSizes()
        {
            m_RowLabels.Clear();
            foreach (var row in new[] { m_FlightAssistRow, m_ShipHealthRow, m_CollisionDamageRow, m_FriendlyFireRow,
                         m_CountRow, m_LeaderboardRow, m_StartRow }) {
                if (!row.gameObject.activeSelf)
                    continue;
                var label = row.GetComponentInChildren<TMP_Text>(true);
                if (label == null)
                    continue;
                label.enableAutoSizing = true;
                label.ForceMeshUpdate();
                m_RowLabels.Add(label);
                if (m_Values.TryGetValue(row, out var value) && value.gameObject.activeSelf) {
                    value.enableAutoSizing = true;
                    value.ForceMeshUpdate();
                    m_RowLabels.Add(value);
                }
            }
            float size = float.MaxValue;
            foreach (var label in m_RowLabels)
                size = Mathf.Min(size, label.fontSize);
            foreach (var label in m_RowLabels) {
                label.enableAutoSizing = false;
                label.fontSize = size;
            }
        }

        // One slot per player the playlist allows: joined pilots, then bots, then open slots.
        private void RebuildRoster()
        {
            if (slotTemplate == null || slotParent == null)
                return;

            var allowed = GameStartupInfo.AllowedPlayerCounts;
            int slots = allowed.IsEmpty ? HumanCount : Mathf.Max(allowed.Max, HumanCount);
            int required = m_BotRange.IsEmpty ? 0 : m_BotRange.Min;
            int index = 0;
            m_BotSlots.Clear();
            m_TeamSlots.Clear();
            m_TeamSlotPlayers.Clear();

            if (m_PlayerDatabase != null) {
                foreach (var player in m_PlayerDatabase.Players) {
                    string ship = ShipName(player);
                    if (m_UsesTeams)
                        ship = TeamName(player.TeamOrDefault) + " · " + ship;
                    var slot = SetPilotSlot(index++, player.PlayerID, PilotName(player), ship, player.PlayerColor);
                    if (m_UsesTeams) {
                        m_TeamSlots.Add(slot);
                        m_TeamSlotPlayers.Add(player);
                    }
                }
            }
            for (int i = 0; i < m_PreviewPilots; i++)
                SetPilotSlot(index++, i + 1, unnamedPilotFormatText.Resolve(i + 1), noShipTextText.Resolve(), PlayerColors.ForId(i + 1));

            for (int i = 0; i < m_Bots.Count; i++) {
                var bot = m_Bots.Bots[i];
                int difficulty = (int)bot.Difficulty;
                string detail = botDetailFormatText.Resolve(Stepper(DifficultyName(bot.Difficulty),
                    difficulty > (int)BotDifficulty.Easy, difficulty < (int)BotDifficulty.Hard));
                if (i < required)
                    detail += $"<color=#{ColorUtility.ToHtmlStringRGB(requiredColor)}>{requiredDetailText.Resolve()}</color>";
                var accent = botAccent;
                if (m_UsesTeams) {
                    var team = m_Bots.BotTeamOf(i, HumanCount);
                    detail = TeamName(team) + " · " + detail;
                    accent = global::Game.Player.Team.ColourOf(team);
                }
                var slot = Slot(index++, true);
                slot.Set(botTagFormatText.Resolve(i + 1), bot.Name, detail, botPlate, accent, titleColor, detailColor, false);
                m_BotSlots.Add(slot);
                if (m_UsesTeams) {
                    m_TeamSlots.Add(slot);
                    m_TeamSlotPlayers.Add(null);
                }
            }

            int filled = index;
            while (index < slots)
                Slot(index++, false).Set(openTagText.Resolve(), openTitleText.Resolve(), openDetailText.Resolve(), openPlate, openAccent, titleColor, detailColor, true);
            for (int i = index; i < m_Slots.Count; i++)
                m_Slots[i].gameObject.SetActive(false);

            if (slotCount != null)
                slotCount.text = slotCountFormatText.Resolve(filled, slots);
        }

        private BotSetupSlot SetPilotSlot(int index, int playerId, string pilot, string ship, Color color)
        {
            // Pilot slots can only be focused in team modes, where the host assigns their team.
            var slot = Slot(index, m_UsesTeams);
            slot.Set(pilotTagFormatText.Resolve(playerId), pilot, ship, pilotPlate, color, titleColor, detailColor, false);
            return slot;
        }

        // Only bot slots can be focused; the rest are display only.
        private BotSetupSlot Slot(int index, bool selectable)
        {
            while (m_Slots.Count <= index) {
                var slot = Instantiate(slotTemplate, slotParent);
                slot.name = $"Slot {m_Slots.Count + 1}";
                slot.Focused += OnFocused;
                slot.Stepped += OnSlotStepped;
                slot.Submitted += submitted => {
                    if (Busy)
                        return;
                    // Team modes: A moves the pilot or bot to the other team; Cancel leaves the roster.
                    if (m_UsesTeams)
                        SwitchTeam(submitted);
                    else
                        ExitRoster();
                };
                slot.Cancelled += _ => {
                    if (!Busy)
                        ExitRoster();
                };
                m_Slots.Add(slot);
            }
            var target = m_Slots[index];
            target.gameObject.SetActive(true);
            target.interactable = selectable;
            if (!selectable)
                target.navigation = new Navigation { mode = Navigation.Mode.None };
            return target;
        }

        private void OnSlotStepped(BotSetupSlot slot, int direction)
        {
            if (Busy)
                return;
            int index = m_BotSlots.IndexOf(slot);
            if (index >= 0)
                StepDifficulty(index, direction);
            else if (m_UsesTeams)
                SwitchTeam(slot); // Pilots have no difficulty, so Left/Right swaps their team too.
        }

        // The hint bar names what Submit, Left/Right and Cancel do on the focused row; the roster hint says whether
        // RB enters or leaves the roster.
        private void OnFocused(Selectable focused)
        {
            m_Focused = focused;
            bool editing = EditingRoster;

            SetHint(selectHint, editing ? (m_UsesTeams ? TextTables.Ui(SwitchTeamHintKey) : doneHintTextText.Resolve())
                : focused == m_StartRow ? (m_CanStart ? startHintTextText.Resolve() : null)
                : IsToggle(focused) ? toggleHintTextText.Resolve()
                : continueHintTextText.Resolve());
            SetHint(changeHint, editing ? (focused is BotSetupSlot slot && m_BotSlots.Contains(slot)
                    ? difficultyHintTextText.Resolve() : TextTables.Ui(SwitchTeamHintKey))
                : focused == m_CountRow ? countHintTextText.Resolve()
                : IsToggle(focused) ? leaderboardHintTextText.Resolve()
                : focused == m_ShipHealthRow ? changeHintTextText.Resolve()
                : null);
            SetHint(backHint, editing ? backToMenuHintTextText.Resolve() : backHintTextText.Resolve());
            SetHint(rosterHint, EditableSlots.Count == 0 ? null : editing ? rosterDoneHintTextText.Resolve() : rosterEditHintTextText.Resolve());
        }

        private bool IsToggle(Selectable row)
            => row == m_FlightAssistRow || row == m_CollisionDamageRow || row == m_FriendlyFireRow || row == m_LeaderboardRow;

        private static void SetHint(EventSystemGlyphText hint, string template)
        {
            if (hint == null)
                return;
            hint.gameObject.SetActive(template != null);
            if (template != null)
                hint.Template = template;
        }

        private string PilotName(IPlayer player)
            => string.IsNullOrWhiteSpace(player.PilotName) ? unnamedPilotFormatText.Resolve(player.PlayerID) : player.PilotName;

        private string ShipName(IPlayer player)
            => player.SelectedShip is ShipDefinition.ShipDefinition ship ? ship.DisplayName : noShipTextText.Resolve();

        private void Select(Selectable row)
        {
            var es = EventSystem.current;
            if (es != null && row != null && row.gameObject.activeInHierarchy)
                es.SetSelectedGameObject(row.gameObject);
        }

        private void StartMatch()
        {
            if (Busy || start == null || !m_CanStart)
                return;
            m_Bots.SetCount(PlaylistRules.ClampBots(GameStartupInfo.AllowedPlayerCounts, HumanCount, m_Bots.Count), m_PilotNames, NextBotName);
            start.TryTrigger();
        }

        private void GoBack()
        {
            if (Busy || back == null)
                return;
            back.TryTrigger();
        }
    }
}
