using System.Collections.Generic;

namespace Riry.RiryTools.Editor
{
    /// <summary>
    /// Splits each recorded packet in Unity: face tracking parameters go to the OSC receiver under their Remap target
    /// names, the Gesture/Expression parameters to FTEmulatorGesturePlayback. A packet that needs no change reaches the
    /// receiver as it was recorded.
    /// </summary>
    internal static class FTEmulatorPlaybackRouter
    {
        private static readonly List<FTEmulatorOscMessage> Messages = new List<FTEmulatorOscMessage>();

        internal static void Route(byte[] data, FTEmulatorOscReceiver receiver)
        {
            Messages.Clear();
            // A packet that does not decode is the receiver's to count.
            if (!FTEmulatorOscCodec.TryDecode(data, data.Length, Messages, out string _))
            {
                receiver.Receive(data, data.Length, null);
                return;
            }
            FTEmulatorRemap remap = FTEmulatorRemap.Current;
            if (!Changes(remap))
            {
                receiver.Receive(data, data.Length, null);
                return;
            }
            foreach (FTEmulatorOscMessage message in Messages)
            {
                if (!FTEmulatorOscCodec.TryDecodeParameter(message, out FTEmulatorParameterValue value))
                {
                    Forward(message, receiver);
                    continue;
                }
                if (FTEmulatorRemap.CategoryOf(value.Name) == FTEmulatorRemap.Category.Gesture)
                {
                    FTEmulatorGesturePlayback.Recorded(value);
                    continue;
                }
                foreach (string target in remap != null ? remap.Route(value.Name) : new[] { value.Name })
                {
                    byte[] packet = FTEmulatorOscCodec.Encode(FTEmulatorOscCodec.ParameterPrefix + target, Argument(value));
                    receiver.Receive(packet, packet.Length, null);
                }
            }
        }

        // True when a message is a Gesture/Expression parameter or a face tracking parameter that does not play as itself.
        private static bool Changes(FTEmulatorRemap remap)
        {
            foreach (FTEmulatorOscMessage message in Messages)
            {
                if (!FTEmulatorOscCodec.TryDecodeParameter(message, out FTEmulatorParameterValue value)) continue;
                if (FTEmulatorRemap.CategoryOf(value.Name) == FTEmulatorRemap.Category.Gesture) return true;
                if (remap == null) continue;
                string[] route = remap.Route(value.Name);
                if (route.Length != 1 || route[0] != value.Name) return true;
            }
            return false;
        }

        // A message that is not an avatar parameter, sent on by itself. One with several arguments cannot be encoded again
        // and is left out.
        private static void Forward(FTEmulatorOscMessage message, FTEmulatorOscReceiver receiver)
        {
            if (message.Arguments.Count != 1) return;
            FTEmulatorOscArgument argument = message.Arguments[0];
            object value;
            switch (argument.Tag)
            {
                case 'f': value = argument.Float; break;
                case 'i': value = argument.Int; break;
                case 'T': value = true; break;
                case 'F': value = false; break;
                case 's': value = argument.Text ?? ""; break;
                case 'b': value = argument.Blob ?? new byte[0]; break;
                default: return;
            }
            byte[] packet = FTEmulatorOscCodec.Encode(message.Address, value);
            receiver.Receive(packet, packet.Length, null);
        }

        private static object Argument(FTEmulatorParameterValue value)
        {
            switch (value.Type)
            {
                case FTEmulatorValueType.Bool: return value.Value != 0f;
                case FTEmulatorValueType.Int: return (int)value.Value;
                default: return value.Value;
            }
        }
    }
}

// ============================================================================
// GLOSSARY: FTEmulator playback router
// ============================================================================
//
// FTEmulatorPlaybackRouter (this file)  Between FTEmulatorRecording.Advance and the OSC receiver.
//   Route(data, receiver)    A packet that does not decode, or needs no change (Changes), goes to the receiver as recorded.
//                            Otherwise each message: Gesture/Expression parameters (FTEmulatorRemap.CategoryOf) to
//                            FTEmulatorGesturePlayback.Recorded; face tracking parameters encoded again once per
//                            FTEmulatorRemap.Route target (none: not played); other messages sent on by themselves (Forward;
//                            one with several arguments is left out).
