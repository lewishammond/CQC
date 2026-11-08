using System.Collections.Generic;
using CQC.Game.GameModes;
using CQC.Game.Loading;
using CQC.Game.Localization;
using CQC.Game.Menu.GameModeSelect;
using CQC.Game.Menu.Transitions;
using CQC.Game.Player.Names;
using CQC.Game.Playlists;
using CQC.Game.ShipDefinition;
using CQC.Game.Teams;
using CQC.Game.UI.InputGlyphs;
using CQC.Game.UI.Palette;
using Game.Player;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.Localization;
using UnityEngine.UI;

namespace CQC.Game.Menu.BotSetup
{
    /// <summary>
    /// Roster, shown after every joined player is ready: a hangar with a bay per slot, showing the ship that will fly
    /// from it. The arrows move between bays as they sit on screen. Submit on an open bay adds a bot there; on a bot it
    /// steps its difficulty, and UI/ResetRules (X) removes it, down to the bots the playlist needs
    /// (<see cref="PlaylistRules.BotRange"/>). Start Match is focused on arrival, so Submit goes straight on to the match;
    /// Up reaches the bays. With a team mode in the playlist the hangar splits into the two teams: UI/EditRules (Y), or Submit on a pilot,
    /// moves them to the other team; UI/NextTab (RB) shuffles everyone into even teams; and each team's name above its
    /// bays can be renamed (optional, so it is never focused first). Down from the bays returns to Start Match. If the
    /// roster can't start, the slot count, Start and a message turn red. Bots get callsigns from the players' name pool
    /// that no player or other bot uses. Cancel returns to the join screen with everyone still joined.
    /// </summary>
    [AddComponentMenu("CQC/Menu/Bot Setup Controller")]
    public sealed class BotSetupController : MonoBehaviour
    {
        [Header("Start")]
        [SerializeField, Tooltip("The Start Match plate; the themed game mode button.")]
        private GameModeSelectButton rowPrefab;
        [SerializeField, Tooltip("Where the Start Match plate goes, bottom right under the hangar.")]
        private RectTransform startParent;
        [SerializeField, Tooltip("Start's colours while the roster can't start.")]
        private GameModeSelectButton.StateColors blockedIdle = new(Superficial35Palette.Wine, Superficial35Palette.Ice);
        [SerializeField] private GameModeSelectButton.StateColors blockedHighlighted = new(Superficial35Palette.Red, Superficial35Palette.Black);
        [SerializeField, Tooltip("Alpha of a difficulty arrow that can't step any further.")] private string dimArrowAlpha = "#40";

        [Header("Names")]
        [SerializeField, Tooltip("Callsign pool bots are named from; the same one players pick from.")]
        private DefaultNamesRegistry botNames;

        [Header("Hangar")]
        [SerializeField, Tooltip("Copied per bay; hidden itself.")] private BotSetupSlot slotTemplate;
        [SerializeField, Tooltip("Lays out the whole hangar; rebuilt before the bays are sized.")]
        private RectTransform hangar;
        [SerializeField, Tooltip("Bay grids of the hangar's two sides, left then right. In team modes the left is team A; " +
            "free-for-all uses only the left and hides the right's parent.")]
        private RectTransform[] columns = System.Array.Empty<RectTransform>();
        [SerializeField, Tooltip("Team name above each side, left then right; shown only in team modes.")]
        private RosterTeamHeader[] teamHeaders = System.Array.Empty<RosterTeamHeader>();
        [SerializeField, Tooltip("Above the bays in team modes: which of the playlist's modes the teams apply to.")]
        private TMP_Text teamsNote;
        [SerializeField, Min(1), Tooltip("Bays side by side before wrapping to a second row: the whole hangar, free-for-all.")]
        private int baysPerRow = 4;
        [SerializeField, Min(1), Tooltip("Bays side by side per team before wrapping, in team modes.")]
        private int baysPerTeamRow = 2;
        [SerializeField, Min(1f), Tooltip("Widest a bay gets, so a small roster doesn't stretch across the hangar.")]
        private float maxBayWidth = 300f;
        [SerializeField, Min(1f)] private float maxBayHeight = 520f;
        [SerializeField, Min(0f), Tooltip("Delay between bays in the entrance.")] private float entranceStagger = 0.04f;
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
        [SerializeField, Tooltip("Added to the tag of a bot the playlist needs. Edit the text in the UI string table.")] private LocalizedString requiredDetailText = new();
        [SerializeField, Tooltip("Edit the text in the UI string table.")] private LocalizedString openTagText = new();
        [SerializeField, Tooltip("Edit the text in the UI string table.")] private LocalizedString openTitleText = new();
        [SerializeField, Tooltip("Deck light of a bot's bay outside team modes.")] private Color botAccent = Superficial35Palette.Cyan;
        [SerializeField, Tooltip("Deck light of an open bay.")] private Color openAccent = Superficial35Palette.Gray;
        [SerializeField] private Color requiredColor = Superficial35Palette.Gold;
        [SerializeField] private Color blockedColor = Superficial35Palette.Red;

