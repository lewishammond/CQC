using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Users;

namespace CQC.Game.UI.InputGlyphs
{
    [CreateAssetMenu(
        menuName = "CQC/UI/Controller Icon Catalog", order = -899,
        fileName = "ControllerIconCatalog")]
    public sealed class ControllerIconCatalog : ScriptableObject
    {
        [SerializeField] private List<ControllerIconEntry> entries = new();

        public bool TryGetIcon(PlayerInput playerInput, out ControllerIconEntry entry)
        {
            if (playerInput != null)
            {
                foreach (InputDevice device in playerInput.devices)
                {
                    foreach (ControllerIconEntry candidate in entries)
                    {
                        if (candidate.Matches(device))
                        {
                            entry = candidate;
                            return true;
                        }
                    }
                }
            }

            return TryGetIcon(PlayerInputGlyphResolver.GetGlyphSet(playerInput), out entry);
        }

        public bool TryGetIcon(InputUser inputUser, out ControllerIconEntry entry)
        {
            if (!inputUser.valid)
            {
                entry = null;
                return false;
            }

            foreach (InputDevice device in inputUser.pairedDevices)
            {
                foreach (ControllerIconEntry candidate in entries)
                {
                    if (candidate.Matches(device))
                    {
                        entry = candidate;
                        return true;
                    }
                }
            }

            return TryGetIcon(PlayerInputGlyphResolver.GetGlyphSet(inputUser), out entry);
        }

        public bool TryGetIcon(InputGlyphSet glyphSet, out ControllerIconEntry entry)
        {
            foreach (ControllerIconEntry candidate in entries)
            {
                if (candidate.GlyphSet == glyphSet)
                {
                    entry = candidate;
                    return true;
                }
            }

            entry = null;
            return false;
        }

        public void ReplaceEntries(IEnumerable<ControllerIconEntry> iconEntries)
        {
            entries = new List<ControllerIconEntry>(iconEntries);
        }
    }

    [Serializable]
    public sealed class ControllerIconEntry
    {
        [field: SerializeField] public string ControllerName { get; private set; }
        [field: SerializeField] public InputGlyphSet GlyphSet { get; private set; }
        [field: SerializeField] public string GlyphPath { get; private set; }
        [field: SerializeField] public List<string> InputSystemLayouts { get; private set; }

        public bool Matches(InputDevice device)
        {
            if (device == null)
                return false;

            foreach (string layout in InputSystemLayouts)
            {
                if (!string.IsNullOrEmpty(layout) &&
                    (string.Equals(device.layout, layout, StringComparison.OrdinalIgnoreCase) ||
                     string.Equals(device.GetType().Name, layout, StringComparison.OrdinalIgnoreCase)))
                {
                    return true;
                }
            }

            return false;
        }

        public static ControllerIconEntry Create(
            string controllerName,
            InputGlyphSet glyphSet,
            string glyphPath,
            params string[] inputSystemLayouts)
        {
            return new ControllerIconEntry
            {
                ControllerName = controllerName,
                GlyphSet = glyphSet,
                GlyphPath = glyphPath,
                InputSystemLayouts = new List<string>(inputSystemLayouts)
            };
        }
    }
}
