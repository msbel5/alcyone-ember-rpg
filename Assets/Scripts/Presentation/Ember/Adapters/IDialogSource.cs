using System.Collections.Generic;

namespace EmberCrpg.Presentation.Ember.Adapters
{
    /// <summary>
    /// Audit (eighth pass B-P2): moved out of DialogBoxPanel.cs so adapter
    /// types can implement it without taking a using on the UI namespace.
    /// The dialog source is a command-channel surface the simulation hands
    /// to the player: it knows the current NPC line, the available Ask-About
    /// topics, and which topic the player just picked.
    /// </summary>
    public interface IDialogSource
    {
        /// <summary>M3b: stable key binding this conversation's speaker to a voice signature.</summary>
        ulong VoiceKey => 0UL;

        /// <summary>Whether a woman's voice belongs to the face, or null when nobody can tell.</summary>
        bool? SpeaksAsWoman => null;

        string GetCurrentLine();
        IReadOnlyList<string> GetTopics();
        void SelectTopic(string topicId);

        /// <summary>The topic as the player would say it. One without words is not shown.</summary>
        string GetTopicLabel(string topicId) => null;

        /// <summary>Whether the player already has the answer they would get now.</summary>
        bool WasAsked(string topicId) => false;
        void AskFreeText(string question) { }

        /// <summary>
        /// Ends the current conversation — clears the active speaker, line, and per-NPC topic set. Called when
        /// the player switches dialog context (e.g. opens the Oracle) so a stale NPC conversation cannot bleed
        /// its topics or replies into the new one. Default no-op for stateless / single-context sources.
        /// </summary>
        void EndConversation() { }

        /// <summary>
        /// True while the dialog source is waiting on an async LLM (NPC line
        /// generation, DM ConsultFate response, etc.). Panels poll this to
        /// render a "thinking…" indicator instead of an empty / stale line.
        /// Default false for sources that never block.
        /// </summary>
        bool IsThinking => false;

        /// <summary>The actor to trade with when the speaker has wares, else 0.</summary>
        ulong TraderId => 0UL;

        /// <summary>Why the current line is the game's own and not the language model's, or null when it is not.</summary>
        string AnswerNote => null;

        /// <summary>Asks the model once more for the line it did not give.</summary>
        void AskAgain() { }

        /// <summary>Why the other side ended the talk (danger, death), or null while it may go on.</summary>
        string BrokenOffBecause => null;
    }

    /// <summary>
    /// Audit (eighth pass B-P2): portrait-aware dialog source. The lookup of
    /// the sprite by name is left to a separate ISpriteByName provider on
    /// the host so this interface stays free of UnityEngine types.
    /// </summary>
    public interface IDialogSourcePortrait : IDialogSource
    {
        string GetPortraitName();
    }
}
