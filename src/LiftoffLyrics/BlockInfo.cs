using UnityEngine;

namespace LiftoffLyrics
{
    /// <summary>
    /// One block of words as the flat test view needs it: where it is, what it says, and
    /// how tall one row is. Filled from the real painters, so the panel shows the same
    /// placement the drone sees.
    /// </summary>
    internal struct BlockInfo
    {
        public Vector3 Position;
        public Quaternion Rotation;
        public Color Colour;
        public string Text;
        public float RowHeight;
        public int Rows;
        public float Alpha;
    }
}