        [Header("Toggles")]
        [SerializeField, Tooltip("Above the hangar: Shuffle Teams and its button; team modes only.")]
        private EventSystemGlyphText shuffleToggle;

        [Header("Summary")]
        [SerializeField] private TMP_Text summary;
        [SerializeField, Tooltip("Edit the text in the UI string table.")] private LocalizedString summaryTextText = new();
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
        [SerializeField, Tooltip("Editor only: the ship preview pilots (and so their bots) fly.")]
        private ShipDefinition.ShipDefinition previewShip;
        [SerializeField, Tooltip("Ships bots pick from at random; each bot keeps its pick until it is removed.")]
        private ShipRoster botShips;

        [Header("Teams")]
        [SerializeField, Tooltip("Finds each mode's implementation; a mode with the Teams Required rule asks the host to assign teams.")]
        private GameModeImplementationRegistry implementationRegistry;

        [Header("Flow")]
        [SerializeField, Tooltip("Loading; where Start goes.")] private SceneTransitionTrigger start;
        [SerializeField, Tooltip("Player join; where Cancel goes.")] private SceneTransitionTrigger back;

        [Header("Input")]
        [SerializeField, Tooltip("UI/NextTab (RB): shuffles the teams, in team modes.")] private InputActionReference shuffleAction;
        [SerializeField, Tooltip("UI/EditRules (Y): moves the focused pilot or bot to the other team, in team modes.")]
        private InputActionReference switchTeamAction;
        [SerializeField, Tooltip("UI/ResetRules (X): removes the focused bot.")] private InputActionReference removeBotAction;

        [Header("Hints")]
        [SerializeField, Tooltip("Submit hint; reworded for the focused bay.")] private EventSystemGlyphText selectHint;
        [SerializeField, Tooltip("Other buttons for the focused bay: remove, switch team, or the renaming letters.")] private EventSystemGlyphText changeHint;
        [SerializeField, Tooltip("Cancel hint.")] private EventSystemGlyphText backHint;
        [SerializeField, Tooltip("Edit the text in the UI string table.")] private LocalizedString startHintTextText = new();
        [SerializeField, Tooltip("Edit the text in the UI string table.")] private LocalizedString backHintTextText = new();

        // Each bay's occupant, parallel to m_Slots: a player, a bot index, or neither (open).
        private readonly List<BotSetupSlot> m_Slots = new();
        private readonly List<IPlayer> m_SlotPlayers = new();
        private readonly List<int> m_SlotBots = new();
        // Every active bay per side in layout order, and how many columns that side's grid has.
        private readonly List<BotSetupSlot>[] m_Layout = { new(), new() };
        private readonly int[] m_LayoutColumns = new int[2];
        private readonly List<string> m_PilotNames = new();
        private readonly List<int> m_Shuffle = new();
        private readonly System.Random m_Random = new();
        private readonly RosterShipSprites m_ShipSprites = new();
        private IPlayerDatabase m_PlayerDatabase;
        private BotSettings m_Bots;
        private PlayerRange m_BotRange;
        private bool m_UsesTeams;
        private bool m_PlayedEntrance;

        private GameModeSelectButton m_StartRow;
        private GameModeSelectButton.StateColors m_StartIdle;
        private GameModeSelectButton.StateColors m_StartHighlighted;
        private Selectable m_Focused;
        private BotSetupSlot m_LastBay;
        private Color m_SlotCountColor;
        private int m_PreviewPilots;
        private bool m_CanStart;

        private const string StartMatchKey = "BotSetup.StartMatch";
        private const string TeamSummaryKey = "BotSetup.TeamSummary";
        private const string TeamsNoteKey = "BotSetup.TeamsNote";
        private const string AddBotHintKey = "BotSetup.AddBotHint";
        private const string RemoveBotHintKey = "BotSetup.RemoveBotHint";
        private const string CycleDifficultyHintKey = "BotSetup.CycleDifficultyHint";
        private const string SwitchTeamHintKey = "BotSetup.SwitchTeamButtonHint";
        private const string SwitchTeamSubmitHintKey = "BotSetup.SwitchTeamSubmitHint";
        private const string RenameTeamHintKey = "BotSetup.RenameTeamHint";
        private const string RenameKeepHintKey = "BotSetup.RenameKeepHint";
        private const string RenameLetterHintKey = "BotSetup.RenameLetterHint";
        private const string RenameDiscardHintKey = "BotSetup.RenameDiscardHint";
        private const string ShuffleToggleKey = "BotSetup.ShuffleToggle";
        private const string HintGap = "    ";

        private static bool Busy => SceneTransitioner.IsTransitioning;
        private int HumanCount => (m_PlayerDatabase != null ? m_PlayerDatabase.PlayerCount : 0) + m_PreviewPilots;
        private bool Renaming => m_Focused is RosterTeamHeader { IsEditing: true };
        private int MinBots => m_BotRange.IsEmpty ? 0 : m_BotRange.Min;
        private int MaxBots => m_BotRange.IsEmpty ? 0 : m_BotRange.Max;

