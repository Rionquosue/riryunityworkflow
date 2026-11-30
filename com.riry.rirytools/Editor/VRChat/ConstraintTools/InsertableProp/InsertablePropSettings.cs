using System;
using UnityEngine;
using VRC.SDK3.Avatars.Components;

namespace Riry.RiryTools.Editor
{
    /// <summary>The platform an Insertable prop is built for: PC drops a physics body, Android drops onto a raycast hit.</summary>
    internal enum InsertablePropPlatform { PC, Android }

    /// <summary>Insertable prop's settings, saved with the tab (field names are what Unity serialized before).</summary>
    [Serializable]
    internal sealed class InsertablePropSettings
    {
        public InsertablePropPlatform platform;
        public bool allowSelf = true;
        public bool allowOthers = true;
        public float captureRadius = 0.05f;
        public float gripSmoothing = 0.08f;
        public float insertSmoothing = 0.15f;
        public float stiffness = 1500f;
    }

    /// <summary>What an Insertable prop is built from: the avatar, the prop prefab and the socket.</summary>
    internal sealed class InsertablePropInputs
    {
        public VRCAvatarDescriptor Avatar;
        public GameObject PropPrefab;
        public Transform Socket;
    }
}

// ============================================================================
// GLOSSARY: InsertablePropSettings
//   InsertablePropPlatform   PC or Android.
//   InsertablePropSettings   platform, who may grab (allowSelf, allowOthers), captureRadius, the smoothing values and stiffness.
//   InsertablePropInputs     Avatar, PropPrefab, Socket.
// ============================================================================
