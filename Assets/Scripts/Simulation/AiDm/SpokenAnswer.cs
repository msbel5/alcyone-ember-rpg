using System.Collections.Generic;
using System.Linq;

namespace EmberCrpg.Simulation.AiDm
{
    /// <summary>
    /// What of an answer is still to be read out. The text arrives in pieces, grows, and may be replaced at the end.
    /// Only finished sentences are handed out, and each of them once.
    /// </summary>
    public sealed class SpokenAnswer
    {
        private static readonly string[] Nothing = new string[0];
        private List<string> _said = new List<string>();
        private string _text;
        private bool _finished;

        /// <summary>Somebody asked something new, or somebody else speaks.</summary>
        public void Begin()
        {
            _said.Clear();
            _text = null;
        }

        /// <param name="finished">False while the model still writes: the last sentence may change until then.</param>
        /// <param name="replaced">What was handed out before belongs to an answer that no longer counts.</param>
        public IReadOnlyList<string> Next(string text, bool finished, out bool replaced)
        {
            replaced = false;
            if (text == _text && finished == _finished) return Nothing; // the screen asks in every frame
            _text = text;
            _finished = finished;

            int end = 0;
            var sentences = SpeechSentenceChunker.Drain(text, ref end);
            string rest = finished && text != null ? text.Substring(end).Trim() : string.Empty;
            if (SpeechSentenceChunker.IsSpeech(rest)) sentences.Add(rest);

            if (sentences.Count >= _said.Count && _said.SequenceEqual(sentences.Take(_said.Count)))
            {
                var next = sentences.Skip(_said.Count).ToList();
                _said = sentences;
                return next;
            }
            // Cleaned up at the end: what was read stays read. Nothing in common: it is another answer.
            var fresh = sentences.Except(_said).ToList();
            replaced = sentences.Count > 0 && fresh.Count == sentences.Distinct().Count();
            if (sentences.Count > 0) _said = sentences;
            return fresh;
        }
    }
}