        private void Start()
        {
            m_PlayerDatabase = IPlayerDatabase.Get();
#if UNITY_EDITOR
            if (m_PlayerDatabase == null || m_PlayerDatabase.PlayerCount == 0)
                m_PreviewPilots = previewPilots;
#endif
            CollectPilotNames();
            m_Bots = GameStartupInfo.Bots;
            m_BotRange = PlaylistRules.BotRange(GameStartupInfo.AllowedPlayerCounts, HumanCount);
            // Default to the bots the match needs: none unless short of players. Names left from an earlier visit are
            // kept unless a player has since taken one.
            m_Bots.SetCount(MinBots, m_PilotNames, NextBotName);
            m_Bots.RenameConflicts(m_PilotNames, NextBotName);
            m_UsesTeams = GameStartupInfo.UsesTeams(implementationRegistry);
            ApplyTeams();

            if (slotTemplate != null)
                slotTemplate.gameObject.SetActive(false);
            if (slotCount != null)
                m_SlotCountColor = slotCount.color;
            if (players != null)
                players.text = playersFormatText.Resolve(GameStartupInfo.AllowedPlayerCounts.ToDisplayString());
            if (summary != null)
                summary.text = m_UsesTeams ? TextTables.Ui(TeamSummaryKey) : summaryTextText.Resolve();
            if (columns.Length > 1 && columns[1] != null && columns[1].parent != null)
                columns[1].parent.gameObject.SetActive(m_UsesTeams);
            SetUpTeamHeaders();
            SetUpTeamsNote();
            SetUpToggles();
            CreateStart();
            m_ShipSprites.Loaded += RefreshShips;

            Refresh();
            // Start first, so players who are happy with the roster can press straight through the menus.
            Select(m_StartRow != null ? m_StartRow : FirstBay());
        }

        private void OnEnable()
        {
            Bind(shuffleAction, OnShuffleAction);
            Bind(switchTeamAction, OnSwitchTeamAction);
            Bind(removeBotAction, OnRemoveBotAction);
        }

        private void OnDisable()
        {
            Unbind(shuffleAction, OnShuffleAction);
            Unbind(switchTeamAction, OnSwitchTeamAction);
            Unbind(removeBotAction, OnRemoveBotAction);
        }

        private void OnDestroy() => m_ShipSprites.Dispose();

        private static void Bind(InputActionReference reference, System.Action<InputAction.CallbackContext> handler)
        {
            if (reference == null || reference.action == null)
                return;
            reference.action.performed += handler;
            reference.action.Enable();
        }

        private static void Unbind(InputActionReference reference, System.Action<InputAction.CallbackContext> handler)
        {
            if (reference != null && reference.action != null)
                reference.action.performed -= handler;
        }

        // The shoulder and face buttons act on the hangar; none of them while a team is being renamed, whose letters
        // take every button.
        private bool CanAct => !Busy && !Renaming;

        private void OnShuffleAction(InputAction.CallbackContext _)
        {
            if (CanAct)
                ShuffleTeams();
        }

        private void OnSwitchTeamAction(InputAction.CallbackContext _)
        {
            if (CanAct && m_Focused is BotSetupSlot slot)
                SwitchTeam(slot);
        }

        private void OnRemoveBotAction(InputAction.CallbackContext _)
        {
            if (CanAct && m_Focused is BotSetupSlot slot)
                RemoveBot(slot);
        }

