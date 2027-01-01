using UnityEngine;
using System.Text;

namespace MyGame.NPC
{
    /// <summary>
    /// Utility for creating a typewriter text reveal effect.
    /// Gradually reveals dialogue text character-by-character with optional punctuation pauses.
    /// 
    /// Usage:
    /// 1. Create a new instance or call Reset() with full text
    /// 2. Call Update(deltaTime) each frame
    /// 3. Check IsComplete or query GetDisplayedText() for current progress
    /// 4. Optionally call CompleteInstantly() to skip animation
    /// 
    /// The typewriter operates independently of DialogueManager state.
    /// It is a stateless text animation utility.
    /// </summary>
    public class TypewriterEffect
    {
        private string fullText;
        private float charsPerSecond = 50f;
        private float punctuationPauseDuration = 0.1f;
        private bool instantDisplay = false;

        private float elapsedTime = 0f;
        private int displayedCharCount = 0;
        private bool isComplete = false;

        private StringBuilder displayBuffer = new StringBuilder();

        /// <summary>
        /// Creates a new typewriter effect with the given text and speed.
        /// </summary>
        public TypewriterEffect(string text, float charsPerSecond = 50f, float punctuationPause = 0.1f, bool instant = false)
        {
            Reset(text, charsPerSecond, punctuationPause, instant);
        }

        /// <summary>
        /// Resets the typewriter to show new text.
        /// </summary>
        public void Reset(string text, float charsPerSecond = 50f, float punctuationPause = 0.1f, bool instant = false)
        {
            fullText = text ?? string.Empty;
            this.charsPerSecond = Mathf.Max(1f, charsPerSecond);
            this.punctuationPauseDuration = Mathf.Max(0f, punctuationPause);
            this.instantDisplay = instant;

            elapsedTime = 0f;
            displayedCharCount = 0;
            isComplete = instant || string.IsNullOrEmpty(fullText);

            displayBuffer.Clear();
            UpdateDisplayBuffer();
        }

        /// <summary>
        /// Updates the typewriter effect. Call once per frame.
        /// </summary>
        public void Update(float deltaTime)
        {
            if (isComplete || instantDisplay)
                return;

            elapsedTime += deltaTime;

            int targetCharCount = CalculateTargetCharCount(elapsedTime);
            displayedCharCount = targetCharCount;

            if (displayedCharCount >= fullText.Length)
            {
                displayedCharCount = fullText.Length;
                isComplete = true;
            }

            UpdateDisplayBuffer();
        }

        /// <summary>
        /// Gets the currently displayed text (up to the calculated character count).
        /// </summary>
        public string GetDisplayedText()
        {
            return displayBuffer.ToString();
        }

        /// <summary>
        /// Gets the percentage of text revealed (0 to 1).
        /// </summary>
        public float GetProgress()
        {
            if (fullText.Length == 0)
                return 1f;

            return (float)displayedCharCount / fullText.Length;
        }

        /// <summary>
        /// Whether the typewriter effect is complete (all text revealed).
        /// </summary>
        public bool IsComplete => isComplete;

        /// <summary>
        /// Instantly completes the typewriter effect, revealing all remaining text.
        /// </summary>
        public void CompleteInstantly()
        {
            displayedCharCount = fullText.Length;
            isComplete = true;
            UpdateDisplayBuffer();
        }

        /// <summary>
        /// Gets the full (untruncated) text.
        /// </summary>
        public string GetFullText() => fullText;

        // ============ Private Helpers ============

        private int CalculateTargetCharCount(float timeElapsed)
        {
            if (string.IsNullOrEmpty(fullText))
                return 0;

            int charCount = 0;
            float timeAccumulated = 0f;
            float timePerChar = 1f / charsPerSecond;

            for (int i = 0; i < fullText.Length; i++)
            {
                char c = fullText[i];

                // Add time for this character and check BEFORE adding any punctuation pause,
                // so the character itself reveals on schedule - the pause delays what comes
                // AFTER it, not the character itself.
                timeAccumulated += timePerChar;

                if (timeAccumulated > timeElapsed)
                    break;

                charCount = i + 1;

                // Add punctuation pause after committing to reveal this character, so it
                // delays the next character's reveal instead of this one's.
                if (IsPunctuation(c))
                {
                    timeAccumulated += punctuationPauseDuration;
                }
            }

            return charCount;
        }

        private void UpdateDisplayBuffer()
        {
            displayBuffer.Clear();

            if (displayedCharCount > 0 && !string.IsNullOrEmpty(fullText))
            {
                displayBuffer.Append(fullText, 0, Mathf.Min(displayedCharCount, fullText.Length));
            }
        }

        private bool IsPunctuation(char c)
        {
            return c == '.' || c == '!' || c == '?';
        }
    }
}
