using System.Collections.Generic;
using UnityEngine;

namespace MyGame.NPC
{
    public enum BarkPickMode
    {
        /// <summary>Any line, any time (can repeat).</summary>
        Random = 0,
        /// <summary>Random, but never the same line twice in a row.</summary>
        RandomNoImmediateRepeat = 1,
        /// <summary>Top to bottom, looping.</summary>
        Sequential = 2
    }

    /// <summary>
    /// A bundle of bark lines that share a mood/situation ("idle grumbles", "after the blackout", ...).
    /// Create via: Create > Game > Dialogue > Bark Set. Stateless - the NPCBarker remembers its own position.
    /// </summary>
    [CreateAssetMenu(fileName = "Barks_New", menuName = "Game/Dialogue/Bark Set", order = 2)]
    public class BarkSet : ScriptableObject
    {
        [SerializeField] private BarkPickMode pickMode = BarkPickMode.RandomNoImmediateRepeat;
        [SerializeField] private List<BarkLine> lines = new List<BarkLine>();

        public BarkPickMode PickMode => pickMode;
        public IReadOnlyList<BarkLine> Lines => lines;
        public int LineCount => lines.Count;

        /// <summary>
        /// Picks the next line. 'state' is caller-owned memory (start it at -1): the last index used.
        /// </summary>
        public bool TryPick(ref int state, out BarkLine line)
        {
            line = default;
            int n = lines.Count;
            if (n == 0) return false;

            int index;
            switch (pickMode)
            {
                case BarkPickMode.Sequential:
                    index = (state + 1) % n;
                    break;

                case BarkPickMode.RandomNoImmediateRepeat:
                    if (n == 1) index = 0;
                    else if (state < 0) index = Random.Range(0, n);
                    else
                    {
                        index = Random.Range(0, n - 1);
                        if (index >= state) index++;
                    }
                    break;

                default:
                    index = Random.Range(0, n);
                    break;
            }

            state = index;
            line = lines[index];
            return true;
        }
    }
}
