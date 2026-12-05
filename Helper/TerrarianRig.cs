using Microsoft.Xna.Framework;
using System.Collections.Generic;

namespace Terrarians.Helper{
    public enum LimbID
    {
        LowerTorso, UpperTorso, Neck, Head,
        LeftBreast, RightBreast,
        UpperArmL, LowerArmL, HandL,
        UpperArmR, LowerArmR, HandR,
        UpperLegL, LowerLegL, FootL,
        UpperLegR, LowerLegR, FootR
    }

    public class LimbDef
    {
        public string TexturePath;
        public Vector2 Pivot1; // Where I attach to my parent (Origin point for drawing)
        public Vector2 Pivot2; // Where my child attaches to me
        public LimbID? Parent; // Nullable, as the root has no parent

        public LimbDef(string texture, float p1X, float p1Y, float p2X, float p2Y, LimbID? parent)
        {
            TexturePath = "Terrarians/Assets/Terrarian1/" + texture;
            Pivot1 = new Vector2(p1X, p1Y);
            Pivot2 = new Vector2(p2X, p2Y);
            Parent = parent;
        }
    }

    public static class TerrarianRig
    {
        // The hardcoded Rig map defining origins and parent-child relationships
        public static Dictionary<LimbID, LimbDef> Rig = new Dictionary<LimbID, LimbDef>()
        {
            // ROOT: Lower Torso (Pivot 2 connects to Upper Torso, Pivot 1 is center of mass)
            { LimbID.LowerTorso, new LimbDef("LowerTorso", 9, 10, 9, 2, null) },

            // CORE BRANCH
            { LimbID.UpperTorso, new LimbDef("UpperTorso", 9, 13, 9, 0, LimbID.LowerTorso) },
            { LimbID.Neck,       new LimbDef("Neck",       1,  5,  1,  2, LimbID.UpperTorso) },
            { LimbID.Head,       new LimbDef("Head",       5, 9, 5, 0, LimbID.Neck) },
            
            { LimbID.LeftBreast, new LimbDef("LeftBreast", 3, 6, 0, 0, LimbID.UpperTorso) },
            { LimbID.RightBreast,new LimbDef("RightBreast",3, 6, 0, 0, LimbID.UpperTorso) },

            // LEFT ARM BRANCH
            { LimbID.UpperArmL,  new LimbDef("UpperArmL",  3,  1,  2, 14, LimbID.UpperTorso) },
            { LimbID.LowerArmL,  new LimbDef("LowerArmL",  5,  1,  1, 12, LimbID.UpperArmL) },
            { LimbID.HandL,      new LimbDef("HandL",      1,  0,  0,  0, LimbID.LowerArmL) },

            // RIGHT ARM BRANCH
            { LimbID.UpperArmR,  new LimbDef("UpperArmR",  1,  1,  2, 14, LimbID.UpperTorso) },
            { LimbID.LowerArmR,  new LimbDef("LowerArmR",  1,  1,  5, 12, LimbID.UpperArmR) },
            { LimbID.HandR,      new LimbDef("HandR",      2,  0,  0,  0, LimbID.LowerArmR) },

            // LEFT LEG BRANCH (Connected to Lower Torso)
            { LimbID.UpperLegL,  new LimbDef("UpperLegL",  5,  4,  4, 21, LimbID.LowerTorso) },
            { LimbID.LowerLegL,  new LimbDef("LowerLegL",  4,  2,  3, 21, LimbID.UpperLegL) },
            { LimbID.FootL,      new LimbDef("FootL",      3,  0,  0,  0, LimbID.LowerLegL) },

            // RIGHT LEG BRANCH
            { LimbID.UpperLegR,  new LimbDef("UpperLegR",  4,  3,  5, 21, LimbID.LowerTorso) },
            { LimbID.LowerLegR,  new LimbDef("LowerLegR",  1,  1,  2, 21, LimbID.UpperLegR) },
            { LimbID.FootR,      new LimbDef("FootR",      2,  0,  0,  0, LimbID.LowerLegR) }
        };
        // Note: Adjust the placeholder numbers above to match your actual pixel coordinates!

        public static float ApplyEasing(float t, string type){
            switch (type.ToLower()){
                case "easein": return t * t;
                case "easeout": return t * (2f - t);
                case "ease": return t * t * (3f - 2f * t); // Smoothstep
                case "instant": return 0f; // Stays on Frame A until it snaps to Frame B
                case "linear":
                default: return t; 
            }
        }
    }


    
}