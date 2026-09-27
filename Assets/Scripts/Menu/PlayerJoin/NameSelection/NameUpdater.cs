using System;
using System.Collections;
using CQC.Game.Menu.PlayerJoin;
using Game.Player;
using TMPro;
using UnityEngine;

namespace CQC.Game.Menu.PlayerJoin.NameSelection
{
    public class NameUpdater : MonoBehaviour
    {
        private const float k_LetterDuration = 0.14f;
        private const float k_LetterStagger = 0.035f;
        private const float k_LetterTravel = 0.24f;
        private const string k_NameMonospaceTag = "<mspace=0.9em>";
        [SerializeField] private TMP_Text nameText;
        [SerializeField] private NameSelectionFlow nameSelection;

        private PlayerJoinUI m_PlayerJoinUI;
        private Coroutine m_SwitchAnimation;
        private string m_DisplayedName;

        private void OnEnable()
        {
            m_PlayerJoinUI = GetComponentInParent<PlayerJoinUI>();
            nameSelection.onConfirmed.AddListener(OnNameUpdated);

            m_PlayerJoinUI.PlayerChanged += OnPlayerChanged;
            OnPlayerChanged();
        }

        private void OnPlayerChanged()
        {
            if (m_PlayerJoinUI?.Player != null)
            {
                UpdateNameText(m_PlayerJoinUI.Player.PilotName);
                nameSelection?.SetDisplayedName(m_PlayerJoinUI.Player.PilotName);
            }
            else
            {
                UpdateNameText("???");
            }
        }

        private void OnDisable()
        {
            nameSelection.onConfirmed.RemoveListener(OnNameUpdated);
            if (m_PlayerJoinUI != null)
                m_PlayerJoinUI.PlayerChanged -= OnPlayerChanged;

            StopSwitchAnimation();
            SetNameText(m_DisplayedName);
        }

        private void OnNameUpdated(string pilotName)
        {
            if (m_PlayerJoinUI?.Player != null)
                m_PlayerJoinUI.Player.PilotName = pilotName;

            if (string.Equals(m_DisplayedName, pilotName, StringComparison.Ordinal))
                return;

            if (!Application.isPlaying || nameText == null || m_DisplayedName == null)
            {
                UpdateNameText(pilotName);
                return;
            }

            StopSwitchAnimation();
            var oldName = m_DisplayedName;
            SetNameText(oldName);
            m_DisplayedName = pilotName;
            m_SwitchAnimation = StartCoroutine(SwitchName(oldName, pilotName));
        }

        private void UpdateNameText(string name)
        {
            StopSwitchAnimation();
            m_DisplayedName = name;
            SetNameText(name);
        }

        private IEnumerator SwitchName(string oldName, string newName)
        {
            yield return AnimateLetters(oldName, true);
            SetNameText(newName);
            yield return AnimateLetters(newName, false);
            nameText.ForceMeshUpdate();
            m_SwitchAnimation = null;
        }

        private IEnumerator AnimateLetters(string name, bool outgoing)
        {
            var duration = k_LetterDuration + Mathf.Max(0, name.Length - 1) * k_LetterStagger;
            var elapsed = 0f;
            while (elapsed < duration)
            {
                AnimateNameGlyphs(name.Length, elapsed, outgoing);
                elapsed += Time.unscaledDeltaTime;
                yield return null;
            }

            AnimateNameGlyphs(name.Length, duration, outgoing);
        }

        private void AnimateNameGlyphs(int nameLength, float elapsed, bool outgoing)
        {
            nameText.ForceMeshUpdate();
            var textInfo = nameText.textInfo;
            for (var i = 0; i < nameLength && i < textInfo.characterCount; i++)
            {
                var character = textInfo.characterInfo[i];
                if (!character.isVisible)
                    continue;

                var progress = Mathf.Clamp01((elapsed - i * k_LetterStagger) / k_LetterDuration);
                var eased = outgoing ? progress * progress : 1f - Mathf.Pow(1f - progress, 3f);
                var alpha = outgoing ? 1f - eased : eased;
                var offset = outgoing ? k_LetterTravel * eased : -k_LetterTravel * (1f - eased);
                var mesh = textInfo.meshInfo[character.materialReferenceIndex];
                var verticalOffset = (character.ascender - character.descender) * offset;
                for (var vertex = 0; vertex < 4; vertex++)
                {
                    var index = character.vertexIndex + vertex;
                    mesh.vertices[index].y += verticalOffset;
                    var color = mesh.colors32[index];
                    color.a = (byte)Mathf.RoundToInt(color.a * alpha);
                    mesh.colors32[index] = color;
                }
            }

            nameText.UpdateVertexData(TMP_VertexDataUpdateFlags.Vertices | TMP_VertexDataUpdateFlags.Colors32);
        }

        private void StopSwitchAnimation()
        {
            if (m_SwitchAnimation == null)
                return;

            StopCoroutine(m_SwitchAnimation);
            m_SwitchAnimation = null;
            if (nameText != null)
                nameText.ForceMeshUpdate();
        }

        private void SetNameText(string name)
        {
            if (nameText != null && name != null)
                nameText.text = k_NameMonospaceTag + name;
        }
    }
}
