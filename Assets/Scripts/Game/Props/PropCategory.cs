using System;
using CQC.Game.Destruction;
using CQC.Game.Fracture;
using Unity.U2D.Physics;
using UnityEngine;

namespace CQC.Game.Props
{
    /// <summary>
    /// Groups props in the Level Editor palette and picks defaults for new art. The art folder
    /// <c>Assets/Art/Props/&lt;Category&gt;/</c> uses these names. Append new categories at the end.
    /// </summary>
    public enum PropCategory
    {
        Asteroid = 0,
        NavBeacon = 1,
        Gate = 2,
        Satellite = 3,
        Cargo = 4,
        Debris = 5,
        Station = 6,
        Other = 7,
        /// <summary>Scripted props ships use by touching them, e.g. a shield recharge pad.</summary>
        Pickup = 8,
        /// <summary>Whole stations assembled from Station pieces. Hidden from the palette's "All" tab.</summary>
        StationLayout = 9,
    }

    /// <summary>How a prop takes part in physics.</summary>
    public enum PropBody
    {
        /// <summary>Solid but never moves (stations, gates).</summary>
        Static = 0,
        /// <summary>Solid, drifts when shot or pushed, then slows down (rocks, beacons, cargo).</summary>
        Dynamic = 1,
        /// <summary>No collider: background decoration that ships and bullets pass through.</summary>
        None = 2,
    }

    /// <summary>The switches the Level Editor shows for a prop: how it breaks and how it moves.</summary>
    [Serializable]
    public struct PropBehaviour
    {
        [Tooltip("Bullets and explosions erode the prop pixel by pixel.")]
        public bool pixelDestruction;
        [Tooltip("The prop shatters into fragments: when a hit cuts it apart, or on its first hit without pixel destruction.")]
        public bool fracture;
        [Tooltip("Static: solid and fixed. Dynamic: solid and pushable. None: decoration with no collider.")]
        public PropBody body;

        public static PropBehaviour Default => new() { pixelDestruction = true, body = PropBody.Dynamic };

        /// <summary>The switches <paramref name="prop"/> has, read from its components (a prefab or a placed copy).</summary>
        public static PropBehaviour Of(GameObject prop)
        {
            var pose = prop.GetComponent<PhysicsPose>();
            return new PropBehaviour
            {
                pixelDestruction = prop.GetComponent<DestructionObject>() != null,
                fracture = prop.GetComponent<BreakableObject>() != null,
                body = pose == null ? PropBody.None : pose.definition.type == PhysicsBody.BodyType.Static ? PropBody.Static : PropBody.Dynamic,
            };
        }

        /// <summary>Destruction and fracture need a collider to be hit, so they only apply with a body.</summary>
        public bool IsSolid => body != PropBody.None;
        public bool HasPixelDestruction => pixelDestruction && IsSolid;
        public bool HasFracture => fracture && IsSolid;

        public override string ToString() =>
            $"{body}{(HasPixelDestruction ? " + pixel destruction" : string.Empty)}{(HasFracture ? " + fracture" : string.Empty)}";
    }
}