        private void Update()
        {
            // Keeps gamepad/keyboard working after a click on empty space clears the selection.
            var es = EventSystem.current;
            if (!Busy && es != null && es.isActiveAndEnabled && es.currentSelectedGameObject == null)
                Select(m_Focused != null && m_Focused.gameObject.activeInHierarchy && m_Focused.IsInteractable()
                    ? m_Focused
                    : m_StartRow != null ? m_StartRow : FirstBay());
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

        // Start Match: the menu's themed plate, filling its spot under the hangar.
        private void CreateStart()
        {
            if (rowPrefab == null || startParent == null)
                return;
            m_StartRow = Instantiate(rowPrefab, startParent);
            m_StartRow.name = "StartMatch";
            m_StartRow.Locked = false;
            var rect = (RectTransform)m_StartRow.transform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            var icon = m_StartRow.transform.Find("Icon");
            if (icon != null)
                icon.gameObject.SetActive(false);
            m_StartRow.SetContent(TextTables.Ui(StartMatchKey), null);
            var label = m_StartRow.GetComponentInChildren<TMP_Text>(true);
            if (label != null)
                label.alignment = TextAlignmentOptions.CenterGeoAligned;
            m_StartIdle = m_StartRow.Idle;
            m_StartHighlighted = m_StartRow.Highlighted;
            m_StartRow.Focused += OnFocused;
            m_StartRow.Submitted += _ => StartMatch();
            m_StartRow.Cancelled += _ => GoBack();
        }

        private void SetUpToggles()
        {
            AddClick(shuffleToggle, ShuffleTeams);
            if (shuffleToggle != null) {
                shuffleToggle.gameObject.SetActive(m_UsesTeams);
                shuffleToggle.Template = TextTables.Ui(ShuffleToggleKey);
            }
        }

        // The mouse clicks a toggle's prompt to do what its button does.
        private void AddClick(EventSystemGlyphText toggle, UnityEngine.Events.UnityAction action)
        {
            if (toggle == null)
                return;
            if (!toggle.TryGetComponent(out PromptClick click))
                click = toggle.gameObject.AddComponent<PromptClick>();
            click.Configure(PromptClick.Target.Event);
            click.OnClick.AddListener(() => {
                if (CanAct)
                    action();
            });
        }

        // In team modes everyone gets a team up front, so adding or removing a bot never reshuffles the others. Players
        // wear their team's colour (join screen, HUD) while a team mode is chosen, and their own colour otherwise.
        private void ApplyTeams()
        {
            if (m_PlayerDatabase != null) {
                foreach (var player in m_PlayerDatabase.Players) {
                    if (m_UsesTeams && player.Team == TeamId.None)
                        player.Team = player.TeamOrDefault;
                    player.ShowsTeamColour = m_UsesTeams;
                }
            }
            if (!m_UsesTeams)
                return;
            for (int i = 0; i < m_Bots.Count; i++)
                m_Bots.SetTeam(i, m_Bots.BotTeamOf(i, HumanCount));
        }

        private void SetUpTeamHeaders()
        {
            foreach (var header in teamHeaders) {
                if (header == null)
                    continue;
                header.gameObject.SetActive(m_UsesTeams);
                if (!m_UsesTeams)
                    continue;
                header.Focused += OnFocused;
                header.Cancelled += _ => GoBack();
                header.EditingChanged += (h, _) => OnFocused(h);
                header.Renamed += OnTeamRenamed;
            }
        }

        // A playlist can mix free-for-all and team modes, so say which modes the teams are for.
        private void SetUpTeamsNote()
        {
            if (teamsNote == null)
                return;
            teamsNote.gameObject.SetActive(m_UsesTeams);
            if (!m_UsesTeams)
                return;
            var names = new List<string>();
            void Add(IGameModeDescription mode)
            {
                if (mode != null && implementationRegistry.UsesTeams(mode) && !names.Contains(mode.Name))
                    names.Add(mode.Name);
            }
            var playlist = GameStartupInfo.CurrentPlaylist;
            if (playlist != null) {
                for (int i = 0; i < playlist.Count; i++)
                    Add(playlist[i].Mode);
            }
            Add(GameStartupInfo.GameMode);
            teamsNote.text = TextTables.Ui(TeamsNoteKey, string.Join(", ", names));
        }

        private static TeamId SideTeam(int side) => side == 0 ? TeamId.A : TeamId.B;

        private void OnTeamRenamed(RosterTeamHeader header, string name)
        {
            int side = System.Array.IndexOf(teamHeaders, header);
            if (side < 0)
                return;
            GameStartupInfo.SetTeamName(SideTeam(side), name);
            Refresh();
        }

        // Fills an open bay with a new bot, on that bay's side in team modes; focus stays on it.
        private void AddBot(BotSetupSlot bay)
        {
            if (m_Bots.Count >= MaxBots)
                return;
            int side = m_Layout[1].Contains(bay) ? 1 : 0;
            m_Bots.SetCount(m_Bots.Count + 1, m_PilotNames, NextBotName);
            int bot = m_Bots.Count - 1;
            if (m_UsesTeams)
                m_Bots.SetTeam(bot, SideTeam(side));
            Refresh();
            var added = SlotOf(null, bot);
            if (added == null)
                return;
            added.PlaySettle();
            Select(added);
        }

        // Removes the bay's bot unless the playlist needs it; focus stays where the bot was.
        private void RemoveBot(BotSetupSlot bay)
        {
            int index = m_Slots.IndexOf(bay);
            int bot = index >= 0 ? m_SlotBots[index] : -1;
            if (bot < 0 || m_Bots.Count <= MinBots)
                return;
            m_Bots.RemoveAt(bot);
            Refresh();
            if (bay.gameObject.activeInHierarchy && bay.IsInteractable())
                Select(bay);
            else
                Select(FirstBay() ?? m_StartRow);
            if (m_Focused != null)
                OnFocused(m_Focused);
        }

        // Clamped with the mouse's arrows; wraps with Submit, which has only one direction.
        private void StepDifficulty(int index, int direction, bool wrap)
        {
            if (index < 0 || index >= m_Bots.Count)
                return;
            int levels = (int)BotDifficulty.Hard - (int)BotDifficulty.Easy + 1;
            int current = (int)m_Bots.Bots[index].Difficulty - (int)BotDifficulty.Easy;
            int next = wrap ? ((current + direction) % levels + levels) % levels : Mathf.Clamp(current + direction, 0, levels - 1);
            if (next == current)
                return;
            m_Bots.SetDifficulty(index, (BotDifficulty)(next + (int)BotDifficulty.Easy));
            Refresh();
            SlotOf(null, index)?.PlaySettle();
        }

        // Moves the bay's pilot or bot to the other team; focus follows them to their new bay.
        private void SwitchTeam(BotSetupSlot bay)
        {
            int index = m_Slots.IndexOf(bay);
            if (!m_UsesTeams || index < 0)
                return;
            var player = m_SlotPlayers[index];
            int bot = m_SlotBots[index];
            if (player != null)
                player.Team = TeamIds.Other(player.TeamOrDefault);
            else if (bot >= 0)
                m_Bots.SetTeam(bot, TeamIds.Other(m_Bots.BotTeamOf(bot, HumanCount)));
            else
                return;
            Refresh();
            var moved = SlotOf(player, bot);
            if (moved == null)
                return;
            moved.PlaySettle();
            Select(moved);
        }

        /// <summary>A balanced random split: everyone shuffled, then dealt to the teams in turn.</summary>
        public void ShuffleTeams()
        {
            if (Busy || !m_UsesTeams)
                return;
            int humans = m_PlayerDatabase != null ? m_PlayerDatabase.PlayerCount : 0;
            int total = humans + m_Bots.Count;
            m_Shuffle.Clear();
            for (int i = 0; i < total; i++)
                m_Shuffle.Add(i);
            for (int i = total - 1; i > 0; i--) {
                int j = m_Random.Next(i + 1);
                (m_Shuffle[i], m_Shuffle[j]) = (m_Shuffle[j], m_Shuffle[i]);
            }
            // Which team gets the odd one out is random too.
            int offset = m_Random.Next(2);
            for (int position = 0; position < total; position++) {
                var team = TeamIds.Alternate(position + offset);
                int who = m_Shuffle[position];
                if (who < humans)
                    m_PlayerDatabase.Players[who].Team = team;
                else
                    m_Bots.SetTeam(who - humans, team);
            }
            Refresh();
            foreach (var bays in m_Layout) {
                foreach (var bay in bays)
                    bay.PlaySettle();
            }
            if (m_Focused is BotSetupSlot)
                Select(FirstBay() ?? m_StartRow);
        }

        private BotSetupSlot SlotOf(IPlayer player, int bot)
        {
            for (int i = 0; i < m_Slots.Count; i++) {
                if (!m_Slots[i].gameObject.activeSelf)
                    continue;
                if (player != null ? m_SlotPlayers[i] == player : bot >= 0 && m_SlotBots[i] == bot)
                    return m_Slots[i];
            }
            return null;
        }

        private Selectable FirstBay()
        {
            foreach (var bays in m_Layout) {
                foreach (var bay in bays) {
                    if (bay.IsInteractable())
                        return bay;
                }
            }
            return null;
        }

        private void Refresh()
        {
            RefreshTeamHeaders();
            RebuildHangar();
            RefreshStartCriteria();
            RebuildNavigation();
            if (m_Focused != null)
                OnFocused(m_Focused);
        }

        private void RefreshTeamHeaders()
        {
            if (!m_UsesTeams)
                return;
            for (int i = 0; i < teamHeaders.Length && i < TeamIds.Count; i++) {
                if (teamHeaders[i] == null)
                    continue;
                var team = SideTeam(i);
                teamHeaders[i].Set(string.Empty, GameStartupInfo.TeamName(team), global::Game.Player.Team.ColourOf(team));
            }
        }

        // The match can start with at least one pilot and a total the playlist allows. The bot count is held in range,
        // so this only fails when the joined pilots alone don't fit.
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
            if (m_StartRow != null) {
                m_StartRow.Idle = m_CanStart ? m_StartIdle : blockedIdle;
                m_StartRow.Highlighted = m_CanStart ? m_StartHighlighted : blockedHighlighted;
            }
            if (blockedMessage != null) {
                blockedMessage.gameObject.SetActive(!m_CanStart);
                blockedMessage.text = reason ?? string.Empty;
                blockedMessage.color = blockedColor;
            }
        }

