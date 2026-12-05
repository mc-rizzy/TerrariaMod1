using System.Collections.Generic;
using Microsoft.Xna.Framework;

// Represents the total animation file (e.g. IdleAnimation.json)
namespace Terrarians.Helper{
    public class AnimationData
    {
        public List<AnimFrame> Frames { get; set; }
    }

    public class AnimFrame
    {
        public float durationToNextFrame { get; set; }
        public string smoothing { get; set; } // "linear", "easeIn", "easeOut", "ease", "instant"
        public Dictionary<string, TransformData> vectors { get; set; }
    }

    public class TransformData
    {
        public float rotation { get; set; } // Stored in degrees in JSON
        public string rotatingDirection { get; set; } // "clockwise", "counterclockwise"
        public float positionX { get; set; }
        public float positionY { get; set; }
        public int zIndex { get; set; }
    }

    // A helper struct to hold calculation data before drawing
    public struct DrawCommand
    {
        public LimbID LimbId;
        public Vector2 Position;
        public float Rotation;
        public int ZIndex;

        public DrawCommand(LimbID id, Vector2 pos, float rot, int z)
        {
            LimbId = id;
            Position = pos;
            Rotation = rot;
            ZIndex = z;
        }
    }
}