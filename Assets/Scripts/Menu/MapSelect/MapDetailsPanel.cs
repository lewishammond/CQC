using System;
using System.Collections.Generic;
using CQC.Game.GameModes;
using DG.Tweening;
using TMPro;
using UnityEngine;
using CQC.Game.Localization;
using UnityEngine.Localization;

namespace CQC.Game.Menu.MapSelect
{
    /// <summary>Name, description and variant tabs for the map shown in the carousel.</summary>
    [AddComponentMenu("CQC/Menu/Map Details Panel")]
    public sealed class MapDetailsPanel : MonoBehaviour
    {
        [Header("Text")]
        [SerializeField] private TMP_Text title;
        [SerializeField] private TMP_Text description;
        [SerializeField, Range(0.3f, 1f), Tooltip("Smallest the title may shrink to, as a fraction of its font size, before truncating.")]
        private float minTitleScale = 0.6f;

        [Header("Chips")]
        [SerializeField, Tooltip("Size, recommended players, then the map's tags.")] private GameObject chipRow;
        [SerializeField, Tooltip("Inactive template cloned per chip; its child TMP_Text shows the chip's text.")]
        private GameObject chipTemplate;
        [SerializeField, Tooltip("{0} is the fewest players, {1} the most. Edit the text in the UI string table.")] private LocalizedString playersFormatText = new();
        [SerializeField, Tooltip("Used when the fewest and most players match. {0} is the count. Edit the text in the UI string table.")] private LocalizedString exactPlayersFormatText = new();

        [SerializeField, Tooltip("Chip text for each map size, in MapSize order (Small, Medium, Large). Edit the text in the UI string table.")]
        private LocalizedString[] sizeNamesText = Array.Empty<LocalizedString>();

        [Header("Variants")]
        [SerializeField, Tooltip("Hidden when the map has a single allowed variant.")]
        private GameObject variantRow;
        [SerializeField] private Transform tabParent;
        [SerializeField, Tooltip("Inactive template cloned per variant.")] private MapVariantTab tabTemplate;

        [Header("Random")]
        [SerializeField, Tooltip("Edit the text in the UI string table.")] private LocalizedString randomTitleText = new();
        [SerializeField, Tooltip("{0} is the number of maps it picks from. Edit the text in the UI string table.")] private LocalizedString randomDescriptionText = new();

        [Header("Transition")]
        [SerializeField, Tooltip("Parts that fade and slide in, in stagger order, when the shown map changes.")]
        private RectTransform[] transitionParts = new RectTransform[0];
        [SerializeField] private Vector2 transitionOffset = new Vector2(0f, -18f);
        [SerializeField, Min(0f)] private float transitionDuration = 0.28f;
        [SerializeField, Min(0f)] private float transitionStagger = 0.04f;
        [SerializeField] private Ease transitionEase = Ease.OutCubic;

        /// <summary>Raised with the variant index when a tab is clicked.</summary>
        public event Action<int> VariantClicked;

        private readonly List<MapVariantTab> m_Tabs = new();
        private int m_TabCount;
        private readonly List<GameObject> m_Chips = new();
        private readonly List<TMP_Text> m_ChipLabels = new();
        private int m_ChipCount;
        private CanvasGroup[] m_PartGroups;
        private Vector2[] m_PartPositions;
        private Sequence m_Transition;

        private void Awake()
        {
            if (tabTemplate != null)
                tabTemplate.gameObject.SetActive(false);
            if (chipTemplate != null)
                chipTemplate.SetActive(false);

            // Long map names shrink to fit the title box instead of truncating.
            if (title != null) {
                float size = title.fontSize;
                title.fontSizeMax = size;
                title.fontSizeMin = size * minTitleScale;
                title.enableAutoSizing = true;
            }

            m_PartGroups = new CanvasGroup[transitionParts.Length];
            m_PartPositions = new Vector2[transitionParts.Length];
            for (int i = 0; i < transitionParts.Length; i++) {
                var part = transitionParts[i];
                if (part == null)
                    continue;
                m_PartGroups[i] = part.TryGetComponent(out CanvasGroup group) ? group : part.gameObject.AddComponent<CanvasGroup>();
                m_PartPositions[i] = part.anchoredPosition;
            }
        }

        private void OnDisable() => ResetTransition();

        public void Show(MapChoice choice, int variantIndex, bool animate)
        {
            if (choice == null)
                return;

            var map = choice.Map;
            Set(title, map.DisplayName);
            Set(description, map.Description);
            BuildChips(map);
            BuildTabs(choice, variantIndex);

            if (animate)
                PlayTransition();
        }

        /// <summary>Shows the Random entry: no chips or variants, just what it picks from.</summary>
        public void ShowRandom(int mapCount, bool animate)
        {
            Set(title, randomTitleText.Resolve());
            Set(description, randomDescriptionText.Resolve(mapCount));
            ClearChips();
            HideTabs();

            if (animate)
                PlayTransition();
        }