        private string DifficultyName(BotDifficulty difficulty)
        {
            int index = (int)difficulty;
            return index >= 0 && index < difficultyNamesText.Length ? difficultyNamesText[index].Resolve() : string.Empty;
        }

        // "< Normal >" with an arrow dimmed once it can't step any further.
        private string Stepper(string value, bool canDecrease, bool canIncrease)
            => $"{Arrow("<", canDecrease)} {value} {Arrow(">", canIncrease)}";

        private string Arrow(string arrow, bool enabled)
            => enabled ? $"<noparse>{arrow}</noparse>" : $"<alpha={dimArrowAlpha}><noparse>{arrow}</noparse><alpha=#FF>";

        // The arrows move between bays as they sit on screen, crossing from one team's side to the other's; Up from a
        // team's top row reaches its name, and Down from the bottom row reaches Start Match.
        private void RebuildNavigation()
        {
            for (int c = 0; c < m_Layout.Length; c++) {
                var bays = m_Layout[c];
                int cols = m_LayoutColumns[c];
                for (int i = 0; i < bays.Count; i++) {
                    if (!bays[i].IsInteractable())
                        continue;
                    int row = i / cols, col = i % cols;
                    var header = m_UsesTeams && c < teamHeaders.Length ? teamHeaders[c] : null;
                    bays[i].navigation = new Navigation {
                        mode = Navigation.Mode.Explicit,
                        selectOnLeft = InRow(c, row, col - 1, -1) ?? (c == 1 ? EdgeOfRow(0, row, true) : null),
                        selectOnRight = InRow(c, row, col + 1, 1) ?? (c == 0 && m_UsesTeams ? EdgeOfRow(1, row, false) : null),
                        selectOnUp = InColumn(c, row - 1, col, -1) ?? header,
                        selectOnDown = InColumn(c, row + 1, col, 1) ?? m_StartRow
                    };
                }
            }
            for (int i = 0; i < teamHeaders.Length; i++) {
                if (teamHeaders[i] == null)
                    continue;
                var other = teamHeaders.Length > 1 ? teamHeaders[1 - Mathf.Min(i, 1)] : null;
                teamHeaders[i].navigation = new Navigation {
                    mode = Navigation.Mode.Explicit,
                    selectOnLeft = i == 1 ? other : null,
                    selectOnRight = i == 0 ? other : null,
                    selectOnDown = InColumn(i, 0, 0, 1) ?? m_StartRow
                };
            }
            if (m_StartRow != null) {
                m_StartRow.navigation = new Navigation {
                    mode = Navigation.Mode.Explicit,
                    selectOnUp = m_LastBay != null && m_LastBay.gameObject.activeInHierarchy && m_LastBay.IsInteractable()
                        ? m_LastBay
                        : FirstBay()
                };
            }

            if (m_Focused != null && (!m_Focused.gameObject.activeInHierarchy || !m_Focused.IsInteractable()))
                Select(FirstBay() ?? m_StartRow);
        }

