using System;
using System.Collections.Generic;
using CQC.Steam.Accounts;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;
using Unity.Steamworks.Interop;

namespace CQC.Steam.RemotePlayTogether.Samples.GameLobby
{
    /// <summary>
    /// A self-contained Remote Play Together lobby UI. Add this component to an empty GameObject,
    /// then run with Steam configured for the game. It represents one host and at most seven guests.
    /// </summary>
    public sealed class SteamRemotePlayLobbySample : MonoBehaviour
    {
        const int MaximumPlayers = 8;
        const int MaximumGuests = MaximumPlayers - 1;

        readonly TMP_Text[] slotLabels = new TMP_Text[MaximumPlayers];
        readonly RawImage[] slotAvatars = new RawImage[MaximumPlayers];
        readonly Dictionary<ulong, Texture2D> avatars = new Dictionary<ulong, Texture2D>();

        SteamRemotePlayTogether remotePlay;
        TMP_Text statusLabel;
        Button startButton;
        float nextRefreshTime;
        bool initialized;

        /// <summary>Raised by the Start Game button. Hook this up to your game's scene/loading flow.</summary>
        public event Action StartRequested;

        void Awake()
        {
            CreateUi();
        }

        void OnEnable()
        {
            InitializeSteam();
        }

        void OnDisable()
        {
            if (remotePlay != null)
            {
                remotePlay.SessionConnected -= OnSessionChanged;
                remotePlay.SessionDisconnected -= OnSessionChanged;
                remotePlay.Dispose();
                remotePlay = null;
            }

            if (initialized)
            {
                CQC.Steam.Accounts.SteamClient.Shutdown();
                initialized = false;
            }
        }

        void OnDestroy()
        {
            foreach (Texture2D avatar in avatars.Values)
                Destroy(avatar);

            avatars.Clear();
        }

        void Update()
        {
            if (remotePlay == null || Time.unscaledTime < nextRefreshTime)
                return;

            nextRefreshTime = Time.unscaledTime + 2f;
            remotePlay.Refresh();
            UpdateRoster();
        }

        void InitializeSteam()
        {
            if (initialized)
                return;

            ESteamAPIInitResult result = CQC.Steam.Accounts.SteamClient.Initialize(out string error);
            if (result != ESteamAPIInitResult.k_ESteamAPIInitResult_OK)
            {
                statusLabel.text = "Steam is unavailable: " + error;
                return;
            }

            try
            {
                remotePlay = new SteamRemotePlayTogether();
                remotePlay.SessionConnected += OnSessionChanged;
                remotePlay.SessionDisconnected += OnSessionChanged;
                initialized = true;
                statusLabel.text = "Invite friends or share a guest invitation.";
                UpdateRoster();
            }
            catch (InvalidOperationException exception)
            {
                CQC.Steam.Accounts.SteamClient.Shutdown();
                remotePlay = null;
                statusLabel.text = "Steam client interfaces are unavailable: " + exception.Message;
            }
        }

        void OnSessionChanged(RemotePlayTogetherSession _)
        {
            UpdateRoster();
        }

        void UpdateRoster()
        {
            if (!initialized)
                return;

            var players = new List<RemotePlayTogetherSession>(remotePlay.Sessions);
            int guests = Mathf.Min(players.Count, MaximumGuests);
            SetSlot(0, CurrentUser.Id, CurrentUser.Name + "  (Host)");

            for (int index = 0; index < MaximumGuests; index++)
            {
                if (index < guests)
                {
                    RemotePlayTogetherSession player = players[index];
                    var account = new SteamAccountId(player.SteamId);
                    string name = string.IsNullOrEmpty(player.ClientName) ? "Remote guest" : player.ClientName;
                    SetSlot(index + 1, account, name + (player.IsGuest ? "  (Guest)" : string.Empty));
                }
                else
                {
                    SetSlot(index + 1, default, "Open slot");
                }
            }

            bool isFull = guests >= MaximumGuests;
            startButton.interactable = true;
            statusLabel.text = isFull
                ? "Lobby is full — 8 of 8 players connected."
                : $"{guests + 1} of {MaximumPlayers} players connected.";
        }

        void SetSlot(int index, SteamAccountId account, string label)
        {
            slotLabels[index].text = label;
            slotAvatars[index].texture = null;

            if (!account.IsValid)
                return;

            if (!avatars.TryGetValue(account.Value, out Texture2D avatar)
                && CurrentUser.TryGetProfilePicture(account, SteamProfilePictureSize.Medium, out avatar))
            {
                avatars.Add(account.Value, avatar);
            }

            slotAvatars[index].texture = avatar;
        }

        void ShowInviteOverlay()
        {
            if (remotePlay == null)
                return;

            if (!SteamUtils.IsOverlayEnabled())
            {
                statusLabel.text = "Steam overlay is disabled. Enable it in Steam Settings > In Game.";
                return;
            }

            if (!remotePlay.ShowInviteOverlay())
                statusLabel.text = "Steam could not open the Remote Play Together invite overlay.";
        }

