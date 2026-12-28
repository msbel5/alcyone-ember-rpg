using System;
using System.Collections.Generic;
using EmberCrpg.Domain.Worldgen;
using EmberCrpg.Presentation.Ember.Adapters;

namespace EmberCrpg.Presentation.Ember.UI.InGame.Screens
{
    /// <summary>Reads the saved opening and public pre-game events only. Never inspect live memories or quest secrets.</summary>
    public sealed class HistoryPages
    {
        private const int Size = 5;
        private readonly List<WorldHistoryEvent> _source;
        private readonly string[] _opening;
        private readonly DomainSimulationAdapter _game;
        private readonly List<int> _matching = new();
        private int _lastYear;
        public bool Active, Opening, Recent;
        public bool Local = true;
        public int Offset { get; private set; }
        public int Count => Opening ? _opening.Length : _matching.Count;
        public bool More => Offset + Size < Count;
        public string Town => _game.World.Overland != null && _game.World.Overland.TryGetSettlement(_game.StartingSettlement, out var home)
            ? home.Name : null;

        public HistoryPages(DomainSimulationAdapter game)
        {
            _game = game;
            _source = game.World.Chronicle;
            _opening = game.World.OpeningHistory ?? Array.Empty<string>();
            foreach (var entry in _source)
                if (entry != null) _lastYear = Math.Max(_lastYear, entry.Year);
            Local = Town != null;
            Filter();
        }

        // Save loads can replace the lists while keeping the adapter alive.
        public bool BelongsTo(DomainSimulationAdapter game) => _game == game &&
            _source == game.World.Chronicle && _opening == game.World.OpeningHistory;

        public void Filter()
        {
            Offset = 0;
            _matching.Clear();
            if (Opening) return;
            for (int i = 0; i < _source.Count; i++)
            {
                var e = _source[i];
                if (e == null || e.Kind == WorldHistoryKind.FigureAssassinated || e.Kind == WorldHistoryKind.None) continue;
                if (Local && !e.PrimarySettlement.Equals(_game.StartingSettlement) && !e.SecondarySettlement.Equals(_game.StartingSettlement)) continue;
                if (Recent && _lastYear - e.Year >= 100) continue;
                _matching.Add(i);
            }
            _matching.Sort((a, b) => _source[b].Year != _source[a].Year ?
                _source[b].Year.CompareTo(_source[a].Year) : a.CompareTo(b));
        }

        public void Turn(bool forward)
        {
            if (forward && More) Offset += Size;
            else if (!forward && Offset > 0) Offset -= Size;
        }

        public IEnumerable<string> Lines()
        {
            if (Count == 0) yield return Opening ? "This save has no surviving opening account." :
                "No public record survives for this selection.";
            for (int i = Offset; i < Math.Min(Count, Offset + Size); i++)
            {
                if (Opening) { yield return _opening[i]; continue; }
                var e = _source[_matching[i]];
                var place = e.PrimarySettlement is { } id && _game.World.Overland != null &&
                    _game.World.Overland.TryGetSettlement(id, out var town) ? " · " + town.Name : "";
                yield return $"Year {e.Year} of the old era{place} — {e.Subject}\n{e.Detail}";
            }
        }
    }
}