        // The nearest focusable bay along a row of side c, starting at col and stepping by step.
        private Selectable InRow(int c, int row, int col, int step)
        {
            var bays = m_Layout[c];
            int cols = m_LayoutColumns[c];
            for (; col >= 0 && col < cols; col += step) {
                int i = row * cols + col;
                if (i < bays.Count && bays[i].IsInteractable())
                    return bays[i];
            }
            return null;
        }

        // The focusable bay of side c nearest the given row's facing edge; its last row if it has fewer rows.
        private Selectable EdgeOfRow(int c, int row, bool fromRight)
        {
            var bays = m_Layout[c];
            int cols = m_LayoutColumns[c];
            if (bays.Count == 0 || cols == 0)
                return null;
            int rows = (bays.Count + cols - 1) / cols;
            for (int r = Mathf.Min(row, rows - 1); r >= 0; r--) {
                var found = fromRight ? InRow(c, r, cols - 1, -1) : InRow(c, r, 0, 1);
                if (found != null)
                    return found;
            }
            return null;
        }

        // The nearest focusable bay up or down from (row, col): the same column if it can, else the closest in that row.
        private Selectable InColumn(int c, int row, int col, int step)
        {
            var bays = m_Layout[c];
            int cols = m_LayoutColumns[c];
            if (cols == 0)
                return null;
            int rows = (bays.Count + cols - 1) / cols;
            for (; row >= 0 && row < rows; row += step) {
                Selectable best = null;
                int bestDistance = int.MaxValue;
                for (int x = 0; x < cols; x++) {
                    int i = row * cols + x;
                    if (i >= bays.Count || !bays[i].IsInteractable() || Mathf.Abs(x - col) >= bestDistance)
                        continue;
                    best = bays[i];
                    bestDistance = Mathf.Abs(x - col);
                }
                if (best != null)
                    return best;
            }
            return null;
        }