        void CreateGuestInvite()
        {
            if (remotePlay == null)
                return;

            if (!SteamUtils.IsOverlayEnabled())
            {
                statusLabel.text = "Steam overlay is disabled. Enable it in Steam Settings > In Game.";
                return;
            }

            statusLabel.text = remotePlay.CreateGuestInvite()
                ? "Guest invite created in the Steam overlay."
                : "Steam could not create a Remote Play Together guest invite.";
        }

        void StartGame()
        {
            if (remotePlay == null)
                return;

            StartRequested?.Invoke();
            statusLabel.text = "Start requested — connect this event to your game flow.";
        }

        void CreateUi()
        {
            EnsureEventSystem();

            var canvasObject = new GameObject("Steam Remote Play Lobby Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasObject.transform.SetParent(transform, false);
            var canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;

            GameObject panel = CreatePanel(canvasObject.transform, "Lobby Panel", new Color(0.04f, 0.07f, 0.12f, 0.96f));
            var panelRect = panel.GetComponent<RectTransform>();
            panelRect.anchorMin = new Vector2(0.5f, 0.5f);
            panelRect.anchorMax = new Vector2(0.5f, 0.5f);
            panelRect.pivot = new Vector2(0.5f, 0.5f);
            panelRect.sizeDelta = new Vector2(700f, 820f);

            var layout = panel.AddComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(32, 32, 28, 28);
            layout.spacing = 12;
            layout.childAlignment = TextAnchor.UpperCenter;
            layout.childControlWidth = true;
            layout.childControlHeight = false;
            layout.childForceExpandWidth = true;

            AddText(panel.transform, "Steam Remote Play Together", 34, FontStyles.Bold, 54f);
            statusLabel = AddText(panel.transform, "Connecting to Steam…", 18, FontStyles.Normal, 30f);

            GameObject buttonRow = new GameObject("Invite Buttons", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            buttonRow.transform.SetParent(panel.transform, false);
            buttonRow.AddComponent<LayoutElement>().preferredHeight = 46f;
            var buttons = buttonRow.GetComponent<HorizontalLayoutGroup>();
            buttons.spacing = 10f;
            buttons.childControlWidth = true;
            buttons.childForceExpandWidth = true;
            AddButton(buttonRow.transform, "Invite Friends", ShowInviteOverlay);
            AddButton(buttonRow.transform, "Guest Invite", CreateGuestInvite);

            AddText(panel.transform, "PLAYERS", 16, FontStyles.Bold, 26f);
            for (int index = 0; index < MaximumPlayers; index++)
                CreateSlot(panel.transform, index);

            startButton = AddButton(panel.transform, "Start Game", StartGame);
            startButton.GetComponent<LayoutElement>().preferredHeight = 52f;
        }

        void CreateSlot(Transform parent, int index)
        {
            GameObject row = CreatePanel(parent, "Player Slot " + (index + 1), new Color(0.10f, 0.15f, 0.23f, 1f));
            row.AddComponent<LayoutElement>().preferredHeight = 60f;
            var layout = row.AddComponent<HorizontalLayoutGroup>();
            layout.padding = new RectOffset(10, 14, 6, 6);
            layout.spacing = 12;
            layout.childAlignment = TextAnchor.MiddleLeft;
            layout.childControlWidth = false;
            layout.childControlHeight = true;

            var avatar = new GameObject("Avatar", typeof(RectTransform), typeof(RawImage), typeof(LayoutElement));
            avatar.transform.SetParent(row.transform, false);
            avatar.GetComponent<LayoutElement>().preferredWidth = 48f;
            avatar.GetComponent<RawImage>().color = new Color(1f, 1f, 1f, 0.9f);
            slotAvatars[index] = avatar.GetComponent<RawImage>();

            slotLabels[index] = AddText(row.transform, "Open slot", 20, FontStyles.Normal, 40f);
            slotLabels[index].gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;
        }

        static GameObject CreatePanel(Transform parent, string name, Color color)
        {
            var panel = new GameObject(name, typeof(RectTransform), typeof(Image));
            panel.transform.SetParent(parent, false);
            panel.GetComponent<Image>().color = color;
            return panel;
        }

        static TMP_Text AddText(Transform parent, string value, float size, FontStyles style, float height)
        {
            var textObject = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI), typeof(LayoutElement));
            textObject.transform.SetParent(parent, false);
            var text = textObject.GetComponent<TextMeshProUGUI>();
            text.text = value;
            text.fontSize = size;
            text.fontStyle = style;
            text.color = Color.white;
            text.alignment = TextAlignmentOptions.MidlineLeft;
            textObject.GetComponent<LayoutElement>().preferredHeight = height;
            return text;
        }

        static Button AddButton(Transform parent, string label, Action action)
        {
            var buttonObject = new GameObject(label, typeof(RectTransform), typeof(Image), typeof(Button), typeof(LayoutElement));
            buttonObject.transform.SetParent(parent, false);
            buttonObject.GetComponent<Image>().color = new Color(0.13f, 0.42f, 0.72f, 1f);
            var button = buttonObject.GetComponent<Button>();
            button.onClick.AddListener(() => action());
            TMP_Text text = AddText(buttonObject.transform, label, 18, FontStyles.Bold, 38f);
            text.alignment = TextAlignmentOptions.Center;
            return button;
        }

        static void EnsureEventSystem()
        {
            if (FindFirstObjectByType<EventSystem>() != null)
                return;

            new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
        }
    }
}