        /// <summary>Blanks everything, e.g. when the mode allows no maps.</summary>
        public void Clear()
        {
            Set(title, string.Empty);
            Set(description, string.Empty);
            ClearChips();
            HideTabs();
        }

        public void SetVariant(int variantIndex)
        {
            for (int i = 0; i < m_TabCount; i++)
                m_Tabs[i].SetActive(i == variantIndex);
        }

        private void BuildChips(Maps.Map map)
        {
            if (chipTemplate == null) {
                ClearChips();
                return;
            }
            m_ChipCount = 0;
            AddChip(SizeName(map.Size));
            AddChip(map.MinPlayers == map.MaxPlayers
                ? exactPlayersFormatText.Resolve(map.MaxPlayers)
                : playersFormatText.Resolve(map.MinPlayers, map.MaxPlayers));
            for (int i = 0; i < map.TagCount; i++) {
                string tag = map.GetTag(i);
                if (!string.IsNullOrWhiteSpace(tag))
                    AddChip(tag);
            }
            for (int i = m_ChipCount; i < m_Chips.Count; i++)
                m_Chips[i].SetActive(false);
            if (chipRow != null)
                chipRow.SetActive(m_ChipCount > 0);
        }

        // Chips are reused across maps; extra ones are deactivated rather than destroyed.
        private void AddChip(string text)
        {
            if (m_ChipCount == m_Chips.Count) {
                var chip = Instantiate(chipTemplate, chipTemplate.transform.parent);
                chip.name = $"Chip {m_Chips.Count}";
                m_Chips.Add(chip);
                m_ChipLabels.Add(chip.GetComponentInChildren<TMP_Text>(true));
            }
            m_Chips[m_ChipCount].SetActive(true);
            Set(m_ChipLabels[m_ChipCount], text);
            m_ChipCount++;
        }

        private string SizeName(Maps.MapSize size)
        {
            int index = (int)size;
            return index >= 0 && index < sizeNamesText.Length ? sizeNamesText[index].Resolve() : string.Empty;
        }

        private void ClearChips()
        {
            m_ChipCount = 0;
            for (int i = 0; i < m_Chips.Count; i++)
                m_Chips[i].SetActive(false);
            if (chipRow != null)
                chipRow.SetActive(false);
        }

        private void HideTabs()
        {
            m_TabCount = 0;
            if (variantRow != null)
                variantRow.SetActive(false);
        }

        // Tabs are reused across maps; extra ones are deactivated rather than destroyed.
        private void BuildTabs(MapChoice choice, int variantIndex)
        {
            var variants = choice.Variants;
            bool show = variants.Count > 1 && tabTemplate != null;
            if (variantRow != null)
                variantRow.SetActive(show);

            m_TabCount = show ? variants.Count : 0;
            while (m_Tabs.Count < m_TabCount) {
                var tab = Instantiate(tabTemplate, tabParent != null ? tabParent : tabTemplate.transform.parent);
                tab.name = $"Tab {m_Tabs.Count}";
                // Right after the template and earlier tabs, so a layout row keeps hints placed after them at the end.
                if (tab.transform.parent == tabTemplate.transform.parent)
                    tab.transform.SetSiblingIndex(tabTemplate.transform.GetSiblingIndex() + m_Tabs.Count + 1);
                tab.Clicked += OnTabClicked;
                m_Tabs.Add(tab);
            }

            for (int i = 0; i < m_Tabs.Count; i++) {
                bool used = i < m_TabCount;
                m_Tabs[i].gameObject.SetActive(used);
                if (used)
                    m_Tabs[i].Setup(i, variants[i].VariantName, i == variantIndex);
            }
        }

        private void OnTabClicked(int index) => VariantClicked?.Invoke(index);

        private void PlayTransition()
        {
            ResetTransition();
            m_Transition = DOTween.Sequence().SetUpdate(true).SetLink(gameObject);
            for (int i = 0; i < transitionParts.Length; i++) {
                var part = transitionParts[i];
                if (part == null)
                    continue;
                var group = m_PartGroups[i];
                group.alpha = 0f;
                part.anchoredPosition = m_PartPositions[i] + transitionOffset;
                float at = i * transitionStagger;
                m_Transition.Insert(at, group.DOFade(1f, transitionDuration).SetEase(transitionEase));
                m_Transition.Insert(at, part.DOAnchorPos(m_PartPositions[i], transitionDuration).SetEase(transitionEase));
            }
        }

        private void ResetTransition()
        {
            m_Transition?.Kill();
            m_Transition = null;
            for (int i = 0; i < transitionParts.Length; i++) {
                if (transitionParts[i] == null)
                    continue;
                m_PartGroups[i].alpha = 1f;
                transitionParts[i].anchoredPosition = m_PartPositions[i];
            }
        }

        private static void Set(TMP_Text text, string value)
        {
            if (text != null)
                text.text = value;
        }
    }
}