        // One bay per player the playlist allows: joined pilots, then bots, then open bays. Free-for-all lines them all
        // up in one hangar; team modes give each team its own side, with open bays evening the sides out.
        private void RebuildHangar()
        {
            if (slotTemplate == null || columns.Length < 2 || columns[0] == null || columns[1] == null)
                return;

            var allowed = GameStartupInfo.AllowedPlayerCounts;
            int slots = allowed.IsEmpty ? HumanCount : Mathf.Max(allowed.Max, HumanCount);
            bool canAdd = m_Bots.Count < MaxBots;
            int index = 0;
            m_Layout[0].Clear();
            m_Layout[1].Clear();

            if (m_PlayerDatabase != null) {
                foreach (var player in m_PlayerDatabase.Players) {
                    var bay = Slot(index++, m_UsesTeams, player, -1);
                    var colour = m_UsesTeams ? global::Game.Player.Team.ColourOf(player.TeamOrDefault) : player.PlayerColor;
                    bay.Set(pilotTagFormatText.Resolve(player.PlayerID), PilotName(player), ShipName(player.SelectedShip),
                        colour, m_ShipSprites.Get(player.SelectedShip), false);
                    Place(bay, player.TeamOrDefault);
                }
            }
            for (int i = 0; i < m_PreviewPilots; i++) {
                var bay = Slot(index++, false, null, -1);
                var team = TeamIds.Alternate(i);
                var colour = m_UsesTeams ? global::Game.Player.Team.ColourOf(team) : PlayerColors.ForId(i + 1);
                bay.Set(pilotTagFormatText.Resolve(i + 1), unnamedPilotFormatText.Resolve(i + 1), ShipName(previewShip),
                    colour, m_ShipSprites.Get(previewShip), false);
                Place(bay, team);
            }

            for (int i = 0; i < m_Bots.Count; i++) {
                var bot = m_Bots.Bots[i];
                int difficulty = (int)bot.Difficulty;
                string detail = botDetailFormatText.Resolve(Stepper(DifficultyName(bot.Difficulty),
                    difficulty > (int)BotDifficulty.Easy, difficulty < (int)BotDifficulty.Hard));
                string tag = botTagFormatText.Resolve(i + 1);
                if (i < MinBots)
                    tag += $"<color=#{ColorUtility.ToHtmlStringRGB(requiredColor)}>{requiredDetailText.Resolve()}</color>";
                var team = m_UsesTeams ? m_Bots.BotTeamOf(i, HumanCount) : TeamId.None;
                var accent = m_UsesTeams ? global::Game.Player.Team.ColourOf(team) : botAccent;
                var bay = Slot(index++, true, null, i);
                bay.Set(tag, bot.Name, detail, accent, m_ShipSprites.Get(BotShip(i)), false);
                Place(bay, team);
            }

            int filled = index;
            while (index < slots) {
                var bay = Slot(index++, canAdd, null, -1);
                bay.Set(openTagText.Resolve(), openTitleText.Resolve(), string.Empty, openAccent, null, true);
                // Open bays aren't on a team yet; they even the sides out, and a bot added there joins that side.
                Place(bay, m_Layout[0].Count <= m_Layout[1].Count ? TeamId.A : TeamId.B);
            }
            for (int i = index; i < m_Slots.Count; i++)
                m_Slots[i].gameObject.SetActive(false);

            SizeBays();
            if (slotCount != null)
                slotCount.text = slotCountFormatText.Resolve(filled, slots);

            if (!m_PlayedEntrance) {
                m_PlayedEntrance = true;
                float delay = 0f;
                foreach (var bays in m_Layout) {
                    foreach (var bay in bays) {
                        bay.PlayEntrance(delay);
                        delay += entranceStagger;
                    }
                }
            }
        }

        // Puts a bay in the hangar, in roster order: on its team's side in team modes, otherwise all on one side.
        private void Place(BotSetupSlot bay, TeamId team)
        {
            int c = m_UsesTeams && team == TeamId.B ? 1 : 0;
            var parent = columns[c];
            if (bay.transform.parent != parent)
                bay.transform.SetParent(parent, false);
            bay.transform.SetAsLastSibling();
            m_Layout[c].Add(bay);
        }

        // Sizes each side's grid so its bays fit: up to a row's worth side by side, wrapping onto more rows when needed.
        // In team modes both sides share one shape so the teams line up.
        private void SizeBays()
        {
            int perRow = m_UsesTeams ? baysPerTeamRow : baysPerRow;
            int largest = Mathf.Max(m_Layout[0].Count, m_Layout[1].Count, 1);
            // Shrink the cells first: the grids' preferred height feeds back into the layout, and a stale one would
            // squash the team names above them.
            foreach (var column in columns) {
                if (column != null && column.TryGetComponent(out GridLayoutGroup grid))
                    grid.cellSize = new Vector2(grid.cellSize.x, 1f);
            }
            if (hangar != null)
                LayoutRebuilder.ForceRebuildLayoutImmediate(hangar);

            for (int c = 0; c < columns.Length && c < m_Layout.Length; c++) {
                if (!columns[c].TryGetComponent(out GridLayoutGroup grid))
                    continue;
                int count = m_UsesTeams ? largest : Mathf.Max(1, m_Layout[c].Count);
                int cols = Mathf.Min(count, perRow);
                int rows = (count + cols - 1) / cols;
                m_LayoutColumns[c] = cols;
                var rect = columns[c].rect;
                float width = (rect.width - grid.padding.horizontal - grid.spacing.x * (cols - 1)) / cols;
                float height = (rect.height - grid.padding.vertical - grid.spacing.y * (rows - 1)) / rows;
                grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
                grid.constraintCount = cols;
                grid.cellSize = new Vector2(Mathf.Min(width, maxBayWidth), Mathf.Min(height, maxBayHeight));
            }
            if (hangar != null)
                LayoutRebuilder.ForceRebuildLayoutImmediate(hangar);
        }

        // Pilot bays can only be focused in team modes, where the host assigns their team; bots always can be, and open
        // bays while another bot fits.
        private BotSetupSlot Slot(int index, bool selectable, IPlayer player, int bot)
        {
            while (m_Slots.Count <= index) {
                var created = Instantiate(slotTemplate, columns[0]);
                created.name = $"Bay {m_Slots.Count + 1}";
                created.Focused += OnFocused;
                created.Stepped += OnBayStepped;
                created.Submitted += OnBaySubmitted;
                created.Cancelled += _ => GoBack();
                m_Slots.Add(created);
                m_SlotPlayers.Add(null);
                m_SlotBots.Add(-1);
            }
            var target = m_Slots[index];
            m_SlotPlayers[index] = player;
            m_SlotBots[index] = bot;
            target.gameObject.SetActive(true);
            target.interactable = selectable;
            if (!selectable)
                target.navigation = new Navigation { mode = Navigation.Mode.None };
            return target;
        }

        // A bot flies a random roster ship, picked once and kept; without a roster it borrows its paired pilot's ship.
        private IShipDefinition BotShip(int bot)
        {
            var assigned = m_Bots.Bots[bot].Ship;
            if (assigned != null)
                return assigned;
            if (botShips != null && botShips.Count > 0) {
                var pick = botShips.Ships[m_Random.Next(botShips.Count)];
                m_Bots.SetShip(bot, pick);
                return pick;
            }
            int humans = m_PlayerDatabase != null ? m_PlayerDatabase.PlayerCount : 0;
            return humans > 0 ? m_PlayerDatabase.Players[bot % humans].SelectedShip : previewShip;
        }

        // Sprites finish loading after the bays are built; fill them in.
        private void RefreshShips()
        {
            for (int i = 0; i < m_Slots.Count; i++) {
                if (!m_Slots[i].gameObject.activeSelf)
                    continue;
                var player = m_SlotPlayers[i];
                int bot = m_SlotBots[i];
                IShipDefinition ship = player != null ? player.SelectedShip
                    : bot >= 0 ? BotShip(bot)
                    : i < HumanCount ? previewShip
                    : null;
                if (ship != null)
                    m_Slots[i].SetShip(m_ShipSprites.Get(ship));
            }
        }

        // The mouse steps a bot's difficulty by clicking either side of its arrows.
        private void OnBayStepped(BotSetupSlot bay, int direction)
        {
            if (!CanAct)
                return;
            int index = m_Slots.IndexOf(bay);
            StepDifficulty(index >= 0 ? m_SlotBots[index] : -1, direction, false);
        }

        // Submit adds a bot to an open bay, steps a bot's difficulty round, or (team modes) moves a pilot across.
        private void OnBaySubmitted(BotSetupSlot bay)
        {
            if (Busy)
                return;
            int index = m_Slots.IndexOf(bay);
            if (index < 0)
                return;
            int bot = m_SlotBots[index];
            if (bot >= 0)
                StepDifficulty(bot, 1, true);
            else if (m_SlotPlayers[index] != null)
                SwitchTeam(bay);
            else
                AddBot(bay);
        }

        // The hint bar names what Submit, the face buttons and Cancel do on the focused bay or plate.
        private void OnFocused(Selectable focused)
        {
            m_Focused = focused;
            if (focused is BotSetupSlot focusedBay) {
                m_LastBay = focusedBay;
                if (m_StartRow != null) {
                    var nav = m_StartRow.navigation;
                    nav.selectOnUp = focusedBay;
                    m_StartRow.navigation = nav;
                }
            }

            if (focused is RosterTeamHeader header) {
                bool renaming = header.IsEditing;
                SetHint(selectHint, TextTables.Ui(renaming ? RenameKeepHintKey : RenameTeamHintKey));
                SetHint(changeHint, renaming ? TextTables.Ui(RenameLetterHintKey) : null);
                SetHint(backHint, renaming ? TextTables.Ui(RenameDiscardHintKey) : backHintTextText.Resolve());
                return;
            }

            SetHint(backHint, backHintTextText.Resolve());
            if (focused == m_StartRow) {
                SetHint(selectHint, m_CanStart ? startHintTextText.Resolve() : null);
                SetHint(changeHint, null);
                return;
            }

            int index = focused is BotSetupSlot bay ? m_Slots.IndexOf(bay) : -1;
            int bot = index >= 0 ? m_SlotBots[index] : -1;
            bool isPilot = index >= 0 && m_SlotPlayers[index] != null;
            if (bot >= 0) {
                SetHint(selectHint, TextTables.Ui(CycleDifficultyHintKey));
                string remove = m_Bots.Count > MinBots ? TextTables.Ui(RemoveBotHintKey) : null;
                string swap = m_UsesTeams ? TextTables.Ui(SwitchTeamHintKey) : null;
                SetHint(changeHint, remove != null && swap != null ? remove + HintGap + swap : remove ?? swap);
            } else if (isPilot) {
                SetHint(selectHint, TextTables.Ui(SwitchTeamSubmitHintKey));
                SetHint(changeHint, null);
            } else {
                SetHint(selectHint, index >= 0 ? TextTables.Ui(AddBotHintKey) : null);
                SetHint(changeHint, null);
            }
        }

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

        private string ShipName(IShipDefinition definition)
            => definition is ShipDefinition.ShipDefinition ship ? ship.DisplayName : noShipTextText.Resolve();

        private void Select(Selectable target)
        {
            var es = EventSystem.current;
            if (es != null && target != null && target.gameObject.activeInHierarchy)
                es.SetSelectedGameObject(target.gameObject);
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
